// Local multiplayer network (no internet, no accounts): one phone hosts on its hotspot or the shared Wi-Fi,
// the others find it by a UDP broadcast (or type its code) and connect over TCP. The host relays everything and
// decides hits, health and kills. Plain C# (no UnityEngine) so it can be tested on its own; sockets run on
// background threads and hand messages to the game through a queue it drains every frame.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace TorchTag.Net
{
    public enum Msg : byte
    {
        Hello = 1,      // client -> host: name
        Welcome = 2,    // host -> client: your id, mode
        Roster = 3,     // host -> all: players
        Pose = 4,       // anyone: id, position, rotation (host space), floor y, gun, flags
        Shot = 5,       // shooter -> all: id, from, to, gun
        Hit = 6,        // shooter -> host: target, zone, damage
        Damage = 7,     // host -> all: target, attacker, zone, hp, killed
        Start = 8,      // host -> all: mode, seconds of countdown
        End = 9,        // host -> all: winner id or team
        Respawn = 10,   // host -> all: id, hp
        Aligned = 11,   // client -> host: lined up with the host's screen (bool)
        Score = 12,     // host -> all: target score, time left
        Bye = 13,
        Robots = 14,    // host -> all (co-op): wave, core, score and every robot's place and state
        RobotHit = 15,  // client -> host (co-op): robot id, zone, damage
        Bolt = 16,      // host -> all (co-op): a robot's shot to draw
        RobotDead = 17, // host -> all (co-op): robot id, killer, weak spot
    }

    public class Player
    {
        public byte id; public string name = ""; public byte team; public short kills, deaths; public float hp = 130; public bool alive = true, aligned;
    }

    // one received message: type + payload reader + who sent it (host side: the connection id)
    public struct Packet
    {
        public Msg type; public byte[] data; public int from;
        public BinaryReader Reader() { return new BinaryReader(new MemoryStream(data, false)); }
    }

    public static class Wire
    {
        public const int TcpPort = 47778, UdpPort = 47777;
        public const string Tag = "TTAG1";

        public static byte[] Make(Msg t, Action<BinaryWriter> body)
        {
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write((ushort)0); w.Write((byte)t);
            if (body != null) body(w);
            w.Flush();
            var b = ms.ToArray();
            int len = b.Length - 2; b[0] = (byte)(len & 255); b[1] = (byte)(len >> 8);
            return b;
        }

        // reads framed messages from a stream until it closes
        public static void ReadLoop(Stream s, int from, ConcurrentQueue<Packet> q, Func<bool> running)
        {
            var hdr = new byte[2];
            while (running())
            {
                if (!Fill(s, hdr, 2)) break;
                int len = hdr[0] | (hdr[1] << 8);
                if (len < 1) continue;
                var buf = new byte[len];
                if (!Fill(s, buf, len)) break;
                var data = new byte[len - 1]; Buffer.BlockCopy(buf, 1, data, 0, len - 1);
                q.Enqueue(new Packet { type = (Msg)buf[0], data = data, from = from });
            }
        }
        static bool Fill(Stream s, byte[] b, int n)
        {
            int got = 0;
            while (got < n) { int r; try { r = s.Read(b, got, n - got); } catch { return false; } if (r <= 0) return false; got += r; }
            return true;
        }

        public static string LocalIPv4()
        {
            foreach (var a in LocalAddrs()) return a.Key.ToString();
            return "";
        }
        // (address, broadcast) for every up IPv4 interface that is not loopback; hotspot and Wi-Fi first
        // filled on Android from the main thread (Java's interface list is the reliable one there)
        public static volatile List<KeyValuePair<IPAddress, IPAddress>> Cached;
        public static List<KeyValuePair<IPAddress, IPAddress>> LocalAddrs()
        {
            var cached = Cached;
            if (cached != null && cached.Count > 0) return new List<KeyValuePair<IPAddress, IPAddress>>(cached);
            var list = new List<KeyValuePair<IPAddress, IPAddress>>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up && ni.OperationalStatus != OperationalStatus.Unknown) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var ip = ua.Address.GetAddressBytes();
                        byte[] mask = null;
                        try { if (ua.IPv4Mask != null) mask = ua.IPv4Mask.GetAddressBytes(); } catch { }
                        if (mask == null || mask.Length != 4 || (mask[0] | mask[1] | mask[2] | mask[3]) == 0) mask = new byte[] { 255, 255, 255, 0 };
                        var bc = new byte[4]; for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | ~mask[i]);
                        var pair = new KeyValuePair<IPAddress, IPAddress>(ua.Address, new IPAddress(bc));
                        string n = (ni.Name ?? "").ToLowerInvariant();
                        if (n.StartsWith("wlan") || n.StartsWith("ap") || n.StartsWith("swlan")) list.Insert(0, pair); else list.Add(pair);
                    }
                }
            }
            catch { }
            return list;
        }

        // short join code: the last two numbers of the host's address, e.g. "43-12" for 192.168.43.12
        // join number: digits only, so any phone keypad can type it (last two parts of the host's Wi-Fi address as one
        // number, 3rd x 256 + 4th: 192.168.59.67 -> 15171). Old "59-67" codes still work.
        public static string CodeFor(string ip)
        {
            var p = ip.Split('.'); if (p.Length != 4) return "";
            return int.TryParse(p[2], out var a) && int.TryParse(p[3], out var b) ? (a * 256 + b).ToString() : "";
        }
        public static string IpFromCode(string code)
        {
            code = (code ?? "").Trim();
            var me = LocalIPv4().Split('.');
            var digits = new System.Text.StringBuilder(); foreach (var ch in code) if (char.IsDigit(ch)) digits.Append(ch);
            bool onlyDigits = digits.Length > 0 && digits.Length == code.Replace(" ", "").Length;
            if (onlyDigits && me.Length == 4 && int.TryParse(digits.ToString(), out var n) && n > 0 && n < 65536)
                return me[0] + "." + me[1] + "." + (n / 256) + "." + (n % 256);
            var c = code.Replace(' ', '-').Replace('.', '-').Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (c.Length == 2 && me.Length == 4) return me[0] + "." + me[1] + "." + c[0] + "." + c[1];
            if (c.Length == 4) return string.Join(".", c);
            return "";
        }
    }

    /* ---------- host ---------- */
    public class LanHost : IDisposable
    {
        public readonly ConcurrentQueue<Packet> Inbox = new ConcurrentQueue<Packet>();
        public readonly ConcurrentQueue<int> Left = new ConcurrentQueue<int>();
        public string Name = "TORCH TAG";
        public volatile int PlayerCount = 1;
        public volatile byte Mode;
        public volatile bool Open = true;               // still taking players (lobby)
        TcpListener listener; UdpClient udp;
        volatile bool running;
        readonly Dictionary<int, Conn> conns = new Dictionary<int, Conn>();
        readonly object lk = new object();
        int nextConn = 1;
        public int Port { get; private set; }

        class Conn { public int id; public TcpClient tcp; public NetworkStream s; public readonly object wl = new object(); }

        public void Start(int port = Wire.TcpPort, bool discovery = true)
        {
            running = true;
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(AcceptLoop) { IsBackground = true, Name = "tt-accept" }.Start();
            if (discovery) new Thread(BeaconLoop) { IsBackground = true, Name = "tt-beacon" }.Start();
        }

        void AcceptLoop()
        {
            while (running)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); } catch { if (!running) return; Thread.Sleep(50); continue; }
                if (!Open) { try { c.Close(); } catch { } continue; }
                c.NoDelay = true;
                var conn = new Conn { tcp = c, s = c.GetStream() };
                lock (lk) { conn.id = nextConn++; conns[conn.id] = conn; }
                new Thread(() =>
                {
                    Wire.ReadLoop(conn.s, conn.id, Inbox, () => running);
                    Drop(conn.id);
                }) { IsBackground = true, Name = "tt-read" }.Start();
            }
        }

        void Drop(int id)
        {
            Conn c = null;
            lock (lk) { if (conns.TryGetValue(id, out c)) conns.Remove(id); }
            if (c == null) return;
            try { c.tcp.Close(); } catch { }
            Left.Enqueue(id);
        }

        // "TTAG1|name|players|mode|port" to every local network, once a second
        void BeaconLoop()
        {
            try { udp = new UdpClient(); udp.EnableBroadcast = true; } catch { return; }
            while (running)
            {
                if (Open)
                {
                    var b = Encoding.UTF8.GetBytes(Wire.Tag + "|" + Name.Replace("|", " ") + "|" + PlayerCount + "|" + Mode + "|" + Port);
                    var sent = new HashSet<string>();
                    foreach (var a in Wire.LocalAddrs())
                    {
                        if (!sent.Add(a.Value.ToString())) continue;
                        try { udp.Send(b, b.Length, new IPEndPoint(a.Value, Wire.UdpPort)); } catch { }
                    }
                    try { udp.Send(b, b.Length, new IPEndPoint(IPAddress.Broadcast, Wire.UdpPort)); } catch { }
                }
                Thread.Sleep(900);
            }
        }

        public void Send(int conn, byte[] msg)
        {
            Conn c; lock (lk) conns.TryGetValue(conn, out c);
            if (c == null) return;
            if (!Write(c, msg)) Drop(conn);
        }
        public void SendAll(byte[] msg, int except = 0)
        {
            List<Conn> list; lock (lk) list = new List<Conn>(conns.Values);
            foreach (var c in list) if (c.id != except && !Write(c, msg)) Drop(c.id);
        }
        static bool Write(Conn c, byte[] msg)
        {
            try { lock (c.wl) c.s.Write(msg, 0, msg.Length); return true; } catch { return false; }
        }
        public void Kick(int conn) { Drop(conn); }

        public void Dispose()
        {
            running = false;
            try { listener.Stop(); } catch { }
            try { if (udp != null) udp.Close(); } catch { }
            List<Conn> list; lock (lk) { list = new List<Conn>(conns.Values); conns.Clear(); }
            foreach (var c in list) try { c.tcp.Close(); } catch { }
        }
    }

    /* ---------- client ---------- */
    public class LanClient : IDisposable
    {
        public readonly ConcurrentQueue<Packet> Inbox = new ConcurrentQueue<Packet>();
        public volatile bool Connected, Lost;
        TcpClient tcp; NetworkStream s; readonly object wl = new object();
        volatile bool running;

        // connects on a background thread; Connected or Lost tells how it went
        public void Connect(string ip, int port = Wire.TcpPort)
        {
            running = true;
            new Thread(() =>
            {
                try
                {
                    tcp = new TcpClient(); tcp.NoDelay = true;
                    var ar = tcp.BeginConnect(ip, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(5000) || !tcp.Connected) { Lost = true; try { tcp.Close(); } catch { } return; }
                    tcp.EndConnect(ar);
                    s = tcp.GetStream(); Connected = true;
                    Wire.ReadLoop(s, 0, Inbox, () => running);
                }
                catch { }
                Connected = false; Lost = true;
            }) { IsBackground = true, Name = "tt-client" }.Start();
        }
        public void Send(byte[] msg)
        {
            if (!Connected) return;
            try { lock (wl) s.Write(msg, 0, msg.Length); } catch { Connected = false; Lost = true; }
        }
        public void Dispose() { running = false; Connected = false; try { if (tcp != null) tcp.Close(); } catch { } }
    }

    /* ---------- finding games ---------- */
    public class Discovery : IDisposable
    {
        public class Room { public string ip, name; public int players, port; public byte mode; public DateTime seen; }
        readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
        readonly object lk = new object();
        UdpClient udp; volatile bool running;
        public string Error;

        public void Start()
        {
            running = true;
            try
            {
                udp = new UdpClient();
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.EnableBroadcast = true;
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, Wire.UdpPort));
            }
            catch (Exception e) { Error = e.Message; return; }
            new Thread(() =>
            {
                var any = new IPEndPoint(IPAddress.Any, 0);
                while (running)
                {
                    byte[] b;
                    try { b = udp.Receive(ref any); } catch { if (!running) return; Thread.Sleep(100); continue; }
                    var p = Encoding.UTF8.GetString(b).Split('|');
                    if (p.Length < 5 || p[0] != Wire.Tag) continue;
                    int n, port; byte mode;
                    int.TryParse(p[2], out n); int.TryParse(p[4], out port); byte.TryParse(p[3], out mode);
                    var ip = any.Address.ToString();
                    lock (lk) rooms[ip] = new Room { ip = ip, name = p[1], players = n, port = port > 0 ? port : Wire.TcpPort, mode = mode, seen = DateTime.UtcNow };
                }
            }) { IsBackground = true, Name = "tt-discover" }.Start();
        }
        public List<Room> Rooms()
        {
            var now = DateTime.UtcNow; var list = new List<Room>();
            lock (lk) foreach (var r in rooms.Values) if ((now - r.seen).TotalSeconds < 4) list.Add(r);
            list.Sort((a, b) => string.CompareOrdinal(a.ip, b.ip));
            return list;
        }
        public void Dispose() { running = false; try { if (udp != null) udp.Close(); } catch { } }
    }
}
