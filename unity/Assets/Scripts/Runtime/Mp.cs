// Multiplayer in the same room: free-for-all or two teams, up to 8 phones on one hotspot or Wi-Fi (no internet).
// Phones line up once by scanning the host's screen (ARCore image tracking), so every phone shares the host's space.
// Each phone sends where it is 20 times a second; other players get hit zones around that pose (head behind the
// phone, body and legs down to their floor), so a hit follows the person even when they hide the phone.
// The shooter decides what it hit (what you see is what you hit); the host checks it, keeps health and score.
using System.Collections.Generic;
using System.IO;
using TorchTag.Net;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace TorchTag
{
    public class Remote
    {
        public byte id;
        public GameObject root;
        public SphereCollider head; public CapsuleCollider body, legs;
        public Transform ring; public MeshRenderer ringR;
        public Vector3 HeadPos, PhonePos;            // local space
        public float FloorY;
        public byte gun; public bool aiming, valid;
        public float flash;
        struct Snap { public float t; public Vector3 p; public Quaternion q; public float fy; }
        readonly Snap[] buf = new Snap[10]; int n;

        public void Push(float t, Vector3 p, Quaternion q, float fy)
        {
            if (n == buf.Length) { System.Array.Copy(buf, 1, buf, 0, n - 1); n--; }
            buf[n++] = new Snap { t = t, p = p, q = q, fy = fy };
        }
        // host-space pose 100 ms in the past, between two received poses (smooth even at 20 updates a second)
        public bool Sample(float t, out Vector3 p, out Quaternion q, out float fy)
        {
            p = Vector3.zero; q = Quaternion.identity; fy = 0;
            if (n == 0) return false;
            if (t <= buf[0].t || n == 1) { p = buf[0].p; q = buf[0].q; fy = buf[0].fy; return true; }
            for (int i = n - 1; i > 0; i--)
            {
                if (buf[i - 1].t <= t)
                {
                    var a = buf[i - 1]; var b = buf[i];
                    if (t >= b.t) { p = b.p; q = b.q; fy = b.fy; return true; }
                    float k = (t - a.t) / Mathf.Max(1e-4f, b.t - a.t);
                    p = Vector3.Lerp(a.p, b.p, k); q = Quaternion.Slerp(a.q, b.q, k); fy = Mathf.Lerp(a.fy, b.fy, k);
                    return true;
                }
            }
            var l = buf[n - 1]; p = l.p; q = l.q; fy = l.fy; return true;
        }
    }

    public class Mp : MonoBehaviour
    {
        public enum Role { None, Host, Client }
        public enum Phase { Off, Browse, Lobby, Countdown, Fight, Over }
        public Role role { get; private set; }
        public Phase phase { get; private set; }
        public bool Active => role != Role.None;
        public bool Fighting => phase == Phase.Fight;
        public byte myId { get; private set; }
        public byte mode { get; private set; }               // 0 free-for-all, 1 teams
        public int Target => mode == 1 ? 20 : 10;
        public bool IsCoop => mode == 2;                     // 2 = squad vs robots (co-op)
        public Quaternion HostTurn => Q;
        float RespawnDelay => mode == 2 ? 6 : 4;
        public float TimeLeft { get; private set; }
        public bool Aligned { get; private set; }
        public float AlignProgress { get; private set; }
        public string Status = "";
        public readonly SortedDictionary<byte, Player> players = new SortedDictionary<byte, Player>();
        public readonly Dictionary<byte, Remote> remotes = new Dictionary<byte, Remote>();
        public bool MeAlive => Me == null || Me.alive;
        public Player Me { get { Player p; players.TryGetValue(myId, out p); return p; } }
        public float RespawnIn { get; private set; }
        public string KilledBy = "";
        public readonly List<string> feed = new List<string>(); public float feedT;
        public string Winner = "";
        public bool IWon { get; private set; }
        public string Code = "";

        Game g;
        LanHost host; LanClient client; Discovery disc;
        readonly Dictionary<int, byte> connToId = new Dictionary<int, byte>();
        byte nextId = 1;
        float poseT, countdown, rosterT;
        readonly Dictionary<byte, float> respawnAt = new Dictionary<byte, float>();
        // client space -> host space: host = Q * client + T (Q turns only around the vertical)
        Quaternion Q = Quaternion.identity, Qi = Quaternion.identity; Vector3 T;
        // the host's phone pose (host space) as last received, for lining up
        Vector3 hostCamPos; Quaternion hostCamRot = Quaternion.identity; float hostPoseAt = -9, hostMove;
        ARTrackedImageManager images;
        readonly List<Vector3> sampleT = new List<Vector3>(); Vector2 yawSum; int samples;
        Material ringMat;
        public static readonly Color Blue = new Color(.3f, .72f, 1f), RedT = new Color(1f, .32f, .3f);

        public void Init(Game game)
        {
            g = game;
            images = FindObjectOfType<ARTrackedImageManager>();
            if (images) { images.enabled = false; images.trackedImagesChanged += OnImages; }
            ringMat = new Material(g.matAdd) { mainTexture = TT.Ring };
            mpb = new MaterialPropertyBlock();
        }

        public static string MyName
        {
            get { var n = PlayerPrefs.GetString("tt-name", ""); if (string.IsNullOrEmpty(n)) { n = "PLAYER " + Random.Range(10, 99); PlayerPrefs.SetString("tt-name", n); } return n; }
            set { var n = (value ?? "").Trim().ToUpperInvariant(); if (n.Length > 12) n = n.Substring(0, 12); if (n.Length > 0) PlayerPrefs.SetString("tt-name", n); }
        }
        public static Color TeamColor(byte t) => t == 0 ? Blue : RedT;
        public Color ColorOf(byte id) { Player p; if (!players.TryGetValue(id, out p)) return Color.white; return mode == 1 ? TeamColor(p.team) : new Color(1f, .55f, .2f); }
        public string NameOf(byte id) { if (id == Coop.RobotId) return "ROBOT"; if (id == Coop.CoreId) return "CORE"; Player p; return players.TryGetValue(id, out p) ? p.name : "?"; }

        /* ---------- addresses (Android: read on the main thread through Java, cached for the network threads) ---------- */
        public static void RefreshAddrs()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var list = new List<KeyValuePair<System.Net.IPAddress, System.Net.IPAddress>>();
            try
            {
                using (var nic = new AndroidJavaClass("java.net.NetworkInterface"))
                using (var en = nic.CallStatic<AndroidJavaObject>("getNetworkInterfaces"))
                {
                    while (en != null && en.Call<bool>("hasMoreElements"))
                    {
                        using (var itf = en.Call<AndroidJavaObject>("nextElement"))
                        {
                            if (!itf.Call<bool>("isUp") || itf.Call<bool>("isLoopback")) continue;
                            string name = (itf.Call<string>("getName") ?? "").ToLowerInvariant();
                            using (var addrs = itf.Call<AndroidJavaObject>("getInterfaceAddresses"))
                            {
                                int count = addrs.Call<int>("size");
                                for (int i = 0; i < count; i++)
                                {
                                    using (var ia = addrs.Call<AndroidJavaObject>("get", i))
                                    using (var ad = ia.Call<AndroidJavaObject>("getAddress"))
                                    {
                                        string ip = ad.Call<string>("getHostAddress");
                                        if (string.IsNullOrEmpty(ip) || ip.Contains(":")) continue;
                                        string bcs = null;
                                        using (var bc = ia.Call<AndroidJavaObject>("getBroadcast")) if (bc != null) bcs = bc.Call<string>("getHostAddress");
                                        System.Net.IPAddress a, b;
                                        if (!System.Net.IPAddress.TryParse(ip, out a)) continue;
                                        if (bcs == null || !System.Net.IPAddress.TryParse(bcs, out b)) { var x = a.GetAddressBytes(); x[3] = 255; b = new System.Net.IPAddress(x); }
                                        var pair = new KeyValuePair<System.Net.IPAddress, System.Net.IPAddress>(a, b);
                                        if (name.StartsWith("wlan") || name.StartsWith("ap") || name.StartsWith("swlan") || name.StartsWith("softap")) list.Insert(0, pair); else list.Add(pair);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (System.Exception e) { Debug.Log("Torch Tag: interfaces: " + e.Message); }
            if (list.Count > 0) Wire.Cached = list;
#endif
        }

        /* ---------- sessions ---------- */
        public void OpenBrowser()
        {
            Leave();
            AndroidNet.Acquire();
            RefreshAddrs();
            disc = new Discovery(); disc.Start();
            phase = Phase.Browse;
        }
        public List<Discovery.Room> Rooms() => disc != null ? disc.Rooms() : new List<Discovery.Room>();

        public void Host()
        {
            Leave();
            AndroidNet.Acquire();
            RefreshAddrs();
            role = Role.Host; phase = Phase.Lobby; myId = 0; mode = (byte)PlayerPrefs.GetInt("tt-mpmode", 0);
            players.Clear(); connToId.Clear(); nextId = 1;
            players[0] = new Player { id = 0, name = MyName, team = 0, aligned = true };
            Q = Qi = Quaternion.identity; T = Vector3.zero; Aligned = true;
            host = new LanHost { Name = MyName, Mode = mode };
            try { host.Start(); }
            catch (System.Exception e) { Status = "Could not open the game: " + e.Message; Leave(); return; }
            Code = Wire.CodeFor(Wire.LocalIPv4());
            Status = "";
            g.floor.BeginScan();
            Broadcast(RosterMsg());
            g.MpLobby();
        }

        public void Join(string ip, int port = Wire.TcpPort)
        {
            if (string.IsNullOrEmpty(ip)) { Status = "That code didn't work. Check it on the host's screen."; return; }
            var keepDisc = disc; disc = null;
            Leave();
            disc = keepDisc;
            AndroidNet.Acquire();
            role = Role.Client; phase = Phase.Lobby; myId = 255; Aligned = false; AlignProgress = 0; samples = 0; yawSum = Vector2.zero; sampleT.Clear();
            players.Clear(); helloSent = false;
            client = new LanClient(); client.Connect(ip, port);
            Status = "Connecting...";
            g.floor.BeginScan();
            g.MpLobby();
        }

        public void Leave()
        {
            if (g != null && g.Coop != null) g.Coop.Stop();
            if (client != null) { client.Send(Wire.Make(Msg.Bye, null)); client.Dispose(); client = null; }
            if (host != null) { host.SendAll(Wire.Make(Msg.Bye, null)); host.Dispose(); host = null; }
            if (disc != null) { disc.Dispose(); disc = null; }
            foreach (var r in remotes.Values) if (r.root) Destroy(r.root);
            remotes.Clear(); players.Clear(); respawnAt.Clear(); feed.Clear();
            if (images) images.enabled = false;
            role = Role.None; phase = Phase.Off; Status = "";
        }
        void OnDestroy() { Leave(); AndroidNet.Release(); }
        void OnApplicationQuit() { Leave(); }

        public void SetMode(byte m)
        {
            if (role != Role.Host || phase != Phase.Lobby) return;
            mode = m; host.Mode = m; PlayerPrefs.SetInt("tt-mpmode", m);
            Balance(); Broadcast(RosterMsg());
        }
        void Balance()
        {
            int i = 0;
            foreach (var p in players.Values) { p.team = (byte)(mode == 1 ? i % 2 : 0); i++; }
        }

        public void StartMatch()
        {
            if (role != Role.Host || (phase != Phase.Lobby && phase != Phase.Over)) return;
            foreach (var p in players.Values) { p.kills = p.deaths = 0; p.hp = TT.MaxHp; p.alive = true; }
            respawnAt.Clear();
            host.Open = false;
            TimeLeft = mode == 2 ? 3600 : 360;
            var m = Wire.Make(Msg.Start, w => { w.Write(mode); w.Write((byte)3); });
            host.SendAll(m);
            Broadcast(RosterMsg());
            BeginCountdown(3);
        }
        public void BackToLobby()
        {
            if (role != Role.Host) return;
            phase = Phase.Lobby; host.Open = true; Broadcast(RosterMsg());
            host.SendAll(Wire.Make(Msg.Score, w => { w.Write((byte)1); w.Write(0f); }));   // 1 = back to lobby
            g.MpLobby();
        }

        void BeginCountdown(float s)
        {
            phase = Phase.Countdown; countdown = s; Winner = ""; feed.Clear();
            g.Hp = TT.MaxHp; KilledBy = "";
            g.MpFight();
            if (mode == 2) g.Coop.Begin(role == Role.Host); else g.Coop.Stop();
        }

        /* ---------- per frame ---------- */
        void Update()
        {
            if (role == Role.None) return;
            float dt = Time.unscaledDeltaTime;
            if (role == Role.Host) HostNet(); else ClientNet();
            if (role == Role.None) return;

            // pose out, 20 times a second
            poseT -= dt;
            if (poseT <= 0 && (role == Role.Host || Aligned || phase == Phase.Lobby))
            {
                poseT = .05f;
                var cam = g.Cam.transform;
                var p = ToHost(cam.position); var q = Q * cam.rotation;
                float fy = ToHost(new Vector3(cam.position.x, g.floor.Y, cam.position.z)).y;
                byte flags = (byte)((g.Weapon.Aim > .5f ? 1 : 0) | (Aligned ? 2 : 0) | (MeAlive ? 4 : 0));
                var m = PoseMsg(myId, p, q, fy, (byte)g.Weapon.Cur, flags);
                if (role == Role.Host) host.SendAll(m); else client.Send(m);
            }

            if (g.floor.Ready && g.floor.Scanning && !g.floor.Fallback) g.floor.EndScan();
            if (phase == Phase.Lobby && role == Role.Client && !Aligned && images && !images.enabled && myId != 255) { images.enabled = true; }

            if (phase == Phase.Countdown)
            {
                float before = countdown; countdown -= dt;
                if (Mathf.CeilToInt(before) != Mathf.CeilToInt(countdown) && countdown > 0) { g.Hud.Banner(Mathf.CeilToInt(countdown).ToString(), mode == 2 ? "SQUAD VS ROBOTS · DEFEND THE CORE" : mode == 1 ? "TEAMS · FIRST TO " + Target : "FREE FOR ALL · FIRST TO " + Target, .9f); Sfx.I.Play("tick", .9f); }
                if (countdown <= 0) { phase = Phase.Fight; g.Hud.Banner(mode == 2 ? "DEFEND THE CORE" : "FIGHT", mode == 2 ? "10 WAVES · DON'T LET IT FALL" : "", 1.4f); Sfx.I.Play("start", 1); }
            }
            if (phase == Phase.Fight)
            {
                TimeLeft = Mathf.Max(0, TimeLeft - dt);
                if (role == Role.Host)
                {
                    var due = new List<byte>();
                    foreach (var kv in respawnAt) if (Time.unscaledTime >= kv.Value) due.Add(kv.Key);
                    foreach (var id in due) { respawnAt.Remove(id); DoRespawn(id); }
                    if (TimeLeft <= 0 && mode != 2) EndMatch();
                }
                if (!MeAlive) RespawnIn = Mathf.Max(0, RespawnIn - dt);
            }
            feedT -= dt; if (feedT <= 0 && feed.Count > 0) { feed.RemoveAt(0); feedT = 2.5f; }

            UpdateRemotes();
            if (role == Role.Host) { rosterT -= dt; if (rosterT <= 0) { rosterT = 2; host.PlayerCount = players.Count; } }
        }

        /* ---------- host networking ---------- */
        void HostNet()
        {
            int left;
            while (host.Left.TryDequeue(out left))
            {
                byte id;
                if (connToId.TryGetValue(left, out id))
                {
                    connToId.Remove(left);
                    Player p; if (players.TryGetValue(id, out p)) AddFeed(p.name + " LEFT");
                    players.Remove(id); DropRemote(id);
                    Broadcast(RosterMsg());
                }
            }
            Packet pk;
            while (host.Inbox.TryDequeue(out pk))
            {
                byte from;
                var r = pk.Reader();
                switch (pk.type)
                {
                    case Msg.Hello:
                        {
                            string name = r.ReadString();
                            if (players.Count >= 8 || phase != Phase.Lobby) { host.Kick(pk.from); break; }
                            byte id = nextId++;
                            connToId[pk.from] = id;
                            players[id] = new Player { id = id, name = Clean(name), team = 0 };
                            Balance();
                            host.Send(pk.from, Wire.Make(Msg.Welcome, w => { w.Write(id); w.Write(mode); }));
                            Broadcast(RosterMsg());
                            AddFeed(Clean(name) + " JOINED");
                            Sfx.I.Play("confirm", .7f);
                            break;
                        }
                    case Msg.Pose:
                        {
                            if (!connToId.TryGetValue(pk.from, out from)) break;
                            r.ReadByte();
                            ReadPose(r, from);
                            // relay with the true sender id
                            var data = (byte[])pk.data.Clone(); data[0] = from;
                            host.SendAll(Wire.Make(Msg.Pose, w => w.Write(data)), pk.from);
                            break;
                        }
                    case Msg.Shot:
                        {
                            if (!connToId.TryGetValue(pk.from, out from)) break;
                            r.ReadByte(); ShowShot(from, r);
                            var data = (byte[])pk.data.Clone(); data[0] = from;
                            host.SendAll(Wire.Make(Msg.Shot, w => w.Write(data)), pk.from);
                            break;
                        }
                    case Msg.Hit:
                        {
                            if (!connToId.TryGetValue(pk.from, out from)) break;
                            byte target = r.ReadByte(); sbyte zone = r.ReadSByte(); float dmg = r.ReadSingle();
                            HostHit(from, target, zone, dmg);
                            break;
                        }
                    case Msg.RobotHit:
                        {
                            if (!connToId.TryGetValue(pk.from, out from)) break;
                            if (phase == Phase.Fight && g.Coop.On) { Player sp; if (players.TryGetValue(from, out sp) && sp.alive) g.Coop.HostHit(from, r); }
                            break;
                        }
                    case Msg.Aligned:
                        {
                            if (!connToId.TryGetValue(pk.from, out from)) break;
                            Player p; if (players.TryGetValue(from, out p)) { p.aligned = r.ReadBoolean(); Broadcast(RosterMsg()); }
                            break;
                        }
                    case Msg.Bye:
                        host.Kick(pk.from); break;
                }
            }
        }

        static string Clean(string n) { n = (n ?? "").Trim().ToUpperInvariant(); if (n.Length > 12) n = n.Substring(0, 12); return n.Length == 0 ? "PLAYER" : n; }

        // host only: check and apply a hit reported by a shooter (or by the host itself)
        void HostHit(byte shooter, byte target, sbyte zone, float dmg)
        {
            if (phase != Phase.Fight || shooter == target || mode == 2) return;   // co-op: friends can't hurt each other
            Player s, t;
            if (!players.TryGetValue(shooter, out s) || !players.TryGetValue(target, out t)) return;
            if (!s.alive || !t.alive) return;
            if (mode == 1 && s.team == t.team) return;
            dmg = Mathf.Clamp(dmg, 0, 160) * TT.ZoneMul((Zone)zone);
            t.hp = Mathf.Max(0, t.hp - dmg);
            bool killed = t.hp <= 0;
            if (killed) { t.alive = false; t.deaths++; s.kills++; respawnAt[target] = Time.unscaledTime + RespawnDelay; }
            var m = Wire.Make(Msg.Damage, w => { w.Write(target); w.Write(shooter); w.Write(zone); w.Write(t.hp); w.Write(killed); });
            host.SendAll(m);
            OnDamage(target, shooter, zone, t.hp, killed);
            if (killed) { Broadcast(RosterMsg()); CheckWin(); }
        }
        void DoRespawn(byte id)
        {
            Player p; if (!players.TryGetValue(id, out p)) return;
            p.hp = TT.MaxHp; p.alive = true;
            host.SendAll(Wire.Make(Msg.Respawn, w => { w.Write(id); w.Write(TT.MaxHp); }));
            OnRespawn(id);
            Broadcast(RosterMsg());
        }
        void CheckWin()
        {
            if (mode == 2) return;                           // co-op ends by waves or the core
            if (mode == 1)
            {
                int a = 0, b = 0; foreach (var p in players.Values) { if (p.team == 0) a += p.kills; else b += p.kills; }
                if (a >= Target || b >= Target) EndMatch();
            }
            else foreach (var p in players.Values) if (p.kills >= Target) { EndMatch(); return; }
        }
        void EndMatch()
        {
            if (phase != Phase.Fight) return;
            string win = WinnerText();
            host.SendAll(Wire.Make(Msg.End, w => w.Write(win)));
            OnEnd(win);
        }
        string WinnerText()
        {
            if (mode == 1)
            {
                int a = 0, b = 0; foreach (var p in players.Values) { if (p.team == 0) a += p.kills; else b += p.kills; }
                return a == b ? "DRAW" : (a > b ? "BLUE TEAM WINS" : "RED TEAM WINS");
            }
            Player best = null; bool tie = false;
            foreach (var p in players.Values) { if (best == null || p.kills > best.kills) { best = p; tie = false; } else if (p.kills == best.kills) tie = true; }
            return best == null || tie ? "DRAW" : best.name + " WINS";
        }

        void Broadcast(byte[] roster) { if (host != null) host.SendAll(roster); }
        byte[] RosterMsg()
        {
            return Wire.Make(Msg.Roster, w =>
            {
                w.Write(mode); w.Write((byte)phase); w.Write(TimeLeft);
                w.Write((byte)players.Count);
                foreach (var p in players.Values) { w.Write(p.id); w.Write(p.name); w.Write(p.team); w.Write(p.kills); w.Write(p.deaths); w.Write(p.hp); w.Write(p.alive); w.Write(p.aligned); }
            });
        }

        /* ---------- client networking ---------- */
        bool helloSent;
        void ClientNet()
        {
            if (client.Connected && !helloSent) { helloSent = true; client.Send(Wire.Make(Msg.Hello, w => w.Write(MyName))); Status = "Joining..."; }
            if (client.Lost)
            {
                bool wasIn = myId != 255;
                Leave(); helloSent = false;
                g.ToMenu();
                g.Hud.Message(wasIn ? "The host closed the game or the Wi-Fi dropped." : "Couldn't reach that game.\n\nBoth phones must be on the same Wi-Fi or hotspot. On the joining phone, try turning mobile data off, then join again.");
                return;
            }
            Packet pk;
            while (client != null && client.Inbox.TryDequeue(out pk))
            {
                var r = pk.Reader();
                switch (pk.type)
                {
                    case Msg.Welcome:
                        myId = r.ReadByte(); mode = r.ReadByte(); Status = ""; helloSent = true;
                        Sfx.I.Play("confirm", .8f);
                        break;
                    case Msg.Roster: ReadRoster(r); break;
                    case Msg.Pose: { byte id = r.ReadByte(); ReadPose(r, id); break; }
                    case Msg.Shot: { byte id = r.ReadByte(); ShowShot(id, r); break; }
                    case Msg.Damage:
                        {
                            byte target = r.ReadByte(), shooter = r.ReadByte(); sbyte zone = r.ReadSByte(); float hp = r.ReadSingle(); bool killed = r.ReadBoolean();
                            Player p; if (players.TryGetValue(target, out p)) { p.hp = hp; if (killed) { p.alive = false; p.deaths++; Player s; if (players.TryGetValue(shooter, out s)) s.kills++; } }
                            OnDamage(target, shooter, zone, hp, killed);
                            break;
                        }
                    case Msg.Respawn: { byte id = r.ReadByte(); float hp = r.ReadSingle(); Player p; if (players.TryGetValue(id, out p)) { p.hp = hp; p.alive = true; } OnRespawn(id); break; }
                    case Msg.Start: { mode = r.ReadByte(); byte cd = r.ReadByte(); TimeLeft = mode == 2 ? 3600 : 360; foreach (var p in players.Values) { p.kills = p.deaths = 0; p.hp = TT.MaxHp; p.alive = true; } BeginCountdown(cd); break; }
                    case Msg.Robots: g.Coop.ReadSnapshot(r); break;
                    case Msg.Bolt: g.Coop.ReadBolt(r); break;
                    case Msg.RobotDead: g.Coop.ReadDead(r); break;
                    case Msg.End: OnEnd(r.ReadString()); break;
                    case Msg.Score: { byte what = r.ReadByte(); if (what == 1) { phase = Phase.Lobby; g.MpLobby(); } break; }
                    case Msg.Bye:
                        Leave(); helloSent = false; g.ToMenu(); g.Hud.Message("The host closed the game."); return;
                }
            }
        }

        void ReadRoster(BinaryReader r)
        {
            mode = r.ReadByte(); r.ReadByte(); TimeLeft = r.ReadSingle();
            int n = r.ReadByte();
            var seen = new HashSet<byte>();
            for (int i = 0; i < n; i++)
            {
                var p = new Player { id = r.ReadByte(), name = r.ReadString(), team = r.ReadByte(), kills = r.ReadInt16(), deaths = r.ReadInt16(), hp = r.ReadSingle(), alive = r.ReadBoolean(), aligned = r.ReadBoolean() };
                players[p.id] = p; seen.Add(p.id);
            }
            var gone = new List<byte>(); foreach (var id in players.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { players.Remove(id); DropRemote(id); }
            var me = Me; if (me != null && phase == Phase.Fight) g.Hp = me.hp;
        }

        /* ---------- messages both ways ---------- */
        static byte[] PoseMsg(byte id, Vector3 p, Quaternion q, float fy, byte gun, byte flags)
        {
            return Wire.Make(Msg.Pose, w => { w.Write(id); w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); w.Write(fy); w.Write(gun); w.Write(flags); });
        }
        void ReadPose(BinaryReader r, byte id)
        {
            var p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var q = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            float fy = r.ReadSingle(); byte gun = r.ReadByte(); byte flags = r.ReadByte();
            if (id == myId) return;
            if (id == 0) { hostMove = Quaternion.Angle(hostCamRot, q) + Vector3.Distance(hostCamPos, p) * 100; hostCamPos = p; hostCamRot = q; hostPoseAt = Time.unscaledTime; }
            if ((flags & 2) == 0) return;            // that phone hasn't lined up yet: its position means nothing here
            var rm = GetRemote(id);
            rm.Push(Time.unscaledTime, p, q, fy); rm.gun = gun; rm.aiming = (flags & 1) != 0;
        }

        // called by the weapon for each shot (once, with the first pellet's end point)
        public void LocalShot(Vector3 from, Vector3 to, int gun)
        {
            if (!Active || phase != Phase.Fight) return;
            var a = ToHost(from); var b = ToHost(to);
            var m = Wire.Make(Msg.Shot, w => { w.Write(myId); w.Write(a.x); w.Write(a.y); w.Write(a.z); w.Write(b.x); w.Write(b.y); w.Write(b.z); w.Write((byte)gun); });
            if (role == Role.Host) host.SendAll(m); else client.Send(m);
        }
        void ShowShot(byte id, BinaryReader r)
        {
            var a = ToLocal(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            var b = ToLocal(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            byte gun = r.ReadByte();
            if (id == myId) return;
            var c = ColorOf(id);
            Fx.I.Tracer(a, b, new Color(Mathf.Lerp(c.r, 1, .5f), Mathf.Lerp(c.g, 1, .5f), Mathf.Lerp(c.b, 1, .5f), .9f), .02f, .08f);
            Fx.I.Flash(a, .05f, .3f, new Color(1, .7f, .35f), .07f);
            Sfx.I.PlayAt("g_" + TT.Weapons[Mathf.Clamp(gun, 0, TT.Weapons.Length - 1)].Snd + Random.Range(1, 4), a, .8f, Random.Range(.95f, 1.05f));
            // a shot that passes close by: whoosh
            var eye = g.Cam.transform.position; var seg = b - a; float t = Mathf.Clamp01(Vector3.Dot(eye - a, seg) / Mathf.Max(1e-4f, seg.sqrMagnitude));
            if ((a + seg * t - eye).magnitude < 1f) Sfx.I.Play("bolt", .5f, 1.3f);
        }

        // the local weapon hit another player's zone
        public bool CanHit(Remote rm)
        {
            if (phase != Phase.Fight || !MeAlive || rm == null) return false;
            Player t, me = Me; if (!players.TryGetValue(rm.id, out t) || !t.alive) return false;
            return !(mode == 1 && me != null && me.team == t.team);
        }
        public void LocalHit(Remote rm, Zone zone, float dmg, Vector3 at)
        {
            Fx.I.Sparks(at, (g.Cam.transform.position - at).normalized, zone == Zone.Weak ? 14 : 8, zone == Zone.Weak ? new Color(1, .75f, .3f) : new Color(1, .4f, .35f), 3, .04f);
            rm.flash = 1;
            if (role == Role.Host) HostHit(myId, rm.id, (sbyte)zone, dmg);
            else client.Send(Wire.Make(Msg.Hit, w => { w.Write(rm.id); w.Write((sbyte)zone); w.Write(dmg); }));
        }

        void OnDamage(byte target, byte shooter, sbyte zone, float hp, bool killed)
        {
            if (target == myId)
            {
                g.Hp = hp;
                Remote s; Vector3 from = remotes.TryGetValue(shooter, out s) ? s.HeadPos : g.Cam.transform.position + g.Cam.transform.forward;
                g.MpHurt(from, killed);
                if (killed) { KilledBy = NameOf(shooter); RespawnIn = RespawnDelay; }
            }
            if (shooter == myId) g.Hud.HitMarker(killed ? 2 : zone == (sbyte)Zone.Weak ? 1 : 0);
            if (killed)
            {
                string how = zone == (sbyte)Zone.Weak ? " HEADSHOT " : " > ";
                AddFeed(NameOf(shooter) + how + NameOf(target));
                if (shooter == myId) { Missions.Add("mpkill"); Progress.Add(30, 8); g.Hud.Banner("ELIMINATED", NameOf(target), 1.4f); Sfx.I.Play(zone == (sbyte)Zone.Weak ? "hm_head" : "hm_kill", 1); TT.Vibrate(40); }
                Remote rm; if (remotes.TryGetValue(target, out rm)) Fx.I.Sparks(rm.HeadPos, Vector3.up, 24, ColorOf(target), 4);
            }
        }
        void OnRespawn(byte id)
        {
            if (id == myId) { g.Hp = TT.MaxHp; KilledBy = ""; g.Weapon.RefillAll(); g.Hud.Banner("BACK IN", "", 1f); Sfx.I.Play("heal", .8f); }
        }
        void OnEnd(string winner)
        {
            phase = Phase.Over; Winner = winner;
            if (mode == 2) g.Coop.Stop();
            bool won = winner.StartsWith("SQUAD WINS") || winner.StartsWith(NameOf(myId) + " ") || (mode == 1 && Me != null && winner.StartsWith(Me.team == 0 ? "BLUE" : "RED"));
            IWon = won;
            Sfx.I.Play(won ? "victory" : "defeat", 1);
            g.MpOver();
        }
        /* ---------- co-op (squad vs robots) ---------- */
        public void SendAllMsg(byte[] m) { if (host != null) host.SendAll(m); }
        public void SendToHost(byte[] m) { if (client != null) client.Send(m); }
        public void CreditKill(byte id) { Player p; if (players.TryGetValue(id, out p)) { p.kills++; Broadcast(RosterMsg()); } }
        // host: a robot's bolt or blast hurt a player
        public void HostRobotDamage(byte target, float dmg)
        {
            if (phase != Phase.Fight) return;
            Player t; if (!players.TryGetValue(target, out t) || !t.alive) return;
            t.hp = Mathf.Max(0, t.hp - dmg);
            bool killed = t.hp <= 0;
            if (killed) { t.alive = false; t.deaths++; respawnAt[target] = Time.unscaledTime + RespawnDelay; }
            byte robot = Coop.RobotId; sbyte zone = 0;
            host.SendAll(Wire.Make(Msg.Damage, w => { w.Write(target); w.Write(robot); w.Write(zone); w.Write(t.hp); w.Write(killed); }));
            OnDamage(target, robot, zone, t.hp, killed);
            if (killed) Broadcast(RosterMsg());
        }
        public void CoopEnd(bool won, int wave)
        {
            if (phase != Phase.Fight) return;
            string win = won ? "SQUAD WINS · ALL " + Coop.Waves + " WAVES CLEARED" : "CORE DESTROYED · WAVE " + wave;
            host.SendAll(Wire.Make(Msg.End, w => w.Write(win)));
            OnEnd(win);
        }
        void AddFeed(string s) { feed.Add(s); if (feed.Count > 4) feed.RemoveAt(0); feedT = 3; }

        /* ---------- lining up with the host's screen ---------- */
        void OnImages(ARTrackedImagesChangedEventArgs e)
        {
            if (Aligned || role != Role.Client) return;
            foreach (var im in e.updated) Sample(im);
            foreach (var im in e.added) Sample(im);
        }
        void Sample(ARTrackedImage im)
        {
            if (im.trackingState != TrackingState.Tracking) return;
            if (Time.unscaledTime - hostPoseAt > .4f) { Status = "Waiting for the host's phone..."; return; }
            // host's phone moving (more than ~1.5 degrees or 1.5 cm between updates): its pose and the picture disagree
            if (hostMove > 1.5f) { Status = "Host: hold your phone still"; return; }
            // the image's normal points out of the host's screen, i.e. opposite to where the host's camera looks
            var nc = im.transform.up; nc.y = 0;
            var nh = -(hostCamRot * Vector3.forward); nh.y = 0;
            if (nc.sqrMagnitude < .05f || nh.sqrMagnitude < .05f)
            {
                // screen held flat: use the image's top edge instead
                nc = im.transform.forward; nc.y = 0; nh = hostCamRot * Vector3.up; nh.y = 0;
                if (nc.sqrMagnitude < .05f || nh.sqrMagnitude < .05f) return;
            }
            float yaw = Vector3.SignedAngle(nc.normalized, nh.normalized, Vector3.up) * Mathf.Deg2Rad;
            var q = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
            var t = hostCamPos - q * im.transform.position;
            yawSum += new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw)); sampleT.Add(t); samples++;
            AlignProgress = Mathf.Clamp01(samples / 36f);
            Status = "Hold still...";
            if (samples >= 36)
            {
                float y = Mathf.Atan2(yawSum.y, yawSum.x) * Mathf.Rad2Deg;
                // middle of the translations, ignoring the outliers
                sampleT.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
                Vector3 sum = Vector3.zero; int k = 0;
                for (int i = sampleT.Count / 4; i < sampleT.Count * 3 / 4; i++) { sum += sampleT[i]; k++; }
                Q = Quaternion.Euler(0, y, 0); Qi = Quaternion.Inverse(Q); T = k > 0 ? sum / k : sampleT[0];
                Aligned = true; AlignProgress = 1; Status = "";
                images.enabled = false;
                client.Send(Wire.Make(Msg.Aligned, w => w.Write(true)));
                Sfx.I.Play("lockon", 1); TT.Vibrate(40);
            }
        }
        public void Realign()
        {
            if (role != Role.Client) return;
            Aligned = false; samples = 0; AlignProgress = 0; yawSum = Vector2.zero; sampleT.Clear();
            if (images) images.enabled = true;
            client.Send(Wire.Make(Msg.Aligned, w => w.Write(false)));
        }

        public Vector3 ToHost(Vector3 p) => Q * p + T;
        public Vector3 ToLocal(Vector3 p) => Qi * (p - T);

        /* ---------- other players' hit zones ---------- */
        Remote GetRemote(byte id)
        {
            Remote rm;
            if (remotes.TryGetValue(id, out rm)) return rm;
            rm = new Remote { id = id };
            rm.root = new GameObject("player-" + id);
            var rb = rm.root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var hgo = new GameObject("head"); hgo.transform.SetParent(rm.root.transform, false);
            rm.head = hgo.AddComponent<SphereCollider>(); rm.head.radius = .13f;
            hgo.AddComponent<HitBox>().Set(rm, Zone.Weak);
            var bgo = new GameObject("body"); bgo.transform.SetParent(rm.root.transform, false);
            rm.body = bgo.AddComponent<CapsuleCollider>(); rm.body.radius = .22f; rm.body.direction = 1;
            bgo.AddComponent<HitBox>().Set(rm, Zone.Body);
            var lgo = new GameObject("legs"); lgo.transform.SetParent(rm.root.transform, false);
            rm.legs = lgo.AddComponent<CapsuleCollider>(); rm.legs.radius = .17f; rm.legs.direction = 1;
            lgo.AddComponent<HitBox>().Set(rm, Zone.Legs);
            // glowing ring on the floor under them, in their team colour
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(rm.root.transform, false); ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            rm.ringR = ring.GetComponent<MeshRenderer>(); rm.ringR.sharedMaterial = ringMat; rm.ringR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rm.ring = ring.transform;
            remotes[id] = rm;
            return rm;
        }
        void DropRemote(byte id) { Remote rm; if (remotes.TryGetValue(id, out rm)) { if (rm.root) Destroy(rm.root); remotes.Remove(id); } }

        MaterialPropertyBlock mpb;
        static readonly int TintId = Shader.PropertyToID("_TintColor"), ColorId = Shader.PropertyToID("_Color");
        void UpdateRemotes()
        {
            float now = Time.unscaledTime - .1f;
            foreach (var rm in remotes.Values)
            {
                Vector3 p; Quaternion q; float fy;
                Player pl; players.TryGetValue(rm.id, out pl);
                bool alive = pl == null || pl.alive;
                rm.valid = rm.Sample(now, out p, out q, out fy);
                rm.root.SetActive(rm.valid && phase != Phase.Browse);
                if (!rm.valid) continue;
                p = ToLocal(p); q = Qi * q; fy = ToLocal(new Vector3(0, fy, 0)).y;
                rm.PhonePos = p; rm.FloorY = fy;
                var f = q * Vector3.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = q * Vector3.up; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
                // their eyes are behind the phone; the body hangs below the head down to their floor
                var head = p - f * .24f + Vector3.up * .04f;
                head.y = Mathf.Max(head.y, fy + .9f);
                rm.HeadPos = head;
                float neck = head.y - .2f, hip = Mathf.Min(fy + .92f, head.y - .5f);
                rm.root.transform.position = new Vector3(head.x, fy, head.z);
                rm.head.transform.position = head;
                rm.body.transform.position = new Vector3(head.x, (neck + hip) * .5f, head.z);
                rm.body.height = Mathf.Max(.45f, neck - hip + rm.body.radius * 2);
                rm.legs.transform.position = new Vector3(head.x, (hip + fy + .04f) * .5f, head.z);
                rm.legs.height = Mathf.Max(.4f, hip - fy + rm.legs.radius);
                foreach (var c in rm.root.GetComponentsInChildren<Collider>()) c.enabled = alive && phase == Phase.Fight;
                rm.ring.position = new Vector3(head.x, fy + .01f, head.z);
                rm.flash = Mathf.Max(0, rm.flash - Time.unscaledDeltaTime * 5);
                float pulse = 1 + .08f * Mathf.Sin(Time.unscaledTime * 4 + rm.id);
                rm.ring.localScale = Vector3.one * (alive ? .95f * pulse + rm.flash * .4f : .7f);
                var c0 = alive ? ColorOf(rm.id) : new Color(.5f, .5f, .5f); c0.a = alive ? .75f + rm.flash * .25f : .3f;
                mpb.SetColor(TintId, c0 * .5f); mpb.SetColor(ColorId, c0); rm.ringR.SetPropertyBlock(mpb);
            }
        }
    }
}
