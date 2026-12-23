// Turning the phone: does the room move evenly over the screen? The camera takes 30 pictures a second, each arrives 55 to 70 ms late;
// ARCore's word trembles a little and is corrected now and then; the sensor speaks 200 times a second (with noise, a drift, and up to
// 12 ms on the way); the game draws 60 pictures a second, a few come late. Before: everything stands still until the next camera
// picture. Now: Turns.cs / Steady carries the view on. sh smooth.sh
using System; using System.Collections.Generic; using TorchTag; using UnityEngine;
static class SmoothTest
{
    static Random R; static double U(double a, double b) => a + (b - a) * R.NextDouble(); static double G() => Math.Sqrt(-2 * Math.Log(1 - R.NextDouble())) * Math.Cos(2 * Math.PI * R.NextDouble());
    static Quaternion Q(double yaw, double pitch, double roll) => Turns.Norm(Turns.Small(new Vector3(0, (float)yaw, 0)) * Turns.Small(new Vector3((float)pitch, 0, 0)) * Turns.Small(new Vector3(0, 0, (float)roll)));
    static readonly Quaternion[] Quarter = { new Quaternion(0, 0, 0, 1), new Quaternion(0, 0, .70710678f, .70710678f), new Quaternion(0, 0, 1, 0), new Quaternion(0, 0, -.70710678f, .70710678f) };
    // deg: how fast the phone is swung about (usual speed, degrees a second). lagMs: how much ARCore's stamp and the sensor's lie apart. quarter: how the sensor lies in the phone. late: share of game pictures that come too late
    class Out { public double wasRms, isRms, wasLate, isLate, edge50, edge95, reg, lag, offp, known; public int quarter; public double still; }
    static Out Run(double deg, double lagMs, int quarter, double fps, double late, double camFps, int seed, double secs = 60)
    {
        R = new Random(seed); const double H = 1 / 2000.0; int n = (int)(secs / H); var q = new Quaternion[n + 1]; double[] w = new double[3], f = new double[3], ang = new double[3]; double[] k = { 1, .45, .25 };
        for (int i = 0; i <= n; i++) { double t = i * H; bool rest = ((int)(t / 4)) % 5 == 4; for (int a = 0; a < 3; a++) { double sd = rest ? 0 : deg * Math.PI / 180 * k[a]; w[a] += -w[a] * H / .35 + sd * Math.Sqrt(2 * H / .35) * G(); f[a] += (w[a] - f[a]) * H / .05; ang[a] += (f[a] - (a > 0 && !rest ? ang[a] * .8 : 0)) * H; } q[i] = Q(ang[0], ang[1], ang[2]); }
        Func<double, Quaternion> At = t => { double x = Math.Max(0, Math.Min(n - 1, t / H)); int i = (int)x; return Turns.Norm(q[i] * Turns.Part(Turns.Inv(q[i]) * q[i + 1], (float)(x - i))); };
        var s = new Steady(); double nextG = .01, nextP = .1, bias = .01, corr = 0, corrAt = 8; var gy = new Queue<object[]>(); var pics = new Queue<object[]>(); Quaternion raw = Quaternion.identity; double picT = -1, period = 1 / fps, photon = 0; int fr = 0; double regS = 0; int regN = 0; double known = -1;
        var app = new List<Quaternion>(); var was = new List<Quaternion>(); var when = new List<double>(); var edges = new List<double>(); var stills = new List<double>(); Quaternion lastView = Quaternion.identity;
        for (double v = .2; v < secs - .2; v += period)
        {
            fr++; if (R.NextDouble() < late) continue;                                   // this picture came too late: the old one stays
            double now = v + U(0, .004); photon = v + .04;
            while (nextG < now) { double t = nextG; nextG += .005; var d = Turns.Inv(At(t - .0005)) * At(t + .0005); if (d.w < 0) d = new Quaternion(-d.x, -d.y, -d.z, -d.w); var rate = new Vector3(d.x, d.y, d.z) * 2000; rate = Turns.Inv(Quarter[quarter]) * (rate * 1) ; rate = new Vector3(rate.x + (float)(G() * .004 + bias), rate.y + (float)(G() * .004 - bias), rate.z + (float)(G() * .004)); gy.Enqueue(new object[] { t + U(.003, .012), t + lagMs * .001, rate }); }
            while (nextP < now) { double t = nextP; nextP += 1 / camFps; if (t > corrAt) { corrAt = t + U(6, 12); corr += U(-1.5, 1.5) * Math.PI / 180; } var pose = Turns.Norm(Turns.Small(new Vector3(0, (float)corr, 0)) * At(t) * Turns.Small(new Vector3((float)(G() * .0007), (float)(G() * .0007), (float)(G() * .0007)))); pics.Enqueue(new object[] { t + U(.050, .066), t, pose }); }
            while (gy.Count > 0 && (double)gy.Peek()[0] <= now) { var x = gy.Dequeue(); s.turns.Feel((double)x[1], (Vector3)x[2]); }
            while (pics.Count > 0 && (double)pics.Peek()[0] <= now) { var x = pics.Dequeue(); picT = (double)x[1]; raw = (Quaternion)x[2]; s.Picture(picT, raw, now, true); }
            if (picT < 0) continue; s.Frame(now, true, out var view, out var turn); if (known < 0 && s.Good && s.On >= 1) known = v; if (v < 12) continue;
            // the middle of the screen shows this direction of the real room
            var real = At(picT); app.Add(Turns.Norm(real * turn)); was.Add(real); when.Add(photon); var e = turn * new Vector3(0, 0, 1); edges.Add(Math.Max(0, Math.Abs(Math.Atan2(e.x, e.z) * 57.29578) - 1.27) / 65);
            // robots against the room: the virtual camera should look there too (apart from what ARCore itself is off)
            float g = Turns.Angle(view, Turns.Norm(raw * turn)); regS += g * g; regN++; if (((int)(v / 4)) % 5 == 4 && v % 4 > 2.5) stills.Add(Turns.Angle(lastView, view)); lastView = view;
        }
        Func<List<Quaternion>, double, double> rms = (l, lagS) => { double m = 0; int c = 0; for (int i = 0; i < l.Count; i++) { double a = Turns.Angle(l[i], At(when[i] - lagS)); m += a * a; c++; } return Math.Sqrt(m / Math.Max(1, c)); };
        var o = new Out(); o.wasRms = o.isRms = 99; for (double L = .0; L < .2; L += .002) { double a = rms(was, L), b = rms(app, L); if (a < o.wasRms) { o.wasRms = a; o.wasLate = L; } if (b < o.isRms) { o.isRms = b; o.isLate = L; } }
        edges.Sort(); o.edge50 = edges[edges.Count / 2]; o.edge95 = edges[edges.Count * 95 / 100]; o.reg = Math.Sqrt(regS / regN); o.lag = s.Lag * 1000; o.offp = s.Off; o.quarter = s.Quart; o.known = known; stills.Sort(); o.still = stills.Count > 0 ? stills[stills.Count * 9 / 10] : 0; return o;
    }
    static int Main()
    {
        int bad = 0; Console.WriteLine("how far the room is off its even way over the screen (degrees, 1 degree = 37 dots of a phone's screen), and how late it is");
        foreach (var c in new[] { new[] { 15.0, 0, 0, 60, .02, 30 }, new[] { 50.0, 0, 0, 60, .02, 30 }, new[] { 50.0, 6, 2, 60, .02, 30 }, new[] { 50.0, -14, 1, 60, .08, 30 }, new[] { 120.0, 6, 0, 60, .02, 30 }, new[] { 50.0, 6, 0, 45, .1, 30 }, new[] { 50.0, 6, 0, 60, .02, 60 }, new[] { 50.0, 6, 0, 30, .02, 30 } })
        {
            var o = Run(c[0], c[1], (int)c[2], c[3], c[4], c[5], 5); bool ok = o.isRms < Math.Max(.1, o.wasRms * .35) && o.isLate < o.wasLate - .02 && Math.Abs(o.lag - c[1]) < 2 && o.quarter == (4 - (int)c[2]) % 4 && o.reg < .1 && o.still < .06; if (!ok) bad++;
            Console.WriteLine((ok ? "  ok   " : "  FAIL ") + c[0].ToString("0").PadLeft(3) + " deg/s, game " + c[3] + ", camera " + c[5] + ":  before off " + o.wasRms.ToString("0.00") + ", " + (o.wasLate * 1000).ToString("0") + " ms late   now off " + o.isRms.ToString("0.00") + ", " + (o.isLate * 1000).ToString("0") + " ms late;   edge without picture " + (o.edge50 * 100).ToString("0.0") + "/" + (o.edge95 * 100).ToString("0.0") + " % of the width;  robots against the room " + o.reg.ToString("0.000") + ";  at rest " + o.still.ToString("0.000") + ";  learned: quarter " + o.quarter + ", " + o.lag.ToString("0.0") + " ms (real " + c[1] + "), misfit " + o.offp.ToString("0.00") + ", on after " + o.known.ToString("0.0") + " s");
        }
        Console.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED"); return bad;
    }
}
