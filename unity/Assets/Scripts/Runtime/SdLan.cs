// SEVEN DOORS on one hotspot or Wi-Fi, without internet: the phone that leads waits for the others (TCP for what must arrive, UDP for the
// places of everybody, 30 times a second) and calls its room out once a second, so the others see it in a list. Sockets work on their own
// threads and hand the messages over through a queue. Plain C#, so it can be tried out on a computer (tools/doors/Lan.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using TorchTag.Net;

namespace TorchTag
{
    public class SdLan : SdLink
    {
        public const int Port = 47780, CallPort = 47779; public const string Tag = "WDOOR1"; const byte Mark = 0xB7, First = 0xFE, Still = 0xFD; const int Head = 5;
        // one connection. The leading phone has one for every friend, a friend has one
        class Line { public int id; public TcpClient tcp; public Outbox box; public uint token; public volatile IPEndPoint ep; public double udpAt = -9, heard; public volatile bool dead; }
        readonly Dictionary<int, Line> lines = new Dictionary<int, Line>(); readonly object lk = new object(); TcpListener listener; Socket udp; volatile bool running = true; int next = 1; readonly Random rnd = new Random(); Line mine; string host = ""; int port = Port; volatile int turn; readonly byte[] ub = new byte[1500];
        public string Name = "", Ip = ""; public Func<string> Call;       // what is called out about the room: "people|playing|level"
        static bool Fresh(Line l) => l.ep != null && NetClock.Now - Volatile.Read(ref l.udpAt) < 1.5; public bool Fast { get { var l = mine; return l != null && Fresh(l); } }

        /* ---------- the phone that leads ---------- */
        public static SdLan Lead(string name, int port = Port, bool call = true)
        {
            var n = new SdLan { Hosting = true, Name = name, port = port }; try { n.listener = new TcpListener(IPAddress.Any, port); n.listener.Start(); n.port = ((IPEndPoint)n.listener.LocalEndpoint).Port; } catch (Exception e) { n.Error = e.Message; n.Lost = true; n.running = false; return n; }
            try { n.udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); n.udp.Bind(new IPEndPoint(IPAddress.Any, n.port)); Go(n.Hear, "wd-fast"); } catch { n.udp = null; }
            Go(n.Accept, "wd-accept"); if (call) Go(n.Shout, "wd-call"); n.Up = true; return n;
        }
        static void Go(ThreadStart f, string name) => new Thread(f) { IsBackground = true, Name = name }.Start();
        public int PortNow => port;
        void Accept()
        {
            while (running)
            {
                TcpClient c; try { c = listener.AcceptTcpClient(); } catch { if (!running) return; Thread.Sleep(50); continue; }
                try
                {
                    c.NoDelay = true; var l = new Line { tcp = c, heard = NetClock.Now }; lock (lk) { l.id = next++; l.token = (uint)rnd.Next(1, int.MaxValue); lines[l.id] = l; } l.box = new Outbox(c.GetStream(), () => Drop(l.id)); var f = new byte[7]; f[0] = 5; f[2] = First; Put(f, 3, l.token); l.box.Add(f); Go(() => { ReadAll(l, () => running && !l.dead); Drop(l.id); }, "wd-read");
                }
                catch { try { c.Close(); } catch { } }
            }
        }
        static void Put(byte[] b, int o, uint t) { b[o] = (byte)t; b[o + 1] = (byte)(t >> 8); b[o + 2] = (byte)(t >> 16); b[o + 3] = (byte)(t >> 24); }
        static uint Get(byte[] b, int o) => (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24);
        void Drop(int id) { Line l; lock (lk) { if (!lines.TryGetValue(id, out l)) return; lines.Remove(id); } l.dead = true; try { l.tcp.Close(); } catch { } l.box?.Close(0); Gone.Enqueue(id); }
        public override void Close(int who) { Go(() => { Thread.Sleep(300); Line l; lock (lk) lines.TryGetValue(who, out l); if (l == null) return; Drop(who); }, "wd-close"); }
        // small messages with their length in front, until the line breaks
        void ReadAll(Line l, Func<bool> on)
        {
            Stream s; try { s = l.tcp.GetStream(); } catch { return; } var h = new byte[2]; while (on())
            {
                if (!Fill(s, h, 2)) return; int n = h[0] | h[1] << 8; if (n < 1) continue; var b = new byte[n]; if (!Fill(s, b, n)) return; l.heard = NetClock.Now;
                if (b[0] == First && n >= 5 && !Hosting) { l.token = Get(b, 1); mine = l; Lost = false; Up = true; continue; } if (b[0] == Still) continue; In.Enqueue(new Got { from = l.id, data = b, len = n });
            }
        }
        static bool Fill(Stream s, byte[] b, int n) { int g = 0; while (g < n) { int r; try { r = s.Read(b, g, n - g); } catch { return false; } if (r <= 0) return false; g += r; } return true; }
        // the fast way: whoever knows the number of a line speaks for it
        void Hear()
        {
            var b = new byte[2000]; EndPoint from = new IPEndPoint(IPAddress.Any, 0); while (running)
            {
                int n; var u = udp; if (u == null) return; try { n = u.ReceiveFrom(b, ref from); } catch { if (!running) return; Thread.Sleep(3); continue; } if (n <= Head || b[0] != Mark) continue; uint t = Get(b, 1); Line l = null; if (Hosting) { lock (lk) foreach (var x in lines.Values) if (x.token == t) { l = x; break; } } else { l = mine; if (l != null && l.token != t) l = null; } if (l == null) continue;
                var ep = (IPEndPoint)from; if (l.ep == null || !l.ep.Equals(ep)) l.ep = new IPEndPoint(ep.Address, ep.Port); Volatile.Write(ref l.udpAt, NetClock.Now); l.heard = NetClock.Now; if (b[Head] == Still) continue; var d = new byte[n - Head]; Buffer.BlockCopy(b, Head, d, 0, d.Length); In.Enqueue(new Got { from = l.id, data = d, len = d.Length });
            }
        }
        // "WDOOR1|name|people|playing|level|port|version" to every network this phone is in, once a second
        void Shout()
        {
            UdpClient u; try { u = new UdpClient { EnableBroadcast = true }; } catch { return; } while (running)
            {
                if (Open) { string c = "1|0|1"; try { if (Call != null) c = Call(); } catch { } var b = Encoding.UTF8.GetBytes(Tag + "|" + Name.Replace("|", " ") + "|" + c + "|" + port + "|" + SdProto.Version); var sent = new HashSet<string>(); foreach (var a in Wire.LocalAddrs()) if (sent.Add(a.Value.ToString())) try { u.Send(b, b.Length, new IPEndPoint(a.Value, CallPort)); } catch { } try { u.Send(b, b.Length, new IPEndPoint(IPAddress.Broadcast, CallPort)); } catch { } }
                Thread.Sleep(800);
            }
            try { u.Close(); } catch { }
        }

        /* ---------- a friend's phone ---------- */
        public static SdLan Join(string ip, int port = Port) { var n = new SdLan { host = ip, Ip = ip, port = port }; n.Connect(); return n; }
        void Connect()
        {
            int no = ++turn; Lost = false; Go(() =>
            {
                Line l = null; try
                {
                    var c = new TcpClient { NoDelay = true }; var ar = c.BeginConnect(host, port, null, null); if (!ar.AsyncWaitHandle.WaitOne(4000) || !c.Connected) { try { c.Close(); } catch { } if (no == turn) { Error = "NOBODY ANSWERS"; Lost = true; } return; } c.EndConnect(ar); if (no != turn || !running) { c.Close(); return; }
                    l = new Line { tcp = c, heard = NetClock.Now, ep = new IPEndPoint(IPAddress.Parse(host), port) }; l.box = new Outbox(c.GetStream(), () => { l.dead = true; try { l.tcp.Close(); } catch { } }); try { var u = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); u.Bind(new IPEndPoint(IPAddress.Any, 0)); var old = udp; udp = u; try { old?.Close(); } catch { } Go(HearMine, "wd-fast"); } catch { udp = null; }
                    ReadAll(l, () => running && no == turn && !l.dead);
                }
                catch (Exception e) { Error = e.Message; }
                try { l?.tcp.Close(); } catch { } l?.box?.Close(0); if (no == turn) { Up = false; Lost = true; mine = null; }
            }, "wd-join");
        }
        void HearMine() { var u = udp; var b = new byte[2000]; EndPoint from = new IPEndPoint(IPAddress.Any, 0); while (running && u == udp) { int n; try { n = u.ReceiveFrom(b, ref from); } catch { if (!running || u != udp) return; Thread.Sleep(3); continue; } if (n <= Head || b[0] != Mark) continue; var l = mine; if (l == null || Get(b, 1) != l.token) continue; Volatile.Write(ref l.udpAt, NetClock.Now); l.heard = NetClock.Now; if (b[Head] == Still) continue; var d = new byte[n - Head]; Buffer.BlockCopy(b, Head, d, 0, d.Length); In.Enqueue(new Got { from = 0, data = d, len = d.Length }); } }
        // a new line to the same phone: the old one is thrown away
        public override void Again() { if (Hosting || !running) return; Up = false; var l = mine; mine = null; if (l != null) { l.dead = true; try { l.tcp.Close(); } catch { } } while (In.TryDequeue(out _)) { } Connect(); }

        /* ---------- sending ---------- */
        public override void Send(int to, byte[] b, int len, bool sure)
        {
            if (!running) return; if (!Hosting) { var l = mine; if (l != null) One(l, b, len, sure, true); return; } if (to >= 0) { Line l; lock (lk) lines.TryGetValue(to, out l); if (l != null) One(l, b, len, sure, false); return; } lock (lk) { all.Clear(); all.AddRange(lines.Values); } byte[] f = null; foreach (var l in all) { if (sure) { if (f == null) f = Frame(b, len); if (!l.box.Add(f)) Drop(l.id); } else One(l, b, len, false, false); }
        }
        readonly List<Line> all = new List<Line>(); static byte[] Frame(byte[] b, int n) { var f = new byte[n + 2]; f[0] = (byte)n; f[1] = (byte)(n >> 8); Buffer.BlockCopy(b, 0, f, 2, n); return f; }
        // the fast way as soon as it is known to work, before that (and where a network forbids it) the sure one. A friend's phone always tries both
        // for the first moments, because the host can only answer there after hearing it
        void One(Line l, byte[] b, int len, bool sure, bool guest)
        {
            if (l.box == null) return; if (!sure && udp != null && len + Head < ub.Length && (guest || Fresh(l))) { ub[0] = Mark; Put(ub, 1, l.token); Buffer.BlockCopy(b, 0, ub, Head, len); try { udp.SendTo(ub, len + Head, SocketFlags.None, l.ep); if (Fresh(l)) return; } catch { } }
            if (!sure && l.box.Waiting > 6) return; if (!l.box.Add(Frame(b, len))) { if (Hosting) Drop(l.id); else { Up = false; Lost = true; } }
        }
        public override void Dispose()
        {
            if (!running) return; running = false; turn++; List<Line> a; lock (lk) { a = new List<Line>(lines.Values); lines.Clear(); } if (mine != null) a.Add(mine); try { listener?.Stop(); } catch { } foreach (var l in a) Go(() => { l.box?.Close(250); try { l.tcp.Close(); } catch { } }, "wd-end"); var u = udp; Go(() => { Thread.Sleep(60); try { u?.Close(); } catch { } }, "wd-end"); Up = false;
        }
    }

    // the rooms that are called out in this Wi-Fi
    public class SdRooms : IDisposable
    {
        public class Room { public string ip, name; public int people, level, port; public bool playing, other; public double seen; } readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>(); readonly object lk = new object(); UdpClient u; volatile bool running = true; public string Error;
        public SdRooms()
        {
            try { u = new UdpClient(); u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); u.EnableBroadcast = true; u.Client.Bind(new IPEndPoint(IPAddress.Any, SdLan.CallPort)); } catch (Exception e) { Error = e.Message; return; }
            new Thread(() =>
            {
                var from = new IPEndPoint(IPAddress.Any, 0); while (running) { byte[] b; try { b = u.Receive(ref from); } catch { if (!running) return; Thread.Sleep(100); continue; } var p = Encoding.UTF8.GetString(b).Split('|'); if (p.Length < 7 || p[0] != SdLan.Tag) continue; int.TryParse(p[2], out int n); int.TryParse(p[4], out int lv); int.TryParse(p[5], out int port); var ip = from.Address.ToString(); lock (lk) rooms[ip] = new Room { ip = ip, name = p[1], people = n, playing = p[3] == "1", level = lv, port = port > 0 ? port : SdLan.Port, other = p[6] != SdProto.Version.ToString(), seen = NetClock.Now }; }
            }) { IsBackground = true, Name = "wd-rooms" }.Start();
        }
        public List<Room> List() { var l = new List<Room>(); double now = NetClock.Now; lock (lk) foreach (var r in rooms.Values) if (now - r.seen < 3.5) l.Add(r); l.Sort((a, b) => string.CompareOrdinal(a.ip, b.ip)); return l; }
        public void Dispose() { running = false; try { u?.Close(); } catch { } }
    }
}
