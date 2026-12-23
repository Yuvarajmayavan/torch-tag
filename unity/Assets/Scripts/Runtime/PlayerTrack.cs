// Where another player really is, at the exact moment of a camera picture (0.6.23).
// You aim at the real person through the camera, so the hit area must be where that person was when the picture on your
// screen was taken: not in the past (it would trail behind someone who walks) and not in the future.
//   PlayerTrack  the timed poses of one phone; between two poses it blends, past the newest it carries on at their speed
//   Body         head, body and legs hanging behind and below the phone, and the shot test against them
//   AlignFilter  slowly growing errors between two phones' maps, measured by seeing the person in the camera
// Only uses Unity's Vector3 / Quaternion / Mathf, so it is tested outside Unity (tools/tracktest).
using System;
using UnityEngine;

namespace TorchTag
{
    public class PlayerTrack
    {
        struct S { public double t; public Vector3 p; public Quaternion q; public float fy; }
        const int N = 40;
        readonly S[] b = new S[N]; int n;
        public int Count => n;
        public double Newest => n > 0 ? b[n - 1].t : -1e9;
        public Vector3 Vel { get; private set; }
        // ARCore corrects its map now and then, and from one picture to the next the phone is somewhere else, though nobody moved. How
        // often, and the last time: where it should have been, where it says it is, and by how much the map turned (radians)
        public int Jumps { get; private set; } public Vector3 JumpFrom { get; private set; } public Vector3 JumpTo { get; private set; } public float JumpTurn { get; private set; } public Quaternion JumpLooked { get; private set; }
        public bool JumpKnown { get; private set; }            // false: there was a gap before it, and nobody can say how much of it was walking
        public void Clear() { n = 0; Vel = Vector3.zero; }
        static float Yaw(Quaternion q) { var f = Body.Flat(q); return Mathf.Atan2(f.x, f.z); }
        static float Around(float a) { while (a > Mathf.PI) a -= 2 * Mathf.PI; while (a < -Mathf.PI) a += 2 * Mathf.PI; return a; }

        // newest last; late or repeated packets are ignored. Returns false if ignored
        public bool Push(double t, Vector3 p, Quaternion q, float fy)
        {
            if (n > 0)
            {
                double dt = t - b[n - 1].t;
                if (dt < .001) { if (dt < -5) n = 0; else return false; }       // (-5 s: the clock was set again)
                else if (dt > 1) n = 0;
                else if (n > 2 && dt < .25)
                {
                    // a hand can swing a phone fast, but not from one picture to the next (50 m/s2 are 3 cm in 33 ms)
                    var l = b[n - 1]; float d = (float)dt, was = Around(Yaw(l.q) - Yaw(b[n - 3].q)) * (float)(dt / Math.Max(.01, l.t - b[n - 3].t)); var should = l.p + Vel * d; var off = p - should; float turn = Around(Yaw(q) - Yaw(l.q) - was);
                    if (off.magnitude > .055f + 25 * d * d || off.magnitude > .03f && Mathf.Abs(turn) > .07f + 40 * d * d) { JumpFrom = should; JumpTo = p; JumpLooked = l.q; JumpTurn = Mathf.Abs(turn) > .035f ? turn : 0; JumpKnown = true; Jumps++; Move(); }
                }
                else if ((p - b[n - 1].p).magnitude > .12f + 8 * (float)dt) { JumpFrom = JumpTo = p; JumpTurn = 0; JumpLooked = q; JumpKnown = false; n = 0; Jumps++; }
            }
            if (n == N) { Array.Copy(b, 1, b, 0, N - 1); n--; }
            b[n++] = new S { t = t, p = p, q = q, fy = fy };
            Fit();
            return true;
        }

        // the way so far, told in the corrected map: the speed stays known
        void Move()
        {
            float c = Mathf.Cos(JumpTurn), s = Mathf.Sin(JumpTurn); var y = new Quaternion(0, Mathf.Sin(JumpTurn * .5f), 0, Mathf.Cos(JumpTurn * .5f));
            for (int i = 0; i < n; i++) { var v = b[i].p - JumpFrom; b[i].p = new Vector3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c) + JumpTo; b[i].q = y * b[i].q; }
        }

        // speed over the last tenth of a second (straight-line fit, so one shaky pose doesn't throw it off)
        void Fit()
        {
            double t1 = b[n - 1].t; int k = n - 1; while (k > 0 && t1 - b[k - 1].t < .11) k--;
            int m = n - k; if (m < 2 || t1 - b[k].t < .02) { if (n < 2) Vel = Vector3.zero; return; }
            double mt = 0; Vector3 mp = Vector3.zero; for (int i = k; i < n; i++) { mt += b[i].t - t1; mp += b[i].p - b[n - 1].p; }
            mt /= m; mp *= 1f / m;
            double d = 0; Vector3 s = Vector3.zero;
            for (int i = k; i < n; i++) { double x = b[i].t - t1 - mt; d += x * x; s += (b[i].p - b[n - 1].p - mp) * (float)x; }
            var v = s * (float)(1 / Math.Max(1e-6, d)); float sp = v.magnitude; if (sp > 6) v *= 6 / sp;
            Vel = v;
        }

        // how fast they moved at moment t (over a tenth of a second around it)
        public Vector3 VelAt(double t) { if (n < 2 || t > b[n - 1].t - .02) return Vel; double a = Math.Max(b[0].t, t - .05), z = Math.Min(b[n - 1].t, t + .05); if (z - a < .03) return Vel; Sample(a, out var p, out _, out _); Sample(z, out var q, out _, out _); var v = (q - p) * (float)(1 / (z - a)); float m = v.magnitude; return m > 6 ? v * (6 / m) : v; }

        // how far past the newest pose a moment lies (seconds, 0 = known)
        public float Ahead(double t) => n == 0 ? 9 : (float)Math.Max(0, t - b[n - 1].t);

        public bool Sample(double t, out Vector3 p, out Quaternion q, out float fy)
        {
            p = Vector3.zero; q = Quaternion.identity; fy = 0;
            if (n == 0) return false;
            var l = b[n - 1];
            if (t >= l.t)
            {
                // carry on at their speed; the longer without news, the less of it (people stop and turn)
                float a = (float)Math.Min(.4, t - l.t); a = a < .1f ? a : .1f + (a - .1f) * .35f;
                p = l.p + Vel * a; q = l.q; fy = l.fy; return true;
            }
            for (int i = n - 1; i > 0; i--)
                if (b[i - 1].t <= t)
                {
                    float k = (float)((t - b[i - 1].t) / Math.Max(1e-5, b[i].t - b[i - 1].t));
                    p = Vector3.Lerp(b[i - 1].p, b[i].p, k); q = Quaternion.Slerp(b[i - 1].q, b[i].q, k); fy = Mathf.Lerp(b[i - 1].fy, b[i].fy, k); return true;
                }
            p = b[0].p; q = b[0].q; fy = b[0].fy; return true;
        }
    }

    // the person behind a phone, in this phone's space
    public struct Body
    {
        public Vector3 head; public float floorY;
        public const float HeadR = .13f, BodyR = .22f, LegR = .17f, Back = .24f;

        public static Vector3 Flat(Quaternion q)
        {
            var f = q * Vector3.forward; f.y = 0; if (f.sqrMagnitude < .02f) { f = q * Vector3.up; f.y = 0; }
            return f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
        }

        // the shot against the three parts. extra = how much wider than the body still counts (aim help).
        // Returns the part and how far along the shot; false = miss, and 'miss' says by how much
        public bool Hit(Vector3 o, Vector3 d, float extra, out Zone zone, out float dist, out float miss)
        {
            float neck = head.y - .2f, hip = Mathf.Min(floorY + .92f, head.y - .5f);
            float hm = Near(o, d, head, head, out float hd) - HeadR;
            float bm = Near(o, d, new Vector3(head.x, neck - .06f, head.z), new Vector3(head.x, hip, head.z), out float bd) - BodyR;
            float lm = Near(o, d, new Vector3(head.x, hip, head.z), new Vector3(head.x, Mathf.Min(hip, floorY + .1f), head.z), out float ld) - LegR;
            zone = Zone.Body; dist = bd; miss = bm;
            if (lm < miss) { zone = Zone.Legs; dist = ld; miss = lm; }
            // a head hit has to be on the head: aim help alone never gives a headshot
            if (hm <= .02f && (hm <= 0 || miss > 0)) { zone = Zone.Weak; dist = hd; miss = hm; }
            else if (miss > extra && hm < miss) { miss = hm; dist = hd; zone = Zone.Body; }
            return dist > .15f && miss <= extra;
        }

        // smallest distance between a ray (d unit length) and the segment a-b; t = where along the ray
        static float Near(Vector3 o, Vector3 d, Vector3 a, Vector3 b, out float t)
        {
            Vector3 u = b - a, w = o - a; float uu = Vector3.Dot(u, u), ud = Vector3.Dot(u, d), wu = Vector3.Dot(w, u), wd = Vector3.Dot(w, d);
            float s = 0; float den = uu - ud * ud;
            if (uu > 1e-8f) s = den > 1e-6f * uu ? Mathf.Clamp01((wu - ud * wd) / den) : 0;
            t = Mathf.Max(0, Vector3.Dot(a + u * s - o, d));
            if (uu > 1e-8f) { s = Mathf.Clamp01(Vector3.Dot(o + d * t - a, u) / uu); t = Mathf.Max(0, Vector3.Dot(a + u * s - o, d)); }
            return (o + d * t - (a + u * s)).magnitude;
        }
    }

    // What this phone's own camera says about one player (0.9.38). The other phone's word alone puts him beside where he really
    // stands, because the two maps drift apart; a circle was drawn on that empty spot, and a shot at it took his energy. Now a place
    // counts only when the camera has backed it up: it has seen him there not long ago, and neither phone has lost its map since.
    public class Sight
    {
        const double Early = .8, Carry = 5;                    // so long the network may carry him on after a picture that had him: even the best finder misses somebody for a second or three (behind a chair, too near, too dark), and those shots are real hits
        public double SeenAt { get; private set; } = -99;      // the moment of the last picture that had him (host time)
        Vector3 off; int gone; double goneFrom; bool doubt, real;       // off: how far beside the network's word he stood there, along the floor. gone: pictures since then that should have had him. real: a picture had him (and the match has not only just begun)
        // after a scan: the maps lie on each other. Before a match: nobody seen yet, and what was in doubt stays so
        public void Clear() { Forget(); doubt = false; }
        public void Forget() { SeenAt = -99; off = Vector3.zero; gone = 0; real = false; }
        // the fight begins: until the camera has had its chance, his phone's word is good
        public void Begin(double t) { if (real && t - SeenAt < 3) return; Forget(); SeenAt = t; }
        // one of the two maps has slipped, and nobody knows how far: nothing counts until the camera has him again
        public void Doubt() { doubt = true; }
        public void Saw(double t, Vector3 beside) { off = !real || doubt || Math.Abs(t - SeenAt) > 1.5 ? beside : Vector3.Lerp(off, beside, .6f); SeenAt = t; gone = 0; doubt = false; real = true; }
        public void Missing(double t) { if (gone++ == 0) goneFrom = t; }
        // missing in at least so many pictures that should have had him, over at least so many seconds
        public bool Gone(double t, int pictures, double seconds) => gone >= pictures && t - goneFrom > seconds;
        // may the network's word (moved by Shift) stand for him at this moment?
        public bool Sure(double t) => !doubt && t - SeenAt > -Early && t - SeenAt < Carry;
        // may a circle be drawn at his feet? Only right after a picture that had him
        public bool Draw(double t) => real && !doubt && Math.Abs(t - SeenAt) < .6;
        // what is left to correct: all of it right after a picture, nothing two seconds later
        public Vector3 Shift(double t) { double a = Math.Abs(t - SeenAt); return off * (a < .5 ? 1 : Mathf.Clamp01((float)(1 - (a - .5) / 1.5))); }
        public float Beside => off.magnitude;
    }

    // Two phones line up once, and then each one's map creeps a little. Every time the camera sees the person, the sideways
    // gap between where they are seen and where the network says they are is measured, and a small Kalman filter turns those
    // gaps into: a turn, a shift, how far behind the phone this person stands, and how late the two phones' pictures are
    // against each other (0.9.37: no two phone models stamp their pictures alike, and at a run 30 ms are a hand's width).
    public class AlignFilter
    {
        const int D = 5; readonly double[] x = new double[D];                 // turn (rad), shift x, shift z, extra distance behind the phone, lag (s)
        readonly double[,] P = new double[D, D]; readonly double[] K = new double[D], H = new double[D]; readonly double[,] np = new double[D, D];
        static readonly double[] Prior = { .07, .16, .16, .10, .030 }, Drift = { .004, .025, .025, .01, .0015 }, Fresh = { .055, .12, .12, .10, .030 };    // one sigma; drift per sqrt(second); right after the scan (LineUp is good to a few centimetres; the lag is the phones' own and stays)
        double last = -1, restless = 1; int refused; float dy;        // restless: how much bigger the gaps are than they should be (1 = as expected)
        public int Count { get; private set; }
        public double LastAt { get; private set; } = -99;
        public float LastGap { get; private set; }
        // the person in this phone's picture of moment t is where their phone was at t + Lag
        public double Lag => x[4];
        public float Behind => Body.Back + (float)x[3];
        public string Info => Count + " looks, pictures " + (x[4] >= 0 ? "+" : "") + Mathf.RoundToInt((float)x[4] * 1000) + " ms, map turned " + Math.Round(x[0] * 57.3, 1) + " deg, moved " + Mathf.RoundToInt(Mathf.Sqrt((float)(x[1] * x[1] + x[2] * x[2])) * 100) + " cm, stands " + Mathf.RoundToInt(Behind * 100) + " cm behind the phone, restless " + Math.Round(restless, 1);

        public AlignFilter() { Reset(); }
        public void Reset() { for (int i = 0; i < D - 1; i++) x[i] = 0; dy = 0; Count = 0; LastAt = -99; restless = 1; Loosen(); for (int i = 0; i < D; i++) P[i, i] = Fresh[i] * Fresh[i]; }
        // believe the camera again, even if it puts the player metres away from where the network has them
        public void Widen() { double l = P[4, 4]; for (int i = 0; i < D; i++) for (int j = 0; j < D; j++) P[i, j] = i == j ? (i == 0 ? .16 : i < 3 ? 2.2 : i == 3 ? .02 : l) : 0; refused = 0; wide = 3; } int wide;
        // their map jumped: the place has to be learned again, the clocks have not changed
        public void Loosen() { double l = P[4, 4]; for (int i = 0; i < D; i++) for (int j = 0; j < D; j++) P[i, j] = i == j ? (i == 4 && l > 0 ? l : Prior[i] * Prior[i]) : 0; refused = 0; }

        // their map jumped (PlayerTrack.Jump...), but they did not: what was learned is moved along, so they stay where they are.
        // The places are given in this phone's space
        public void Jumped(Vector3 from, Vector3 to, Quaternion looked, float turn)
        {
            var was = Apply(from, looked, -9).head; double a = x[0]; x[0] = a - turn; var f = Body.Flat(looked); var g = Turn(f, turn);
            var now = Turn(to - g * (Body.Back + (float)x[3]), x[0]); x[1] = was.x - now.x; x[2] = was.z - now.z; Unsure();
        }
        // my own map jumped: everybody else is now somewhere else in it. from, to: where my phone should have been, and is
        public void MapMoved(Vector3 from, Vector3 to, float turn)
        {
            var v = Turn(new Vector3((float)x[1] - from.x, 0, (float)x[2] - from.z), turn); x[0] += turn; x[1] = v.x + to.x; x[2] = v.z + to.z; Unsure();
        }
        void Unsure() { P[0, 0] += .0004; P[1, 1] += .003; P[2, 2] += .003; }

        static Vector3 Turn(Vector3 v, double a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return new Vector3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c); }

        // the corrected person for a phone pose given in this phone's space (the pose of moment t + Lag)
        public Body Apply(Vector3 phone, Quaternion q, float floorY)
        {
            var f = Body.Flat(q);
            var h = Turn(phone - f * (Body.Back + (float)x[3]), x[0]) + new Vector3((float)x[1], .04f + dy, (float)x[2]);
            h.y = Mathf.Max(h.y, floorY + .9f);
            return new Body { head = h, floorY = floorY };
        }

        // sideways gap (m, + = the network puts them to the right of where they are seen) and how sure we were
        public float Gap(Vector3 phone, Quaternion q, Vector3 vel, Vector3 eye, Vector3 seenDir, out float sigma)
        {
            double r = Measure(phone, q, vel, eye, seenDir, false, out float dist);
            sigma = (float)Math.Sqrt(Var() + Noise(dist, 0)); return (float)r;
        }
        // how far their place lies beside the line from the eye to where they are seen (or along: how far away it is), and in H how that depends on what is learned
        double Measure(Vector3 phone, Quaternion q, Vector3 vel, Vector3 eye, Vector3 seenDir, bool along, out float dist)
        {
            var f = Body.Flat(q); var o = seenDir; o.y = 0; o = o.normalized; var n = along ? o : new Vector3(o.z, 0, -o.x);
            var v = Turn(phone - f * (Body.Back + (float)x[3]), x[0]);
            var h = v + new Vector3((float)x[1], 0, (float)x[2]); var d = h - eye; d.y = 0; dist = d.magnitude;
            var ft = Turn(f, x[0]); var vt = Turn(vel, x[0]);
            H[0] = n.x * v.z - n.z * v.x; H[1] = n.x; H[2] = n.z; H[3] = -(n.x * ft.x + n.z * ft.z); H[4] = n.x * vt.x + n.z * vt.z;
            return n.x * d.x + n.z * d.z;
        }
        double Var() { double s = 0; for (int i = 0; i < D; i++) for (int j = 0; j < D; j++) s += H[i] * P[i, j] * H[j]; return s; }
        static double Noise(float dist, float speed) { double s = .045 + .008 * dist + .02 * speed; return s * s; }
        void Learn(double r, double S)
        {
            for (int i = 0; i < D; i++) { double s = 0; for (int j = 0; j < D; j++) s += P[i, j] * H[j]; K[i] = s / S; }
            for (int i = 0; i < D; i++) x[i] -= K[i] * r;
            x[3] = Math.Max(-.12, Math.Min(.35, x[3])); x[4] = Math.Max(-.08, Math.Min(.08, x[4]));
            for (int i = 0; i < D; i++) for (int j = 0; j < D; j++) { double s = 0; for (int k = 0; k < D; k++) s += ((i == k ? 1 : 0) - K[i] * H[k]) * P[k, j]; np[i, j] = s; }
            for (int i = 0; i < D; i++) for (int j = 0; j < D; j++) P[i, j] = (np[i, j] + np[j, i]) * .5;
        }

        // the camera saw this person at time t in direction seenDir from eye; phone: their pose at t + Lag, vel: how they moved.
        // False = didn't fit (someone else?)
        public bool See(double t, Vector3 phone, Quaternion q, Vector3 vel, Vector3 eye, Vector3 seenDir)
        {
            if (last >= 0) { double el = Math.Min(20, Math.Max(0, t - last)); for (int i = 0; i < D; i++) P[i, i] = Math.Max(P[i, i], Math.Min(P[i, i] + Drift[i] * Drift[i] * el * (i < 3 ? restless : 1), Prior[i] * Prior[i] * 1.5)); }      // only ever adds: taking away from the diagonal alone would break the matrix
            last = t;
            double r = Measure(phone, q, vel, eye, seenDir, false, out float dist);
            if (dist < .7f) return false;
            double S = Var() + Noise(dist, vel.magnitude), lim = wide > 0 ? 6 : Math.Min(1.2, Math.Max(.22, 3 * Math.Sqrt(S))); if (wide > 0) wide--;
            LastGap = (float)r; restless += (Math.Min(40, 1 + 12 * Math.Max(0, r * r / S - 1.3)) - restless) * .08;
            if (Math.Abs(r) > lim) { if (++refused > 20) Loosen(); return false; }
            refused = 0; Learn(r, S); Count++; LastAt = t; return true;
        }
        // after See: how far away they stand along the floor (their feet on it, or how tall they look). rough: how wrong that may be (.1 = 10 %)
        public void SeeFar(Vector3 phone, Quaternion q, Vector3 vel, Vector3 eye, Vector3 seenDir, float range, float rough)
        {
            if (range < .5f) return; double r = Measure(phone, q, vel, eye, seenDir, true, out _) - range, s = .06 + rough * range, S = Var() + s * s; if (r * r > 12 * S) r = Math.Sign(r) * Math.Sqrt(12 * S); Learn(r, S);
        }
        // the top of the person in the picture is at this height where they stand (metres, this phone's space)
        public void SeeTop(float topY, float headYNow) { float e = topY - (headYNow + .12f); if (Mathf.Abs(e) < .45f) dy = Mathf.Clamp(dy + e * .12f, -.35f, .35f); }
    }
}
