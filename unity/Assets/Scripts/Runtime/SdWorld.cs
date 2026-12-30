// The street of SEVEN DOORS as the game feels it: what stops people and bullets, floors and stairs, the ways through it, the names of
// the places. Plain arithmetic without Unity's physics, so the same code also runs on a computer without Unity, where whole matches are
// played in seconds to see whether they are fair and long enough (tools/doors).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TorchTag
{
    public enum SdMat { Stone, Metal, Wood, Cloth, Dirt, Glass }
    public class SdPlace { public string name; public Vector3 lo, hi; public bool Has(Vector3 p) => p.x >= lo.x && p.x <= hi.x && p.y >= lo.y - .1f && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z; }
    public class SdDoor { public int n; public Vector3 p, o, hingeA, hingeB; public float w, h; public readonly Vector3[] lamp = new Vector3[6]; public Vector3 Front => p + o * 1.15f; }
    public struct SdStart { public int team; public Vector3 p; public float yaw; }

    public class SdWorld
    {
        struct Solid { public Vector3 c, h, ax, ay, az, lo, hi; public float y0, y1; public int dir; public byte mat, flags; public bool ramp, flat; public float reach; }
        Solid[] S; public SdPlace[] places; public SdDoor[] doors; public SdStart[] starts; public int Count => S.Length;
        public const float R = .30f, Tall = 1.78f, Low = 1.18f, Step = .43f;
        // how far this map goes, and places the game asks for by name (x, y, z, turn): "gold", "tea0", ...
        public float X0 = -25, X1 = 25, Z0 = -12.5f, Z1 = 15; readonly Dictionary<string, Vector3> spot = new Dictionary<string, Vector3>(); readonly Dictionary<string, float> turn = new Dictionary<string, float>(); public Vector3 Spot(string n) => spot.TryGetValue(n, out var v) ? v : Vector3.zero; public float SpotYaw(string n) => turn.TryGetValue(n, out float v) ? v : 0; public bool HasSpot(string n) => spot.ContainsKey(n);
        // solids near a place, for walking (2 metre squares)
        const float G = 2; int GX, GZ; int[][] near;
        static string Str(BinaryReader r) { int n = r.ReadByte(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
        static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        public static SdWorld Read(byte[] raw)
        {
            var w = new SdWorld(); using (var r = new BinaryReader(new MemoryStream(raw)))
            {
                if (Str(r) != "SDW1") throw new Exception("street file"); int n = r.ReadUInt16(); w.S = new Solid[n];
                for (int i = 0; i < n; i++)
                {
                    var s = new Solid { ramp = r.ReadByte() == 1, mat = r.ReadByte(), flags = r.ReadByte(), c = V(r), h = V(r) }; var a = V(r); var b = V(r); var c = V(r);
                    if (s.ramp) { s.y0 = a.x; s.y1 = a.y; s.dir = (int)a.z; s.lo = new Vector3(s.c.x - s.h.x, 0, s.c.z - s.h.z); s.hi = new Vector3(s.c.x + s.h.x, Mathf.Max(s.y0, s.y1), s.c.z + s.h.z); s.ax = new Vector3(1, 0, 0); s.ay = Vector3.up; s.az = new Vector3(0, 0, 1); }
                    else { s.ax = a; s.ay = b; s.az = c; var e = new Vector3(Mathf.Abs(a.x) * s.h.x + Mathf.Abs(b.x) * s.h.y + Mathf.Abs(c.x) * s.h.z, Mathf.Abs(a.y) * s.h.x + Mathf.Abs(b.y) * s.h.y + Mathf.Abs(c.y) * s.h.z, Mathf.Abs(a.z) * s.h.x + Mathf.Abs(b.z) * s.h.y + Mathf.Abs(c.z) * s.h.z); s.lo = s.c - e; s.hi = s.c + e; }
                    s.flat = s.ay.y > .999f; s.reach = Mathf.Sqrt(s.h.x * s.h.x + s.h.z * s.h.z); w.S[i] = s;
                }
                w.places = new SdPlace[r.ReadByte()]; for (int i = 0; i < w.places.Length; i++) w.places[i] = new SdPlace { name = Str(r), lo = V(r), hi = V(r) };
                w.doors = new SdDoor[r.ReadByte()]; for (int i = 0; i < w.doors.Length; i++) { var d = new SdDoor { n = r.ReadByte(), p = V(r), o = V(r), w = r.ReadSingle(), h = r.ReadSingle(), hingeA = V(r), hingeB = V(r) }; for (int k = 0; k < 6; k++) d.lamp[k] = V(r); w.doors[i] = d; }
                w.starts = new SdStart[r.ReadByte()]; for (int i = 0; i < w.starts.Length; i++) w.starts[i] = new SdStart { team = r.ReadByte(), p = V(r), yaw = r.ReadSingle() };
                if (r.BaseStream.Position < r.BaseStream.Length) { r.ReadBytes(4); w.X0 = r.ReadSingle(); w.X1 = r.ReadSingle(); w.Z0 = r.ReadSingle(); w.Z1 = r.ReadSingle(); int k = r.ReadByte(); while (k-- > 0) { string s = Str(r); w.spot[s] = V(r); w.turn[s] = r.ReadSingle(); } }
            }
            int GX = w.GX = (int)((w.X1 - w.X0 + 4) / G) + 1, GZ = w.GZ = (int)((w.Z1 - w.Z0 + 4.5f) / G) + 1; w.near = new int[GX * GZ][]; w.NX = Mathf.RoundToInt((w.X1 - w.X0) / C); w.NZ = Mathf.CeilToInt((w.Z1 - w.Z0) / C); w.shown = Named(w);
            var list = new List<int>(); for (int z = 0; z < GZ; z++) for (int x = 0; x < GX; x++)
                {
                    list.Clear(); float x0 = w.X0 - 2 + x * G - .6f, z0 = w.Z0 - 2.5f + z * G - .6f, x1 = x0 + G + 1.2f, z1 = z0 + G + 1.2f; for (int i = 0; i < w.S.Length; i++) { ref var s = ref w.S[i]; if ((s.flags & 1) != 0 && s.hi.x > x0 && s.lo.x < x1 && s.hi.z > z0 && s.lo.z < z1) list.Add(i); } w.near[z * GX + x] = list.ToArray();
                }
            return w;
        }
        int[] Near(float x, float z) => near[Mathf.Clamp((int)((z - Z0 + 2.5f) / G), 0, GZ - 1) * GX + Mathf.Clamp((int)((x - X0 + 2) / G), 0, GX - 1)];
        static float RampAt(ref Solid s, float x, float z) { float k = s.dir == 0 ? (x - s.lo.x) / (s.hi.x - s.lo.x) : s.dir == 1 ? (s.hi.x - x) / (s.hi.x - s.lo.x) : s.dir == 2 ? (z - s.lo.z) / (s.hi.z - s.lo.z) : (s.hi.z - z) / (s.hi.z - s.lo.z); return s.y0 + (s.y1 - s.y0) * Mathf.Clamp01(k); }

        /* ---------- walking ---------- */
        // the floor under somebody: the highest one he can stand on that is not higher than 'up' above his feet
        public float Floor(Vector3 p, float up, float r, out int mat)
        {
            float best = 0; mat = (int)SdMat.Stone; float lim = p.y + up; foreach (int i in Near(p.x, p.z))
            {
                ref var s = ref S[i]; if (s.ramp) { if (p.x < s.lo.x - r || p.x > s.hi.x + r || p.z < s.lo.z || p.z > s.hi.z) continue; float y = RampAt(ref s, p.x, p.z); if (y <= lim && y > best) { best = y; mat = s.mat; } continue; }
                float t = s.hi.y; if (t > lim || t <= best) continue; float dx = p.x - s.c.x, dz = p.z - s.c.z, u = dx * s.ax.x + dz * s.ax.z, v = dx * s.az.x + dz * s.az.z; if (Mathf.Abs(u) < s.h.x + r && Mathf.Abs(v) < s.h.z + r) { best = t; mat = s.mat; }
            }
            return best;
        }
        // pushes somebody out of walls. Things not higher than a step are stepped on, things above the head don't matter
        public Vector3 Out(Vector3 p, float r, float tall, float step, out bool touched)
        {
            touched = false; for (int pass = 0; pass < 3; pass++)
            {
                bool any = false; foreach (int i in Near(p.x, p.z))
                {
                    ref var s = ref S[i]; float dx, dz; if (s.ramp)
                    {
                        // the side of a flight of stairs is a wall where the stairs are higher than a step
                        if (p.x < s.lo.x - r || p.x > s.hi.x + r || p.z < s.lo.z - r || p.z > s.hi.z + r) continue; float cx = Mathf.Clamp(p.x, s.lo.x, s.hi.x), cz = Mathf.Clamp(p.z, s.lo.z, s.hi.z); if (RampAt(ref s, cx, cz) <= p.y + step) continue; dx = p.x - cx; dz = p.z - cz; float q = dx * dx + dz * dz; if (q > r * r) continue;
                        if (q > 1e-8f) { q = Mathf.Sqrt(q); p.x = cx + dx / q * r; p.z = cz + dz / q * r; } else { float a = p.z - s.lo.z, b = s.hi.z - p.z; if (a < b) p.z = s.lo.z - r; else p.z = s.hi.z + r; } any = touched = true; continue;
                    }
                    if (s.hi.y <= p.y + step || s.lo.y >= p.y + tall) continue; dx = p.x - s.c.x; dz = p.z - s.c.z; if (dx * dx + dz * dz > (s.reach + r) * (s.reach + r)) continue;
                    float u = dx * s.ax.x + dz * s.ax.z, v = dx * s.az.x + dz * s.az.z, cu = Mathf.Clamp(u, -s.h.x, s.h.x), cv = Mathf.Clamp(v, -s.h.z, s.h.z), du = u - cu, dv = v - cv, d2 = du * du + dv * dv; if (d2 >= r * r) continue;
                    if (d2 > 1e-8f) { float d = Mathf.Sqrt(d2), k = (r - d) / d; du *= k; dv *= k; } else { float a = s.h.x - Mathf.Abs(u) + r, b = s.h.z - Mathf.Abs(v) + r; if (a < b) { du = u < 0 ? -a : a; dv = 0; } else { dv = v < 0 ? -b : b; du = 0; } }
                    p.x += du * s.ax.x + dv * s.az.x; p.z += du * s.ax.z + dv * s.az.z; any = touched = true;
                }
                if (!any) break;
            }
            p.x = Mathf.Clamp(p.x, X0 + r, X1 - r); p.z = Mathf.Clamp(p.z, Z0 + r, Z1 - r); return p;
        }
        // is there room for somebody of this height here?
        public bool Free(Vector3 p, float r, float tall) { foreach (int i in Near(p.x, p.z)) { ref var s = ref S[i]; if (s.ramp) { if (p.x > s.lo.x - r * .5f && p.x < s.hi.x + r * .5f && p.z > s.lo.z - r && p.z < s.hi.z + r && RampAt(ref s, Mathf.Clamp(p.x, s.lo.x, s.hi.x), Mathf.Clamp(p.z, s.lo.z, s.hi.z)) > p.y + Step) return false; continue; } if (s.hi.y <= p.y + Step || s.lo.y >= p.y + tall) continue; float dx = p.x - s.c.x, dz = p.z - s.c.z, u = Mathf.Abs(dx * s.ax.x + dz * s.ax.z) - s.h.x, v = Mathf.Abs(dx * s.az.x + dz * s.az.z) - s.h.z; u = Mathf.Max(0, u); v = Mathf.Max(0, v); if (u * u + v * v < r * r) return false; } return true; }
        // one move of one person: along walls, up steps and stairs, down to the floor, jumping and falling
        public void Go(ref Vector3 p, ref float vy, ref bool air, Vector3 d, float tall, float dt, out float landed, out int mat)
        {
            landed = 0; float len = Mathf.Sqrt(d.x * d.x + d.z * d.z); int n = Mathf.Clamp((int)(len / .14f) + 1, 1, 8); float step = air ? .16f : Step;
            for (int k = 0; k < n; k++) { p.x += d.x / n; p.z += d.z / n; p = Out(p, R, tall, step, out _); if (!air) { float f = Floor(p, Step, .12f, out _); if (f > p.y) p.y = f; } }
            float fl = Floor(p, air ? .2f : Step, .14f, out mat);
            if (!air) { if (fl >= p.y - Step - .02f) { p.y = fl; vy = 0; } else { air = true; vy = 0; } }
            if (air) { vy -= 15.5f * dt; float y = p.y + vy * dt; if (vy > 0 && !Free(new Vector3(p.x, y, p.z), R * .8f, tall)) { vy = 0; y = p.y; } if (vy <= 0 && y <= fl) { landed = -vy; y = fl; air = false; vy = 0; } p.y = y; }
        }

        /* ---------- bullets and looks ---------- */
        public SdShell Shell;       // the surfaces as they are drawn: bullets and looks (mask 2) end there; the boxes are for walking and for the camera
        public bool Ray(Vector3 o, Vector3 d, float far, out float t, out Vector3 n, out int mat, int mask = 2)
        {
            if (mask == 2 && Shell != null) return Shell.Ray(o, d, far, out t, out n, out mat);
            t = far; n = -d; mat = 0; bool any = false; float ix = 1 / (Mathf.Abs(d.x) < 1e-7f ? 1e-7f : d.x), iy = 1 / (Mathf.Abs(d.y) < 1e-7f ? 1e-7f : d.y), iz = 1 / (Mathf.Abs(d.z) < 1e-7f ? 1e-7f : d.z);
            for (int i = 0; i < S.Length; i++)
            {
                ref var s = ref S[i]; if ((s.flags & mask) == 0) continue;
                float a = (s.lo.x - o.x) * ix, b = (s.hi.x - o.x) * ix, t0 = a < b ? a : b, t1 = a < b ? b : a; a = (s.lo.y - o.y) * iy; b = (s.hi.y - o.y) * iy; float u0 = a < b ? a : b, u1 = a < b ? b : a; if (u0 > t0) t0 = u0; if (u1 < t1) t1 = u1; a = (s.lo.z - o.z) * iz; b = (s.hi.z - o.z) * iz; u0 = a < b ? a : b; u1 = a < b ? b : a; if (u0 > t0) t0 = u0; if (u1 < t1) t1 = u1; if (t1 < 0 || t0 > t1 || t0 >= t) continue;
                if (s.ramp) { if (Wedge(ref s, o, d, t, out float w, out var wn)) { t = w; n = wn; mat = s.mat; any = true; } continue; }
                var q = o - s.c; float px = q.x * s.ax.x + q.y * s.ax.y + q.z * s.ax.z, py = q.x * s.ay.x + q.y * s.ay.y + q.z * s.ay.z, pz = q.x * s.az.x + q.y * s.az.y + q.z * s.az.z, dx = d.x * s.ax.x + d.y * s.ax.y + d.z * s.ax.z, dy = d.x * s.ay.x + d.y * s.ay.y + d.z * s.ay.z, dz = d.x * s.az.x + d.y * s.az.y + d.z * s.az.z;
                float e0 = -1e9f, e1 = 1e9f; int ax = 0; float sg = 1; if (!Slab(px, dx, s.h.x, 0, ref e0, ref e1, ref ax, ref sg) || !Slab(py, dy, s.h.y, 1, ref e0, ref e1, ref ax, ref sg) || !Slab(pz, dz, s.h.z, 2, ref e0, ref e1, ref ax, ref sg)) continue; if (e0 <= 1e-4f || e0 >= t) continue; t = e0; n = (ax == 0 ? s.ax : ax == 1 ? s.ay : s.az) * sg; mat = s.mat; any = true;
            }
            return any;
        }
        static bool Slab(float p, float d, float h, int k, ref float e0, ref float e1, ref int ax, ref float sg) { if (Mathf.Abs(d) < 1e-7f) return Mathf.Abs(p) <= h; float a = (-h - p) / d, b = (h - p) / d; float s = -1; if (a > b) { float q = a; a = b; b = q; s = 1; } if (a > e0) { e0 = a; ax = k; sg = s; } if (b < e1) e1 = b; return e0 <= e1; }
        static bool Wedge(ref Solid s, Vector3 o, Vector3 d, float far, out float t, out Vector3 n)
        {
            t = 0; n = Vector3.up; float e0 = -1e9f, e1 = 1e9f; float sl = (s.y1 - s.y0) / ((s.dir < 2 ? s.hi.x - s.lo.x : s.hi.z - s.lo.z) + 1e-6f) * (s.dir == 1 || s.dir == 3 ? -1 : 1); var up = s.dir < 2 ? new Vector3(-sl, 1, 0) : new Vector3(0, 1, -sl); var at = s.dir < 2 ? new Vector3(s.lo.x, s.dir == 0 ? s.y0 : s.y1, 0) : new Vector3(0, s.dir == 2 ? s.y0 : s.y1, s.lo.z);
            var N = nv; N[0] = new Vector3(-1, 0, 0); N[1] = new Vector3(1, 0, 0); N[2] = new Vector3(0, 0, -1); N[3] = new Vector3(0, 0, 1); N[4] = up; var P = pv; P[0] = s.lo; P[1] = s.hi; P[2] = s.lo; P[3] = s.hi; P[4] = at;
            for (int i = 0; i < 5; i++) { float dn = Vector3.Dot(N[i], d), di = Vector3.Dot(N[i], P[i] - o); if (Mathf.Abs(dn) < 1e-7f) { if (di < 0) return false; continue; } float k = di / dn; if (dn < 0) { if (k > e0) { e0 = k; n = N[i]; } } else if (k < e1) e1 = k; if (e0 > e1) return false; }
            if (e0 <= 1e-4f || e0 >= far) return false; t = e0; n = n.normalized; return true;
        }
        static readonly Vector3[] nv = new Vector3[5], pv = new Vector3[5];
        public bool Sees(Vector3 a, Vector3 b) { var d = b - a; float l = d.magnitude; return l < .05f || !Ray(a, d * (1 / l), l - .02f, out _, out _, out _); }
        static readonly string[] On = { "the terrace", "the stairs to the terrace", "the porch of the old house", "the road", "the roof of the ice factory", "the stairs to the roof", "the big boat", "the west boat", "the east boat", "the dock", "the harbour road" }, AtThe = { "the auto stand", "the building site", "the west end", "the east end", "the containers", "the harbour office", "the cold store", "the harbour gate", "the fish market" };
        string shown = "the road"; static string Named(SdWorld w) => w.X1 > 30 ? "the harbour road" : "the road"; public bool Harbour => X1 > 30;
        // "on the terrace", "in the tea shop"
        public string Where(Vector3 p) { string s = Place(p); return (s == "the water lorry" ? "beside " : Array.IndexOf(On, s) >= 0 ? "on " : Array.IndexOf(AtThe, s) >= 0 ? "at " : "in ") + s; }
        public string Place(Vector3 p) { foreach (var q in places) if (q.Has(p)) return q.name; return shown; }

        /* ---------- the ways through the street ---------- */
        const float C = .4f; int NX, NZ; int[] first; readonly List<Vector3> node = new List<Vector3>(); readonly List<int> cellOf = new List<int>(); int[] link, more; float[] tight; public int Nodes => node.Count; public Vector3 NodeAt(int i) => node[i];
        static readonly int[] DX = { 1, 0, -1, 0, 1, -1, -1, 1 }, DZ = { 0, 1, 0, -1, 1, 1, -1, -1 };
        public void Map()
        {
            first = new int[NX * NZ]; for (int i = 0; i < first.Length; i++) first[i] = -1; var next = new List<int>(); node.Clear(); cellOf.Clear(); var ys = new List<float>();
            for (int z = 0; z < NZ; z++) for (int x = 0; x < NX; x++)
                {
                    var p = new Vector3(X0 + (x + .5f) * C, 0, Z0 + (z + .5f) * C); if (p.x > X1 - .2f || p.z > Z1 - .2f) continue; ys.Clear(); ys.Add(0); foreach (int i in Near(p.x, p.z)) { ref var s = ref S[i]; float y; if (s.ramp) { if (p.x < s.lo.x || p.x > s.hi.x || p.z < s.lo.z || p.z > s.hi.z) continue; y = RampAt(ref s, p.x, p.z); } else { float dx = p.x - s.c.x, dz = p.z - s.c.z; if (Mathf.Abs(dx * s.ax.x + dz * s.ax.z) > s.h.x || Mathf.Abs(dx * s.az.x + dz * s.az.z) > s.h.z) continue; y = s.hi.y; } if (y < 6 && !ys.Contains(y)) ys.Add(y); }
                    ys.Sort(); float last = -9; for (int k = ys.Count - 1; k >= 0; k--) { if (last > -9 && last - ys[k] < .3f) continue; var q = new Vector3(p.x, ys[k], p.z); q.y = Mathf.Max(q.y, Floor(q, Step, .1f, out _)); if (last > -9 && last - q.y < .3f || !Free(q, R - .02f, Tall)) continue; last = q.y; next.Add(first[z * NX + x]); first[z * NX + x] = node.Count; node.Add(q); cellOf.Add(z * NX + x); }
                }
            int n = node.Count; more = next.ToArray(); link = new int[n * 8]; for (int i = 0; i < link.Length; i++) link[i] = -1;
            for (int i = 0; i < n; i++) { int c = cellOf[i], x = c % NX, z = c / NX; for (int k = 0; k < 8; k++) { int X = x + DX[k], Z = z + DZ[k]; if (X < 0 || Z < 0 || X >= NX || Z >= NZ) continue; float bd = 9; for (int j = first[Z * NX + X]; j >= 0; j = more[j]) { float dy = Mathf.Abs(node[j].y - node[i].y); if (dy > Step || dy >= bd) continue; var m = (node[i] + node[j]) * .5f; m.y = Mathf.Max(node[i].y, node[j].y); if (!Free(m, R - .04f, Tall)) continue; link[i * 8 + k] = j; bd = dy; } } }
            // no cutting of corners: a slanted step needs both straight ones
            for (int i = 0; i < n; i++) { for (int k = 4; k < 8; k++) { int a = k == 4 ? 0 : k == 5 ? 2 : k == 6 ? 2 : 0, b = k == 4 ? 1 : k == 5 ? 1 : k == 6 ? 3 : 3; if (link[i * 8 + a] < 0 || link[i * 8 + b] < 0) link[i * 8 + k] = -1; } }
            tight = new float[n]; for (int i = 0; i < n; i++) { int c = 0; for (int k = 0; k < 8; k++) if (link[i * 8 + k] >= 0) c++; tight[i] = c == 8 ? 0 : .35f; }
            // only what can be walked to from the start counts
            var see = new bool[n]; var st = new Stack<int>(); foreach (var s in starts) { int i = Closest(s.p); if (i >= 0 && !see[i]) { see[i] = true; st.Push(i); } } while (st.Count > 0) { int i = st.Pop(); for (int k = 0; k < 8; k++) { int j = link[i * 8 + k]; if (j >= 0 && !see[j]) { see[j] = true; st.Push(j); } } } open = see; g = new float[n]; from = new int[n]; stamp = new int[n]; heap = new int[n * 8 + 16]; key = new float[n * 8 + 16]; good.Clear(); for (int i = 0; i < n; i++) if (see[i]) good.Add(i);
        }
        bool[] open; float[] g; int[] from, stamp; int mark; int[] heap; float[] key; int hn; public readonly List<int> good = new List<int>();
        public int Closest(Vector3 p)
        {
            int best = -1; float bd = 1e9f; int cx = (int)((p.x - X0) / C), cz = (int)((p.z - Z0) / C); for (int r = 0; r < 6 && (best < 0 || bd >= 60); r++) for (int z = cz - r; z <= cz + r; z++) for (int x = cx - r; x <= cx + r; x++) { if (x < 0 || z < 0 || x >= NX || z >= NZ || Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) != r) continue; for (int j = first[z * NX + x]; j >= 0; j = more[j]) { if (open != null && !open[j]) continue; float dy = Mathf.Abs(node[j].y - p.y); float d = (node[j] - p).sqrMagnitude + dy * dy * 8 + (dy > 1.3f ? 60 : 0); if (d < bd) { bd = d; best = j; } } } return best;
        }
        void Push(int i, float k) { int c = hn++; while (c > 0) { int p = (c - 1) >> 1; if (key[p] <= k) break; heap[c] = heap[p]; key[c] = key[p]; c = p; } heap[c] = i; key[c] = k; }
        int Pop(out float k) { int r = heap[0]; k = key[0]; int l = heap[--hn]; float lk = key[hn]; int c = 0; while (true) { int a = c * 2 + 1; if (a >= hn) break; if (a + 1 < hn && key[a + 1] < key[a]) a++; if (key[a] >= lk) break; heap[c] = heap[a]; key[c] = key[a]; c = a; } heap[c] = l; key[c] = lk; return r; }
        // the way from a to b, as few corners as possible. danger: makes places dearer (a way round somebody's guns). Returns its length, -1: none
        public float Path(Vector3 a, Vector3 b, List<Vector3> way, Func<int, float> danger = null)
        {
            way.Clear(); int s = Closest(a), e = Closest(b); if (s < 0 || e < 0) return -1; mark++; hn = 0; var goal = node[e]; g[s] = 0; from[s] = -1; stamp[s] = mark; Push(s, 0); int guard = 0; bool ok = false;
            while (hn > 0 && guard++ < 90000)
            {
                int i = Pop(out float k); if (i == e) { ok = true; break; } var p = node[i]; float gi = g[i]; { float hx0 = goal.x - p.x, hz0 = goal.z - p.z; if (k > gi + Mathf.Sqrt(hx0 * hx0 + hz0 * hz0) + .01f) continue; }
                for (int q = 0; q < 8; q++) { int j = link[i * 8 + q]; if (j < 0) continue; float c = gi + (q < 4 ? C : C * 1.4142f) + tight[j] * C + (danger != null ? danger(j) * C : 0); if (stamp[j] == mark && c >= g[j] - 1e-4f) continue; stamp[j] = mark; g[j] = c; from[j] = i; var o = node[j]; float hx = goal.x - o.x, hz = goal.z - o.z; if (hn < heap.Length - 1) Push(j, c + Mathf.Sqrt(hx * hx + hz * hz)); }
            }
            if (!ok) return -1; raw.Clear(); for (int i = e; i >= 0; i = from[i]) raw.Add(node[i]); raw.Reverse(); float len = 0; for (int i = 1; i < raw.Count; i++) len += (raw[i] - raw[i - 1]).magnitude; int at = 0; way.Add(raw[0]); while (at < raw.Count - 1) { int to = at + 1, far = Mathf.Min(raw.Count - 1, at + 26); for (int j = far; j > at + 1; j--) if (Line(raw[at], raw[j])) { to = j; break; } way.Add(raw[to]); at = to; } return len;
        }
        readonly List<Vector3> raw = new List<Vector3>(); public float LastCost(Vector3 b) { int e = Closest(b); return e >= 0 && stamp[e] == mark ? g[e] : -1; }
        // can one walk straight from a to b?
        public bool Line(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dz = b.z - a.z, l = Mathf.Sqrt(dx * dx + dz * dz); int n = Mathf.Max(1, (int)(l / .22f)); var p = a; for (int i = 1; i <= n; i++) { p.x = a.x + dx * i / n; p.z = a.z + dz * i / n; float f = Floor(p, Step, .12f, out _); if (Mathf.Abs(f - p.y) > Step + .01f) return false; p.y = f; if (!Free(p, R + .03f, Tall)) return false; } return Mathf.Abs(p.y - b.y) < .5f;
        }
        public Vector3 Somewhere(System.Random r) => node[good[r.Next(good.Count)]];
    }
}
