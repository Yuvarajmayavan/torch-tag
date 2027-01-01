// How people move in SEVEN DOORS. Real recorded steps in every direction (tools/motion/steps.py), mixed by the way somebody goes, and on top
// of them what makes a fighter: feet that stay where they stand, a body that leans into a start, a stop and a turn, a gun that looks at its
// target and pushes the shoulder back, and a reload in clear steps: old magazine out, a new one from the vest, in, and the bolt.
// Plain mathematics in the frame of the person (metres, he looks along z), so it costs little and can be drawn on any computer
// (tools/motion). Nothing here touches Unity's objects; FighterFight.cs carries the result to the bones.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TorchTag
{
    public struct FightPose { public float speed, dir, low, pitch, reload, lean, since, toss; public bool air, sprint, slide, lying, dead, gunUp, ads, empty, near; public Vector3 aim, at; public float yaw; public int fall; }

    // one recorded motion, or one round of steps
    public class MoveClip
    {
        public string name; public int frames, nb; public float T, speed, off; public Vector2 way; public bool round; public Vector3[] hip; public Quaternion[] rot;
        static Dictionary<string, MoveClip> all; public static string[] Bone;
        static string S(BinaryReader r) { int n = r.ReadByte(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
        public static MoveClip Get(string n) => all != null && all.TryGetValue(n, out var c) ? c : null; public static bool Loaded => all != null;
        public static void Load(byte[] moves, byte[] steps)
        {
            all = new Dictionary<string, MoveClip>(); using (var r = new BinaryReader(new MemoryStream(moves)))
            {
                S(r); int c = r.ReadByte(); for (int k = 0; k < c; k++) { var m = new MoveClip { name = S(r), frames = r.ReadUInt16() }; float fps = r.ReadSingle(); m.nb = r.ReadByte(); var b = new string[m.nb]; for (int i = 0; i < m.nb; i++) b[i] = S(r); Bone = b; m.T = (m.frames - 1) / fps; m.way = new Vector2(0, 1); m.Body(r); all[m.name] = m; }
            }
            using (var r = new BinaryReader(new MemoryStream(steps)))
            {
                S(r); int c = r.ReadByte(), fr = r.ReadByte(), nb = r.ReadByte(); for (int i = 0; i < nb; i++) S(r); for (int k = 0; k < c; k++) { var m = new MoveClip { name = S(r), frames = fr, nb = nb, round = true }; m.T = r.ReadSingle(); m.speed = r.ReadSingle(); float a = r.ReadSingle() * Mathf.Deg2Rad; m.way = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); m.Body(r); all[m.name] = m; }
            }
        }
        void Body(BinaryReader r) { hip = new Vector3[frames]; rot = new Quaternion[frames * nb]; for (int f = 0; f < frames; f++) { hip[f] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); for (int i = 0; i < nb; i++) rot[f * nb + i] = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f); } }
        // u: part of the clip, 0..1. Adds w times this picture to q (four numbers each, made whole again at the end)
        public void Add(float u, float w, Quaternion[] q, ref Vector3 h, bool first)
        {
            float x = Mathf.Clamp(u, 0, 1) * (frames - 1); int f = Mathf.Min((int)x, frames - 2); float k = x - f, a = w * (1 - k), b = w * k; int i0 = f * nb, i1 = i0 + nb; h += hip[f] * a + hip[f + 1] * b;
            for (int i = 0; i < nb; i++) { var p = rot[i0 + i]; var n = rot[i1 + i]; float s = p.x * n.x + p.y * n.y + p.z * n.z + p.w * n.w < 0 ? -b : b; float X = p.x * a + n.x * s, Y = p.y * a + n.y * s, Z = p.z * a + n.z * s, W = p.w * a + n.w * s; if (first) q[i] = new Quaternion(X, Y, Z, W); else { var o = q[i]; if (o.x * X + o.y * Y + o.z * Z + o.w * W < 0) { X = -X; Y = -Y; Z = -Z; W = -W; } q[i] = new Quaternion(o.x + X, o.y + Y, o.z + Z, o.w + W); } }
        }
    }

    // small tools: turning things without Unity's own functions, so that everything here runs anywhere
    public static class Tn
    {
        public static Quaternion Whole(Quaternion q) { float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); if (m < 1e-9f) return Quaternion.identity; m = 1 / m; return new Quaternion(q.x * m, q.y * m, q.z * m, q.w * m); }
        public static Quaternion Mix(Quaternion a, Quaternion b, float k) { float s = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0 ? -k : k, i = 1 - k; return Whole(new Quaternion(a.x * i + b.x * s, a.y * i + b.y * s, a.z * i + b.z * s, a.w * i + b.w * s)); }
        public static Quaternion Part(Quaternion q, float k) => Mix(Quaternion.identity, q, k);
        public static Vector3 X(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; public static float Len(Vector3 a) => Mathf.Sqrt(Dot(a, a));
        public static Vector3 One(Vector3 a) { float l = Len(a); return l < 1e-7f ? new Vector3(0, 0, 1) : a * (1 / l); }
        public static Quaternion Look(Vector3 f, Vector3 up)
        {
            var z = One(f); var x = X(up, z); if (Dot(x, x) < 1e-9f) x = X(new Vector3(.01f, 1, .02f), z); x = One(x); var y = X(z, x); float t = x.x + y.y + z.z; Quaternion q;
            if (t > 0) { float s = Mathf.Sqrt(t + 1) * 2; q = new Quaternion((y.z - z.y) / s, (z.x - x.z) / s, (x.y - y.x) / s, s / 4); } else if (x.x > y.y && x.x > z.z) { float s = Mathf.Sqrt(1 + x.x - y.y - z.z) * 2; q = new Quaternion(s / 4, (y.x + x.y) / s, (z.x + x.z) / s, (y.z - z.y) / s); } else if (y.y > z.z) { float s = Mathf.Sqrt(1 + y.y - x.x - z.z) * 2; q = new Quaternion((y.x + x.y) / s, s / 4, (z.y + y.z) / s, (z.x - x.z) / s); } else { float s = Mathf.Sqrt(1 + z.z - x.x - y.y) * 2; q = new Quaternion((z.x + x.z) / s, (z.y + y.z) / s, s / 4, (x.y - y.x) / s); } return Whole(q);
        }
        public static Quaternion FromTo(Vector3 a, Vector3 b) { a = One(a); b = One(b); float d = Dot(a, b); if (d < -.99999f) { var p = X(Mathf.Abs(a.x) < .8f ? new Vector3(1, 0, 0) : new Vector3(0, 1, 0), a); p = One(p); return new Quaternion(p.x, p.y, p.z, 0); } var c = X(a, b); return Whole(new Quaternion(c.x, c.y, c.z, 1 + d)); }
        public static Quaternion About(float deg, Vector3 ax) { float r = deg * .5f * Mathf.Deg2Rad, s = Mathf.Sin(r); return new Quaternion(ax.x * s, ax.y * s, ax.z * s, Mathf.Cos(r)); }
        public static Quaternion Yaw(float deg) { float r = deg * .5f * Mathf.Deg2Rad; return new Quaternion(0, Mathf.Sin(r), 0, Mathf.Cos(r)); }
        public static float E(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); } public static float K(float r, float a, float b) => E((r - a) / (b - a)); public static float Wrap(float a) { a %= 360; return a > 180 ? a - 360 : a < -180 ? a + 360 : a; }
    }

    // what is the same for everybody with this body: bones, lengths, where the palm is, and how the recorded motions stand on his feet
    public class MoveRig
    {
        public class Limb { public int a, b, c, d; public float l1, l2; }
        public class Hand { public int clav, arm, fore, hand; public Vector3 f, p; public Quaternion inv; public float len; public int[] fb = new int[15], ff = new int[15], fj = new int[15]; public Vector3[] ax = new Vector3[15]; public int nf; }
        public readonly int n; public readonly int[] par; public readonly Vector3[] pos; public readonly Quaternion[] rot; public readonly int[] main, map; public readonly Quaternion[] G0; public readonly Vector3[] P0;
        public readonly int root, pelvis, s0, s1, s2, neck, head; public readonly Limb[] leg = new Limb[2]; public readonly Hand[] hand = new Hand[2]; public readonly float unit, ankle, toe; readonly Dictionary<string, Vector2> fix = new Dictionary<string, Vector2>();
        static readonly Dictionary<string, MoveRig> made = new Dictionary<string, MoveRig>(); public static MoveRig Get(string id, string[] bone, int[] parent, Vector3[] p, Quaternion[] r, float idleHip) { if (!made.TryGetValue(id, out var m)) made[id] = m = new MoveRig(bone, parent, p, r, idleHip); return m; }
        MoveRig(string[] bone, int[] parent, Vector3[] p, Quaternion[] r, float idleHip)
        {
            n = bone.Length; par = parent; pos = p; rot = r; G0 = new Quaternion[n]; P0 = new Vector3[n]; for (int i = 0; i < n; i++) { int q = par[i]; if (q >= 255) { G0[i] = rot[i]; P0[i] = pos[i]; } else { G0[i] = G0[q] * rot[i]; P0[i] = P0[q] + G0[q] * pos[i]; } }
            int B(string s) => Array.IndexOf(bone, s); root = B("Root"); pelvis = B("Pelvis"); s0 = B("Spine"); s1 = B("Spine1"); s2 = B("Spine2"); neck = B("Neck"); head = B("Head"); map = new int[MoveClip.Bone.Length]; var use = new SortedSet<int> { root }; for (int i = 0; i < map.Length; i++) { map[i] = B(MoveClip.Bone[i]); for (int k = map[i]; k >= 0 && k < 255; k = par[k]) use.Add(k); } main = new int[use.Count]; use.CopyTo(main); unit = P0[pelvis].y / idleHip;
            for (int s = 0; s < 2; s++)
            {
                string q = s == 0 ? "L" : "R"; var l = leg[s] = new Limb { a = B(q + "Thigh"), b = B(q + "Calf"), c = B(q + "Foot"), d = B(q + "Toe0") }; l.l1 = Tn.Len(P0[l.b] - P0[l.a]); l.l2 = Tn.Len(P0[l.c] - P0[l.b]);
                var h = hand[s] = new Hand { clav = B(q + "Clavicle"), arm = B(q + "UpperArm"), fore = B(q + "Forearm"), hand = B(q + "Hand") }; var iq = Quaternion.Inverse(G0[h.hand]); var f = P0[B(q + "Finger2")] - P0[h.hand]; h.len = Tn.Len(f); f = Tn.One(f); var pa = Tn.X(f, P0[B(q + "Finger1")] - P0[B(q + "Finger4")]) * (s == 1 ? 1 : -1); pa = Tn.One(pa - f * Tn.Dot(pa, f)); h.f = iq * f; h.p = iq * pa; h.inv = Quaternion.Inverse(Tn.Look(h.f, h.p));
                for (int a = 0; a < 5; a++) for (int j = 0; j < 3; j++) { int b = B(q + "Finger" + a + (j == 0 ? "" : j.ToString())); if (b < 0) continue; int c = j < 2 ? B(q + "Finger" + a + (j + 1)) : -1; var d = c >= 0 ? P0[c] - P0[b] : P0[b] - P0[par[b]]; h.fb[h.nf] = b; h.ff[h.nf] = a; h.fj[h.nf] = j; h.ax[h.nf++] = Tn.One(Quaternion.Inverse(G0[b]) * Tn.X(Tn.One(d), pa)); }
            }
            ankle = (P0[leg[0].c].y + P0[leg[1].c].y) * .5f; toe = (P0[leg[0].d].y + P0[leg[1].d].y) * .5f;
        }
        // how much a motion has to be lifted so that nobody sinks in or floats, and where its round has to begin (left foot lands)
        public Vector2 Fix(MoveClip c)
        {
            if (fix.TryGetValue(c.name, out var v)) return v; var L = new Quaternion[n]; var G = new Quaternion[n]; var P = new Vector3[n]; var q = new Quaternion[c.nb]; float low = 9; var zl = new float[c.frames]; var yl = new float[c.frames]; var tz = new float[2, c.frames]; var ty = new float[2, c.frames]; Array.Copy(rot, L, n);
            for (int f = 0; f < c.frames; f++)
            {
                var h = Vector3.zero; c.Add(f / (float)(c.frames - 1), 1, q, ref h, true); for (int i = 0; i < c.nb; i++) if (map[i] >= 0) L[map[i]] = Tn.Whole(q[i]); Fk(L, G, P, h * unit); float m = 9; for (int s = 0; s < 2; s++) m = Mathf.Min(m, Mathf.Min(P[leg[s].c].y - ankle, P[leg[s].d].y - toe)); low = Mathf.Min(low, m);
                zl[f] = P[leg[0].c].z; yl[f] = P[leg[0].c].y; for (int s = 0; s < 2; s++) { tz[s, f] = P[leg[s].d].z; ty[s, f] = P[leg[s].d].y; }
            }
            float u = 0; if (!c.round) { int far = 0; for (int f = 1; f < c.frames; f++) if (zl[f] > zl[far]) far = f; float min = 9; foreach (var y in yl) min = Mathf.Min(min, y); int at = far; for (int k = 0; k < c.frames - 1; k++) { int f = (far + k) % (c.frames - 1); if (yl[f] < min + .045f) { at = f; break; } } u = at / (float)(c.frames - 1); if (c.speed == 0) { var sp = new List<float>(); for (int s = 0; s < 2; s++) { float mn = 9; for (int f = 0; f < c.frames; f++) mn = Mathf.Min(mn, ty[s, f]); for (int f = 1; f < c.frames; f++) if (ty[s, f] < mn + .03f && ty[s, f - 1] < mn + .03f && tz[s, f] < tz[s, f - 1]) sp.Add(tz[s, f - 1] - tz[s, f]); } sp.Sort(); if (sp.Count > 0) c.speed = sp[sp.Count / 2] * (c.frames - 1) / c.T / unit; } }
            return fix[c.name] = new Vector2(-low, u);
        }
        // from the turns of the bones to places. hips: where the pelvis is
        public void Fk(Quaternion[] L, Quaternion[] G, Vector3[] P, Vector3 hips)
        {
            for (int k = 0; k < main.Length; k++) { int i = main[k], p = par[i]; if (p >= 255) { G[i] = L[i]; P[i] = hips; } else { G[i] = G[p] * L[i]; P[i] = i == pelvis ? hips : P[p] + G[p] * pos[i]; } }
        }
    }

    // where things are on a gun (gun space, metres): filled by Weapon.Copy
    public class GunSpots { public bool pistol, bolt, pump, drum; public Vector3 grip, fore, mag, handle; public float muzzle, magLow, magFront, magBack, magTilt; }

    // one person in motion
    public class SdMover
    {
        public readonly MoveRig R; public readonly Quaternion[] L; readonly Quaternion[] G; readonly Vector3[] P; readonly Quaternion[] acc; public Vector3 Hips; public Func<Vector3, float> Ground;       // the floor at a place of the world
        public GunSpots Gun; public Vector3 GunP; public Quaternion GunQ = Quaternion.identity; public int Mag; public Vector3 MagP; public Quaternion MagQ = Quaternion.identity;       // Mag: 0 in the gun, 1 in the hand (MagP, MagQ), 2 nowhere
        public bool Bomb; public Vector3 BombP; public Quaternion BombQ = Quaternion.identity;       // a bomb in the right hand
        public bool Fingers; public static float Side = .30f; public float BodyK => bodyK; public Vector3 At(int bone) => P[bone]; public Quaternion Turned(int bone) => G[bone];
        const int Id = 0, WF = 1, WB = 2, WR = 3, WL = 4, RF = 5, RB = 6, RR = 7, RL = 8, CF = 9, CB = 10, CR = 11, CL = 12, SP = 13, LO = 14, AI = 15, SL = 16, NC = 17; static readonly string[] Names = { "sIdle", "wF", "wB", "wR", "wL", "rF", "rJ", "rR", "rL", "cF", "cB", "cR", "cL", "sSprint", "sLow", "sAir", "sSlide" };
        static MoveClip[] clip; static MoveClip die, die2, rise; readonly Vector2[] fix = new Vector2[NC]; readonly float[] w = new float[NC], want = new float[NC]; float phase, idleT, hipT; MoveClip body; float bodyT = -1, bodyK; bool wasDown, wasDead;
        Vector3 wv, lastAt, pushV, push; float lastYaw, yawV; bool begun; float kick, kickV, kickY, kickYV, flinch, flinchV, flinchY, flinchYV, land, dip, upK = 1, adsK, runK, relK, sink, hang; readonly Vector3[] lockP = new Vector3[2], fromP = new Vector3[2]; readonly float[] lockY = new float[2], fromY = new float[2], stepT = { 1, 1 }; float lockK; Vector3 chest; float leanK; public float Step, Stretch;       // Step: a foot has come down (0..1, for the sound)
        public SdMover(MoveRig r)
        {
            R = r; L = new Quaternion[r.n]; G = new Quaternion[r.n]; P = new Vector3[r.n]; Array.Copy(r.rot, L, r.n); if (clip == null) { var c = new MoveClip[NC]; for (int i = 0; i < NC; i++) c[i] = MoveClip.Get(Names[i]); die = MoveClip.Get("sDie"); die2 = MoveClip.Get("sDie2"); rise = MoveClip.Get("sRise"); clip = c; } acc = new Quaternion[clip[0].nb];
            for (int i = 0; i < NC; i++) fix[i] = r.Fix(clip[i]); w[Id] = 1;
        }
        public static void Forget() { clip = null; }
        public void Shot(float power) { kickV += 26 * power; kickYV += (((int)(phase * 977) & 1) == 0 ? 1 : -1) * 9 * power; sinceShot = 0; } float sinceShot = 9;
        public void Flinch(float a, float side) { flinchV += a; flinchYV += side; } public void Landed(float v) { land = Mathf.Min(1, v * .12f); }
        public void Still() { begun = false; bodyT = -1; bodyK = 0; body = null; wasDead = wasDown = false; }

        public void Tick(float dt, in FightPose f)
        {
            if (!begun) { begun = true; lastAt = f.at; lastYaw = f.yaw; wv = Vector3.zero; stepT[0] = stepT[1] = 1; lockK = 0; } dt = Mathf.Min(dt, .12f); sinceShot += dt; var inv = Tn.Yaw(-f.yaw);
            Downs(dt, f); float up = 1 - bodyK, s = f.speed, rad = f.dir * Mathf.Deg2Rad; var go = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));

            /* which recorded steps, and how much of each */
            Array.Clear(want, 0, NC); float hipW = 0, hipWant = 0, low = Tn.E(f.low), mv = Mathf.Clamp01(s / .9f), run = Tn.K(s, 1.5f, 2.9f); float cF = go.y > 0 ? go.y * go.y : 0, cB = go.y < 0 ? go.y * go.y : 0, cR = go.x > 0 ? go.x * go.x : 0, cL = go.x < 0 ? go.x * go.x : 0;
            if (f.slide) want[SL] = 1; else if (f.air) want[AI] = 1;
            else
            {
                float st = (1 - low), spr = f.sprint ? Tn.K(s, 3.6f, 5.6f) * cF : 0; want[Id] = st * (1 - mv); want[LO] = low * (1 - mv); spr *= .55f; float a = st * mv * (1 - spr); want[SP] = st * mv * spr; want[WF] = a * (1 - run) * cF; want[WB] = a * (1 - run) * cB; want[WR] = a * (1 - run) * cR; want[WL] = a * (1 - run) * cL; float ab = Mathf.Abs(f.dir), cr = low * mv, bk = Tn.K(ab, 104, 136), sd = (1 - bk) * Side * (go.x * go.x); want[RB] = a * run * bk; want[RR] = go.x > 0 ? a * run * sd : 0; want[RL] = go.x < 0 ? a * run * sd : 0; want[RF] = a * run * (1 - bk - sd); hipW = a * run * (1 - sd) + a * spr + cr * (1 - sd); hipWant = bk > .5f ? Mathf.Clamp(Tn.Wrap(f.dir - 180), -48, 48) : Mathf.Clamp(f.dir, -58, 58); want[CB] = cr * bk; want[CR] = go.x > 0 ? cr * sd : 0; want[CL] = go.x < 0 ? cr * sd : 0; want[CF] = cr * (1 - bk - sd);
            }
            hipT += Tn.Wrap(hipWant * hipW - hipT) * Mathf.Min(1, dt * 10); float sum = 0; for (int i = 0; i < NC; i++) { w[i] = Mathf.MoveTowards(w[i], want[i], dt * (i >= AI ? 9 : 7)); sum += w[i]; } if (sum < .01f) { w[Id] = 1; sum = 1; }
            float ws = 0, ps = 0; var nat = Vector2.zero; for (int i = WF; i <= SP; i++) if (w[i] > 0) { ws += w[i]; ps += w[i] * clip[i].T; nat += clip[i].way * (clip[i].speed * R.unit * w[i]); }
            { float c = Mathf.Cos(hipT * Mathf.Deg2Rad), q = Mathf.Sin(hipT * Mathf.Deg2Rad); nat = new Vector2(nat.x * c + nat.y * q, nat.y * c - nat.x * q); } float natS = Mathf.Sqrt(nat.x * nat.x + nat.y * nat.y), stretch = 1; if (ws > .02f) { natS /= ws; float T = Mathf.Clamp(1.04f * Mathf.Pow(Mathf.Max(s, .5f), -.30f), .58f, 1.25f); stretch = Mathf.Clamp(s * T / Mathf.Max(.05f, natS * (ps / ws)), .15f, 2.4f); Stretch = stretch; float before = phase; phase += dt / Mathf.Max(.2f, T); if (phase >= 1 || before < .5f && phase >= .5f) Step = mv; phase -= Mathf.Floor(phase); }
            idleT += dt / 2.5f; idleT -= Mathf.Floor(idleT); var h = Vector3.zero; bool first = true; float lift = 0;
            for (int i = 0; i < NC; i++) { if (w[i] < .004f) continue; float k = w[i] / sum, u = i >= WF && i <= SP ? phase + fix[i].y : idleT; u -= Mathf.Floor(u); clip[i].Add(u, k, acc, ref h, first); first = false; lift += fix[i].x * k; }
            float cw = (w[CF] + w[CB] + w[CR] + w[CL]) / sum; h *= R.unit; h.y += lift;
            if (body != null) { var bh = Vector3.zero; for (int i = 0; i < acc.Length; i++) acc[i] = Tn.Whole(acc[i]); BodyMix(ref h); }
            L[R.root] = R.rot[R.root]; for (int i = 0; i < R.map.Length; i++) if (R.map[i] >= 0) L[R.map[i]] = Tn.Whole(acc[i]); R.Fk(L, G, P, h);

            /* his weight: he leans into a start, a stop and a turn */
            var vel = new Vector3(go.x, 0, go.y) * s; vel = Tn.Yaw(f.yaw) * vel; if (dt > 1e-4f) { var ac = (vel - wv) * (1 / Mathf.Max(dt, .008f)); wv = vel; ac.y = 0; float l = Tn.Len(ac); if (l > 26) ac *= 26 / l; ac = inv * ac; for (float rest = dt; rest > 0; rest -= .02f) { float t = Mathf.Min(rest, .02f); pushV += ((ac * .0052f - push) * 95 - pushV * 15) * t; push += pushV * t; } float yv = Tn.Wrap(f.yaw - lastYaw) / Mathf.Max(dt, .008f); lastYaw = f.yaw; yawV += (Mathf.Clamp(yv, -260, 260) - yawV) * Mathf.Min(1, dt * 9); }
            float steady = up * (f.air || f.slide ? .3f : 1), bank = Mathf.Clamp(yawV * s * .012f, -7, 7); var lean = Tn.About(Mathf.Clamp(push.z * 57 * 1.25f, -11, 11) * steady, new Vector3(1, 0, 0)) * Tn.About((Mathf.Clamp(-push.x * 57 * 1.25f, -11, 11) - bank) * steady, new Vector3(0, 0, 1)); leanK += (f.lean - leanK) * Mathf.Min(1, dt * 11); Peel(f, dt);

            /* feet: where they come down, how far they reach, what they stand on */
            land = Mathf.Max(0, land - dt * 3.2f); dip += (land - dip) * Mathf.Min(1, dt * 18); float idle = (w[Id] + w[LO]) / sum * up, foot = up * (1 - (w[AI] + w[SL]) / sum); var nd = natS > .05f ? nat * (1 / Mathf.Max(1e-4f, Mathf.Sqrt(nat.x * nat.x + nat.y * nat.y))) : go; float moveW = ws / sum * foot; Vector3 a0 = P[R.leg[0].c], a1 = P[R.leg[1].c]; var fq0 = G[R.leg[0].c]; var fq1 = G[R.leg[1].c]; h.y -= .345f * R.unit * cw;
            if (hipT * hipT > .01f) { var hq = Tn.Yaw(hipT * up); a0 = h + hq * (a0 - h); a1 = h + hq * (a1 - h); fq0 = hq * fq0; fq1 = hq * fq1; } a0 = Reach(a0, h, nd, go, stretch, moveW); a1 = Reach(a1, h, nd, go, stretch, moveW); float stand = w[Id] / sum * up; if (stand > .01f) { a0 = Vector3.Lerp(a0, new Vector3(-.125f * R.unit, R.ankle, .165f * R.unit), stand); a1 = Vector3.Lerp(a1, new Vector3(.145f * R.unit, R.ankle, -.17f * R.unit), stand); fq0 = Tn.Mix(fq0, Tn.Yaw(-6) * R.G0[R.leg[0].c], stand); fq1 = Tn.Mix(fq1, Tn.Yaw(40) * R.G0[R.leg[1].c], stand); h.y -= .045f * stand; h.x += .01f * stand; h.z += (-.01f - h.z) * stand; }
            float pel = stand * 16; pel += hipT * up; Plant(dt, f, idle * foot, inv, ref a0, ref a1, ref fq0, ref fq1, ref pel);
            h.y -= dip * .17f; h += new Vector3(leanK * .175f, -Mathf.Abs(leanK) * .03f, 0) * up; h = Vector3.Lerp(h, lean * h, 1);
            float g0 = 0, g1 = 0; if (Ground != null && f.near && foot > .5f) { g0 = Floor(f, a0); g1 = Floor(f, a1); float dn = Mathf.Min(0, Mathf.Min(g0, g1)); sink += (Mathf.Clamp(dn, -.34f, 0) - sink) * Mathf.Min(1, dt * 12); h.y += sink * foot; a0.y += g0 * foot; a1.y += g1 * foot; } else sink = 0;
            if (pel != 0 || steady > 0) { var q = lean * Tn.Yaw(pel); L[R.root] = q * L[R.root]; }
            R.Fk(L, G, P, h); if (foot > .02f) { float need = Mathf.Max(Short(0, a0), Short(1, a1)); hang += (Mathf.Clamp(need, 0, .16f) - hang) * Mathf.Min(1, dt * 20); if (hang > .002f) { h.y -= hang * foot; R.Fk(L, G, P, h); } Leg(0, a0, fq0, foot); Leg(1, a1, fq1, foot); }
            Hips = h; if (up > .02f) { Upper(dt, f, up, lean); } else { Mag = 0; }
        }

        /* ---------- falling, lying, getting up ---------- */
        void Downs(float dt, in FightPose f)
        {
            if (f.dead && !wasDead) { body = f.fall == 1 ? die2 : die; bodyT = 0; bodyK = 0; } if (f.lying && !wasDown && !f.dead) { body = die; bodyT = 0; bodyK = 0; } if (!f.lying && !f.dead && (wasDown || wasDead)) { if (wasDead) { body = null; bodyT = -1; bodyK = 0; } else { body = rise; bodyT = 0; } } wasDead = f.dead; wasDown = f.lying;
            if (body == null) { bodyK = 0; return; } bodyT += dt * (body == rise ? 1.5f : body == die2 ? 1.1f : 1.55f); bodyK = Mathf.MoveTowards(bodyK, 1, dt * 7); if (body == rise && bodyT > rise.T - .2f) { bodyK = Mathf.Clamp01((rise.T - bodyT) / .2f); if (bodyT >= rise.T) { body = null; bodyT = -1; bodyK = 0; } }
        }
        static Quaternion[] tmp = new Quaternion[32]; void BodyMix(ref Vector3 h) { var bh = Vector3.zero; body.Add(Mathf.Min(bodyT / body.T, .9999f), 1, tmp, ref bh, true); for (int i = 0; i < acc.Length; i++) acc[i] = Tn.Mix(acc[i], Tn.Whole(tmp[i]), bodyK); h = Vector3.Lerp(h, bh * R.unit, bodyK); }

        /* ---------- feet ---------- */
        // the recorded step, turned to the way he really goes and made as long as his speed needs
        static Vector3 Reach(Vector3 a, Vector3 h, Vector2 nd, Vector2 go, float k, float much) { if (much < .01f) return a; float x = a.x - h.x, z = a.z - h.z, al = x * nd.x + z * nd.y, ac = x * nd.y - z * nd.x; var t = new Vector3(h.x + go.x * al * k + go.y * ac, a.y, h.z + go.y * al * k - go.x * ac); return Vector3.Lerp(a, t, much); }
        float Floor(in FightPose f, Vector3 a) { var q = Tn.Yaw(f.yaw); var p = f.at + q * new Vector3(a.x, 0, a.z); return Mathf.Clamp(Ground(p + new Vector3(0, .05f, 0)) - f.at.y, -.34f, .34f); }
        // standing: a foot stays where it is until the body has turned or moved too far away from it, then it steps
        void Plant(float dt, in FightPose f, float idle, Quaternion inv, ref Vector3 a0, ref Vector3 a1, ref Quaternion q0, ref Quaternion q1, ref float pel)
        {
            float k = idle > .55f ? 1 : 0; if (k > 0 && lockK <= 0) { for (int s = 0; s < 2; s++) { lockP[s] = f.at + Tn.Yaw(f.yaw) * (s == 0 ? a0 : a1); lockY[s] = f.yaw; stepT[s] = 1; } } lockK = Mathf.MoveTowards(lockK, k, dt * (k > 0 ? 7 : 9)); if (lockK <= 0) return; var yq = Tn.Yaw(f.yaw); float turn = 0;
            if (stepT[0] >= 1 && stepT[1] >= 1) { float e0 = Off(0, f, yq * a0), e1 = Off(1, f, yq * a1); int s = e0 > e1 ? 0 : 1; if (Mathf.Max(e0, e1) > 1) { stepT[s] = 0; fromP[s] = lockP[s]; fromY[s] = lockY[s]; } else if (Mathf.Max(e0, e1) > .45f && yawV * yawV < 90) { stepT[s] = 0; fromP[s] = lockP[s]; fromY[s] = lockY[s]; } }
            for (int s = 0; s < 2; s++)
            {
                var a = s == 0 ? a0 : a1; float up = 0; if (stepT[s] < 1) { stepT[s] = Mathf.Min(1, stepT[s] + dt / .25f); float e = Tn.E(stepT[s]); var to = f.at + yq * a; lockP[s] = Vector3.Lerp(fromP[s], to, e); lockY[s] = fromY[s] + Tn.Wrap(f.yaw + Mathf.Clamp(yawV * .05f, -12, 12) - fromY[s]) * e; up = Mathf.Sin(stepT[s] * Mathf.PI) * .075f; if (stepT[s] >= 1) Step = .4f; }
                var p = inv * (lockP[s] - f.at); p.y = a.y + up; float dy = Tn.Wrap(lockY[s] - f.yaw); turn += dy * .5f; a = Vector3.Lerp(a, p, lockK); var q = Tn.Yaw(dy * lockK); if (s == 0) { a0 = a; q0 = q * q0; } else { a1 = a; q1 = q * q1; }
            }
            pel += Mathf.Clamp(turn, -45, 45) * .6f * lockK;
        }
        float Off(int s, in FightPose f, Vector3 a) { var d = lockP[s] - f.at - a; d.y = 0; return Tn.Len(d) / .17f + Mathf.Abs(Tn.Wrap(lockY[s] - f.yaw)) / 38; }
        float Short(int s, Vector3 to) { var l = R.leg[s]; if (to.y > R.ankle + .17f) return 0; var d = P[l.a] - to; float flat = d.x * d.x + d.z * d.z, r = (l.l1 + l.l2) * .992f; float h = r * r - flat; return h <= 0 ? .16f : d.y - Mathf.Sqrt(h); }
        void Leg(int s, Vector3 to, Quaternion fq, float k)
        {
            var l = R.leg[s]; Vector3 a = P[l.a], b = P[l.b], c = P[l.c]; to = Vector3.Lerp(c, to, k); var ca = c - a; var d = to - a; float D = Mathf.Min(Tn.Len(d), (l.l1 + l.l2) * .9985f); d = Tn.One(d); var was = Tn.One(ca); var pole = b - a; pole -= was * Tn.Dot(pole, was); pole += G[R.pelvis] * Quaternion.Inverse(R.G0[R.pelvis]) * new Vector3(s == 0 ? -.012f : .012f, 0, .05f); pole = Tn.FromTo(was, d) * pole; pole = Tn.One(pole - d * Tn.Dot(pole, d));
            float cs = Mathf.Clamp((l.l1 * l.l1 + D * D - l.l2 * l.l2) / (2 * l.l1 * D), -1, 1); var knee = a + d * (l.l1 * cs) + pole * (l.l1 * Mathf.Sqrt(1 - cs * cs)); var r1 = Tn.FromTo(b - a, knee - a); G[l.a] = r1 * G[l.a]; var c1 = r1 * (c - b); var r2 = Tn.FromTo(c1, a + d * D - knee) * r1; G[l.b] = r2 * G[l.b]; G[l.c] = Tn.Mix(G[l.c], fq, k); P[l.b] = knee; P[l.c] = a + d * D;
            L[l.a] = Quaternion.Inverse(G[R.par[l.a]]) * G[l.a]; L[l.b] = Quaternion.Inverse(G[l.a]) * G[l.b]; L[l.c] = Quaternion.Inverse(G[l.b]) * G[l.c];
        }

        /* ---------- chest, head, gun and hands ---------- */
        float peel, tossK; Spot tossS; bool tossOn; void Peel(in FightPose f, float dt) { peel = leanK; }
        void Spin(int b, Quaternion q) { G[b] = q * G[b]; int p = R.par[b]; L[b] = p >= 255 ? G[b] : Quaternion.Inverse(G[p]) * G[b]; }
        void Upper(float dt, in FightPose f, float up, Quaternion lean)
        {
            for (float rest = Mathf.Min(dt, .2f); rest > 0; rest -= .01f) { float t = Mathf.Min(rest, .01f); flinchV += (-flinch * 190 - flinchV * 17) * t; flinch += flinchV * t; flinchYV += (-flinchY * 190 - flinchYV * 17) * t; flinchY += flinchYV * t; kickV += (-kick * 420 - kickV * 30) * t; kick += kickV * t; kickYV += (-kickY * 380 - kickYV * 24) * t; kickY += kickYV * t; }
            bool rel = f.reload >= 0; float r = f.reload; relK = rel ? Tn.K(r, 0, .11f) * (1 - Tn.K(r, .86f, 1)) : Mathf.MoveTowards(relK, 0, dt * 6); bool fight = f.ads || sinceShot < 1.1f; runK = Mathf.MoveTowards(runK, f.sprint && !fight ? 1 : 0, dt * 4.5f); upK = Mathf.MoveTowards(upK, fight ? 1 : 0, dt * (fight ? 9 : 2.6f)); adsK = Mathf.MoveTowards(adsK, f.ads ? 1 : 0, dt * 6); float aim = Tn.E(upK), sprint = Tn.E(runK);
            // the chest stays calm over the legs and looks where the gun looks; a shot and a hit push it
            tossK = f.toss >= 0 ? Tn.K(f.toss, 0, .16f) * (1 - Tn.K(f.toss, .80f, 1)) : Mathf.MoveTowards(tossK, 0, dt * 6); float wind = f.toss < 0 ? 0 : Tn.K(f.toss, .08f, .33f) * (1 - Tn.K(f.toss, .37f, .50f)), cast = f.toss < 0 ? 0 : Tn.K(f.toss, .38f, .52f) * (1 - Tn.K(f.toss, .62f, .95f)); float crouch = Tn.E(f.low), pit = f.pitch, blade = Gun == null ? 0 : (Gun.pistol ? 6 : 25) * (1 - sprint * .8f) * (1 - relK * .5f), still = Mathf.Lerp(.80f, .38f, sprint); var D = G[R.s2] * Quaternion.Inverse(R.G0[R.s2]); var to = lean * Tn.Yaw(blade * (1 - tossK) + wind * 34 - cast * 26 + kickY * .16f + flinchY * 7) * Tn.About(Mathf.Lerp(pit * .50f + 7 + aim * 3 + crouch * (11 + 8 * Mathf.Min(1, f.speed)), 13, sprint) - flinch * 6 - kick * 1.5f - relK * 2 - wind * 11 + cast * 15, new Vector3(1, 0, 0)) * Tn.About(-peel * 31, new Vector3(0, 0, 1)); var x = Tn.Part(Tn.Mix(D, to, still) * Quaternion.Inverse(D), up); var third = Tn.Part(x, .36f); Spin(R.s1, third); Re(); D = G[R.s2] * Quaternion.Inverse(R.G0[R.s2]); x = Tn.Part(Tn.Mix(D, to, still) * Quaternion.Inverse(D), up); Spin(R.s2, x); Re();
            // the head: along the barrel, down to the magazine while loading, ahead while running
            D = G[R.head] * Quaternion.Inverse(R.G0[R.head]); float down = relK * 17 * (1 - Tn.K(r, .60f, .82f) * .5f); to = Tn.Yaw(-relK * 12) * Tn.About(pit * .86f + down + aim * 3, new Vector3(1, 0, 0)) * Tn.About(-peel * 15 - aim * (Gun != null && !Gun.pistol ? 7 : 0) * (1 - relK), new Vector3(0, 0, 1)); x = Tn.Mix(D, to, .88f) * Quaternion.Inverse(D); Spin(R.head, Tn.Part(x, up)); Re();
            Bomb = false; if (Gun == null) { Mag = 0; return; } Hold(dt, f, up, aim, sprint);
        }
        void Re() => R.Fk(L, G, P, Hips);
        struct Spot { public Vector3 p; public Quaternion q; } static Spot Mix(Spot a, Spot b, float k, Vector3 lift) => new Spot { p = Vector3.Lerp(a.p, b.p, k) + lift * Mathf.Sin(Mathf.PI * k), q = Tn.Mix(a.q, b.q, k) };
        Spot On(Vector3 p, Vector3 f, Vector3 palm) => new Spot { p = GunP + GunQ * p, q = GunQ * Tn.Look(f, palm) };
        static readonly float[,] RcL = { { 18, 22, 18 }, { 8, 30, 34 }, { 58, 68, 40 }, { 62, 70, 42 }, { 66, 70, 42 } }, LcL = { { -6, 10, 8 }, { 42, 52, 34 }, { 48, 56, 36 }, { 52, 58, 36 }, { 54, 60, 38 } }, RcS = { { 10, 20, 18 }, { 6, 16, 16 }, { 56, 66, 40 }, { 60, 68, 42 }, { 64, 68, 42 } }, LcS = { { -8, 8, 6 }, { 40, 46, 30 }, { 44, 50, 30 }, { 46, 52, 32 }, { 48, 54, 34 } }, Open = { { 4, 8, 6 }, { 10, 14, 10 }, { 12, 16, 12 }, { 14, 18, 12 }, { 16, 20, 14 } }, Grab = { { 14, 20, 14 }, { 30, 38, 22 }, { 34, 42, 24 }, { 36, 44, 26 }, { 38, 46, 28 } };
        void Hold(float dt, in FightPose f, float up, float aim, float sprint)
        {
            var g = Gun; bool pis = g.pistol; var nk = P[R.neck]; var cq = Tn.Mix(Quaternion.identity, G[R.s2] * Quaternion.Inverse(R.G0[R.s2]), .55f); float un = R.unit; float bob = Mathf.Sin(phase * 4 * Mathf.PI) * Mathf.Min(1, f.speed / 4);
            // three ways to carry it: at the shoulder (aim), ready in front of the chest with the muzzle a little down, and across the chest while running
            var dir = f.aim - (nk + new Vector3(.08f, -.06f, 0)); if (Tn.Dot(dir, dir) < .04f) dir = new Vector3(0, 0, 1); var aimQ = Tn.Look(dir, new Vector3(-peel * .36f, 1, 0)) * Tn.About(-kick * 1.7f, new Vector3(1, 0, 0)) * Tn.About(kickY * .55f, new Vector3(0, 1, 0)); var aimP = pis ? new Vector3(.02f, -.03f, .45f - kick * .035f) : new Vector3(.080f, -.088f + .012f * adsK, .225f - kick * .028f);
            var rdQ = pis ? Tn.Look(Tn.One(dir) + new Vector3(-.10f, -.75f, 0), new Vector3(0, 1, 0)) : Tn.Look(Tn.One(dir) + new Vector3(-.30f, -.36f, 0), new Vector3(-.12f, 1, 0)); var rdP = pis ? new Vector3(.02f, -.20f, .36f) : new Vector3(.105f, -.165f, .21f);
            var spQ = pis ? Tn.Look(new Vector3(-.20f, -.80f, .55f), new Vector3(0, .6f, .8f)) : Tn.Look(new Vector3(-.74f, -.34f + bob * .05f, .46f), new Vector3(-.30f, .86f, .30f)); var spP = pis ? new Vector3(.10f, -.27f, .24f) : new Vector3(.115f, -.215f + bob * .012f, .21f);
            var q = Tn.Mix(rdQ, aimQ, aim); var p = Vector3.Lerp(rdP, aimP, aim); if (sprint > 0) { q = Tn.Mix(q, spQ, sprint); p = Vector3.Lerp(p, spP, sprint); }
            // loading: the gun comes closer and turns its magazine to the left hand
            if (relK > 0) { float rr = Mathf.Max(0, f.reload), jolt = (Bump(rr, .61f) * .9f + Bump(rr, .69f)) * .016f; var loQ = pis ? Tn.Look(new Vector3(-.28f, .34f, 1), new Vector3(-.34f, 1, 0)) : Tn.Look(new Vector3(-.40f, .30f, 1), new Vector3(-.52f, 1, .05f)); var loP = pis ? new Vector3(.055f, -.125f, .33f) : new Vector3(.125f, -.150f, .235f); loP.y += jolt; q = Tn.Mix(q, loQ, relK); p = Vector3.Lerp(p, loP, relK); }
            p.x *= un; p.y *= un; p.z *= un; GunQ = q; GunP = nk + cq * p + new Vector3(peel * .02f, 0, 0) - q * g.grip;
            if (tossK > 0) { var tq = pis ? Tn.Look(new Vector3(-.10f, .55f, .8f), new Vector3(0, .8f, -.5f)) : Tn.Look(new Vector3(-.34f, .46f, .82f), new Vector3(-.5f, .8f, -.2f)); var tp = nk + cq * (new Vector3(-.17f, -.24f, .30f) * un) - tq * (pis ? g.grip : g.fore); GunQ = Tn.Mix(GunQ, tq, tossK); GunP = Vector3.Lerp(GunP, tp, tossK); }
            // right hand: the grip. A bolt gun is worked by it after every shot
            Vector3 gf = pis ? new Vector3(0, -.30f, .95f) : new Vector3(0, -.42f, .92f), gp = new Vector3(-1, -.05f, 0), lf = pis ? new Vector3(.62f, -.25f, .74f) : new Vector3(.55f, 0, .84f), lp = pis ? new Vector3(1, .05f, -.35f) : new Vector3(-.25f, 1, .1f); var rs = On(g.grip, gf, gp); var rc = pis ? RcS : RcL; var rc2 = rc; float rk = 0;
            if (g.bolt && f.reload < 0 && sinceShot > .16f && sinceShot < .86f) { float b = (sinceShot - .16f) / .7f; var hd = g.handle; var kn = On(hd + new Vector3(.03f, .01f, -.03f), new Vector3(-.55f, .75f, .25f), new Vector3(-.25f, -.1f, 1)); float back = b < .22f ? 0 : b < .45f ? Tn.E((b - .22f) / .23f) : b < .68f ? 1 - Tn.E((b - .45f) / .23f) : 0, on = b < .22f ? Tn.E(b / .22f) : b < .68f ? 1 : 1 - Tn.E((b - .68f) / .32f); kn.p += GunQ * new Vector3(0, 0, -.055f * back); rs = Mix(rs, kn, on, GunQ * new Vector3(.03f, .02f, 0)); rc2 = Grab; rk = on; }
            if (f.toss >= 0) { rs = Cast(f, rs, nk, un, dt, out float ro); rc2 = Round_; rk = ro; } else tossOn = false;
            // left hand: the fore end, or the work of a reload
            var ls = On(g.fore + (g.pump && sinceShot > .12f && sinceShot < .56f ? new Vector3(0, 0, -.075f * Pump((sinceShot - .12f) / .44f)) : Vector3.zero), lf, lp); var lc = pis ? LcS : LcL; var lc2 = lc; float lk = 0; Mag = 0; if (f.reload >= 0) ls = Load(f, ls, ref lc2, ref lk);
            Vector3 rh = Vector3.Lerp(new Vector3(.75f, -.62f, -.35f), new Vector3(.74f, -.66f, -.12f), aim), lh = Vector3.Lerp(new Vector3(-.62f, -.75f, -.1f), new Vector3(-.42f, -.92f, .12f), aim); if (relK > 0) lh = Vector3.Lerp(lh, new Vector3(-.80f, -.62f, -.1f), relK);
            Arm(1, rs, pis ? .62f : .62f, .022f, rh, up); Arm(0, ls, .66f, .026f, lh, up); if (Fingers) { Curl(R.hand[1], rc, rc2, rk); Curl(R.hand[0], lc, lc2, lk); }
        }
        static readonly float[,] Round_ = { { 20, 26, 20 }, { 38, 46, 28 }, { 42, 50, 30 }, { 44, 52, 30 }, { 46, 52, 30 } };
        // the throw: from the grip to the belt, up behind the head (there it waits), over the shoulder and out, and back to the gun
        Spot Cast(in FightPose f, Spot grip, Vector3 nk, float un, float dt, out float round)
        {
            float t = f.toss; var cq = Tn.Mix(Quaternion.identity, G[R.s2] * Quaternion.Inverse(R.G0[R.s2]), .8f); Spot At(Vector3 p, Vector3 fw, Vector3 palm) => new Spot { p = nk + cq * (p * un), q = cq * Tn.Look(fw, palm) };
            var belt = new Spot { p = P[R.pelvis] + G[R.pelvis] * Quaternion.Inverse(R.G0[R.pelvis]) * (new Vector3(.20f, .07f, .06f) * un), q = Tn.Look(new Vector3(.1f, -.95f, .2f), new Vector3(-1, 0, 0)) }; var back = At(new Vector3(.34f, .10f, -.17f), new Vector3(-.15f, .88f, -.45f), new Vector3(-.15f, .40f, .88f)); var top = At(new Vector3(.24f, .30f, .16f), new Vector3(-.05f, .80f, .60f), new Vector3(-.1f, -.60f, .80f)); var outw = At(new Vector3(.06f, .02f, .55f), new Vector3(-.15f, -.25f, .95f), new Vector3(-.25f, -.95f, -.2f)); var down = At(new Vector3(-.03f, -.26f, .36f), new Vector3(-.3f, -.7f, .6f), new Vector3(-.7f, -.3f, -.6f)); var no = Vector3.zero;
            Spot s; if (t < .09f) s = Mix(grip, belt, Tn.K(t, 0, .09f), no); else if (t < .35f) s = Mix(belt, back, Tn.K(t, .11f, .33f), cq * new Vector3(.10f, 0, .06f)); else if (t < .42f) s = Mix(back, top, Mathf.Clamp01((t - .35f) / .07f), no); else if (t < .50f) s = Mix(top, outw, Mathf.Clamp01((t - .42f) / .08f), no); else if (t < .66f) s = Mix(outw, down, Tn.K(t, .50f, .66f), no); else s = Mix(down, grip, Tn.K(t, .68f, .90f), no);
            if (!tossOn) { tossOn = true; tossS = s; } else { float k = Mathf.Min(1, dt * (t > .35f && t < .55f ? 42 : 20)); tossS = Mix(tossS, s, k, no); } s = tossS; round = Tn.K(t, .04f, .10f) * (1 - Tn.K(t, .43f, .48f)); Bomb = t > .09f && t < .445f; BombP = s.p + s.q * new Vector3(0, .035f, .0f); BombQ = s.q; return s;
        }
        static float Bump(float r, float at) { float d = (r - at) / .035f; return d < 0 || d > 1 ? 0 : Mathf.Sin(d * Mathf.PI); } static float Pump(float t) => t < .4f ? Tn.E(t / .4f) : 1 - Tn.E((t - .45f) / .55f);
        // the same moments as in the first person's hands (Arms.cs), so the sounds fit both
        Spot Load(in FightPose f, Spot hold, ref float[,] c, ref float ck)
        {
            var a = Gun; float r = f.reload, mz = (a.magBack + a.magFront) * .5f, low = a.magLow; bool pis = a.pistol, side = pis || a.drum; Vector3 gpv = side ? new Vector3(-.004f, low - .006f, mz - (pis ? .004f : 0)) : new Vector3(-.012f, low + .045f, a.magFront + .004f), gn = side ? new Vector3(.15f, 1, -.1f) : new Vector3(.3f, .25f, -1), gf = side ? new Vector3(.75f, .1f, .65f) : new Vector3(1, .1f, .12f); var grab = On(gpv, gf, gn); var slap = On(new Vector3(-.004f, low - .012f, mz), new Vector3(.8f, 0, .6f), new Vector3(.05f, 1, 0));
            var hd = a.handle; var rack = pis ? On(new Vector3(-.004f, hd.y + .026f, -.022f), new Vector3(1, -.05f, .15f), new Vector3(0, -1, .1f)) : On(hd + new Vector3(-.012f, .004f, .026f), new Vector3(.75f, .62f, .1f), new Vector3(.35f, -.05f, -1)); var dn = GunQ * Tn.One(new Vector3(0, -1, pis ? .3f : .12f + Mathf.Tan(a.magTilt))); var under = grab; under.p += dn * (pis ? .12f : .15f);
            var cq = G[R.s0] * Quaternion.Inverse(R.G0[R.s0]); var pouch = new Spot { p = P[R.s0] + cq * (new Vector3(-.125f, .05f, .165f) * R.unit), q = cq * Tn.Look(new Vector3(.62f, -.62f, .25f), new Vector3(.25f, 0, -1)) }; var back = GunQ * new Vector3(0, 0, -.06f); var rb = rack; rb.p += back; var sd = slap; sd.p += GunQ * new Vector3(0, -.07f, 0); var fr = rb; fr.p += GunQ * new Vector3(-.05f, .01f, -.02f); var t = hold; var no = Vector3.zero; c = Grab; ck = 1;
            if (f.empty ? r < .34f : r < .12f) { float k = f.empty ? Tn.K(r, .02f, .34f) : Tn.K(r, 0, .12f); t = Mix(hold, f.empty ? pouch : grab, k, new Vector3(-.05f, -.04f, 0)); ck = k; } else if (r < .24f) t = Mix(grab, under, Tn.K(r, .12f, .24f), no); else if (r < .34f) t = Mix(under, pouch, Tn.K(r, .24f, .34f), no); else if (r < .39f) t = pouch; else if (r < .54f) t = Mix(pouch, under, Tn.K(r, .39f, .54f), new Vector3(-.05f, .03f, .06f)); else if (r < .61f) t = Mix(under, grab, Tn.K(r, .54f, .61f), no); else if (r < .66f) { t = Mix(grab, sd, Tn.K(r, .61f, .66f), no); c = Open; } else if (r < .69f) { t = Mix(sd, slap, Tn.K(r, .66f, .69f), no); c = Open; }
            else if (f.empty && !a.bolt) { if (r < .78f) { t = Mix(slap, rack, Tn.K(r, .69f, .78f), new Vector3(-.06f, 0, 0)); } else if (r < .84f) t = Mix(rack, rb, Tn.K(r, .78f, .84f), no); else if (r < .87f) { t = Mix(rb, fr, Tn.K(r, .84f, .87f), no); c = Open; } else { float k = Tn.K(r, .87f, .99f); t = Mix(fr, hold, k, new Vector3(-.05f, -.03f, 0)); ck = 1 - k; } } else { float k = Tn.K(r, .69f, .88f); t = Mix(slap, hold, k, new Vector3(-.05f, -.02f, 0)); ck = 1 - k; c = Open; }
            // the magazine: out of the gun with the hand (an empty one falls by itself), hidden for a moment at the vest, and back in
            if (f.empty && r > .08f && r < .36f) Mag = 2; else if (r > .12f && r < .61f) { if (r > .345f && r < .385f) Mag = 2; else { Mag = 1; var g0 = Tn.Look(gf, gn); MagQ = t.q * Quaternion.Inverse(g0); MagP = t.p - MagQ * gpv; } }
            return t;
        }
        void Curl(MoveRig.Hand h, float[,] a, float[,] b, float k) { for (int i = 0; i < h.nf; i++) { float d = a[h.ff[i], h.fj[i]]; if (k > 0) d += (b[h.ff[i], h.fj[i]] - d) * k; L[h.fb[i]] = R.rot[h.fb[i]] * Tn.About(d, h.ax[i]); } }
        // shoulder, elbow and wrist reach for a place; the elbow points to the hint; the forearm takes most of the hand's twist
        void Arm(int s, Spot t, float along, float deep, Vector3 hint, float k)
        {
            var h = R.hand[s]; var q = t.q * h.inv; var wrist = t.p - q * (h.f * (h.len * along) + h.p * deep); Vector3 a = P[h.arm]; float l1 = Tn.Len(R.pos[h.fore]), l2 = Tn.Len(R.pos[h.hand]);
            // the shoulder comes along a little when the arm alone is too short
            { var c0 = P[h.clav]; float far = Tn.Len(wrist - a) / (l1 + l2); if (far > .90f) { var cr = Tn.Part(Tn.FromTo(a - c0, wrist - c0), Mathf.Clamp01((far - .90f) * 2.2f) * .30f * k); G[h.clav] = cr * G[h.clav]; L[h.clav] = Quaternion.Inverse(G[R.par[h.clav]]) * G[h.clav]; a = c0 + cr * (a - c0); G[h.arm] = cr * G[h.arm]; G[h.fore] = cr * G[h.fore]; G[h.hand] = cr * G[h.hand]; P[h.fore] = c0 + cr * (P[h.fore] - c0); P[h.hand] = c0 + cr * (P[h.hand] - c0); P[h.arm] = a; } }
            var d = wrist - a; float D = Mathf.Clamp(Tn.Len(d), .08f, (l1 + l2) * .995f); d = Tn.One(d); float cs = Mathf.Clamp((l1 * l1 + D * D - l2 * l2) / (2 * l1 * D), -1, 1); var hi = Tn.One(hint - d * Tn.Dot(hint, d)); var el = a + d * (cs * l1) + hi * (Mathf.Sqrt(1 - cs * cs) * l1); Vector3 b = P[h.fore], c = P[h.hand];
            var r1 = Tn.FromTo(b - a, el - a); var ga = r1 * G[h.arm]; var gf = r1 * G[h.fore]; var gh = r1 * G[h.hand]; var c1 = r1 * (c - b); var w = a + d * D; var r2 = Tn.FromTo(c1, w - el); gf = r2 * gf; gh = r2 * gh; var ax = Tn.One(w - el); var rel = q * Quaternion.Inverse(gh); float sn = rel.x * ax.x + rel.y * ax.y + rel.z * ax.z, m = Mathf.Sqrt(sn * sn + rel.w * rel.w); if (m > 1e-5f) { m = rel.w < 0 ? -m : m; var tw = new Quaternion(ax.x * sn / m, ax.y * sn / m, ax.z * sn / m, rel.w / m); gf = Tn.Part(tw, .6f) * gf; }
            if (k < 1) { ga = Tn.Mix(G[h.arm], ga, k); gf = Tn.Mix(G[h.fore], gf, k); q = Tn.Mix(G[h.hand], q, k); } G[h.arm] = ga; G[h.fore] = gf; G[h.hand] = q; P[h.fore] = el; P[h.hand] = w; L[h.arm] = Quaternion.Inverse(G[R.par[h.arm]]) * ga; L[h.fore] = Quaternion.Inverse(ga) * gf; L[h.hand] = Quaternion.Inverse(gf) * q;
        }
    }
}
