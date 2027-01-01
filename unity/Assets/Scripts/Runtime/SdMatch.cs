// SEVEN DOORS, the rules of the match. Two teams of four on one street. A shot enemy drops a key. Five keys open the shining door. The
// first team with four of the seven doors wins; at three doors each one golden key decides. The other team's keys stay for the next door.
// Some doors start a special minute; a new player meets these rules one by one, one more in each match.
// Plain C# (no scene, no physics): the phone that leads the match runs it, and the computer check plays whole matches in seconds.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public enum SdRule { None, Dead, Shh, Ask }
    public enum SdPhase { Ready, Play, Over }
    public enum SdEv { Shot, Hurt, Kill, Drop, Take, In, Open, Shine, Rule, RuleEnd, Gold, Answer, Back, Lie, Rise, Dust, Tea, Over, Loud, Near, Toss, Boom }
    public struct SdEvent { public SdEv k; public int a, b, c; public float f; public Vector3 p, q; public string s; }

    public class SdMan
    {
        public int id, team; public string who, name, nick; public bool bot, me; public SdBrain brain;
        // where he is and what he does
        public Vector3 p, vel; public float vy, yaw, pitch; public bool air, crouch, sprint, ads, lying; public float slide, stand = 1; public int ground;
        public float hp, hurtT = 99, safe, back, shown, noise, boost; public bool alive = true;
        public int keys, kills, deaths, assists, carried, opened, best, row; public float landed; public bool gold; public float putT; public float lean, leanTo, toss = -1; public int bombs = SdMatch.BombsALife; public bool hold;      // leaning out (-1 left .. 1 right), the arm with the bomb
        public bool off; public bool remote, away; public int life; public bool Person => me || remote && !away;       // remote: a friend on another phone; away: he is lost for a moment, the computer plays for him
        public WeaponStats gun; public int ammo; public float cool, reload;
        public readonly float[] owed = new float[8];             // how much each enemy has hurt him in this life
        public bool Up => alive && !lying; public float Tall => lying ? .5f : Mathf.Lerp(SdWorld.Low, SdWorld.Tall, stand);
        public Vector3 Eye => p + new Vector3(0, lying ? .32f : Mathf.Lerp(1.05f, 1.62f, stand) - Mathf.Abs(lean) * .07f, 0) + (lean == 0 ? Vector3.zero : SdMatch.Right(yaw) * (lean * SdMatch.LeanFar));
        public Vector3 Chest => p + new Vector3(0, lying ? .22f : Mathf.Lerp(.82f, 1.25f, stand), 0);
        public Vector3 Look => SdMatch.Dir(yaw, pitch);
    }
    public class SdKey { public int id; public Vector3 p; public float t, born; public bool gold, fake; public int by = -1, own = -1; public float ownT; public bool Mine(int id) => own == id && ownT > 0; }

    public partial class SdMatch
    {
        public const float Hp = 130, BackIn = 5, OwnTime = 5, RuleTime = 60, KeyLife = 40; public const int DoorN = 7, Win = 4; public static int Locks = 5;
        public static float Run = 4.4f, Sprint = 6.2f, Crouch = 2.2f, Slow = 2.7f, Jump = 5.6f;
        public readonly SdWorld W; public readonly SdMan[] men = new SdMan[8]; public readonly List<SdKey> keys = new List<SdKey>(); public readonly List<SdEvent> ev = new List<SdEvent>(); public readonly System.Random R;
        public SdPhase phase = SdPhase.Ready; public float clock, wait = 3, over; public readonly int[] score = new int[2], locks = new int[2]; public readonly int[] order = new int[DoorN], won = { -1, -1, -1, -1, -1, -1, -1 }; public int at = -1; float shineIn;
        public SdRule rule; public float ruleT; readonly List<SdRule> bag = new List<SdRule>(); public readonly bool[] asked = new bool[2]; public string answer; public Vector3 answerAt; public float answerT; public int winner = -1, shots, hits; public float Limit = 660; int keyId;
        public SdDoor Door => at >= 0 && at < DoorN ? W.doors[order[at] - 1] : null; public bool Last => at == DoorN - 1 && !School; public int Need => Last || School ? 1 : Locks;
        public Vector3[] TeaAt => teaAt ?? (teaAt = new[] { W.Spot("tea0"), W.Spot("tea1"), W.Spot("tea2") }); Vector3[] teaAt; public readonly float[] tea = new float[3];
        public Action<SdMan, SdMan> Fell; public static int Us; public bool Mirror; public SdNet Net;       // the team of the person in front of this phone: always blue for him

        public static readonly string[] Who = { "kabir", "meera", "arjun", "vix", "ghost", "major", "seven", "ghost" }, Name = { "YUVA", "ANITHA", "ARJUN", "VEERA", "LEO", "MAJOR PANDI", "SEVEN", "SHADOW" };
        public static Vector3 Dir(float yaw, float pitch) { float a = yaw * Mathf.Deg2Rad, b = pitch * Mathf.Deg2Rad, c = Mathf.Cos(b); return new Vector3(Mathf.Sin(a) * c, -Mathf.Sin(b), Mathf.Cos(a) * c); }
        public float F() => (float)R.NextDouble(); public float F(float a, float b) => a + (b - a) * (float)R.NextDouble();
        public void Say(SdEv k, int a = -1, int b = -1, int c = 0, float f = 0, Vector3 p = default, Vector3 q = default, string s = null) => ev.Add(new SdEvent { k = k, a = a, b = b, c = c, f = f, p = p, q = q, s = s });

        // cast: eight fighter numbers, the first four are blue. me: which of the eight is played by a person here (-1: none)
        readonly bool flip;           // which team starts at which end changes from match to match
        public SdMatch(SdWorld w, int seed, int[] cast = null, int me = -1, float skill = .5f, float mates = .5f)
        {
            W = w; R = new System.Random(seed); flip = R.Next(2) == 1; if (W.Nodes == 0) W.Map(); var c = cast ?? new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
            for (int i = 0; i < 8; i++) { var m = men[i] = new SdMan { id = i, team = i < 4 ? 0 : 1, who = Who[c[i]], name = Name[c[i]], nick = Name[c[i]], bot = i != me, me = i == me, hp = Hp }; Put(m, i % 4); if (m.bot) m.brain = new SdBrain(this, m, Mathf.Clamp01((m.team == 0 ? mates : skill) + F(-.14f, .14f))); }
            Order();
        }
        // the order of the doors: middle, one near each side, middle, one near each side. Then the seventh
        void Order() { bool x = R.Next(2) == 0; order[0] = x ? 4 : 6; order[3] = x ? 6 : 4; bool y = R.Next(2) == 0; order[1] = y ? 3 : 5; order[2] = y ? 5 : 3; y = R.Next(2) == 0; order[4] = y ? 1 : 2; order[5] = y ? 2 : 1; order[6] = 7; }
        void Put(SdMan m, int k)
        {
            // the start place of his own side that is furthest from the enemies
            var best = W.starts[0]; float bd = -1; int n = 0; foreach (var s in W.starts) { if ((flip ? 1 - s.team : s.team) != m.team) continue; float d = 60; foreach (var o in men) if (o != null && o.team != m.team && o.alive) d = Mathf.Min(d, (o.p - s.p).magnitude); d = Mathf.Min(d, 22) + (n++ == k ? .5f : 0) + F() * .2f; if (d > bd) { bd = d; best = s; } }
            m.p = best.p + new Vector3(F(-.5f, .5f), 0, F(-1.2f, 1.2f)); m.p = W.Out(m.p, SdWorld.R, SdWorld.Tall, SdWorld.Step, out _); m.p.y = W.Floor(m.p, 1, .1f, out _); m.yaw = Open(m.p, best.yaw); m.pitch = 0; m.vel = Vector3.zero; m.vy = 0; m.air = false; m.stand = 1; m.crouch = m.lying = m.sprint = m.ads = false; m.slide = 0; m.lean = m.leanTo = 0; m.toss = -1; m.hold = false; m.bombs = BombsALife;
        }

        // where the view is widest, rather towards the enemy than away: nobody starts with his nose at a wall
        float Open(Vector3 p, float to)
        {
            var e = p + Vector3.up * 1.5f; float b = to, bk = -1e9f; for (int i = 0; i < 24; i++) { float y = to + i * 15, k = 9 * Mathf.Cos(i * 15 * Mathf.Deg2Rad); for (int j = -2; j <= 2; j++) { float d = 22; if (W.Ray(e, Dir(y + j * 9, 3), 22, out float t, out _, out _, 3)) d = t; k += Mathf.Min(d, 22) * (j == 0 ? .5f : .25f); if (d < 3) k -= 5; } if (k > bk) { bk = k; b = y; } } return Mathf.Repeat(b + 180, 360) - 180;
        }

        /* ---------- moving ---------- */
        // wish: where to (ground, length 0..1). The same for people and computer players
        public void Walk(SdMan m, Vector3 wish, bool jump, float dt)
        {
            if (m.lying) { wish = Vector3.zero; jump = false; }
            Lean(m, dt); Arm(m, dt); bool low = m.crouch || m.slide > 0; if (!low && m.stand < 1 && !W.Free(m.p, SdWorld.R * .9f, SdWorld.Tall)) low = true; m.stand = Mathf.MoveTowards(m.stand, low ? 0 : 1, dt * 6.5f);
            float top = m.ads ? Slow : m.crouch ? Crouch : m.sprint ? Sprint : Run; if (m.ads && m.crouch) top = 1.7f; if (m.leanTo != 0 && !m.crouch && !m.sprint) top = Mathf.Min(top, Slow); if (m.hold) top = Mathf.Min(top, 3.6f); if (m.gold) top *= .93f; if (m.boost > 0) top *= 1.05f; var want = wish * top;
            if (m.slide > 0) { m.slide -= dt; var f = m.vel; f.y = 0; float s = f.magnitude; if (s > .1f) want = f * (Mathf.Lerp(2.4f, 8.2f, Mathf.Clamp01(m.slide / .75f)) / s); if (m.air) m.slide = Mathf.Max(m.slide, .3f); }
            float acc = m.air ? 10 : want.sqrMagnitude > m.vel.sqrMagnitude ? 42 : 34; var dv = want - m.vel; dv.y = 0; m.vel += Vector3.ClampMagnitude(dv, acc * dt); m.vel.y = 0;
            if (jump && !m.air) { m.air = true; m.vy = Jump; if (m.slide > 0) m.slide = 0; m.crouch = false; }
            var was = m.p; W.Go(ref m.p, ref m.vy, ref m.air, m.vel * dt, m.Tall, dt, out float land, out m.ground); m.landed = land;
            // a wall takes the speed away
            if (dt > 0) { var real = (m.p - was) * (1 / dt); real.y = 0; if (real.sqrMagnitude < m.vel.sqrMagnitude * .8f) m.vel = Vector3.Lerp(m.vel, real, Mathf.Min(1, dt * 14)); }
        }

        /* ---------- shooting ---------- */
        static bool Ball(Vector3 o, Vector3 d, Vector3 c, float r, ref float t) { var q = o - c; float b = Vector3.Dot(q, d), k = q.sqrMagnitude - r * r, h = b * b - k; if (h < 0) return false; h = -b - Mathf.Sqrt(h); if (h < 0 || h >= t) return false; t = h; return true; }
        static bool Pill(Vector3 o, Vector3 d, Vector3 a, Vector3 b, float r, ref float t)
        {
            var ba = b - a; var oa = o - a; float baba = ba.sqrMagnitude, bard = Vector3.Dot(ba, d), baoa = Vector3.Dot(ba, oa), rdoa = Vector3.Dot(d, oa), oaoa = oa.sqrMagnitude, A = baba - bard * bard, B = baba * rdoa - baoa * bard, C = baba * oaoa - baoa * baoa - r * r * baba, h = B * B - A * C; bool any = false;
            if (h >= 0 && A > 1e-7f) { float q = (-B - Mathf.Sqrt(h)) / A, y = baoa + q * bard; if (y > 0 && y < baba) { if (q > 0 && q < t) { t = q; any = true; } return any; } }
            any |= Ball(o, d, a, r, ref t); any |= Ball(o, d, b, r, ref t); return any;
        }
        // does this line meet him, and where. more: gentle help for the thumb
        public bool Meets(SdMan m, Vector3 o, Vector3 d, float more, ref float t, out Zone z)
        {
            z = Zone.Body; if (!m.alive) return false; var mid = m.Chest; var to = mid - o; float along = Vector3.Dot(to, d); if (along < -1 || (to - d * along).sqrMagnitude > 3.2f) return false; bool hit = false;
            if (m.lying) { var f = Dir(m.yaw, 0); var a = m.p + new Vector3(0, .17f, 0) - f * .75f; var b = m.p + new Vector3(0, .17f, 0) + f * .45f; if (Pill(o, d, a, b, .19f + more, ref t)) hit = true; if (Ball(o, d, m.p + new Vector3(0, .16f, 0) + f * .78f, .14f + more, ref t)) { hit = true; z = Zone.Weak; } return hit; }
            float e = Mathf.Lerp(1.05f, 1.62f, m.stand); var fw = Dir(m.yaw, 0); var ls = m.lean == 0 ? Vector3.zero : Right(m.yaw) * m.lean; var foot = m.p + new Vector3(0, .14f, 0); var hip = m.p + new Vector3(0, e * .56f, 0) + ls * .09f; var neck = m.p + new Vector3(0, e * .85f - Mathf.Abs(m.lean) * .05f, 0) + fw * (m.stand < .5f ? .12f : .03f) + ls * .30f;
            if (Pill(o, d, foot, hip, .155f + more, ref t)) { hit = true; z = Zone.Legs; } if (Pill(o, d, hip, neck, .215f + more, ref t)) { hit = true; z = Zone.Body; } if (Ball(o, d, m.p + new Vector3(0, e + .03f - Mathf.Abs(m.lean) * .07f, 0) + ls * LeanFar + fw * (m.stand < .5f ? .18f : .06f), .135f + more * .6f, ref t)) { hit = true; z = Zone.Weak; } return hit;
        }
        public struct Trace { public Vector3 end, n; public int mat; public SdMan man; public Zone zone; public bool wall; }
        public Trace Line(SdMan from, Vector3 o, Vector3 d, float help, bool friends = false)
        {
            var r = new Trace(); float t = 90; r.n = -d; if (W.Ray(o, d, t, out float wt, out var wn, out int mat)) { t = wt; r.n = wn; r.mat = mat; r.wall = true; }
            foreach (var m in men) { if (m == from || !m.alive || (!friends && m.team == from.team)) continue; float q = t; if (Meets(m, o, d, 0, ref q, out var z)) { t = q; r.man = m; r.zone = z; r.wall = false; r.n = -d; } }
            if (r.man == null && help > 0) foreach (var m in men) { if (m == from || !m.alive || m.team == from.team) continue; float q = t; if (Meets(m, o, d, help, ref q, out var z)) { t = q; r.man = m; r.zone = z == Zone.Weak ? Zone.Body : z; r.wall = false; r.n = -d; } }
            r.end = o + d * t; return r;
        }
        public static float ZoneK(Zone z) => z == Zone.Weak ? 2.1f : z == Zone.Legs ? .75f : 1;
        // guns lose strength far away, short ones sooner
        public static float FarK(WeaponStats s, float d) { float a = s.cls == "shotgun" ? 6 : s.cls == "smg" || s.cls == "pistol" ? 13 : s.cls == "sniper" ? 60 : 24, b = a * 2.4f; return Mathf.Lerp(1, s.cls == "shotgun" ? .25f : .6f, Mathf.Clamp01((d - a) / (b - a))); }
        // one bullet that has met somebody. Returns true when he falls
        public bool Hurt(SdMan m, SdMan by, float dmg, Zone z, Vector3 at, string with = null)
        {
            if (!m.alive || m.safe > 0 || phase != SdPhase.Play) return false; if (Mirror) { if (by.me) Net.Hurt(m, dmg, z, at); return false; } dmg *= ZoneK(z); m.hp -= dmg; m.hurtT = 0; m.owed[by.id] += dmg; Say(SdEv.Hurt, m.id, by.id, (int)z, dmg, at, by.p); if (m.brain != null) m.brain.Felt(by); if (m.lying && m.hp > 0) Rise(m); if (m.hp > 0) return false;
            m.hp = 0; m.alive = false; m.back = School ? 1e9f : BackIn; m.deaths++; if (by != m) { by.kills++; by.best = Mathf.Max(by.best, ++by.row); } m.row = 0; foreach (var o in men) if (o != by && o.team == by.team && m.owed[o.id] > 25) o.assists++; Say(SdEv.Kill, m.id, by.id, (int)z, (at - by.Eye).magnitude, m.p, by.p, with ?? by.gun?.id); int n = 1 + m.keys; bool gold = m.gold; m.keys = 0; m.gold = false; m.lying = false; m.sprint = m.ads = false; if (Last) n = 0;          // at the seventh door only the golden key counts
            for (int i = 0; i < n && keys.Count < 24; i++) { Drop(m, i, n, false, false); if (by.Person && by != m) { var mk = keys[keys.Count - 1]; mk.own = by.id; mk.ownT = OwnTime; } } if (gold) Drop(m, 0, 1, true, false); Array.Clear(m.owed, 0, 8); if (Fell != null) Fell(m, by); return true;
        }
        // the key of somebody you brought down is yours for five seconds: your own team leaves it (the others do not)
        public bool Kept(SdKey k, SdMan m) => k.ownT > 0 && k.own >= 0 && k.own != m.id && men[k.own].team == m.team && men[k.own].alive;
        void Drop(SdMan m, int i, int n, bool gold, bool fake)
        {
            var p = m.p; if (n > 1 || fake) { float a = i * 6.283f / Mathf.Max(1, n) + m.yaw * Mathf.Deg2Rad; var q = p + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (fake ? .85f : .6f); if (W.Free(q, .2f, 1) && W.Sees(p + Vector3.up * .5f, q + Vector3.up * .5f)) p = q; } p.y = W.Floor(p + new Vector3(0, .1f, 0), .4f, .1f, out _);
            var k = new SdKey { id = ++keyId, p = p, t = gold || School ? 1e9f : KeyLife, born = clock, gold = gold, fake = fake, by = m.id }; keys.Add(k); Say(SdEv.Drop, k.id, m.id, gold ? 1 : 0, 0, p);
        }

        // a shot has been fired: everybody near hears it, and the enemy's map shows it for a moment (not while all guns are silenced)
        public void Shot(SdMan m, Vector3 from, Trace r) { if (Mirror) { if (m.me) Net.Shot(r); return; } Say(SdEv.Shot, m.id, r.man != null ? r.man.id : -1, r.mat, 0, r.end, r.n); m.safe = 0; bool quiet = rule == SdRule.Shh || m.gun != null && m.gun.quiet; if (!quiet) m.shown = Mathf.Max(m.shown, 1.1f); foreach (var o in men) if (o.brain != null && o.team != m.team && o.Up) { float d = (o.p - m.p).magnitude; if (d < (quiet ? 7 : 30) && F() < .25f) o.brain.Heard(m, d); } }
        // what a team knows about each enemy: where he was, and when
        public readonly Vector3[,] lastAt = new Vector3[2, 8]; readonly float[,] lastT = new float[2, 8]; public int paths; public void Know(int team, SdMan o) { lastAt[team, o.id] = o.p; lastT[team, o.id] = clock + 1000; } public bool Knows(int team, int id, float within) => clock + 1000 - lastT[team, id] < within;

        /* ---------- rule 1: play dead ---------- */
        public bool CanLie(SdMan m) => rule == SdRule.Dead && phase == SdPhase.Play && m.alive && !m.lying && !m.air && !m.gold;
        public void Lie(SdMan m) { if (!CanLie(m)) return; if (Mirror) { Net.Lie(); return; } m.lying = true; m.leanTo = m.lean = 0; m.hold = false; m.toss = -1; m.sprint = m.ads = m.crouch = false; m.vel = Vector3.zero; m.slide = 0; Drop(m, 0, 1, false, true); Say(SdEv.Lie, m.id, -1, 0, 0, m.p); foreach (var o in men) if (o.brain != null && o.team != m.team) o.brain.SawFall(m); }
        public void Rise(SdMan m) { if (!m.lying) return; if (Mirror) { Net.Rise(); return; } m.lying = false; m.stand = 0; for (int i = keys.Count - 1; i >= 0; i--) if (keys[i].fake && keys[i].by == m.id) { Say(SdEv.Dust, keys[i].id, m.id, 0, 0, keys[i].p); keys.RemoveAt(i); } Say(SdEv.Rise, m.id, -1, 0, 0, m.p); }

        /* ---------- rule 2: shh ---------- */
        // k: how loud it is around his real phone, 0..1
        public void Loud(SdMan m, float k) { m.noise = k; if (Mirror) { Net.Loud = Mathf.Max(Net.Loud, k); return; } if (rule != SdRule.Shh || !m.alive || k < .5f) return; if (m.shown < .6f) Say(SdEv.Loud, m.id, -1, 0, k, m.p); m.shown = 1.6f; }

        /* ---------- rule 3: ask Vedha ---------- */
        public static readonly string[] Questions = { "WHERE ARE THEIR KEYS?", "WHO IS NEAREST TO THE DOOR?", "WHERE IS THEIR BEST FIGHTER?", "WHERE ARE MOST OF THEM?" };
        public bool CanAsk(int team) => rule == SdRule.Ask && !asked[team] && phase == SdPhase.Play;
        public void Ask(int team, int q)
        {
            if (!CanAsk(team)) return; if (Mirror) { Net.Ask(q); return; } asked[team] = true; SdMan b = null; float bk = -1e9f; int n = 0; foreach (var m in men) { if (m.team == team || !m.alive) continue; n++; float k = q == 0 ? (m.gold ? 50 : m.keys * 10) + F() : q == 1 ? -(m.p - Door.p).sqrMagnitude : q == 2 ? m.kills * 10 + m.carried * 4 + F() : 0; if (q == 3) foreach (var o in men) if (o.team == m.team && o.alive && (o.p - m.p).magnitude < 9) k++; if (k > bk) { bk = k; b = m; } }
            string s; if (b == null) s = "Nobody. All of them have fallen."; else { string at = W.Where(b.p), who = b.name == "SHADOW" ? "The shadow" : Nice(b.name); if (q == 0) s = b.gold ? who + " has the golden key, " + at + "." : b.keys > 0 ? who + " has " + (b.keys == 1 ? "one key" : b.keys + " keys") + ", " + at + "." : "They carry no key now."; else if (q == 3) { int c = 0; foreach (var o in men) if (o.team == b.team && o.alive && (o.p - b.p).magnitude < 9) c++; n = c; s = c <= 1 ? "They are all in different places. " + who + " is " + at + "." : (c == 2 ? "Two" : c == 3 ? "Three" : "All four") + " of them are " + at + "."; } else s = who + " is " + at + "."; } said = SdTalk.Answer(q, b, b == null ? "" : W.Where(b.p), n);
            answer = s; answerT = 7; answerAt = b != null ? b.p : Vector3.zero; bool shows = b != null && !(q == 0 && b.keys == 0 && !b.gold); if (shows) b.shown = 5; Say(SdEv.Answer, team, shows ? b.id : -1, q, 0, answerAt, default, s); foreach (var m in men) if (m.brain != null && shows && m.team == team) m.brain.Told(b);
        }
        public string[] said = { }; public static string Nice(string n) { var c = n.ToLowerInvariant().ToCharArray(); bool up = true; for (int i = 0; i < c.Length; i++) { if (up) c[i] = char.ToUpperInvariant(c[i]); up = c[i] == ' '; } return new string(c); }

        /* ---------- the clock ---------- */
        public void Tick(float dt)
        {
            if (phase == SdPhase.Over) { over += dt; return; } if (Mirror) { Follow(dt); return; }
            if (phase == SdPhase.Ready) { wait -= dt; if (wait > 0) return; phase = SdPhase.Play; Shine(); }
            clock += dt; Bombs(dt); if (phase != SdPhase.Play) return; answerT = Mathf.Max(0, answerT - dt); if (shineIn > 0) { shineIn -= dt; if (shineIn <= 0) Shine(); }
            for (int i = 0; i < 3; i++) if (tea[i] > 0) tea[i] -= dt;
            foreach (var m in men)
            {
                m.safe = Mathf.Max(0, m.safe - dt); m.shown = Mathf.Max(0, m.shown - dt); m.hurtT += dt; m.boost = Mathf.Max(0, m.boost - dt); if (!m.alive) { if (m.off) continue; m.back -= dt; if (m.back <= 0) { m.alive = true; m.hp = Hp; m.hurtT = 99; Put(m, m.id % 4); m.safe = 2; if (m.gun != null) m.ammo = m.gun.mag; m.reload = 0; if (m.brain != null) m.brain.Fresh(); m.life++; Say(SdEv.Back, m.id, -1, m.life & 127, m.yaw, m.p); } continue; }
                if (m.hurtT > 4.5f && m.hp < Hp) m.hp = Mathf.Min(Hp, m.hp + dt * 28);
                if (m.lying) { foreach (var o in men) if (o.team != m.team && o.Up && (o.p - m.p).sqrMagnitude < 36) { nearT -= dt; if (nearT <= 0) { nearT = .5f; Say(SdEv.Near, m.id, o.id, 0, (o.p - m.p).magnitude); } } continue; }
                // keys on the ground
                for (int i = keys.Count - 1; i >= 0; i--) { var k = keys[i]; var d = k.p - m.p; if (d.x * d.x + d.z * d.z > 1.0f || Mathf.Abs(d.y) > 1.2f) continue; if (k.fake) { if (men[k.by].team == m.team) continue; Say(SdEv.Dust, k.id, k.by, 1, 0, k.p); keys.RemoveAt(i); continue; } if (clock - k.born < .5f && !k.gold || Kept(k, m)) continue; if (k.gold) m.gold = true; else m.keys++; Say(SdEv.Take, k.id, m.id, k.gold ? 1 : 0, 0, k.p); keys.RemoveAt(i); }
                // the shining door takes keys one by one
                var dr = Door; if (dr != null && shineIn <= 0 && (Last ? m.gold : m.keys > 0)) { var d = m.p - dr.p; float outw = Vector3.Dot(d, dr.o), side = Mathf.Sqrt(Mathf.Max(0, d.x * d.x + d.z * d.z - outw * outw)); if (outw > -.2f && outw < 1.75f && side < 1.15f && Mathf.Abs(d.y) < 1) { m.putT += dt; if (m.putT > (Last ? 2.2f : .42f)) { m.putT = 0; PutKey(m, dr); if (phase == SdPhase.Over) return; } } else m.putT = 0; } else m.putT = 0;
                for (int i = 0; i < 3; i++) if (tea[i] <= 0 && (m.p - TeaAt[i]).sqrMagnitude < 1.1f && (m.hp < Hp - 5 || m.Person)) { tea[i] = 24; m.hp = Hp; m.hurtT = 99; m.boost = 12; Say(SdEv.Tea, m.id, i, 0, 0, TeaAt[i]); }
            }
            foreach (var k in keys) if (k.ownT > 0) k.ownT -= dt;
            for (int i = keys.Count - 1; i >= 0; i--) if (!keys[i].gold && !keys[i].fake && (keys[i].t -= dt) <= 0) { Say(SdEv.Dust, keys[i].id, -1, 2, 0, keys[i].p); keys.RemoveAt(i); }
            if (rule != SdRule.None) { ruleT -= dt; if (rule == SdRule.Shh) foreach (var m in men) if (!m.Person && m.alive && F() < dt * .035f) Loud(m, .8f); if (rule == SdRule.Ask && !asked[1] && AllBots(1) && ruleT < askAt) Ask(1, R.Next(4)); if (rule == SdRule.Ask && !asked[0] && AllBots(0) && ruleT < askAt - 4) Ask(0, R.Next(4)); if (ruleT <= 0) EndRule(); }
            paths = 1; foreach (var m in men) { if (m.shown > 0 && m.Up) Know(1 - m.team, m); if (m.brain != null && !m.off && !m.Person && !(School && m.team == 1)) m.brain.Tick(dt); }
            if (clock > Limit && !School && phase == SdPhase.Play && score[0] != score[1]) End(score[0] > score[1] ? 0 : 1);
        }
        // on a friend's phone the match only follows what the leading phone tells: here just the clocks run on
        void Follow(float dt)
        {
            if (phase == SdPhase.Ready) { wait -= dt; return; } clock += dt; Bombs(dt); ruleT = Mathf.Max(0, ruleT - dt); answerT = Mathf.Max(0, answerT - dt); for (int i = 0; i < 3; i++) if (tea[i] > 0) tea[i] -= dt; foreach (var k in keys) k.t -= dt; paths = 1;
            foreach (var m in men) { m.safe = Mathf.Max(0, m.safe - dt); m.shown = Mathf.Max(0, m.shown - dt); m.boost = Mathf.Max(0, m.boost - dt); m.hurtT += dt; if (!m.alive) m.back = Mathf.Max(0, m.back - dt); }
        }
        // somebody comes into a running match: his fighter starts afresh, in his own hands
        public void Bring(SdMan m) { m.hp = Hp; m.alive = true; m.keys = 0; m.gold = false; Put(m, m.id % 4); m.safe = 2; m.life++; Say(SdEv.Back, m.id, -1, m.life & 127, m.yaw, m.p); }
        float nearT, askAt; bool AllBots(int t) { foreach (var m in men) if (m.team == t && m.Person) return false; return true; }
        void PutKey(SdMan m, SdDoor d)
        {
            int t = m.team; if (Last) m.gold = false; else m.keys--; m.carried++; locks[t]++; Say(SdEv.In, d.n, m.id, locks[t], 0, d.p); if (locks[t] < Need) return;
            won[d.n - 1] = t; lastWon = t; m.opened++; score[t]++; Say(SdEv.Open, d.n, m.id, t, 1, d.p); if (School) { phase = SdPhase.Ready; wait = 1e9f; return; } if (score[t] >= Win) { End(t); return; }
            // a door can start a special minute: only when none is running, and not before the last door
            shineIn = 3.2f; if (rule != SdRule.None || Rules.Count == 0 || at >= DoorN - 2) return; if (bag.Count == 0) bag.AddRange(Rules); int i = R.Next(bag.Count); if (bag.Contains(FirstRule)) i = bag.IndexOf(FirstRule); FirstRule = SdRule.None; rule = bag[i]; bag.RemoveAt(i); ruleT = RuleTime; asked[0] = asked[1] = false; askAt = F(40, 52); Say(SdEv.Rule, (int)rule);
        }
        int lastWon; public readonly List<SdRule> Rules = new List<SdRule> { SdRule.Dead, SdRule.Shh, SdRule.Ask };       // the special rules of this match
        public SdRule FirstRule = SdRule.Dead;
        // for the check on a pretended phone
        public void Force(SdRule r) { EndRule(); rule = r; ruleT = RuleTime; asked[0] = asked[1] = false; askAt = 40; Say(SdEv.Rule, (int)r); }
        void EndRule() { if (rule == SdRule.None) return; foreach (var m in men) if (m.lying) Rise(m); var r = rule; rule = SdRule.None; ruleT = 0; Say(SdEv.RuleEnd, (int)r); }
        void Shine()
        {
            // whoever opened the last door starts again; the keys of the others stay
            if (at < 0 || at + 1 == DoorN - 1) locks[0] = locks[1] = 0; else locks[lastWon] = 0; at++; shineIn = 0;
            // of a pair of doors the one nearer to the team behind comes first
            if ((at == 1 || at == 4) && score[0] != score[1]) { int a = order[at], b = order[at + 1]; bool west = W.doors[a - 1].p.x < 0, need = score[0] < score[1]; if (west != need) { order[at] = b; order[at + 1] = a; } }
            Say(SdEv.Shine, order[at], -1, at, 0, Door.p);
            if (Last && !School) { EndRule(); foreach (var m in men) m.keys = 0; keys.Clear(); var g = new SdKey { id = ++keyId, p = W.Spot("gold"), t = 1e9f, gold = true }; g.p.y = W.Floor(g.p + new Vector3(0, .5f, 0), 1, .1f, out _); keys.Add(g); Say(SdEv.Gold, g.id, -1, 0, 0, g.p); }
        }
        /* ---------- the lesson before the first match: one enemy who does not shoot, one key, one door ---------- */
        public bool School { get; private set; }
        public void Lesson(Vector3 me, float yaw, Vector3 foe, int door)
        {
            Clean(); School = true; for (int i = 0; i < 8; i++) { var m = men[i]; m.off = i != 0 && i != 4; m.alive = !m.off; if (m.off) m.p = new Vector3(0, -30, 0); } var a = men[0]; a.p = Stand(me); a.yaw = yaw; a.pitch = 0; a.safe = 0; var b = men[4]; b.p = Stand(foe); var d = a.p - b.p; b.yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; b.hp = 70; b.safe = 0;
            for (int i = 0; i < DoorN; i++) if (order[i] == door) { order[i] = order[0]; order[0] = door; } phase = SdPhase.Play; Shine();
        }
        Vector3 Stand(Vector3 p) { p = W.Out(p, SdWorld.R, SdWorld.Tall, SdWorld.Step, out _); p.y = W.Floor(p, 1, .1f, out _); return p; }
        // the real match begins, whatever was before
        public void Real(float after) { Clean(); School = false; Order(); foreach (var m in men) { m.off = false; m.alive = true; Put(m, m.id % 4); m.safe = 0; if (m.brain != null) m.brain.Fresh(); } phase = SdPhase.Ready; wait = after; }
        void Clean()
        {
            keys.Clear(); bombs.Clear(); nextBomb[0] = nextBomb[1] = 0; ev.Clear(); bag.Clear(); rule = SdRule.None; ruleT = shineIn = clock = over = 0; at = winner = -1; shots = hits = 0; answerT = 0; for (int i = 0; i < 2; i++) { score[i] = locks[i] = 0; asked[i] = false; } for (int i = 0; i < DoorN; i++) won[i] = -1; for (int i = 0; i < 3; i++) tea[i] = 0;
            foreach (var m in men) { m.hp = Hp; m.hurtT = 99; m.back = m.shown = m.noise = m.boost = m.putT = 0; m.keys = m.kills = m.deaths = m.assists = m.carried = m.opened = m.best = m.row = 0; m.gold = m.lying = m.crouch = m.sprint = m.ads = m.air = false; m.vel = Vector3.zero; m.vy = m.slide = 0; m.stand = 1; m.lean = m.leanTo = 0; m.toss = -1; m.hold = false; m.bombs = BombsALife; m.reload = m.cool = 0; Array.Clear(m.owed, 0, 8); }
        }
        public void Finish(int w) { if (phase != SdPhase.Over) End(w); }
        void End(int w) { EndRule(); phase = SdPhase.Over; winner = w; Say(SdEv.Over, w); }
        // the best player: most keys brought to doors, then kills
        public SdMan Best() { SdMan b = null; foreach (var m in men) if (b == null || m.carried * 100 + m.kills * 2 + m.opened > b.carried * 100 + b.kills * 2 + b.opened) b = m; return b; }
    }
}
