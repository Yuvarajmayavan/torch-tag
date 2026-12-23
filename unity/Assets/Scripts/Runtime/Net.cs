// Local multiplayer network (no internet, no accounts): one phone hosts on its hotspot or the shared Wi-Fi,
// the others find it by a UDP broadcast (or type its code) and connect over TCP. The host relays everything and
// decides hits, health and kills. Plain C# (no UnityEngine) so it can be tested on its own; sockets run on
// background threads and hand messages to the game through a queue it drains every frame.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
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
        Ping = 18,      // client -> host: my clock (answered at once on the network thread)
        Pong = 19,      // host -> client: your clock back, host clock
        Face = 20,      // client -> host -> all: whose, and the small photo with its points (FacePic)
        Follow = 21,    // anyone (co-op): which robot I am aiming at (0 = none)
        Scan = 22,      // client -> host, in the lobby: how far I am with scanning the crest (0 = I don't see it, 255 = done)
    }

    // one steady clock per phone, precise to microseconds and readable from any thread
    public static class NetClock
    {
        static readonly Stopwatch sw = Stopwatch.StartNew();
        public static double Now => sw.Elapsed.TotalSeconds;
    }

    // how far the host's clock is ahead of this phone's. The fastest round trip of the last half minute is the most
    // honest one (a slow one was stuck in a Wi-Fi queue on one side), so that one sets the offset.
    public class ClockSync
    {
        struct S { public double off, rtt, at; }
        readonly S[] b = new S[64]; int n, w; readonly object lk = new object();
        double off, rtt = 1; volatile bool ready;
        public bool Ready => ready;
        public double Offset { get { lock (lk) return off; } }
        public double Rtt { get { lock (lk) return rtt; } }
        public void Add(double sent, double got, double remote)
        {
            double r = got - sent; if (r < 0 || r > 2) return;
            lock (lk)
            {
                b[w] = new S { off = remote - (sent + got) * .5, rtt = r, at = got }; w = (w + 1) % b.Length; if (n < b.Length) n++;
                int best = -1; for (int i = 0; i < n; i++) if (got - b[i].at < 30 && (best < 0 || b[i].rtt < b[best].rtt)) best = i;
                double t = b[best].off; rtt = b[best].rtt;
                off = !ready || Math.Abs(t - off) > .015 ? t : off + (t - off) * .2;      // slide, don't jump
                ready = true;
            }
        }
    }

    // where one phone was at one moment (host clock). 43 bytes, sent for every camera frame.
    public struct PoseData
    {
        public byte id; public double t; public float px, py, pz, qx, qy, qz, qw, fy; public byte gun, flags;
        public const int Size = 43;
        public void Put(byte[] b, int o)
        {
            b[o] = id; Buffer.BlockCopy(BitConverter.GetBytes(t), 0, b, o + 1, 8);
            F(b, o + 9, px); F(b, o + 13, py); F(b, o + 17, pz); F(b, o + 21, qx); F(b, o + 25, qy); F(b, o + 29, qz); F(b, o + 33, qw); F(b, o + 37, fy);
            b[o + 41] = gun; b[o + 42] = flags;
        }
        static void F(byte[] b, int o, float v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, o, 4); }
        public static bool Get(byte[] b, int o, int len, out PoseData p)
        {
            p = default(PoseData); if (len - o < Size) return false;
            p.id = b[o]; p.t = BitConverter.ToDouble(b, o + 1);
            p.px = BitConverter.ToSingle(b, o + 9); p.py = BitConverter.ToSingle(b, o + 13); p.pz = BitConverter.ToSingle(b, o + 17);
            p.qx = BitConverter.ToSingle(b, o + 21); p.qy = BitConverter.ToSingle(b, o + 25); p.qz = BitConverter.ToSingle(b, o + 29); p.qw = BitConverter.ToSingle(b, o + 33);
            p.fy = BitConverter.ToSingle(b, o + 37); p.gun = b[o + 41]; p.flags = b[o + 42];
            return Ok(p.t) && Ok(p.px) && Ok(p.py) && Ok(p.pz) && Ok(p.qx) && Ok(p.qy) && Ok(p.qz) && Ok(p.qw) && Ok(p.fy);
        }
        static bool Ok(double v) { return !double.IsNaN(v) && !double.IsInfinity(v) && Math.Abs(v) < 1e9; }
        public byte[] ToMsg() { var d = this; return Wire.Make(Msg.Pose, w => { var b = new byte[Size]; d.Put(b, 0); w.Write(b); }); }
    }

    // the fast lane: small UDP packets for poses and clock pings. A lost packet is simply replaced by the next one 16-33 ms
    // later, while over TCP one lost packet holds up everything behind it (felt as a freeze and then a jump).
    // [0] mark, [1] kind (1 pose, 2 ping, 3 pong), [2..5] the connection's secret number, then the payload.
    static class Fast
    {
        public const byte Mark = 0xA7, Pose = 1, Ping = 2, Pong = 3; public const int Head = 6;
        public static void Header(byte[] b, byte kind, uint token) { b[0] = Mark; b[1] = kind; Token(b, token); }
        public static void Token(byte[] b, uint t) { b[2] = (byte)t; b[3] = (byte)(t >> 8); b[4] = (byte)(t >> 16); b[5] = (byte)(t >> 24); }
        public static uint Token(byte[] b) { return (uint)(b[2] | (b[3] << 8) | (b[4] << 16) | (b[5] << 24)); }
        public static void D(byte[] b, int o, double v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, o, 8); }
    }

    // TCP messages go out on their own thread, so one phone with bad Wi-Fi can never freeze the game on another
    class Outbox
    {
        readonly BlockingCollection<byte[]> q = new BlockingCollection<byte[]>(new ConcurrentQueue<byte[]>());
        readonly Thread th; volatile bool dead;
        public int Waiting => q.Count;
        public Outbox(Stream s, Action broke)
        {
            th = new Thread(() =>
            {
                try { foreach (var m in q.GetConsumingEnumerable()) s.Write(m, 0, m.Length); }
                catch { dead = true; broke(); }
            }) { IsBackground = true, Name = "tt-write" };
            th.Start();
        }
        public bool Add(byte[] m) { if (dead || q.Count > 1500) return false; try { q.Add(m); return true; } catch { return false; } }
        public void Close(int waitMs) { try { q.CompleteAdding(); if (Thread.CurrentThread != th) th.Join(waitMs); } catch { } }
    }

    public class Player
    {
        public byte id; public string name = ""; public byte team; public short kills, deaths; public float hp = 130; public bool alive = true, aligned; public string fighter = "seven", gun = "rifle"; public byte skin, level = 1; public int aim; public float scan;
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
        public const byte Version = 5;               // phones must match (2 = 0.6.23: timed poses over UDP, 3 = 0.8: fighters, faces, marked robots, 4 = 0.9.35: new picture to scan, 5 = the name WARDOOR on it)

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
        public static void ReadLoop(Stream s, int from, ConcurrentQueue<Packet> q, Func<bool> running, Func<Msg, byte[], bool> now = null)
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
                if (now != null && now((Msg)buf[0], data)) continue;      // clock pings are answered right here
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

        class Conn { public int id; public TcpClient tcp; public NetworkStream s; public Outbox box; public uint token; public volatile byte pid = 255; public volatile IPEndPoint ep; public double udpAt = -9; public readonly double[] slowAt = new double[256]; }
        public readonly ConcurrentQueue<PoseData> Poses = new ConcurrentQueue<PoseData>();     // from the fast lane, already passed on
        Socket fast; readonly Random rnd = new Random();
        bool Fresh(Conn c) { return c.ep != null && NetClock.Now - c.udpAt < 1.5; }

        public void Start(int port = Wire.TcpPort, bool discovery = true)
        {
            running = true;
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            try
            {
                fast = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                fast.Bind(new IPEndPoint(IPAddress.Any, Port));
                new Thread(FastLoop) { IsBackground = true, Name = "tt-fast", Priority = ThreadPriority.AboveNormal }.Start();
            }
            catch { fast = null; }                       // no fast lane: everything still works over TCP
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
                lock (lk) { conn.id = nextConn++; conn.token = (uint)rnd.Next(1, int.MaxValue); conns[conn.id] = conn; }
                conn.box = new Outbox(conn.s, () => Drop(conn.id));
                new Thread(() =>
                {
                    Wire.ReadLoop(conn.s, conn.id, Inbox, () => running, (t, d) =>
                    {
                        if (t != Msg.Ping) return false;
                        if (d.Length >= 8) { double t0 = BitConverter.ToDouble(d, 0); conn.box.Add(Wire.Make(Msg.Pong, w => { w.Write(t0); w.Write(NetClock.Now); })); }
                        return true;
                    });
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
            if (c.box != null) c.box.Close(0);
            Left.Enqueue(id);
        }

        public uint TokenOf(int conn) { lock (lk) { Conn c; return conns.TryGetValue(conn, out c) ? c.token : 0; } }
        public void SetPlayer(int conn, byte pid) { lock (lk) { Conn c; if (conns.TryGetValue(conn, out c)) c.pid = pid; } }

        // poses arrive here and go straight on to the other phones, without waiting for the game's next frame
        void FastLoop()
        {
            var buf = new byte[256]; var ans = new byte[Fast.Head + 16]; EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                int n; try { n = fast.ReceiveFrom(buf, ref from); } catch { if (!running) return; Thread.Sleep(5); continue; }
                if (n < Fast.Head || buf[0] != Fast.Mark) continue;
                uint tok = Fast.Token(buf); Conn c = null; List<Conn> others = null;
                lock (lk) foreach (var x in conns.Values) if (x.token == tok) { c = x; break; }
                if (c == null) continue;
                var ep = (IPEndPoint)from;
                if (c.ep == null || !c.ep.Equals(ep)) c.ep = new IPEndPoint(ep.Address, ep.Port);
                c.udpAt = NetClock.Now;
                if (buf[1] == Fast.Ping && n >= Fast.Head + 8)
                {
                    Fast.Header(ans, Fast.Pong, tok); Buffer.BlockCopy(buf, Fast.Head, ans, Fast.Head, 8); Fast.D(ans, Fast.Head + 8, NetClock.Now);
                    try { fast.SendTo(ans, ans.Length, SocketFlags.None, c.ep); } catch { }
                }
                else if (buf[1] == Fast.Pose && c.pid != 255)
                {
                    PoseData p; if (!PoseData.Get(buf, Fast.Head, n, out p)) continue;
                    p.id = c.pid; buf[Fast.Head] = c.pid;       // the true sender, whatever the packet claimed
                    Poses.Enqueue(p);
                    lock (lk) others = new List<Conn>(conns.Values);
                    foreach (var o in others)
                    {
                        if (o == c || !Fresh(o)) continue;
                        Fast.Token(buf, o.token);
                        try { fast.SendTo(buf, Fast.Head + PoseData.Size, SocketFlags.None, o.ep); } catch { }
                    }
                }
            }
        }
        // a pose from the game thread: fast lane where it works; the others get it over TCP, at most 20 times a second.
        // slowOnly: the fast lane already passed this one on
        readonly byte[] pb = new byte[Fast.Head + PoseData.Size];
        public void SendPose(PoseData p, int exceptPid = -1, bool slowOnly = false)
        {
            List<Conn> list; lock (lk) list = new List<Conn>(conns.Values);
            byte[] slow = null; double now = NetClock.Now;
            foreach (var c in list)
            {
                if (c.pid == 255 || c.pid == exceptPid) continue;
                if (fast != null && Fresh(c))
                {
                    if (slowOnly) continue;
                    Fast.Header(pb, Fast.Pose, c.token); p.Put(pb, Fast.Head);
                    try { fast.SendTo(pb, pb.Length, SocketFlags.None, c.ep); } catch { }
                }
                else if (c.box != null && c.box.Waiting < 12 && now - c.slowAt[p.id] > .045)
                {
                    c.slowAt[p.id] = now;
                    if (slow == null) slow = p.ToMsg();
                    c.box.Add(slow);
                }
            }
        }

        // "TTAG1|name|players|mode|port|version" to every local network, once a second
        void BeaconLoop()
        {
            try { udp = new UdpClient(); udp.EnableBroadcast = true; } catch { return; }
            while (running)
            {
                if (Open)
                {
                    var b = Encoding.UTF8.GetBytes(Wire.Tag + "|" + Name.Replace("|", " ") + "|" + PlayerCount + "|" + Mode + "|" + Port + "|" + Wire.Version);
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
            return c.box == null || c.box.Add(msg);
        }
        public void Kick(int conn) { Drop(conn); }
        // say goodbye first (the message needs a moment to leave)
        public void KickLater(int conn) { new Thread(() => { Thread.Sleep(400); Drop(conn); }) { IsBackground = true }.Start(); }

        public void Dispose()
        {
            running = false;
            try { listener.Stop(); } catch { }
            try { if (udp != null) udp.Close(); } catch { }
            try { if (fast != null) fast.Close(); } catch { }
            List<Conn> list; lock (lk) { list = new List<Conn>(conns.Values); conns.Clear(); }
            foreach (var c in list) { if (c.box != null) c.box.Close(80); try { c.tcp.Close(); } catch { } }
        }
    }

    /* ---------- client ---------- */
    public class LanClient : IDisposable
    {
        public readonly ConcurrentQueue<Packet> Inbox = new ConcurrentQueue<Packet>();
        public volatile bool Connected, Lost;
        TcpClient tcp; NetworkStream s; Outbox box;
        volatile bool running;
        public readonly ClockSync Clock = new ClockSync();
        public readonly ConcurrentQueue<PoseData> Poses = new ConcurrentQueue<PoseData>();
        Socket fast; uint token; double udpAt = -9, slowAt; IPEndPoint hostEp;
        // the host only answers on the fast lane after hearing us there, so hearing it means both directions work
        public bool FastOk => NetClock.Now - Volatile.Read(ref udpAt) < 1.5;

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
                    s = tcp.GetStream(); box = new Outbox(s, () => { Connected = false; Lost = true; });
                    hostEp = new IPEndPoint(IPAddress.Parse(ip), port);
                    Connected = true;
                    Wire.ReadLoop(s, 0, Inbox, () => running, (t, d) =>
                    {
                        if (t != Msg.Pong) return false;
                        if (d.Length >= 16) Clock.Add(BitConverter.ToDouble(d, 0), NetClock.Now, BitConverter.ToDouble(d, 8));
                        return true;
                    });
                }
                catch { }
                Connected = false; Lost = true;
            }) { IsBackground = true, Name = "tt-client" }.Start();
        }
        public void Send(byte[] msg)
        {
            if (!Connected || box == null) return;
            if (!box.Add(msg)) { Connected = false; Lost = true; }
        }

        // after the host's welcome: open the fast lane and keep the clocks together
        public void StartFast(uint tok)
        {
            token = tok;
            try
            {
                fast = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                fast.Bind(new IPEndPoint(IPAddress.Any, 0));
                new Thread(FastLoop) { IsBackground = true, Name = "tt-fast", Priority = ThreadPriority.AboveNormal }.Start();
            }
            catch { fast = null; }
            new Thread(PingLoop) { IsBackground = true, Name = "tt-ping" }.Start();
        }
        void PingLoop()
        {
            var b = new byte[Fast.Head + 8]; int i = 0;
            while (running)
            {
                Fast.Header(b, Fast.Ping, token); Fast.D(b, Fast.Head, NetClock.Now);
                if (fast != null) try { fast.SendTo(b, b.Length, SocketFlags.None, hostEp); } catch { }
                if (i % 5 == 0) Send(Wire.Make(Msg.Ping, w => w.Write(NetClock.Now)));
                Thread.Sleep(i++ < 30 ? 80 : 350);
            }
        }
        void FastLoop()
        {
            var buf = new byte[256]; EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                int n; try { n = fast.ReceiveFrom(buf, ref from); } catch { if (!running) return; Thread.Sleep(5); continue; }
                if (n < Fast.Head || buf[0] != Fast.Mark || Fast.Token(buf) != token) continue;
                Volatile.Write(ref udpAt, NetClock.Now);
                if (buf[1] == Fast.Pong && n >= Fast.Head + 16) Clock.Add(BitConverter.ToDouble(buf, Fast.Head), NetClock.Now, BitConverter.ToDouble(buf, Fast.Head + 8));
                else if (buf[1] == Fast.Pose) { PoseData p; if (PoseData.Get(buf, Fast.Head, n, out p)) Poses.Enqueue(p); }
            }
        }
        readonly byte[] pb = new byte[Fast.Head + PoseData.Size];
        public void SendPose(PoseData p)
        {
            if (!Connected) return;
            if (fast != null) { Fast.Header(pb, Fast.Pose, token); p.Put(pb, Fast.Head); try { fast.SendTo(pb, pb.Length, SocketFlags.None, hostEp); } catch { } }
            double now = NetClock.Now;
            if (!FastOk && now - slowAt > .045 && box != null && box.Waiting < 12) { slowAt = now; Send(p.ToMsg()); }
        }
        public void Dispose() { running = false; Connected = false; if (box != null) box.Close(80); try { if (fast != null) fast.Close(); } catch { } try { if (tcp != null) tcp.Close(); } catch { } }
    }

    /* ---------- finding games ---------- */
    public class Discovery : IDisposable
    {
        public class Room { public string ip, name; public int players, port; public byte mode; public DateTime seen; public bool old; }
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
                    lock (lk) rooms[ip] = new Room { ip = ip, name = p[1], players = n, port = port > 0 ? port : Wire.TcpPort, mode = mode, seen = DateTime.UtcNow, old = p.Length < 6 || p[5] != Wire.Version.ToString() };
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
