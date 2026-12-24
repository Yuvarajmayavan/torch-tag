// Multiplayer in the same room: free-for-all or two teams, up to 8 phones on one hotspot or Wi-Fi (no internet).
// Phones line up once by scanning the host's screen (ARCore image tracking), so every phone shares the host's space.
// Each phone sends where it is for every camera picture, with the time that picture was taken (Net.cs keeps the clocks
// together). A shot is tested against where the other person was in the very picture you aimed at (PlayerTrack.cs):
// head behind the phone, body and legs down to their floor. The camera also looks for people (Eyes.cs) and pulls each
// hit area onto the real body, and a near miss is tested once more when the exact pose has arrived.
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
        public Transform ring; public MeshRenderer ringR;
        public Vector3 HeadPos;                      // for the ring, the name tag and the robots: smooth on screen
        public byte gun; public bool aiming, valid, realFloor;
        public float flash; public double hitAt;
        public readonly PlayerTrack track = new PlayerTrack();     // host space, host clock
        public readonly AlignFilter align = new AlignFilter();     // what the camera taught us about this player's place
        public int jumps; public bool shown, lost, scans; public float lostAt;       // lost: that phone doesn't know where it is right now (RoomKeep). scans: it is being lined up again
        public readonly Sight sight = new Sight(); public float ringA;                       // what the camera says about where they are, and how clearly their circle is drawn
        // how far a moment of my pictures lies past their newest pose, and how they moved then (host space). The two phones' stamps differ a little: align.Lag
        public float Ahead(double t) => track.Ahead(t + align.Lag); public Vector3 VelAt(double t) => track.VelAt(t + align.Lag);
    }

    public partial class Mp : MonoBehaviour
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
        float countdown, rosterT;
        double poseAt; FrameClock clock; Eyes eyes;
        // host clock minus this phone's clock
        double HostOff => client != null ? client.Clock.Offset : 0;
        // the moment of the picture on this screen, in host time
        double Shown => (clock ? clock.T : NetClock.Now - .07) + HostOff;
        public string NetInfo => role == Role.None ? "" : (client != null ? "PING " + Mathf.RoundToInt((float)client.Clock.Rtt * 1000) + (client.FastOk ? "" : " SLOW LANE") : "HOST") + (eyes && eyes.Wanted ? eyes.Broken ? "  LOCK OFF" : "  LOCK " + Mathf.RoundToInt(eyes.Ms) + " MS" : "");
        // what the camera taught us about the others, for the test report. It outlives the match
        public string Learned { get { var s = new System.Text.StringBuilder(); foreach (var rm in remotes.Values) if (rm.align.Count > 0) s.Append(s.Length > 0 ? "; " : "").Append(rm.align.Info); return s.ToString(); } }
        readonly Dictionary<byte, float> respawnAt = new Dictionary<byte, float>();
        // client space -> host space: host = Q * client + T (Q turns only around the vertical)
        Quaternion Q = Quaternion.identity, Qi = Quaternion.identity; Vector3 T;
        // the host's phone pose (host space) as last received, for lining up
        Vector3 hostCamPos; Quaternion hostCamRot = Quaternion.identity; float hostPoseAt = -9, hostMove;
        ARTrackedImageManager images;
        readonly LineUp line = new LineUp(); Vector3 crestOff = new Vector3(.093f, -.017f, -.008f);     // from the host's back camera to the crest on its screen
        // the crest as this phone sees it, for the picture on the screen
        public const float SquareSize = .06f; public Pose MarkPose { get; private set; } public float MarkAt { get; private set; } = -9; public bool MarkSeen => Time.unscaledTime - MarkAt < .35f && MarkAt > 0; public float AlignedAt { get; private set; } public bool Settled => Aligned && (role != Role.Client || Time.unscaledTime - AlignedAt > 1.7f); float scanT; int scanSent;
        Material ringMat;
        public static readonly Color Blue = new Color(.3f, .72f, 1f), RedT = new Color(1f, .32f, .3f);

        public void Init(Game game)
        {
            g = game;
            images = FindObjectOfType<ARTrackedImageManager>();
            if (images) { images.enabled = false; images.trackedImagesChanged += OnImages; }
            ringMat = new Material(g.matAdd) { mainTexture = TT.Ring };
            clock = g.People.Clock; eyes = g.People.Eyes; eyes.OnSeen += OnSeen; eyes.Place = Expect;
            mpb = new MaterialPropertyBlock();
        }

        public static string MyName
        {
            get { var n = PlayerPrefs.GetString("tt-name", ""); if (string.IsNullOrEmpty(n)) { n = "PLAYER " + Random.Range(10, 99); PlayerPrefs.SetString("tt-name", n); } return n; }
            set { var n = (value ?? "").Trim().ToUpperInvariant(); if (n.Length > 12) n = n.Substring(0, 12); if (n.Length > 0) PlayerPrefs.SetString("tt-name", n); }
        }
        public static Color TeamColor(byte t) => t == 0 ? Blue : RedT;
        public Color ColorOf(byte id) { Player p; if (!players.TryGetValue(id, out p)) return Color.white; return mode == 1 ? TeamColor(p.team) : mode == 2 ? Crew[id % Crew.Length] : new Color(1f, .55f, .2f); }
        // squad against robots: everybody has a colour of their own (gold is left out: it means "together")
        static readonly Color[] Crew = { new Color(.32f, .80f, 1f), new Color(.45f, 1f, .48f), new Color(1f, .48f, .76f), new Color(.76f, .58f, 1f), new Color(.30f, 1f, .86f), new Color(1f, .58f, .32f), new Color(.93f, 1f, .42f), new Color(1f, .42f, .42f) };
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
                            string name = (itf.Call<string>("getName") ?? "").ToLowerInvariant(); if (name.Contains("rmnet") || name.StartsWith("ccmni") || name.StartsWith("pdp") || name.StartsWith("dummy") || name.StartsWith("tun") || name.StartsWith("v4-") || name.StartsWith("clat") || name.StartsWith("seth_") || name.StartsWith("p2p")) continue;       // mobile data and the like: no friend is there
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
            Wire.Cached = list;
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
            players[0] = new Player { id = 0, name = MyName, team = 0, aligned = true }; Dress(players[0]); Faces.Clear();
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
            role = Role.Client; phase = Phase.Lobby; myId = 255; Aligned = false; AlignProgress = 0; line.Clear(); MarkAt = -9; scanSent = -1;
            players.Clear(); helloSent = false;
            client = new LanClient(); client.Connect(ip, port);
            Status = "Connecting...";
            g.floor.BeginScan();
            g.MpLobby();
        }

        public void Leave()
        {
            if (g != null && g.Coop != null) g.Coop.Stop(); Report.Others(Learned);
            if (client != null) { client.Send(Wire.Make(Msg.Bye, null)); client.Dispose(); client = null; }
            if (host != null) { host.SendAll(Wire.Make(Msg.Bye, null)); host.Dispose(); host = null; }
            if (disc != null) { disc.Dispose(); disc = null; }
            foreach (var r in remotes.Values) if (r.root) Destroy(r.root);
            remotes.Clear(); players.Clear(); Faces.Clear(); respawnAt.Clear(); feed.Clear(); late.Clear(); judged.Clear(); matcher.Clear(); OnTarget = false; if (g.People) g.People.MpWants = false;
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
            phase = Phase.Countdown; countdown = s; Winner = ""; feed.Clear(); foreach (var rm in remotes.Values) rm.sight.Forget();
            g.Hp = TT.MaxHp; KilledBy = "";
            g.MpFight();
            if (mode == 2) g.Coop.Begin(role == Role.Host); else g.Coop.Stop();
        }

        /* ---------- per frame ---------- */
        void Update()
        {
            if (role == Role.None) return;
#if UNITY_EDITOR
            if (checking) return;
#endif
            float dt = Time.unscaledDeltaTime;
            if (role == Role.Host) HostNet(); else ClientNet();
            if (role == Role.None) return;

            // pose out for every new camera picture (up to 60 a second; 30 in big rooms), stamped with when it was taken
            double now = NetClock.Now, since = now - poseAt;
            if (((clock.IsNew && since > (players.Count > 4 ? .03 : .0145)) || since > .06) && (role == Role.Host || Aligned || phase == Phase.Lobby) && (client == null || client.Clock.Ready))
            {
                poseAt = now;
                var cam = g.Cam.transform;
                var p = ToHost(cam.position); var q = Q * SteadyView.Taken(cam);
                float fy = ToHost(new Vector3(cam.position.x, g.floor.Y, cam.position.z)).y;
                byte flags = (byte)((g.Weapon.Aim > .5f ? 1 : 0) | (Aligned ? 2 : 0) | (MeAlive ? 4 : 0) | (g.floor.Ready && !g.floor.Fallback ? 8 : 0) | (RoomKeep.Lost ? 16 : 0));
                var m = new PoseData { id = myId, t = Shown, px = p.x, py = p.y, pz = p.z, qx = q.x, qy = q.y, qz = q.z, qw = q.w, fy = fy, gun = (byte)TT.WeaponIndex(g.Weapon.Stats != null ? g.Weapon.Stats.Base : ""), flags = flags };
                if (role == Role.Host) host.SendPose(m); else client.SendPose(m);
            }

            if (g.floor.Ready && g.floor.Scanning && !g.floor.Fallback) g.floor.EndScan();
            if (phase == Phase.Lobby && role == Role.Client && !Aligned && images && !images.enabled && myId != 255) { images.enabled = true; }
            if (phase == Phase.Lobby && role == Role.Client && !Aligned && myId != 255 && client != null) { scanT -= dt; int v = MarkSeen ? 1 + Mathf.RoundToInt(AlignProgress * 254) : 0; if (v != scanSent && scanT <= 0) { scanT = .12f; scanSent = v; client.Send(Wire.Make(Msg.Scan, w => w.Write((byte)v))); } }

            if (phase == Phase.Countdown)
            {
                float before = countdown; countdown -= dt;
                if (Mathf.CeilToInt(before) != Mathf.CeilToInt(countdown) && countdown > 0) { g.Hud.Banner(Mathf.CeilToInt(countdown).ToString(), mode == 2 ? "SQUAD VS ROBOTS · DEFEND THE CORE" : mode == 1 ? "TEAMS · FIRST TO " + Target : "FREE FOR ALL · FIRST TO " + Target, .9f); Sfx.I.Play("tick", .9f); }
                if (countdown <= 0) { phase = Phase.Fight; foreach (var rm in remotes.Values) rm.sight.Begin(Shown); g.Hud.Banner(mode == 2 ? "DEFEND THE CORE" : "FIGHT", mode == 2 ? "10 WAVES · DON'T LET IT FALL" : "", 1.4f); Sfx.I.Play("start", 1); }
            }
            if (phase == Phase.Fight)
            {
                TimeLeft = Mathf.Max(0, TimeLeft - dt);
                if (role == Role.Host)
                {
                    due.Clear();
                    foreach (var kv in respawnAt) if (Time.unscaledTime >= kv.Value) due.Add(kv.Key);
                    foreach (var id in due) { respawnAt.Remove(id); DoRespawn(id); }
                    if (TimeLeft <= 0 && mode != 2) EndMatch();
                }
                if (!MeAlive) RespawnIn = Mathf.Max(0, RespawnIn - dt);
            }
            feedT -= dt; if (feedT <= 0 && feed.Count > 0) { feed.RemoveAt(0); feedT = 2.5f; }
            if (clock.IsNew) OwnMap();

            g.People.MpWants = Settings.CameraLock && mode != 2 && remotes.Count > 0 && Aligned && (phase == Phase.Countdown || phase == Phase.Fight);
            eyes.Crowd = g.People.MpWants && remotes.Count > 1; eyes.Hot = g.People.MpWants && phase == Phase.Fight && (OnTarget || Time.unscaledTime - firedAt < .4f);
            UpdateRemotes();
            // nobody seen for two seconds though somebody should be there, and the picture is nearly black
            bool blind = false; if (Watching && eyes.Bright < 32) foreach (var rm in remotes.Values) if (CanHit(rm) && rm.sight.Gone(Shown, 8, 2)) blind = true; darkT = blind ? 1.5f : darkT - dt; Dark = darkT > 0;
            LateShots(); Judge();
            OnTarget = phase == Phase.Fight && RayPlayers(g.Weapon.CenterRay, Settings.AimAssist ? AimHelp : 0, out _, out _, out _, out _);
            TickAim(dt);
            if (role == Role.Host) { rosterT -= dt; if (rosterT <= 0) { rosterT = 2; host.PlayerCount = players.Count; } }
        }

        // my own map: when ARCore corrects it, the others are at another place in it, though nobody moved
        readonly PlayerTrack mine = new PlayerTrack(); int mineJumps; bool mineLost;
        void OwnMap()
        {
            if (RoomKeep.Lost) { mine.Clear(); mineLost = true; return; } if (!clock.PoseAt(clock.T, out var p, out var q)) { mine.Clear(); return; }
            if (mineLost) { mineLost = false; foreach (var rm in remotes.Values) { rm.align.Loosen(); rm.sight.Doubt(); } }      // back in the room, and nobody knows how far off: the camera shows it again
            mine.Push(clock.T, p, q, 0); if (mineJumps == mine.Jumps) return; mineJumps = mine.Jumps; if (!mine.JumpKnown) return;
            var turn = Quaternion.Euler(0, mine.JumpTurn * Mathf.Rad2Deg, 0); foreach (var rm in remotes.Values) { rm.align.MapMoved(mine.JumpFrom, mine.JumpTo, mine.JumpTurn); rm.HeadPos = turn * (rm.HeadPos - mine.JumpFrom) + mine.JumpTo; }
            // pictures and shots of the last moments are told in the old map
            eyes.MapMoved(mine.JumpFrom, mine.JumpTo, turn); foreach (var l in late) l.ray = new Ray(turn * (l.ray.origin - mine.JumpFrom) + mine.JumpTo, turn * l.ray.direction); foreach (var j in judged) j.ray = new Ray(turn * (j.ray.origin - mine.JumpFrom) + mine.JumpTo, turn * j.ray.direction);
            if (phase == Phase.Fight) Report.MapJump(true, (mine.JumpTo - mine.JumpFrom).magnitude);
        }

        // co-op: everybody knows which robot everybody is aiming at
        int aimWas; float aimT;
        void TickAim(float dt)
        {
            if (mode != 2 || phase != Phase.Fight) return; aimT -= dt; var e = g.Weapon.AimRobot; int id = e != null && MeAlive ? e.netId : 0; if (id == aimWas || aimT > 0) return; aimT = .12f; aimWas = id; var me = Me; if (me != null) me.aim = id;
            if (role == Role.Host) host.SendAll(Wire.Make(Msg.Follow, w => { w.Write(myId); w.Write((ushort)id); })); else client.Send(Wire.Make(Msg.Follow, w => w.Write((ushort)id)));
        }

        /* ---------- host networking ---------- */
        readonly List<byte> due = new List<byte>();
        void HostNet()
        {
            PoseData ps;
            while (host.Poses.TryDequeue(out ps)) { TakePose(ps); host.SendPose(ps, ps.id, true); }     // (phones on the fast lane already have it)
            int left;
            while (host.Left.TryDequeue(out left))
            {
                byte id;
                if (connToId.TryGetValue(left, out id))
                {
                    connToId.Remove(left);
                    Player p; if (players.TryGetValue(id, out p)) AddFeed(p.name + " LEFT");
                    players.Remove(id); Faces.Remove(id); DropRemote(id);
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
                            byte ver = r.BaseStream.Position < r.BaseStream.Length ? r.ReadByte() : (byte)1;
                            if (ver != Wire.Version) { AddFeed(Clean(name) + " MUST UPDATE THE APP"); Status = Clean(name) + " has a different app version. Update WARDOOR on both phones."; host.Send(pk.from, Wire.Make(Msg.Bye, null)); host.KickLater(pk.from); break; }
                            if (players.Count >= 8 || phase != Phase.Lobby) { host.Kick(pk.from); break; }
                            byte id = nextId++;
                            connToId[pk.from] = id; host.SetPlayer(pk.from, id);
                            uint tok = host.TokenOf(pk.from);
                            { var np = new Player { id = id, name = Clean(name), team = 0 }; GetLook(r, np); players[id] = np; }
                            Balance();
                            host.Send(pk.from, Wire.Make(Msg.Welcome, w => { w.Write(id); w.Write(mode); w.Write(Wire.Version); w.Write(tok); }));
                            { var hf = MyFace; if (hf != null) { var m = FaceMsg(0, hf); if (m != null) host.Send(pk.from, m); } foreach (var kv in Faces) { var m = FaceMsg(kv.Key, kv.Value); if (m != null) host.Send(pk.from, m); } }
                            Broadcast(RosterMsg());
                            AddFeed(Clean(name) + " JOINED");
                            Sfx.I.Play("confirm", .7f);
                            break;
                        }
                    case Msg.Face: { if (!connToId.TryGetValue(pk.from, out from)) break; r.ReadByte(); var f = ReadFace(r); if (f != null) { Faces[from] = f; var m = FaceMsg(from, f); if (m != null) host.SendAll(m, pk.from); } break; }
                    case Msg.Follow: { if (!connToId.TryGetValue(pk.from, out from)) break; int at = r.ReadUInt16(); Player ap; if (players.TryGetValue(from, out ap)) ap.aim = at; host.SendAll(Wire.Make(Msg.Follow, w => { w.Write(from); w.Write((ushort)at); }), pk.from); break; }
                    case Msg.Pose:
                        {
                            if (!connToId.TryGetValue(pk.from, out from)) break;
                            // this phone's fast lane doesn't work: its poses come here; pass them on with the true sender id
                            if (!PoseData.Get(pk.data, 0, pk.data.Length, out ps)) break;
                            ps.id = from; TakePose(ps); host.SendPose(ps, from);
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
                            Player p; if (players.TryGetValue(from, out p)) { p.aligned = r.ReadBoolean(); p.scan = 0; if (p.aligned && Sfx.I) { Sfx.I.Play("lockon", .9f); TT.Vibrate(40); } Broadcast(RosterMsg()); }
                            break;
                        }
                    case Msg.Scan:
                        {
                            if (!connToId.TryGetValue(pk.from, out from)) break; Player p; if (players.TryGetValue(from, out p)) { float was = p.scan; p.scan = r.ReadByte() / 255f; if (was <= 0 && p.scan > 0 && Sfx.I) Sfx.I.Play("lockon", .35f); }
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

        /* ---------- how everybody looks ---------- */
        public readonly Dictionary<byte, FacePic> Faces = new Dictionary<byte, FacePic>();
        static void Dress(Player p) { p.fighter = Loadout.Fighter; string id = Loadout.Gun(0); p.gun = MyGuns.IsMine(id) ? "rifle" : id; p.skin = (byte)(MyGuns.IsMine(id) ? 0 : Skins.Of(id)); p.level = (byte)Mathf.Clamp(Progress.Level, 1, 255); }
        static void PutLook(BinaryWriter w, Player p) { w.Write(p.fighter); w.Write(p.gun); w.Write(p.skin); w.Write(p.level); }
        static void GetLook(BinaryReader r, Player p) { p.fighter = r.ReadString(); p.gun = r.ReadString(); p.skin = r.ReadByte(); p.level = r.ReadByte(); if (System.Array.IndexOf(FighterData.Ids, p.fighter) < 0) p.fighter = "seven"; }
        byte[] FaceMsg(byte id, FacePic f) { var b = f.Bytes(); return b.Length > 60000 ? null : Wire.Make(Msg.Face, w => { w.Write(id); w.Write(b.Length); w.Write(b); }); }
        static FacePic ReadFace(BinaryReader r) { try { int n = r.ReadInt32(); return n > 60000 ? null : FacePic.From(r.ReadBytes(n)); } catch (System.Exception e) { Debug.Log("Room Wars: a friend's face could not be read: " + e.Message); return null; } }
        static FacePic MyFace => Loadout.WearFace && !FighterData.Covered(Loadout.Fighter) ? FacePic.Mine : null;
        // everyone in the lobby, for the stage. You stand in the middle
        public List<Stage.Person> People()
        {
            var l = new List<Stage.Person>(); foreach (var p in players.Values) { FacePic f; Faces.TryGetValue(p.id, out f); bool me = p.id == myId; l.Add(new Stage.Person { key = "p" + p.id, me = me, host = p.id == 0, name = p.name, fighter = p.fighter, gun = p.gun, skin = p.skin, level = p.level, face = me ? MyFace : f, ready = p.aligned, team = ColorOf(p.id) }); }
            l.Sort((a, b) => a.me == b.me ? string.CompareOrdinal(a.key, b.key) : a.me ? -1 : 1); return l;
        }
        // changes when somebody joins, leaves or changes their look
        public int PeopleSum { get { int h = 7; foreach (var p in players.Values) { unchecked { h = h * 31 + p.id; h = h * 31 + p.fighter.GetHashCode(); h = h * 31 + p.gun.GetHashCode() + p.skin; h = h * 31 + (Faces.ContainsKey(p.id) ? 1 : 0); } } return h; } }

        void Broadcast(byte[] roster) { if (host != null) host.SendAll(roster); }
        byte[] RosterMsg()
        {
            return Wire.Make(Msg.Roster, w =>
            {
                w.Write(mode); w.Write((byte)phase); w.Write(TimeLeft); var o = g.Hud.CrestOnPhone(); w.Write((short)(o.x * 10000)); w.Write((short)(o.y * 10000));
                w.Write((byte)players.Count);
                foreach (var p in players.Values) { w.Write(p.id); w.Write(p.name); w.Write(p.team); w.Write(p.kills); w.Write(p.deaths); w.Write(p.hp); w.Write(p.alive); w.Write(p.aligned); PutLook(w, p); }
            });
        }

        /* ---------- client networking ---------- */
        bool helloSent;
        void ClientNet()
        {
            if (client.Connected && !helloSent) { helloSent = true; { var mine = new Player(); Dress(mine); client.Send(Wire.Make(Msg.Hello, w => { w.Write(MyName); w.Write(Wire.Version); PutLook(w, mine); })); } Status = "Joining..."; }
            if (client.Lost)
            {
                bool wasIn = myId != 255;
                Leave(); helloSent = false;
                g.ToMenu();
                g.Hud.Message(wasIn ? "The host closed the game or the Wi-Fi dropped." : "Couldn't reach that game.\n\nBoth phones must be on the same Wi-Fi or hotspot. On the joining phone, try turning mobile data off, then join again.");
                return;
            }
            PoseData ps;
            while (client.Poses.TryDequeue(out ps)) TakePose(ps);
            Packet pk;
            while (client != null && client.Inbox.TryDequeue(out pk))
            {
                var r = pk.Reader();
                switch (pk.type)
                {
                    case Msg.Welcome:
                        myId = r.ReadByte(); mode = r.ReadByte(); Status = ""; helloSent = true;
                        if (pk.data.Length < 7 || r.ReadByte() != Wire.Version)
                        {
                            Leave(); helloSent = false; g.ToMenu(); g.Hud.Message("The host has a different version of WARDOOR.\n\nUpdate the app on both phones, then join again."); return;
                        }
                        client.StartFast(r.ReadUInt32()); { var f = MyFace; if (f != null) { var m = FaceMsg(myId, f); if (m != null) client.Send(m); } }
                        Sfx.I.Play("confirm", .8f);
                        break;
                    case Msg.Roster: ReadRoster(r); break;
                    case Msg.Face: { byte id = r.ReadByte(); var f = ReadFace(r); if (f != null && id != myId) Faces[id] = f; break; }
                    case Msg.Follow: { byte id = r.ReadByte(); Player ap; int at = r.ReadUInt16(); if (players.TryGetValue(id, out ap)) ap.aim = at; break; }
                    case Msg.Pose: if (PoseData.Get(pk.data, 0, pk.data.Length, out ps)) TakePose(ps); break;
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
                        byte myIdWas = myId; Leave(); helloSent = false; g.ToMenu(); g.Hud.Message(myIdWas == 255 ? "Couldn't join: the two phones have different versions of WARDOOR.\n\nUpdate the app on both phones, then join again." : "The host closed the game."); return;
                }
            }
        }

        void ReadRoster(BinaryReader r)
        {
            mode = r.ReadByte(); r.ReadByte(); TimeLeft = r.ReadSingle(); crestOff = new Vector3(r.ReadInt16() / 10000f, r.ReadInt16() / 10000f, -.008f);
            int n = r.ReadByte();
            var seen = new HashSet<byte>();
            for (int i = 0; i < n; i++)
            {
                var p = new Player { id = r.ReadByte(), name = r.ReadString(), team = r.ReadByte(), kills = r.ReadInt16(), deaths = r.ReadInt16(), hp = r.ReadSingle(), alive = r.ReadBoolean(), aligned = r.ReadBoolean() }; GetLook(r, p); Player was; if (players.TryGetValue(p.id, out was)) p.aim = was.aim;
                players[p.id] = p; seen.Add(p.id);
            }
            var gone = new List<byte>(); foreach (var id in players.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) { players.Remove(id); DropRemote(id); }
            var me = Me; if (me != null && phase == Phase.Fight) g.Hp = me.hp;
        }

        /* ---------- messages both ways ---------- */
        void TakePose(PoseData d)
        {
            if (d.id == myId) return;
            var p = new Vector3(d.px, d.py, d.pz); var q = new Quaternion(d.qx, d.qy, d.qz, d.qw);
            if (d.id == 0)
            {
                // how much the host's phone moves (degrees + cm, per 50 ms), for lining up
                float el = Mathf.Clamp(Time.unscaledTime - hostPoseAt, .01f, 1);
                if (el > .012f) { hostMove = Mathf.Lerp(hostMove, (Quaternion.Angle(hostCamRot, q) + Vector3.Distance(hostCamPos, p) * 100) * .05f / el, .5f); hostCamPos = p; hostCamRot = q; hostPoseAt = Time.unscaledTime; }
            }
            // that phone hasn't lined up yet, or its owner scans again: its position means nothing here. After a new scan, what was learned about the old one is wrong
            if ((d.flags & 2) == 0) { if (remotes.TryGetValue(d.id, out var again)) again.scans = true; return; }
            if (d.id != 0 && !players.ContainsKey(d.id)) return;
            var rm = GetRemote(d.id); if (rm.scans) { rm.scans = false; rm.track.Clear(); rm.align.Reset(); rm.sight.Clear(); }
            if (!rm.track.Push(d.t, p, q, d.fy)) return; if (phase == Phase.Fight) Report.News((float)(NetClock.Now + HostOff - d.t));
            // their ARCore corrected its map from one picture to the next: they stay where they are. Only after a gap nobody knows, and it is learned again
            if (rm.jumps != rm.track.Jumps) { rm.jumps = rm.track.Jumps; var k = rm.track; if (k.JumpKnown && !rm.lost) { rm.align.Jumped(ToLocal(k.JumpFrom), ToLocal(k.JumpTo), Qi * k.JumpLooked, k.JumpTurn); if (phase == Phase.Fight) Report.MapJump(false, (k.JumpTo - k.JumpFrom).magnitude); } else { rm.align.Loosen(); rm.sight.Doubt(); } }
            bool lost = (d.flags & 16) != 0; if (lost && !rm.lost) rm.lostAt = Time.unscaledTime; rm.lost = lost; rm.gun = d.gun; rm.aiming = (d.flags & 1) != 0; rm.realFloor = (d.flags & 8) != 0;
        }

        // the person at one moment (host time), in this phone's space
        bool BodyAt(Remote rm, double t, out Body b, out Vector3 phone, out Quaternion q)
        {
            b = new Body(); phone = Vector3.zero; q = Quaternion.identity;
            if (!rm.track.Sample(t + rm.align.Lag, out var p, out var hq, out var fy)) return false;
            float fl = ToLocal(new Vector3(0, fy, 0)).y; phone = ToLocal(p); q = Qi * hq;
            // both phones found the real floor and it's the same floor: use ours, so heights can't creep apart
            if (rm.realFloor && g.floor.Ready && !g.floor.Fallback && Mathf.Abs(fl - g.floor.Y) < .4f) { phone.y += g.floor.Y - fl; fl = g.floor.Y; }
            b = rm.align.Apply(phone, q, fl);
            return true;
        }

        /* ---------- shots at people ---------- */
        public const float AimHelp = .07f;                    // aim assist: a shot this close to the body still counts
        public bool OnTarget { get; private set; }             // the crosshair is on someone you can hit
        // the player this shot hits, tested against the picture on the screen right now. seen: the camera sees this very person there
        public bool RayPlayers(Ray ray, float extra, out Remote who, out Zone zone, out float dist, out bool seen) => RayAt(ray, Shown, extra, out who, out zone, out dist, out seen);
        // after a shot that hit no rival: 1 a friend's body stopped it, 2 somebody who doesn't play. And where that was
        public int Stopped { get; private set; } public float StoppedAt { get; private set; } public string StoppedName { get; private set; } = "";
        // the camera sees some person right there (whoever it is): then no wall is in between
        public bool Someone(Ray ray) { var pic = eyes.Wanted ? eyes.Near(Shown - HostOff, .25) : null; if (pic == null) return false; var l = Quaternion.Inverse(pic.rot) * ray.direction; if (l.z < .2f) return false; float u = l.x / l.z, v = l.y / l.z; for (int i = 0; i < pic.n; i++) { var b = pic.box[i]; if (u > b.u0 && u < b.u1 && v > b.v0 && v < b.v1) return true; } return false; }
        // the camera is on and looks for people: then it has the last word on where they are
        bool Watching => eyes.Wanted && !eyes.Broken && (phase == Phase.Fight || phase == Phase.Countdown);
        // the finder has never recognised a person on this phone, though this one should be right there: it can't be the judge
        bool NoJudge(Remote rm, double t) => eyes.Confirmed < 5 && rm.sight.Gone(t, 30, 5);
        // too dark for the camera to see anybody: then their phones have to be believed (and a hint asks for more light)
        public bool Dark { get; private set; } float darkT; bool circleOnly;
        readonly Aim.Man[] men = new Aim.Man[16]; readonly Remote[] manOf = new Remote[16];
        bool RayAt(Ray ray, double t, float extra, out Remote who, out Zone zone, out float dist, out bool seen)
        {
            who = null; zone = Zone.Body; dist = float.MaxValue; seen = false; circleOnly = false; int n = 0; float stranger = 0, su = 0, sv = 0, sd = 0; Remote owner = null; bool inside = false, close = false; var line = Vector3.forward;
            // the outline the camera has from a moment ago: whose is it, and is the crosshair in it?
            var pic = eyes.Wanted ? eyes.Near(t - HostOff, .22) : null; if (pic != null && pic.shape.box < 0) pic = null;
            if (pic != null)
            {
                var b = pic.box[pic.shape.box]; Remote rm = null; Body now = default, then = default; int id = b.player >= 0 ? b.player : b.stranger > 2.5f ? -1 : b.guess; if (id < 0 && b.lone) foreach (var x in remotes.Keys) id = x;
                if (id >= 0 && remotes.TryGetValue((byte)id, out rm) && rm.Ahead(t) < 1.2f && BodyAt(rm, t, out now, out _, out _) && BodyAt(rm, pic.t + HostOff, out then, out _, out _)) sd = Vector3.Dot(now.head - ray.origin, ray.direction); else { rm = null; sd = b.range > .5f ? b.range : 2.5f; }
                // the line carried back to where that person was in the picture
                var at = ray.origin + ray.direction * sd + (rm != null ? then.head - now.head : Vector3.zero) - pic.pos; var l = Quaternion.Inverse(pic.rot) * at; line = at.normalized;
                if (sd > .3f && l.z > .15f) { su = l.x / l.z; sv = l.y / l.z; inside = pic.shape.At(su, sv, extra * .5f / sd) > .45f; if (b.player >= 0 || b.lone) owner = rm; else if (inside && b.stranger > 2.5f) stranger = sd; else if (inside && rm != null) { now.Hit(ray.origin, ray.direction, 9, out _, out _, out float off); if (off < .4f) owner = rm; else inside = false; } close = !inside && owner != null && pic.shape.At(su, sv, .06f / sd) > .45f; }
            }
            foreach (var rm in remotes.Values)
            {
                if (n >= men.Length || rm.Ahead(t) > 1.2f || !BodyAt(rm, t, out var b, out _, out _)) continue;
                // the camera has not seen him for a while: what his phone says is no hit by itself (it was until 0.9.37, and shots at the circle on the floor took his energy)
                if (rm != owner && Watching) { if (rm.sight.Sure(t)) b.head += rm.sight.Shift(t); else if (!Dark && !NoJudge(rm, t)) { if (CanHit(rm) && b.Hit(ray.origin, ray.direction, extra, out _, out _, out _)) circleOnly = true; continue; } }
                b.Hit(ray.origin, ray.direction, 9, out var z, out float d, out float miss); if (d < .15f || miss > 1.5f) { if (rm != owner || !inside) continue; }
                // no fresh news for a moment: allow a little for what they may have done since. A phone that has lost the room says nothing about where its owner is
                miss -= Mathf.Min(.06f, rm.Ahead(t) * rm.track.Vel.magnitude * .35f); if (rm.lost && Time.unscaledTime - rm.lostAt > 1 && rm != owner) miss += .3f;
                var m = new Aim.Man { foe = CanHit(rm), miss = miss, dist = d, zone = z, seen = rm == owner && inside, outside = rm == owner && !inside, sure = rm == owner ? pic.box[pic.shape.box].sure : 0, was = 1 };
                // the camera has this person's outline, and the crosshair is not in it: a hand's width beside it is a near miss, more is nothing,
                // wherever the network has them (until 0.9.36 its word was enough, and shots counted that went past)
                if (rm == owner && !inside) { if (close) { m.outside = false; m.miss = .03f; } else if (pic.shape.sure > .75f) m.miss = 9; }
                if (owner != null && inside && rm != owner && miss <= 0 && BodyAt(rm, pic.t + HostOff, out var past, out _, out _)) { past.Hit(pic.pos, line, 9, out _, out _, out float was); m.was = was; }
                manOf[n] = rm; men[n++] = m;
            }
            int k = Aim.Who(men, n, extra, stranger); Stopped = k == -2 ? 1 : k == -3 ? 2 : 0; if (Stopped > 0) { StoppedAt = stranger > 0 ? stranger : sd; if (Stopped == 1) { float near = 99; for (int i = 0; i < n; i++) if (!men[i].foe && (men[i].seen || men[i].miss <= 0) && men[i].dist < near) { near = men[i].dist; StoppedAt = near; Player sp; StoppedName = players.TryGetValue(manOf[i].id, out sp) && !sp.alive ? "ALREADY OUT" : "FRIEND"; } } else StoppedName = "NOT IN THE GAME"; } if (k < 0) return false; who = manOf[k]; seen = men[k].seen; zone = seen ? pic.shape.ZoneAt(su, sv) : men[k].zone; dist = seen ? sd : men[k].dist; return true;
        }

        // the opponent whose outline the camera has right now, for the line of light around them
        public bool Outline(out Seen pic, out Vector3 shift, out float dist, out byte id, out bool hot)
        {
            shift = Vector3.zero; dist = 0; id = 0; hot = false; pic = eyes ? eyes.Near(Shown - HostOff, .3) : null; if (phase != Phase.Fight || pic == null || pic.shape.box < 0 || pic.box[pic.shape.box].player < 0) return false; if (!remotes.TryGetValue((byte)pic.box[pic.shape.box].player, out var rm) || !CanHit(rm) && !Friend(rm) || !BodyAt(rm, pic.t + HostOff, out var then, out _, out _) || !BodyAt(rm, Shown, out var now, out _, out _)) return false;
            shift = now.head - then.head; dist = Mathf.Max(.5f, Vector3.Dot(then.head - pic.pos, pic.rot * Vector3.forward)); id = rm.id; hot = OnTarget; return true;
        }
        public bool Rival(Remote rm) { Player t, me = Me; return mode != 2 && !(mode == 1 && me != null && players.TryGetValue(rm.id, out t) && t.team == me.team); }
        bool Friend(Remote rm) { Player t, me = Me; return mode == 1 && me != null && players.TryGetValue(rm.id, out t) && t.alive && t.team == me.team; }
        // a shot that hit nobody is tested once more when the exact pose for that moment has arrived (a few hundredths of a
        // second later), and against the person the camera saw in that picture
        class Late { public Ray ray; public double t; public float dmg, extra, until; public bool posed, circle; public Judged judged; }
        readonly List<Late> late = new List<Late>();
        public void Missed(Ray ray, float dmg)
        {
            if (phase != Phase.Fight || mode == 2 || late.Count > 40) return;
            late.Add(new Late { ray = ray, t = Shown, dmg = dmg, extra = Settings.AimAssist ? AimHelp : .02f, until = Time.unscaledTime + .5f, judged = Shot(ray, false) });
        }
        // for the test report: every shot at a rival is looked at once more, with the picture the camera took at that moment. Was the
        // crosshair on him, and did it count?
        class Judged { public Ray ray; public double t; public float at; public bool hit; } readonly List<Judged> judged = new List<Judged>(); float firedAt = -9;
        public void Counted(Ray ray) => Shot(ray, true);
        Judged Shot(Ray ray, bool hit) { firedAt = Time.unscaledTime; var s = new Judged { ray = ray, t = Shown, at = Time.unscaledTime, hit = hit }; if (judged.Count < 150) judged.Add(s); return s; }
        void Judge()
        {
            while (judged.Count > 0 && (Time.unscaledTime - judged[0].at > .7f || phase != Phase.Fight))
            {
                var s = judged[0]; judged.RemoveAt(0); int kind = 3; var pic = eyes.Wanted ? eyes.Near(s.t - HostOff, .08) : null;
                if (pic != null && pic.shape.box >= 0 && pic.box[pic.shape.box].player >= 0 && remotes.TryGetValue((byte)pic.box[pic.shape.box].player, out var rm) && BodyAt(rm, s.t, out var now, out _, out _) && BodyAt(rm, pic.t + HostOff, out var then, out _, out _))
                {
                    float d = Vector3.Dot(now.head - s.ray.origin, s.ray.direction); var l = Quaternion.Inverse(pic.rot) * (s.ray.origin + s.ray.direction * d + then.head - now.head - pic.pos);
                    if (d > .3f && l.z > .15f) { float u = l.x / l.z, v = l.y / l.z; kind = pic.shape.At(u, v) > .45f ? 0 : pic.shape.At(u, v, .12f / d) > .45f ? 1 : 2; }
                }
                Report.Judge(kind, s.hit);
            }
        }
        void LateShots()
        {
            for (int i = late.Count - 1; i >= 0; i--)
            {
                var s = late[i]; bool over = Time.unscaledTime > s.until, sawIt = false; Remote who = null; var zone = Zone.Body; float dist = 0;
                if (!s.posed)
                {
                    bool known = true;
                    foreach (var rm in remotes.Values) if (CanHit(rm) && rm.track.Newest < s.t + rm.align.Lag && rm.Ahead(s.t) < 1) known = false;
                    if (known || over) { s.posed = true; if (!RayAt(s.ray, s.t, s.extra, out who, out zone, out dist, out sawIt)) who = null; s.circle = who == null && circleOnly; }
                }
                if (who == null && s.posed)
                {
                    if (eyes.Wanted && !eyes.Broken && eyes.Newest + HostOff < s.t - .005 && !over) continue;      // that picture is still being looked at
                    late.RemoveAt(i);
                    if (!RaySeen(s, out who, out zone, out dist)) { if (s.circle) Report.CircleOnly(); continue; } sawIt = true;
                }
                else if (who == null) continue;
                else late.RemoveAt(i);
                if (!sawIt && g.floor && g.floor.Blocked(s.ray, dist, out _)) continue;
                Report.Player(true); s.judged.hit = true; g.Weapon.PlayerHit(who, zone, s.dmg, s.ray.origin + s.ray.direction * dist);
            }
        }
        // is the shot inside the outline of a player the camera saw at that moment?
        bool RaySeen(Late s, out Remote who, out Zone zone, out float dist)
        {
            who = null; zone = Zone.Body; dist = 0;
            if (!eyes.Wanted) return false;
            var pic = eyes.Near(s.t - HostOff, .075); if (pic == null) return false;
            var l = Quaternion.Inverse(pic.rot) * s.ray.direction; if (l.z < .2f) return false;
            float u = l.x / l.z, v = l.y / l.z; int under = 0; for (int k = 0; k < pic.n; k++) { var b = pic.box[k]; if (u > b.u0 && u < b.u1 && v > b.v0 && v < b.v1) under++; } if (under > 1 && pic.shape.box < 0) return false;      // two people overlap there: nobody can say who it was
            for (int k = 0; k < pic.n; k++)
            {
                var b = pic.box[k]; if (b.player < 0 || under > 1 && pic.shape.box != k) continue;
                float w = b.u1 - b.u0, h = b.v1 - b.v0;
                if (u < b.u0 + w * .12f || u > b.u1 - w * .12f || v < b.v0 || v > b.v1 - h * .02f) continue;
                if (!remotes.TryGetValue((byte)b.player, out who) || !CanHit(who) || !BodyAt(who, s.t, out var body, out _, out _)) { who = null; continue; }
                dist = Vector3.Dot(body.head - s.ray.origin, s.ray.direction); if (dist < .3f) { who = null; continue; }
                float down = (b.v1 - v) / h;
                zone = !b.cutTop && down < .13f && Mathf.Abs(u - (b.u0 + b.u1) * .5f) < w * .3f ? Zone.Weak : !b.cutTop && !b.cutBottom && down > .56f ? Zone.Legs : Zone.Body;
                if (pic.shape.box == k) { if (pic.shape.At(u, v, .02f / dist) < .45f) { who = null; continue; } zone = pic.shape.ZoneAt(u, v); }
                return true;
            }
            return false;
        }

        // where the camera should look for people in the picture of moment t: at the player nearest to the crosshair
        bool Expect(double t, out Vector3 at)
        {
            at = Vector3.zero; if (!Active || !Aligned || phase != Phase.Fight && phase != Phase.Countdown) return false; t += HostOff; var ray = g.Weapon.CenterRay; float best = .8f;
            foreach (var rm in remotes.Values) { if (rm.lost && Time.unscaledTime - rm.lostAt > 1.5f || rm.Ahead(t) > .5f || !BodyAt(rm, t, out var b, out _, out _)) continue; b.head += rm.sight.Shift(t); var m = new Vector3(b.head.x, Mathf.Lerp(b.floorY, b.head.y, .58f), b.head.z); float c = Vector3.Dot((m - ray.origin).normalized, ray.direction); if (c > best) { best = c; at = m; } }
            return best > .8f;
        }

        // the camera saw people: work out which player each one is (Match.cs), and pull that player's hit area onto the body
        readonly Matcher matcher = new Matcher(); readonly Look[] looks = new Look[8]; readonly List<Cand> cands = new List<Cand>();
        void OnSeen(Seen s)
        {
            if (!Active || !Aligned) return;
            double t = s.t + HostOff; cands.Clear();
            foreach (var rm in remotes.Values)
            {
                if (rm.Ahead(t) > .6f || !BodyAt(rm, t, out var b, out var phone, out var q)) continue; var d = b.head - s.pos; d.y = 0; if (d.sqrMagnitude < .1f) continue; var mv = Qi * rm.VelAt(t); rm.align.Gap(phone, q, mv, s.pos, d.normalized, out float sg); if (rm.lost) sg += Mathf.Min(1.5f, .2f + .8f * (Time.unscaledTime - rm.lostAt)); cands.Add(new Cand { id = rm.id, head = b.head, vel = mv, sigma = sg });
            }
            int n = Mathf.Min(s.n, looks.Length); for (int k = 0; k < n; k++) { var b = s.box[k]; float r = Far(s, k, out float rough); s.box[k].range = r; looks[k] = new Look { dir = (s.rot * new Vector3(s.Middle(k), (b.v0 + b.v1) * .5f, 1)).normalized, half = (b.u1 - b.u0) * .5f, range = r, rough = rough, dressed = b.dressed, top = b.top, low = b.low }; }
            matcher.See(t, s.pos, looks, n, cands);
            for (int k = 0; k < n; k++)
            {
                s.box[k].guess = matcher.guess[k]; s.box[k].sure = matcher.sure[k]; s.box[k].stranger = remotes.Count == 1 && Only(s) == k ? 0 : matcher.stranger[k]; int id = matcher.owner[k]; if (id < 0 || !remotes.TryGetValue((byte)id, out var best) || !BodyAt(best, t, out var body, out var phone, out var q)) continue;
                s.box[k].player = id; if (matcher.sure[k] < 1.6f || best.lost) continue; var b = s.box[k]; bool fits = best.align.See(t, phone, q, Qi * best.VelAt(t), s.pos, looks[k].dir); if (phase == Phase.Fight) Report.Gap(Mathf.Abs(best.align.LastGap)); if (fits && looks[k].range > 0) best.align.SeeFar(phone, q, Qi * best.VelAt(t), s.pos, looks[k].dir, looks[k].range, looks[k].rough); Saw(best, t, s.pos, looks[k].dir, looks[k].range); if (!fits) continue;
                // top of the head, when the phone isn't tilted sideways much
                if (!b.cutTop && !b.cutBottom && Mathf.Abs((s.rot * Vector3.right).y) < .2f)
                {
                    var top = s.rot * new Vector3((b.u0 + b.u1) * .5f, b.v1, 1); float flat = Mathf.Sqrt(top.x * top.x + top.z * top.z);
                    var to = body.head - s.pos; to.y = 0;
                    if (flat > .3f) best.align.SeeTop(s.pos.y + top.y / flat * to.magnitude, body.head.y);
                }
            }
            Lone(s, t);
            // somebody who should have been in this picture, and was not in it (only if the finder looked at all of it)
            if (s.whole) foreach (var rm in remotes.Values) if (CanHit(rm) && rm.sight.SeenAt < t && rm.Ahead(t) < .6f && BodyAt(rm, t, out var b, out _, out _)) { var l = Quaternion.Inverse(s.rot) * (new Vector3(b.head.x, Mathf.Lerp(b.floorY, b.head.y, .6f), b.head.z) - s.pos); if (l.z > .5f && l.x / l.z > s.left * .8f && l.x / l.z < s.right * .8f) rm.sight.Missing(t); }
        }
        // the camera has this player there: whatever is left between that and his phone's word is remembered until the next picture
        void Saw(Remote rm, double t, Vector3 eye, Vector3 dir, float range)
        {
            if (!BodyAt(rm, t, out var b, out _, out _)) return; var o = dir; o.y = 0; o = o.normalized; var n = new Vector3(o.z, 0, -o.x); var d = b.head - eye; float along = range > 0 ? Mathf.Clamp(range - Vector3.Dot(d, o), -.6f, .6f) * .5f : 0;
            rm.sight.Saw(t, n * -Vector3.Dot(d, n) + o * along);
        }
        // how far away somebody in the picture stands (along the floor): the feet on the floor, how tall they look, or the phone's depth
        float Far(Seen s, int k0, out float rough)
        {
            var b = s.box[k0]; float uc = s.Middle(k0); rough = .13f; if (!b.cutBottom && g.floor.Ready && !g.floor.Fallback && !RoomKeep.Lost) { var f = s.rot * new Vector3(uc, b.v0, 1); if (f.y < -.08f) { float k = (g.floor.Y - s.pos.y) / f.y; if (k > .5f && k < 9) return k * Mathf.Sqrt(f.x * f.x + f.z * f.z); } }
            if (!b.cutBottom && !b.cutTop) { rough = .16f; return Mathf.Clamp(1.66f / Mathf.Max(.1f, b.v1 - b.v0), .6f, 9); }
            var dir = s.rot * new Vector3(uc, (b.v0 + b.v1) * .5f, 1).normalized; float dp = g.floor.DepthAt(s.pos, dir); rough = .22f; return dp > .5f && dp < 6 ? dp * Mathf.Sqrt(dir.x * dir.x + dir.z * dir.z) : 0;
        }
        // two players, and exactly one person in the picture: that is your opponent, whatever the maps say. If the phones have
        // drifted apart further than the filter believes, it starts again from what the camera sees
        // the one person in this picture: alone in it, or the only one the second model has confirmed (the finder likes to take coats and curtains for people)
        static int Only(Seen s) { if (s.n == 1) return 0; int k = s.shape.box; if (k < 0 || s.shape.sure < .7f) return -1; for (int i = 0; i < s.n; i++) if (i != k && s.box[i].score > .62f) return -1; return k; }
        int loneMiss; double loneAt;
        void Lone(Seen s, double t)
        {
            if (remotes.Count != 1) return; int k = Only(s); if (k < 0 || s.box[k].score < .5f) return; Remote rm = null; foreach (var x in remotes.Values) rm = x; if (s.box[k].player >= 0) { loneMiss = 0; return; } if (!CanHit(rm) || rm.Ahead(t) > .5f || !BodyAt(rm, t, out var body, out var phone, out var q)) return; var b = s.box[k]; if (b.v1 - b.v0 < .08f) return;
            var dir = (s.rot * new Vector3(s.Middle(k), (b.v0 + b.v1) * .5f, 1)).normalized; var to = body.head - s.pos; to.y = 0; var flat = new Vector3(dir.x, 0, dir.z).normalized; float near = Vector3.Dot(to.normalized, flat); if (to.magnitude < .5f || near < .2f) return;
            // about as tall as your opponent would be there, and the further beside the expected place, the longer it has to stay so: it may be a guest
            if (!b.cutTop && !b.cutBottom) { float tall = (b.v1 - b.v0) * to.magnitude, real = body.head.y - body.floorY + .13f; if (tall < real * .5f || tall > real * 1.8f) return; } s.box[k].lone = near > .9f; if (loneMiss == 0) loneAt = s.t;
            if (++loneMiss < 4 || s.t - loneAt < (near > .9f ? .25 : 1)) return; Name(s, k, rm.id); eyes.Before(s.t, .6, o => { int j = Only(o); if (j >= 0 && o.box[j].player < 0) Name(o, j, rm.id); });
            if (loneMiss % 5 == 0 || loneMiss == 4) { var v = Qi * rm.VelAt(t); rm.align.Widen(); rm.align.See(t, phone, q, v, s.pos, dir); if (b.range > 0) rm.align.SeeFar(phone, q, v, s.pos, dir, b.range, .15f); } Saw(rm, t, s.pos, dir, b.range);
        }
        static void Name(Seen s, int k, byte id) { s.box[k].player = id; s.box[k].sure = 1; s.box[k].stranger = 0; }
        // called by the weapon for each shot (once, with the first pellet's end point)
        // at: the robot that was hit (co-op). Friends then see the shot land on that very robot, wherever it stands on their screen
        public void LocalShot(Vector3 from, Vector3 to, int gun, Enemy at = null)
        {
            if (!Active || phase != Phase.Fight) return;
            var a = ToHost(from); var b = ToHost(to);
            var m = Wire.Make(Msg.Shot, w => { w.Write(myId); w.Write(a.x); w.Write(a.y); w.Write(a.z); w.Write(b.x); w.Write(b.y); w.Write(b.z); w.Write((byte)gun); ushort rid = at != null ? at.netId : (ushort)0; w.Write(rid); if (rid != 0) { var o = Q * (to - at.Middle); w.Write(o.x); w.Write(o.y); w.Write(o.z); } });
            if (role == Role.Host) host.SendAll(m); else client.Send(m);
        }
        void ShowShot(byte id, BinaryReader r)
        {
            var a = ToLocal(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            var b = ToLocal(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            byte gun = r.ReadByte(); ushort rid = r.BaseStream.Position + 2 <= r.BaseStream.Length ? r.ReadUInt16() : (ushort)0;
            if (id == myId) return; if (rid != 0) { var o = Qi * new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); var e = g.Coop.ById(rid); if (e != null) { b = e.Middle + o; if (role != Role.Host) g.Coop.Struck(e, id); Fx.I.Sparks(b, (a - b).normalized, 5, ColorOf(id), 2.6f, .035f); } }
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
            if (phase != Phase.Fight || !MeAlive || rm == null || mode == 2) return false;      // co-op: shots pass through friends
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
            phase = Phase.Over; Winner = winner; Report.Others(Learned);
            if (mode == 2) g.Coop.Stop();
            bool won = winner.StartsWith("SQUAD WINS") || winner.StartsWith(NameOf(myId) + " ") || (mode == 1 && Me != null && winner.StartsWith(Me.team == 0 ? "BLUE" : "RED"));
            IWon = won;
            Sfx.I.Play(won ? "victory" : "defeat", 1);
            g.MpOver();
        }
#if UNITY_EDITOR
        // for the build's own check: friends who are not really there, and an end
        // the scan screens without a second phone: a friend who looks for the crest, holds it, is in
        bool checking; public void CheckScan(Pose? p, float k, bool done) { if (!checking || done && !Aligned) AlignedAt = Time.unscaledTime; checking = true; role = Role.Client; phase = Phase.Lobby; Aligned = done; AlignProgress = k; if (p is Pose q) { MarkPose = q; MarkAt = Time.unscaledTime; } else MarkAt = -9; }
        public void CheckScanEnd() { checking = false; role = Role.Host; Aligned = true; Status = ""; }
        public void CheckScanner(float k) { foreach (var p in players.Values) if (p.id > 100) { p.aligned = k < 0 || p.id != 101; p.scan = p.id == 101 ? Mathf.Max(0, k) : 0; } }
        public void CheckFriends(int n, FacePic face) { string[] nm = { "ARUN", "PRIYA", "SURIYA", "KARTHIK" }, gun = { "smg", "spectre", "sniper", "lmg" }; for (int i = 1; i <= n; i++) { players[(byte)(100 + i)] = new Player { id = (byte)(100 + i), name = nm[i - 1], team = (byte)(i % 2), hp = 100, alive = true, aligned = true, fighter = FighterData.Ids[i], gun = gun[i - 1], level = (byte)(3 * i), kills = (short)(9 - 2 * i), deaths = (short)i }; if (i == 1 && face != null) Faces[101] = face; } }
        public void CheckEnd(string winner) => OnEnd(winner);
        public void CheckAim(int netId) { foreach (var p in players.Values) if (p.id > 100) p.aim = netId; }
        public void CheckAlone() { for (int i = 101; i < 110; i++) players.Remove((byte)i); }
#endif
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
            if (im.trackingState != TrackingState.Tracking) return; var at = im.transform.position; MarkPose = new Pose(at, im.transform.rotation); MarkAt = Time.unscaledTime;
            if (Time.unscaledTime - hostPoseAt > .4f) { Status = "Waiting for the host's phone"; return; }
            // host's phone moving (more than ~1.5 degrees or 1.5 cm between updates): its pose and the picture disagree
            if (hostMove > 1.5f) { Status = "Host: hold your phone still"; return; }
            // from far away or from the side the crest is too small to measure well
            var eye = g.cam.transform.position; if (Vector3.Distance(eye, at) > .85f) { Status = "Come closer to the host's phone"; return; } if (Vector3.Angle(im.transform.up, eye - at) > 62) { Status = "Look at it from the front"; return; }
            Vector3 hostP = hostCamPos; Quaternion hostR = hostCamRot; Remote hr;
            if (remotes.TryGetValue(0, out hr) && client.Clock.Ready && hr.track.Ahead(Shown) < .2f && hr.track.Sample(Shown, out var hp, out var hq, out _)) { hostP = hp; hostR = hq; }
            // the image's normal points out of the host's screen, i.e. opposite to where the host's camera looks
            var nc = im.transform.up; nc.y = 0;
            var nh = -(hostR * Vector3.forward); nh.y = 0;
            if (nc.sqrMagnitude < .05f || nh.sqrMagnitude < .05f)
            {
                // screen held flat: use the image's top edge instead
                nc = im.transform.forward; nc.y = 0; nh = hostR * Vector3.up; nh.y = 0;
                if (nc.sqrMagnitude < .05f || nh.sqrMagnitude < .05f) return;
            }
            // the host's phone says where its camera is. The crest is a hand's width beside it, on the other side of the phone
            line.Add(hostP + hostR * crestOff, at, Vector3.SignedAngle(nc.normalized, nh.normalized, Vector3.up)); AlignProgress = line.Progress; Status = "";
            if (line.Full)
            {
                line.Solve(out Q, out T); Qi = Quaternion.Inverse(Q); Aligned = true; AlignedAt = Time.unscaledTime; AlignProgress = 1;
                foreach (var o in remotes.Values) { o.align.Reset(); o.sight.Clear(); }
                images.enabled = false;
                client.Send(Wire.Make(Msg.Aligned, w => w.Write(true)));
                Sfx.I.Play("lockon", 1); TT.Vibrate(40);
            }
        }
        public void Realign()
        {
            if (role != Role.Client) return;
            Aligned = false; AlignProgress = 0; line.Clear(); MarkAt = -9; scanSent = -1;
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
            double now = Shown; float dt = Time.unscaledDeltaTime;
            foreach (var rm in remotes.Values)
            {
                Player pl; players.TryGetValue(rm.id, out pl);
                bool alive = pl == null || pl.alive;
                rm.valid = BodyAt(rm, now, out var b, out _, out _); if (rm.valid && Watching) b.head += rm.sight.Shift(now);
                // while the camera looks for people, the circle is drawn only where it has just seen them: right at their feet, or not at all
                bool there = rm.valid && phase != Phase.Browse && (!Watching || rm.sight.Draw(now) || NoJudge(rm, now)); if (there && rm.ringA <= 0) rm.shown = false; rm.ringA = Mathf.MoveTowards(rm.ringA, there ? 1 : 0, dt * (there ? 9 : 2.5f));
                bool show = rm.valid && rm.ringA > 0; if (rm.root.activeSelf != show) rm.root.SetActive(show);
                if (!rm.valid) { rm.shown = false; continue; }
                // hits use the exact place; what you see glides there (moves on at their speed, then closes the rest)
                if (!rm.shown || (b.head - rm.HeadPos).sqrMagnitude > 1) { rm.HeadPos = b.head; rm.shown = true; }
                else { rm.HeadPos += Qi * rm.track.Vel * dt; rm.HeadPos = Vector3.Lerp(rm.HeadPos, b.head, 1 - Mathf.Exp(-dt * 16)); }
                var head = rm.HeadPos; float fy = b.floorY;
                rm.root.transform.position = new Vector3(head.x, fy, head.z);
                rm.ring.position = new Vector3(head.x, fy + .01f, head.z);
                rm.flash = Mathf.Max(0, rm.flash - Time.unscaledDeltaTime * 5);
                float pulse = 1 + .08f * Mathf.Sin(Time.unscaledTime * 4 + rm.id);
                rm.ring.localScale = Vector3.one * (alive ? .95f * pulse + rm.flash * .4f : .7f);
                var c0 = alive ? ColorOf(rm.id) : new Color(.5f, .5f, .5f); c0.a = (alive ? .75f + rm.flash * .25f : .3f) * rm.ringA;
                mpb.SetColor(TintId, c0 * .5f); mpb.SetColor(ColorId, c0); rm.ringR.SetPropertyBlock(mpb);
            }
        }
    }
}
