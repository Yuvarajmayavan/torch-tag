// SQUAD VS ROBOTS (multiplayer co-op, "Core Defense"): everyone in the room fights together against robot waves.
// A glowing Power Core stands on the floor in front of the host. Robots attack the nearest player or the core;
// suicide drones dive at it. Survive 10 waves (Titans on 5 and 10) to win; if the core is destroyed, the squad loses.
// Downed players come back after 6 s. Each phone also gets its own flying energy drinks.
// The host runs every robot and sends their places 20 times a second; the other phones show puppets that follow,
// send their hits to the host, and the host decides damage, kills and score.
using System.Collections.Generic;
using System.IO;
using TorchTag.Net;
using UnityEngine;

namespace TorchTag
{
    public class Coop
    {
        public static int Waves = 10;                       // live content can change it; the host sends its number
        public const float CoreMax = 1200;
        public const byte CoreId = 253, RobotId = 254;

        readonly Game g;
        Mp mp => g.Mp;
        public bool On { get; private set; }
        public bool IsHost => mp.role == Mp.Role.Host;
        public int Wave { get; private set; }
        public int Score { get; private set; }
        public int RobotsLeft { get; private set; }
        public float CoreHp { get; private set; } = CoreMax;
        public bool CoreReady { get; private set; }

        Vector3 coreHost;                                   // core position, host space
        readonly Dictionary<ushort, Enemy> byId = new Dictionary<ushort, Enemy>();
        readonly Dictionary<ushort, float> seenAt = new Dictionary<ushort, float>();
        readonly Queue<RobotType> queue = new Queue<RobotType>();
        ushort nextId = 1;
        float spawnT, gap, snapT, coreFlash;
        bool ended, clearShown;

        // core visual
        GameObject core; Transform crystal, ring, halo; Material crystalMat, ringMat, haloMat;

        public Coop(Game game) { g = game; }

        /* ---------- start / stop ---------- */
        public void Begin(bool host)
        {
            Stop();
            On = true; ended = false; Wave = 0; Score = 0; CoreHp = CoreMax; RobotsLeft = 0; nextId = 1;
            if (host)
            {
                var cam = g.Cam.transform; var f = cam.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; f.Normalize();
                coreHost = new Vector3(cam.position.x, g.floor.Y, cam.position.z) + f * 1.6f;
                CoreReady = true;
                gap = 4;                                    // the countdown, then a short breath before wave 1
            }
            else CoreReady = false;
            MakeCore();
        }
        public void Stop()
        {
            if (!On) return;
            On = false;
            g.ClearRobots();
            byId.Clear(); seenAt.Clear(); queue.Clear();
            if (core) Object.Destroy(core); core = null;
        }

        /* ---------- every frame ---------- */
        float coreWas = CoreMax;
        public void Tick(float dt)
        {
            if (CoreHp < coreWas - 60) g.Hud.Call("core", 25); coreWas = CoreHp;
            if (!On) return;
            if (IsHost) TickHost(dt); else TickClient(dt);
            g.TickBoltsCoop(dt);
            if (mp.Fighting && mp.MeAlive) g.TickDrinks(dt);
            TickCore(dt);
        }

        struct Target { public byte id; public Vector3 pos; }
        readonly List<Target> targets = new List<Target>();
        void BuildTargets()
        {
            targets.Clear();
            var me = mp.Me;
            if (me == null || me.alive) targets.Add(new Target { id = mp.myId, pos = g.Cam.transform.position });
            foreach (var rm in mp.remotes.Values)
            {
                if (!rm.valid) continue;
                Player p; if (mp.players.TryGetValue(rm.id, out p) && !p.alive) continue;
                targets.Add(new Target { id = rm.id, pos = rm.HeadPos });
            }
            if (CoreHp > 0) targets.Add(new Target { id = CoreId, pos = coreHost + Vector3.up * .9f });
        }
        Vector3 NearestTarget(Vector3 from)
        {
            float best = float.MaxValue; Vector3 at = coreHost + Vector3.up * .9f;
            foreach (var t in targets)
            {
                float d = (t.pos - from).sqrMagnitude * (t.id == CoreId ? .7f : 1);   // robots like the core a little more
                if (d < best) { best = d; at = t.pos; }
            }
            return at;
        }

        void TickHost(float dt)
        {
            BuildTargets();
            if (mp.Fighting && !ended)
            {
                if (gap > 0)
                {
                    gap -= dt;
                    if (gap <= 0)
                    {
                        if (Wave >= Waves) { ended = true; mp.CoopEnd(true, Wave); return; }
                        NextWave();
                    }
                }
                else
                {
                    spawnT -= dt;
                    int players = Mathf.Max(1, mp.players.Count);
                    int maxAlive = 6 + Wave + 2 * (players - 1);
                    if (queue.Count > 0 && spawnT <= 0 && g.EnemyCount < maxAlive)
                    {
                        var e = g.CoopSpawn(queue.Dequeue(), coreHost);
                        if (e != null) { e.netId = nextId++; byId[e.netId] = e; }
                        spawnT = Mathf.Max(.4f, 1.4f - Wave * .06f) / Mathf.Sqrt(players);
                    }
                    if (queue.Count == 0 && g.EnemyCount == 0)
                    {
                        gap = Wave >= Waves ? 2.5f : 5;
                        CoreHp = Mathf.Min(CoreMax, CoreHp + CoreMax * .1f);
                        g.Hud.Banner("WAVE " + Wave + " CLEAR", Wave >= Waves ? "" : "CORE REPAIRED +10%", 2.6f);
                        Sfx.I.Play("waveclear", .9f); g.Hud.Call("clear", 0);
                    }
                }
            }
            // robots: each goes for the nearest player or the core
            for (int i = g.Enemies.Count - 1; i >= 0; i--)
            {
                var e = g.Enemies[i];
                e.Tick(dt, NearestTarget(e.Pos), g.floor.Y, g);
                if (!e.alive && !e.deadSent)
                {
                    e.deadSent = true;
                    Score += e.T.score;
                    mp.CreditKill(e.lastHitBy);
                    var id = e.netId; var killer = e.lastHitBy; var weak = e.lastWeak;
                    mp.SendAllMsg(Wire.Make(Msg.RobotDead, w => { w.Write(id); w.Write(killer); w.Write(weak); }));
                }
                if (e.gone || (!e.alive && e.T.kamikaze)) { byId.Remove(e.netId); e.Destroy(); g.Enemies.RemoveAt(i); }
            }
            RobotsLeft = queue.Count + g.EnemyCount;
            if (CoreHp <= 0 && !ended && mp.Fighting) { ended = true; mp.CoopEnd(false, Wave); }

            snapT -= dt;
            if (snapT <= 0) { snapT = .05f; mp.SendAllMsg(Snapshot()); }
        }

        void NextWave()
        {
            Wave++; g.CoopWave = Wave; clearShown = false;
            int players = Mathf.Max(1, mp.players.Count);
            var list = TT.WaveList(Wave, false);
            foreach (var t in list) queue.Enqueue(t);
            // more friends, more robots (+40% each), never more than one extra Titan
            int extra = Mathf.RoundToInt(list.Length * .4f * (players - 1));
            for (int i = 0; i < extra; i++) { var t = list[Random.Range(0, list.Length)]; if (!t.boss) queue.Enqueue(t); }
            spawnT = 1.4f;
            g.Hud.Banner("WAVE " + Wave + " / " + Waves, Wave % 5 == 0 ? "TITAN INBOUND · PROTECT THE CORE" : "PROTECT THE CORE", 2.4f);
            Sfx.I.Play("wave", .9f);
        }

        /* ---------- damage the host decides ---------- */
        // a robot bolt between two points: who did it touch? (players by their heads, the core by its crystal)
        public bool BoltHits(Vector3 p0, Vector3 p1, float r, float dmg)
        {
            if (!IsHost) return false;
            foreach (var t in targets)
            {
                var seg = p1 - p0; float k = Mathf.Clamp01(Vector3.Dot(t.pos - p0, seg) / Mathf.Max(1e-5f, seg.sqrMagnitude));
                float d = (p0 + seg * k - t.pos).magnitude;
                if (d < (t.id == CoreId ? r + .35f : r)) { Hurt(t.id, dmg); return true; }
            }
            return false;
        }
        // a suicide drone blew up here: everyone and the core close by gets hurt
        public void Blast(Vector3 at, float dmg)
        {
            if (!IsHost) return;
            foreach (var t in targets) { float d = (t.pos - at).magnitude; if (d < 2.2f) Hurt(t.id, dmg * Mathf.Clamp01(1.3f - d / 2.2f)); }
        }
        void Hurt(byte id, float dmg)
        {
            if (id == CoreId) { CoreHp = Mathf.Max(0, CoreHp - dmg * 1.5f); coreFlash = 1; Sfx.I.PlayAt("shield", coreHost, .6f, .7f); return; }
            mp.HostRobotDamage(id, dmg);
        }

        /* ---------- messages ---------- */
        byte[] Snapshot()
        {
            return Wire.Make(Msg.Robots, w =>
            {
                w.Write((byte)Wave); w.Write((byte)Waves); w.Write(CoreHp); w.Write(Score); w.Write((short)RobotsLeft); w.Write(gap > 0);
                w.Write(coreHost.x); w.Write(coreHost.y); w.Write(coreHost.z);
                int n = 0; foreach (var e in g.Enemies) if (e.alive) n++;
                w.Write((byte)Mathf.Min(n, 255));
                int k = 0;
                foreach (var e in g.Enemies)
                {
                    if (!e.alive || k >= 255) continue; k++;
                    var p = e.Pos;
                    w.Write(e.netId); w.Write((byte)TT.RobotIndex(e.T));
                    w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(e.root.transform.eulerAngles.y);
                    w.Write(e.shield != null); w.Write((byte)Mathf.CeilToInt(e.Health * 255));
                }
            });
        }
        public void SendBolt(Vector3 from, Vector3 at, float speed, bool big)
        {
            mp.SendAllMsg(Wire.Make(Msg.Bolt, w => { w.Write(from.x); w.Write(from.y); w.Write(from.z); w.Write(at.x); w.Write(at.y); w.Write(at.z); w.Write(speed); w.Write(big); }));
        }

        // two of you on the same robot: it takes a quarter more from both, for as long as you both keep hitting it
        public const float Focus = 1.25f;
        public void Struck(Enemy e, byte who) { e.struck[who] = Time.unscaledTime; e.barT = 3; }
        public int Hitters(Enemy e) { int n = 0; float now = Time.unscaledTime; foreach (var t in e.struck.Values) if (now - t < 1.6f) n++; return n; }
        public float Together(Enemy e, byte who = 255) { if (who == 255) who = mp.myId; float now = Time.unscaledTime; foreach (var kv in e.struck) if (kv.Key != who && now - kv.Value < 1.6f) return Focus; return 1; }
        public Enemy ById(ushort id) { Enemy e; return byId.TryGetValue(id, out e) ? e : null; }

        // host: a friend's shot hit a robot
        public void HostHit(byte from, BinaryReader r)
        {
            ushort id = r.ReadUInt16(); sbyte zone = r.ReadSByte(); float dmg = Mathf.Clamp(r.ReadSingle(), 0, 300);
            Enemy e; if (!byId.TryGetValue(id, out e) || !e.alive) return;
            e.lastHitBy = from; e.lastWeak = zone == (sbyte)Zone.Weak;
            dmg *= Together(e, from); Struck(e, from); e.Damage(dmg, (Zone)zone, e.Pos + Vector3.up * e.Top * .5f, g);
        }
        // this phone (not the host) hit a puppet: tell the host
        public void LocalHit(Enemy e, Zone zone, float dmg)
        {
            var id = e.netId; Struck(e, mp.myId);
            mp.SendToHost(Wire.Make(Msg.RobotHit, w => { w.Write(id); w.Write((sbyte)zone); w.Write(dmg); }));
        }

        // other phones: the host's picture of every robot
        public void ReadSnapshot(BinaryReader r)
        {
            if (!On) return;
            int wave = r.ReadByte(); Waves = Mathf.Max(1, (int)r.ReadByte()); CoreHp = r.ReadSingle(); Score = r.ReadInt32(); RobotsLeft = r.ReadInt16(); bool between = r.ReadBoolean();
            coreHost = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); CoreReady = true;
            if (wave != Wave)
            {
                if (wave > 0) { g.Hud.Banner("WAVE " + wave + " / " + Waves, wave % 5 == 0 ? "TITAN INBOUND · PROTECT THE CORE" : "PROTECT THE CORE", 2.4f); Sfx.I.Play("wave", .9f); }
                Wave = wave; g.CoopWave = wave; clearShown = false;
            }
            if (between && !clearShown && Wave > 0) { clearShown = true; g.Hud.Banner("WAVE " + Wave + " CLEAR", Wave >= Waves ? "" : "CORE REPAIRED +10%", 2.6f); Sfx.I.Play("waveclear", .9f); }
            int n = r.ReadByte(); float now = Time.unscaledTime;
            var qi = Quaternion.Inverse(mp.HostTurn);
            for (int i = 0; i < n; i++)
            {
                ushort id = r.ReadUInt16(); int ti = r.ReadByte();
                var p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); float yaw = r.ReadSingle(); bool sh = r.ReadBoolean(); float hp = r.ReadByte() / 255f;
                var lp = mp.ToLocal(p); float ly = (qi * Quaternion.Euler(0, yaw, 0)).eulerAngles.y;
                Enemy e;
                if (!byId.TryGetValue(id, out e))
                {
                    e = g.CoopPuppet(TT.RobotTypes[Mathf.Clamp(ti, 0, TT.RobotTypes.Length - 1)], lp, ly);
                    if (e == null) continue;
                    e.netId = id; byId[id] = e;
                }
                e.SetNet(lp, ly); e.SyncShield(sh, g); e.netHp = hp;
                seenAt[id] = now;
            }
        }
        public void ReadBolt(BinaryReader r)
        {
            if (!On) return;
            var a = mp.ToLocal(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            var b = mp.ToLocal(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            float speed = r.ReadSingle(); bool big = r.ReadBoolean();
            g.FireBolt(a, b, speed, 0, big);                 // drawn only: the host decides who it hits
            // the nearest puppet plays its attack
            Enemy best = null; float bd = 4;
            foreach (var e in byId.Values) { float d = (e.Pos - a).magnitude; if (e.alive && d < bd) { bd = d; best = e; } }
            if (best != null) best.NetAttack();
        }
        public void ReadDead(BinaryReader r)
        {
            ushort id = r.ReadUInt16(); byte killer = r.ReadByte(); bool weak = r.ReadBoolean();
            Enemy e; if (!byId.TryGetValue(id, out e)) return;
            if (killer == mp.myId && e.alive) g.OnKill(e, weak);
            e.NetDie(g);
        }

        void TickClient(float dt)
        {
            float now = Time.unscaledTime;
            var eye = g.Cam.transform.position;
            for (int i = g.Enemies.Count - 1; i >= 0; i--)
            {
                var e = g.Enemies[i];
                // a robot the host stopped mentioning (left the room, or a lost message): let it go
                float seen; if (e.alive && seenAt.TryGetValue(e.netId, out seen) && now - seen > 1.5f) e.NetDie(g);
                e.TickPuppet(dt, eye, g.floor.Y, g);
                if (e.gone || (!e.alive && e.T.kamikaze)) { byId.Remove(e.netId); seenAt.Remove(e.netId); e.Destroy(); g.Enemies.RemoveAt(i); }
            }
        }

        /* ---------- the Power Core ---------- */
        void MakeCore()
        {
            core = new GameObject("powerCore");
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(core.transform, false); c.transform.localPosition = new Vector3(0, .9f, 0); c.transform.localScale = new Vector3(.32f, .5f, .32f);
            crystalMat = new Material(g.matGun);
            crystalMat.SetFloat("_Skin", 3); crystalMat.SetFloat("_Paint", 1); crystalMat.SetColor("_C1", new Color(.3f, .9f, 1f)); crystalMat.SetColor("_C2", new Color(.05f, .1f, .14f));
            c.GetComponent<MeshRenderer>().sharedMaterial = crystalMat; crystal = c.transform;
            var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(core.transform, false); b.transform.localPosition = new Vector3(0, .25f, 0); b.transform.localScale = new Vector3(.42f, .25f, .42f);
            var bm = new Material(g.matGun); bm.SetFloat("_Skin", 4); bm.SetFloat("_Paint", 1); bm.SetColor("_C1", new Color(.34f, .36f, .4f)); bm.SetColor("_C2", new Color(.05f, .055f, .065f));
            b.GetComponent<MeshRenderer>().sharedMaterial = bm;
            var rq = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(rq.GetComponent<Collider>());
            rq.transform.SetParent(core.transform, false); rq.transform.localPosition = new Vector3(0, .01f, 0); rq.transform.localRotation = Quaternion.Euler(90, 0, 0); rq.transform.localScale = Vector3.one * 1.6f;
            ringMat = new Material(g.matAdd) { mainTexture = TT.Ring }; rq.GetComponent<MeshRenderer>().sharedMaterial = ringMat; ring = rq.transform;
            var hq = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(hq.GetComponent<Collider>());
            hq.transform.SetParent(core.transform, false); hq.transform.localPosition = new Vector3(0, .9f, 0); hq.transform.localScale = Vector3.one * 1.3f;
            haloMat = new Material(g.matAdd) { mainTexture = TT.Glow }; hq.GetComponent<MeshRenderer>().sharedMaterial = haloMat; halo = hq.transform;
            foreach (var mr in core.GetComponentsInChildren<MeshRenderer>()) { mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; }
            core.SetActive(false);
        }
        void TickCore(float dt)
        {
            if (!core) return;
            core.SetActive(CoreReady && CoreHp > 0);
            if (!core.activeSelf) return;
            core.transform.position = IsHost ? coreHost : mp.ToLocal(coreHost);
            float k = CoreHp / CoreMax, t = Time.time;
            coreFlash = Mathf.Max(0, coreFlash - dt * 3);
            var col = Color.Lerp(new Color(1f, .25f, .2f), new Color(.3f, .9f, 1f), k);
            crystalMat.SetColor("_C1", Color.Lerp(col, Color.white, coreFlash));
            crystal.localRotation = Quaternion.Euler(0, t * 40, 0);
            crystal.localPosition = new Vector3(0, .9f + Mathf.Sin(t * 1.6f) * .04f, 0);
            ringMat.color = new Color(col.r, col.g, col.b, .6f);
            ring.localScale = Vector3.one * (1.6f + .08f * Mathf.Sin(t * 3));
            haloMat.color = new Color(col.r, col.g, col.b, .35f + .2f * coreFlash + .08f * Mathf.Sin(t * 5));
            halo.rotation = Quaternion.LookRotation(halo.position - g.Cam.transform.position);
        }
    }
}
