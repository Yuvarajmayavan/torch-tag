// The phone's turn sensor as a stand-in for ARCore (RoomKeep). While ARCore works, both are compared: that shows how the
// sensor lies in this phone. When ARCore is lost, the camera goes on turning from the last good moment.
// Only uses Unity's Quaternion / Mathf, so it is tested outside Unity (tools/tracktest).
using UnityEngine;

namespace TorchTag
{
    public class TurnSense
    {
        struct S { public double t; public Quaternion q; } readonly S[] past = new S[32]; int w, n;
        readonly float[] err = new float[4]; int seen; Quaternion c1, g1; double t1 = -9; Quaternion c0, g0; bool have;
        public int Known { get; private set; } = -1;            // which quarter turn fits
        static readonly Quaternion[] Quarter = { new Quaternion(0, 0, 0, 1), new Quaternion(0, 0, .70710678f, .70710678f), new Quaternion(0, 0, 1, 0), new Quaternion(0, 0, -.70710678f, .70710678f) };
        static Quaternion Inv(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static float Angle(Quaternion a, Quaternion b) { float d = Mathf.Min(1, Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w)); return 2 * Mathf.Acos(d) * 57.29578f; }
        // the sensor speaks in a right-handed world, the screen in a left-handed one
        public void Feel(double t, Quaternion raw) { past[w] = new S { t = t, q = new Quaternion(raw.x, raw.y, -raw.z, -raw.w) }; w = (w + 1) % past.Length; if (n < past.Length) n++; }
        // the sensor at the moment the picture on the screen was taken
        bool At(double t, out Quaternion q)
        {
            q = Quaternion.identity; if (n == 0) return false; int a = -1, b = -1; for (int i = 0; i < n; i++) { double d = past[i].t - t; if (d <= 0 && (a < 0 || past[i].t > past[a].t)) a = i; if (d >= 0 && (b < 0 || past[i].t < past[b].t)) b = i; }
            if (a < 0) a = b; if (b < 0) b = a; q = a == b ? past[a].q : Quaternion.Slerp(past[a].q, past[b].q, (float)((t - past[a].t) / System.Math.Max(1e-4, past[b].t - past[a].t))); return System.Math.Abs(past[a].t - t) < .25 || System.Math.Abs(past[b].t - t) < .25;
        }
        // everything works: remember this moment, and compare how far both say the phone has turned
        public void Works(double t, Quaternion cam)
        {
            if (!At(t, out var g)) return; c0 = cam; g0 = g; have = true; double el = t - t1; if (el < .16) return;
            if (el < .6)
            {
                float a = Angle(c1, cam), b = Angle(g1, g); if (a > 6 && b > 3) { var dc = Inv(c1) * cam; var dg = Inv(g1) * g; for (int k = 0; k < 4; k++) { float e = Mathf.Min(2, Angle(Inv(Quarter[k]) * dg * Quarter[k], dc) / a); err[k] = seen == 0 ? e : err[k] + (e - err[k]) * .22f; } seen++; Judge(); }
            }
            c1 = cam; g1 = g; t1 = t;
        }
        void Judge() { int m = 0; for (int k = 1; k < 4; k++) if (err[k] < err[m]) m = k; float next = 9; for (int k = 0; k < 4; k++) if (k != m) next = Mathf.Min(next, err[k]); if (seen >= 5 && err[m] < .30f && next > err[m] * 2) Known = m; else if (Known >= 0 && err[Known] > .6f) Known = -1; }
        // ARCore is gone: where the phone points now
        public bool Turn(double t, out Quaternion cam) { cam = c0; if (!have || Known < 0 || !At(t, out var g)) return false; cam = c0 * (Inv(Quarter[Known]) * (Inv(g0) * g) * Quarter[Known]); return true; }
        public string Info => (Known < 0 ? "not known" : "quarter " + Known + ", off by " + Mathf.RoundToInt(err[Known] * 100) + "%") + " after " + seen + " turns";
    }
}
