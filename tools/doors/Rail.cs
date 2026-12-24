// The rail of the terrace stairs: does it hold somebody who walks up not quite straight, can he jump over it, is the way still open for computer players?
using System; using System.IO; using UnityEngine; using TorchTag;
static class RailT
{
    static void Main(string[] a)
    {
        var w = SdWorld.Read(File.ReadAllBytes(a[0])); w.Map(); int bad = 0;
        foreach (int s in new[] { -1, 1 }) for (float z0 = -8.25f; z0 <= -7.55f; z0 += .1f) for (int ang = -60; ang <= 60; ang += 5)
        {
            var p = new Vector3(s * 15.0f, .05f, z0); if (s > 0) p.x = 14.75f; float vy = 0; bool air = false; float A = ang * Mathf.Deg2Rad; bool on = false; float top = 0; for (int i = 0; i < 1200; i++) { bool first = Mathf.Abs(p.x) > 13.55f; var d = first ? new Vector3(-s, 0, (z0 - p.z) * 2) : new Vector3(-s * Mathf.Cos(A), 0, Mathf.Sin(A)); w.Go(ref p, ref vy, ref air, d * (4.4f / 60), 1.78f, 1 / 60f, out _, out _); top = Math.Max(top, p.y); if (p.y > 1.2f) on = true; if (Mathf.Abs(p.x) < 9.0f) break; if (on && p.y < 1) break; }
            if (p.y < 3.3f) { bad++; if (bad < 8) Console.WriteLine("fell or stuck: side " + s + " start z " + z0.ToString("0.00") + " angle " + ang + " at " + p + " highest " + top); }
        }
        Console.WriteLine("walks up not quite straight, not arrived: " + bad);
        foreach (int s in new[] { -1, 1 }) foreach (int dz in new[] { -1, 1 }) { var p = new Vector3(s * 11.5f, 0, -7.9f); p.y = w.Floor(p + Vector3.up * 3, 5, .1f, out _); float y0 = p.y, vy = 0; bool air = false; for (int i = 0; i < 90; i++) { if (i == 12) { air = true; vy = 5.6f; } w.Go(ref p, ref vy, ref air, new Vector3(0, 0, dz * 4.4f / 60), 1.78f, 1 / 60f, out _, out _); } Console.WriteLine("jump over the rail: side " + s + (dz < 0 ? " back" : " front") + " from " + y0.ToString("0.0") + " m to " + p + (Mathf.Abs(p.z + 7.9f) > 1 ? "  over" : "  NOT over")); }
        foreach (int s in new[] { -1, 1 }) foreach (bool up in new[] { true, false }) { var way = new System.Collections.Generic.List<Vector3>(); var lo = new Vector3(s * 12, .1f, -2); var hi = new Vector3(s * 3, 3.6f, -7.5f); float ok = w.Path(up ? lo : hi, up ? hi : lo, way); float l = 0, m = 0; for (int i = 1; i < way.Count; i++) { l += (way[i] - way[i - 1]).magnitude; if (Mathf.Abs(way[i].x) > 9.4f && Mathf.Abs(way[i].x) < 13.6f && way[i].y > .5f) m = Math.Max(m, Mathf.Abs(way[i].z + 7.9f)); } Console.WriteLine("way " + (up ? "up" : "down") + " side " + s + ": " + ok + " " + way.Count + " points " + l.ToString("0") + " m, farthest from the middle of the stairs " + m.ToString("0.00")); }
        Environment.Exit(bad > 0 ? 1 : 0);
    }
}
