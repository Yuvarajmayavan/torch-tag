// The phone's turn sensor as a stand-in for ARCore (RoomKeep). While ARCore works, both are compared: that shows how the
// sensor lies in this phone. When ARCore is lost, the camera goes on turning from the last good moment.
// Only uses Unity's Quaternion / Mathf, so it is tested outside Unity (tools/tracktest).
using UnityEngine;

namespace TorchTag
{
    public class TurnSense
    {
        struct S { public double t; public Quaternion q; } readonly S[] past = new S[64]; int w, n;
        // the sensor's word reaches the game a little late, or the camera's stamp is a little off: how much is tried out as well (0.9.37;
        // a real report said "off by 38 %", and 30 ms are enough for that when the phone is swung about)
        const int Lags = 13; static double LagOf(int l) => (l - Lags / 2) * .01;
        readonly float[,] err = new float[4, Lags]; int seen, lag = Lags / 2; Quaternion c1; double t1 = -9; Quaternion c0, g0; bool have;
        public int Known { get; private set; } = -1;            // which quarter turn fits
        public double Lag => LagOf(lag);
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
            if (!At(t + LagOf(lag), out var g)) return; c0 = cam; g0 = g; have = true; double el = t - t1; if (el < .16) return;
            if (el < .6)
            {
                float a = Angle(c1, cam); if (a > 6)
                {
                    var dc = Inv(c1) * cam; bool any = false; for (int l = 0; l < Lags; l++) { if (!At(t1 + LagOf(l), out var x) || !At(t + LagOf(l), out var y)) continue; var dg = Inv(x) * y; if (l == lag && Angle(x, y) <= 3) break; any = true; for (int k = 0; k < 4; k++) { float e = Mathf.Min(2, Angle(Inv(Quarter[k]) * dg * Quarter[k], dc) / a); err[k, l] = seen == 0 ? e : err[k, l] + (e - err[k, l]) * .15f; } }
                    if (any) { seen++; Judge(); }
                }
            }
            c1 = cam; t1 = t;
        }
        float Best(int k, out int at) { at = 0; for (int l = 1; l < Lags; l++) if (err[k, l] < err[k, at]) at = l; return err[k, at]; }
        void Judge()
        {
            int m = 0, ml = 0; float b = 9; for (int k = 0; k < 4; k++) { float e = Best(k, out int l); if (e < b) { b = e; m = k; ml = l; } } float next = 9; for (int k = 0; k < 4; k++) if (k != m) next = Mathf.Min(next, Best(k, out _));
            if (seen >= 5 && b < .30f && next > b * 2) { Known = m; if (err[m, lag] > b * 1.05f) lag = ml; } else if (Known >= 0 && Best(Known, out _) > .6f) Known = -1;
        }
        // ARCore is gone: where the phone points now
        public bool Turn(double t, out Quaternion cam) { cam = c0; if (!have || Known < 0 || !At(t + LagOf(lag), out var g)) return false; cam = c0 * (Inv(Quarter[Known]) * (Inv(g0) * g) * Quarter[Known]); return true; }
        public string Info => (Known < 0 ? "not known" : "quarter " + Known + ", " + Mathf.RoundToInt((float)LagOf(lag) * 1000) + " ms, off by " + Mathf.RoundToInt(err[Known, lag] * 100) + "%") + " after " + seen + " turns";
    }
}
