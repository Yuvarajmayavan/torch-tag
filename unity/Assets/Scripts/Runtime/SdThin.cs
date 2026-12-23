// A gun is made of up to thirty thousand small triangles: right in front of your own eye, wasted in the hands of somebody across the street.
// Corners that lie closer together than a few millimetres become one, what is flattened to nothing goes. A gun keeps its outline and its
// colours with a fifth of the work, eight times in every picture. Any gun, also your own from Gun Studio.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public static class SdThin
    {
        // most: how many triangles are fine. The lists are changed in place
        public static void Make(List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t, int most = 7000)
        {
            if (t.Count / 3 <= most) return; float cell = .0042f; List<Vector3> v1 = null, n1 = null; List<Color> c1 = null; List<int> t1 = null;
            for (int go = 0; go < 4; go++) { v1 = new List<Vector3>(v); n1 = new List<Vector3>(n); c1 = new List<Color>(c); t1 = new List<int>(t); Once(v1, n1, c1, t1, cell); float over = t1.Count / 3f / most; if (over <= 1.06f) break; cell *= Mathf.Clamp(Mathf.Pow(over, .75f), 1.08f, 2); }
            v.Clear(); v.AddRange(v1); n.Clear(); n.AddRange(n1); c.Clear(); c.AddRange(c1); t.Clear(); t.AddRange(t1);
        }
        static int Low(float x) => (int)System.Math.Floor(x);
        static int Third(float x) => x > .5f ? 2 : x < -.5f ? 0 : 1;
        static void Once(List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t, float cell)
        {
            int N = v.Count; float f = 1 / cell; var box = new Dictionary<long, int>(N / 3 + 16); var mid = new List<Vector3>(N / 3 + 16); var many = new List<int>(N / 3 + 16); var of = new int[N]; var gr = new Dictionary<long, int>(N / 2 + 16); var gb = new List<int>(N / 2 + 16); var gn = new List<Vector3>(N / 2 + 16); var gc = new List<Color>(N / 2 + 16);
            for (int i = 0; i < N; i++)
            {
                var p = v[i]; long k = ((long)(Low(p.x * f) + 500000) << 40) | ((long)(Low(p.y * f) + 500000) << 20) | (long)(Low(p.z * f) + 500000); if (!box.TryGetValue(k, out int b)) { b = mid.Count; box[k] = b; mid.Add(Vector3.zero); many.Add(0); } mid[b] += p; many[b]++;
                // corners on the same side of an edge and of the same colour go together
                var q = n[i]; var w = c[i]; long g = ((long)b << 24) | (long)((Third(q.x) * 9 + Third(q.y) * 3 + Third(q.z)) << 16) | (long)((int)(w.r * 15) << 8 | (int)(w.g * 15) << 4 | (int)(w.b * 15)); if (!gr.TryGetValue(g, out int o)) { o = gb.Count; gr[g] = o; gb.Add(b); gn.Add(Vector3.zero); gc.Add(w); } gn[o] += q; of[i] = o;
            }
            var seen = new HashSet<long>(); int m = 0; for (int i = 0; i + 2 < t.Count; i += 3)
            {
                int a = of[t[i]], b = of[t[i + 1]], d = of[t[i + 2]], x = gb[a], y = gb[b], z = gb[d]; if (x == y || y == z || x == z) continue;
                // the same triangle again (both faces of a thin plate stay)
                long lo = Mathf.Min(x, Mathf.Min(y, z)), hi = Mathf.Max(x, Mathf.Max(y, z)), me = (long)x + y + z - lo - hi; bool turn = (x < y ? 1 : 0) + (y < z ? 1 : 0) + (z < x ? 1 : 0) == 2; long k = (hi * 2097152 + me) * 2097152 + lo; if (turn) k = -k - 1; if (!seen.Add(k)) continue; t[m++] = a; t[m++] = b; t[m++] = d;
            }
            t.RemoveRange(m, t.Count - m); v.Clear(); n.Clear(); c.Clear(); for (int i = 0; i < gb.Count; i++) { int b = gb[i]; v.Add(mid[b] / many[b]); n.Add(gn[i].normalized); c.Add(gc[i]); }
        }
    }
}
