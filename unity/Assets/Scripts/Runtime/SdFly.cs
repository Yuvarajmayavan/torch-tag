// The short flight over the street before a match: from high above down to your shoulder. The way is chosen so that it never goes through a
// house or close past a roof. Plain C#, so all starting places can be tried out on a computer (tools/doors/Fly.cs).
using UnityEngine;

namespace TorchTag
{
    public static class SdFly
    {
        static readonly Vector3[] high = { new Vector3(15, 8.5f, 0), new Vector3(11, 8, .6f), new Vector3(8, 7.5f, -.4f), new Vector3(18, 7.2f, .4f), new Vector3(5, 7, .4f), new Vector3(13, 6, 0), new Vector3(0, 7.5f, .4f), new Vector3(9, 5, 0), new Vector3(3, 5, 0) };
        static readonly Vector3[] sea = { new Vector3(17, 9, 9), new Vector3(24, 9, -9), new Vector3(12, 9.5f, -9), new Vector3(8, 9, 9.5f), new Vector3(20, 8, 9.5f), new Vector3(26, 8, 9), new Vector3(4, 9.5f, -8.5f), new Vector3(0, 9, 10), new Vector3(30, 9, -10) };       // over the harbour
        public static readonly Vector3[] Six = { new Vector3(0, -1, 0), new Vector3(0, 1, 0), new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) };
        // where the eye is at k (0 far away .. 1 behind your shoulder, then in your head)
        public static Vector3 At(Vector3 a, Vector3 b, Vector3 eye, float k) => Vector3.Lerp(Vector3.Lerp(a, b, k), Vector3.Lerp(b, eye, k), k);
        public static float Room(SdWorld W, Vector3 from, Vector3 dir, float far) { if (W.Ray(from, dir, far, out float t, out _, out _, 3)) far = t; if (W.Ray(from, dir, far, out t, out _, out _)) far = t; return far; }
        // how bad a way is: metres that lead through something, and how close it passes
        public static float Bad(SdWorld W, Vector3 a, Vector3 b, Vector3 eye)
        {
            float bad = 0; var p = a; const int N = 16; for (int i = 0; i <= N; i++) { var q = At(a, b, eye, i / (float)N); if (i > 0) { var d = q - p; float l = d.magnitude; if (l > .001f) { float r = Room(W, p, d / l, l); if (r < l - .01f) bad += 20 + l; } } if (i < N - 3) for (int k = 0; k < 6; k++) { float r = Room(W, q, Six[k], 2.2f); bad += (2.2f - r) * .5f; } p = q; } return bad;
        }
        public static float Plan(SdWorld W, Vector3 eye, float yaw, out Vector3 a, out Vector3 b)
        {
            a = (W.Harbour ? sea : high)[0]; b = eye; float best = 1e9f; foreach (float turn in new[] { 0f, 28, -28 }) foreach (float up in new[] { 16f, 30 })
            {
                var dir = SdMatch.Dir(yaw + turn, up) * -1; float room = Room(W, eye, dir, 3.9f) - .4f; if (room < .3f) continue; var bb = eye + dir * room; foreach (var h in W.Harbour ? sea : high) for (int s = 0; s < 2; s++) { var aa = new Vector3(s == 0 ? h.x : -h.x, h.y, h.z); float far = (aa - bb).magnitude; float k = Bad(W, aa, bb, eye) + (3.5f - room) * 1.2f + Mathf.Abs(far - 15) * .12f + Mathf.Abs(turn) * .02f; if (k < best) { best = k; a = aa; b = bb; } }
            }
            return best;
        }
    }
}
