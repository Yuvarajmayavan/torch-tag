// How the phone turns, from its own turn sensor (about 200 values a second), and what that is good for:
//   Turns    the sensor's values as directions in time
//   Steady   where the view points between two camera pictures (SteadyView puts it on the screen)
// Only uses Unity's Vector3 / Quaternion / Mathf, so it is tested outside Unity (tools/tracktest/smooth.sh).
using System;
using UnityEngine;

namespace TorchTag
{
    public class Turns
    {
        struct S { public double t; public Quaternion q; public Vector3 w; } const int N = 512; readonly S[] b = new S[N]; int n, e;
        public int Count => n; public double Newest => n > 0 ? b[(e + N - 1) % N].t : -1e9; public Vector3 Speed => n > 0 ? b[(e + N - 1) % N].w : Vector3.zero;
        public void Clear() { n = 0; }
        public static Quaternion Inv(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static Quaternion Norm(Quaternion q) { float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); return m > 1e-6f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity; }
        // degrees. By the sine: the cosine knows nothing about angles under a twentieth of a degree
        public static float Angle(Quaternion a, Quaternion b) { var d = Inv(a) * b; float s = Mathf.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z); return 2 * Mathf.Atan2(s, Mathf.Abs(d.w)) * 57.29578f; }
        // a small turn: axis times angle (radians)
        public static Quaternion Small(Vector3 r) { float a = r.magnitude, s = a > 1e-5f ? Mathf.Sin(a * .5f) / a : .5f; return new Quaternion(r.x * s, r.y * s, r.z * s, Mathf.Cos(a * .5f)); }
        public static Quaternion Part(Quaternion q, float k) { if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); var v = new Vector3(q.x, q.y, q.z); float s = v.magnitude; if (s < 1e-7f) return Quaternion.identity; float a = 2 * Mathf.Atan2(s, q.w); return Small(v * (a * k / s)); }

        // w: how fast it turns, in the camera's own axes (radians a second)
        public void Feel(double t, Vector3 w)
        {
            var q = Quaternion.identity; if (n > 0) { var l = b[(e + N - 1) % N]; double dt = t - l.t; if (dt <= 0 && dt > -1) return; if (dt < 0 || dt > .06) n = 0; else q = Norm(l.q * Small((l.w + w) * (float)(dt * .5))); }
            b[e] = new S { t = t, q = q, w = w }; e = (e + 1) % N; if (n < N) n++;
        }
        // the direction at a moment. A little past the newest value it goes on turning
        public bool At(double t, out Quaternion q)
        {
            q = Quaternion.identity; if (n < 2) return false; int o = (e + N - n) % N; var l = b[(e + N - 1) % N]; if (t >= l.t) { double a = t - l.t; if (a > .12) return false; q = Norm(l.q * Small(l.w * (float)Math.Min(a, .03))); return true; }
            if (t < b[o].t) return false; int lo = 0, hi = n - 1; while (hi - lo > 1) { int m = (lo + hi) >> 1; if (b[(o + m) % N].t <= t) lo = m; else hi = m; }
            var x = b[(o + lo) % N]; var y = b[(o + hi) % N]; q = Norm(x.q * Part(Inv(x.q) * y.q, (float)((t - x.t) / Math.Max(1e-6, y.t - x.t)))); return true;
        }
    }

    // The camera gives about 30 pictures a second, each 60 to 90 ms old when it is shown. The robots have to stay where they are in
    // that picture, so until 0.9.38 the room and everything in it moved in 30 small jumps a second when the phone was turned, however
    // fast the game ran. Now the view goes on turning with the sensor between two pictures, and is a little less late
    public class Steady
    {
        public readonly Turns turns = new Turns();
        const int Lags = 17; static double LagOf(float l) => (l - Lags / 2) * .005;
        readonly float[,] err = new float[4, Lags]; int seen; Quaternion c1; double t1 = -9; bool have;      // squares of the misfit
        static readonly Quaternion[] Quarter = { new Quaternion(0, 0, 0, 1), new Quaternion(0, 0, .70710678f, .70710678f), new Quaternion(0, 0, 1, 0), new Quaternion(0, 0, -.70710678f, .70710678f) };
        public int Quart { get; private set; } = -1; public double Lag { get; private set; } public float Off { get; private set; } = 1; public int Seen => seen;
        public bool Good { get; private set; }                  // the sensor and ARCore agree about how the phone turns
        // what was learned on this phone the last time
        public void Remember(int quarter, float lag) { if (quarter < 0 || quarter > 3 || Mathf.Abs(lag) > .04f) return; Quart = quarter; Lag = lag; Off = .1f; Good = true; seen = 4; for (int k = 0; k < 4; k++) for (int l = 0; l < Lags; l++) { float d = (float)(LagOf(l) - lag) * 12; err[k, l] = k == quarter ? .01f + d * d : 1.2f; } }
        public void Again() { turns.Clear(); have = false; pics = 0; c = Quaternion.identity; cOk = false; }

        // the camera's word against the sensor's: how far has the phone turned from one moment to the next?
        void Compare(double t, Quaternion cam)
        {
            double el = t - t1; if (have && el < .12 && el > 0) return;
            if (have && el > 0 && el < .5)
            {
                float a = Turns.Angle(c1, cam); if (a > 2.5f && a < 80)
                {
                    var dc = Turns.Inv(c1) * cam; bool any = false; for (int l = 0; l < Lags; l++) { if (!turns.At(t1 + LagOf(l), out var x) || !turns.At(t + LagOf(l), out var y)) continue; any = true; var dg = Turns.Inv(x) * y; for (int k = 0; k < 4; k++) { float m = Mathf.Min(2, Turns.Angle(Turns.Inv(Quarter[k]) * dg * Quarter[k], dc) / a); m *= m; err[k, l] = seen == 0 ? m : err[k, l] + (m - err[k, l]) * (seen < 12 ? .2f : .06f); } }
                    if (any) { seen++; Judge(); }
                }
            }
            c1 = cam; t1 = t; have = true;
        }
        float Best(int k, out int at) { at = 0; for (int l = 1; l < Lags; l++) if (err[k, l] < err[k, at]) at = l; return err[k, at]; }
        void Judge()
        {
            int m = 0, ml = 0; float b = 99; for (int k = 0; k < 4; k++) { float x = Best(k, out int l); if (x < b) { b = x; m = k; ml = l; } } float next = 99; for (int k = 0; k < 4; k++) if (k != m) next = Mathf.Min(next, Best(k, out _));
            // between two of the lags tried out: the squares lie on a parabola
            float f = ml; if (ml > 0 && ml < Lags - 1) { float p = err[m, ml - 1], q = err[m, ml], r = err[m, ml + 1], d = p - 2 * q + r; if (d > 1e-7f) f += Mathf.Clamp(.5f * (p - r) / d, -.5f, .5f); }
            Off = Mathf.Sqrt(b); if (seen >= 5 && b < .0225f && next > b * 4) { if (m != Quart) { Quart = m; Lag = LagOf(f); cOk = false; } else Lag += (LagOf(f) - Lag) * .2; Good = true; } else if (b > .06f && seen >= 5) Good = false;
        }

        /* ---------- the view ---------- */
        public const float Zoom = 1.04f;                       // so much closer is drawn: the picture has no more to show at its edges when it is drawn turned
        const float Most = 14; public static double Early = .030;      // never turned further than so many degrees; and so many seconds less late than the picture (more would show too much of what the camera has not seen yet)
        double age = .07, gap = .033, tick = 1 / 60.0, shown, last, picT = -9; int pics; Quaternion c = Quaternion.identity, gp = Quaternion.identity, raw = Quaternion.identity; bool cOk, gpOk; float on; readonly double[] ticks = new double[15], order = new double[15]; int tickN;
        public float On => on; public double Age => age; public double Gap => gap; double Lead => Math.Max(0, Math.Min(Early, age - .02)); public float Turned { get; private set; }
        bool G(double t, out Quaternion q) { if (!turns.At(t + Lag, out q)) return false; if (Quart > 0) q = q * Quarter[Quart]; return true; }

        // a new camera picture is on the screen from now on: when it was taken, and which way the phone looked then (ARCore's word)
        public void Picture(double t, Quaternion cam, double now, bool trust)
        {
            if (picT > 0 && t - picT > .005 && t - picT < .12) gap += (t - picT - gap) * (pics < 30 ? .1 : .02); double a = Math.Max(.01, Math.Min(.25, now - t)); age += (a - age) * (pics < 30 ? .1 : .01); if (pics == 0) age = a; pics++;
            picT = t; raw = cam; if (trust) Compare(t, cam); gpOk = Quart >= 0 && G(t, out gp); if (!gpOk) { cOk = false; return; }
            // the tremble of ARCore's word is taken out. A real correction of its map goes through at once, the place jumps in the same moment
            var m = Turns.Norm(cam * Turns.Inv(gp)); float d = cOk ? Turns.Angle(c, m) : 9; c = d > .45f ? m : Turns.Norm(c * Turns.Part(Turns.Inv(c) * m, Mathf.Lerp(.3f, 1, (d - .12f) / .33f))); cOk = true;
        }

        public bool Between(double a, double b, out Quaternion d) { d = Quaternion.identity; if (!G(a, out var x) || !G(b, out var y)) return false; d = Turns.Inv(x) * y; return true; }
        // the frame that is drawn now. view: which way the virtual camera looks. turn: by how much the camera picture has to be drawn turned.
        public void Frame(double now, bool want, out Quaternion view, out Quaternion turn)
        {
            // frames come evenly to the screen, though they do not start evenly
            double dt = now - last; last = now; if (dt > 0 && dt < .12) { ticks[tickN = (tickN + 1) % ticks.Length] = dt; Array.Copy(ticks, order, ticks.Length); Array.Sort(order); double m = order[ticks.Length / 2]; tick += (m - tick) * .1; }
            double by = Math.Max(1, Math.Round((now - shown) / tick)); double guess = shown + by * tick, miss = now - guess; shown = now - shown > .25 || now < shown - .1 ? now : guess + miss * .12; float el = (float)Math.Max(0, Math.Min(.1, dt));
            double at = shown - age + Lead; bool can = want && Good && cOk && gpOk && now - picT < .3 && G(at, out _); on = Mathf.Clamp01(on + (can ? el * 4 : -el * 4)); view = raw; turn = Quaternion.identity; Turned = 0;
            if (on <= 0 || !gpOk || !cOk || !G(at, out var gv)) return; turn = Turns.Inv(gp) * gv; float a = Turns.Angle(Quaternion.identity, turn); float k = on * (a > Most ? Most / a : 1); if (k < 1) turn = Turns.Part(turn, k); Turned = a * k;
            var pic = c * gp; view = Turns.Norm((on < 1 ? raw * Turns.Part(Turns.Inv(raw) * pic, on) : pic) * turn);
        }
    }
}
