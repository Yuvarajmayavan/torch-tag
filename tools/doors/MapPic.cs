// What kind of floor lies where, for the small map: MapPic world.bytes out.raw   (12 dots a metre, 54 x 31.5 m, middle x 0, z 1.25)
using System; using System.IO; using UnityEngine; using TorchTag;
static class MapPic
{
    static void Main(string[] a)
    {
        var w = SdWorld.Read(File.ReadAllBytes(a[0])); w.Map(); const int S = 12; int nx = 54 * S, nz = (int)(31.5f * S); var o = new byte[nx * nz * 2]; foreach (var q in w.places) Console.WriteLine($"{q.name}: {q.lo.x:0.0} {q.lo.y:0.0} {q.lo.z:0.0} .. {q.hi.x:0.0} {q.hi.y:0.0} {q.hi.z:0.0}");
        var good = new System.Collections.Generic.List<Vector3>(); foreach (int i in w.good) good.Add(w.NodeAt(i)); var cell = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Vector3>>(); int C(float x, float z) => (int)Mathf.Floor(x + 40) * 200 + (int)Mathf.Floor(z + 40); foreach (var q in good) { int c = C(q.x, q.z); if (!cell.TryGetValue(c, out var l)) cell[c] = l = new System.Collections.Generic.List<Vector3>(); l.Add(q); }
        bool Reach(Vector3 q, float r) { for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) if (cell.TryGetValue(C(q.x + i, q.z + j), out var l)) foreach (var n in l) { var d = n - q; if (Mathf.Abs(d.y) < .5f && d.x * d.x + d.z * d.z < r * r) return true; } return false; }
        bool In(Vector3 p) { if (!w.Ray(p + Vector3.up * .4f, Vector3.up, 9, out float t, out _, out _, 3)) return false; return t < 5; }
        for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
        {
            float x = -27 + (i + .5f) / S, z = 1.25f - 15.75f + (j + .5f) / S; if (x < -25 || x > 25 || z < -12.5f || z > 15) continue; int k = (j * nx + i) * 2; var p = new Vector3(x, .9f, z); float y = w.Floor(p, .15f, .02f, out _); if (y > -.5f && y < 1.05f) { var q = new Vector3(x, y + .02f, z); if (w.Free(q, .03f, 1.2f) && Reach(q, .62f)) { bool inn = In(q); o[k] = (byte)(inn ? 3 : y < .06f ? 1 : 2); } }
            p.y = 4.3f; y = w.Floor(p, .15f, .02f, out _); if (y > .5f && y < 4.4f) { var q = new Vector3(x, y + .02f, z); if (w.Free(q, .03f, 1.2f) && !In(q)) { float h = y; if (Reach(q, .75f)) o[k + 1] = (byte)(h > 2.8f ? 4 : 5); } }
        }
        File.WriteAllBytes(a[1], o); Console.WriteLine(nx + " x " + nz);
    }
}
