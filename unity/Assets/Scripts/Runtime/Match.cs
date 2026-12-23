// Who is who in the camera picture, when several players walk about and cross each other (0.9.35). Every person the camera
// follows has a trail. Each new picture says how well the trail fits every player: the direction, the distance, how it moves
// and the colours of the clothes, against what the network says about them. Earlier pictures count too, so two people who pass
// each other keep their names, and all trails get their players together: nobody can be two people at once.
//   Matcher  names for the people in the picture, and how sure they are
//   Aim      who gets a shot: the person seen under the crosshair first, then an exact hit, and help from near misses last
// Nothing of it is stored or sent. Only uses Unity's Vector3 / Mathf, so it is tested outside Unity (tools/tracktest).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    // one person in one picture. dir: from the lens to the middle of the body. range 0: not known. top/low: clothes (Eyes.Dress)
    public struct Look { public Vector3 dir, top, low; public float range, rough, half; public bool dressed; }
    // one player at that moment, as the network has them. sigma: how far beside it they may be (metres)
    public struct Cand { public byte id; public Vector3 head, vel; public float sigma; }

    public class Matcher
    {
        const int Slots = 8, MaxTrails = 10; const float Guest = -4.2f;           // a person who fits nobody this well is a guest
        class Trail { public bool on; public int looks; public double t; public Vector3 dir, vel, top, low; public float half, margin; public bool dressed; public int owner = -1, guess = -1; public readonly float[] sum = new float[Slots]; public float guest, alien; }
        readonly Trail[] trails = new Trail[MaxTrails]; readonly int[] idOf = new int[Slots]; readonly Vector3[] top = new Vector3[Slots], low = new Vector3[Slots]; readonly int[] worn = new int[Slots];
        Vector3 eyeWas; double eyeT = -9; Vector3 eyeVel;
        // the answer for the looks of the last picture: the player's id (-1: nobody, or not sure), the best guess, and how sure
        public readonly int[] owner = new int[8], guess = new int[8]; public readonly float[] sure = new float[8], stranger = new float[8];         // stranger: how sure it is that this is no player at all
        public Matcher() { for (int i = 0; i < MaxTrails; i++) trails[i] = new Trail(); Clear(); }
        public void Clear() { foreach (var t in trails) t.on = false; for (int i = 0; i < Slots; i++) { idOf[i] = -1; worn[i] = 0; } eyeT = -9; }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v.normalized; }

        int SlotOf(byte id) { int free = -1; for (int i = 0; i < Slots; i++) { if (idOf[i] == id) return i; if (idOf[i] < 0 && free < 0) free = i; } if (free >= 0) { idOf[free] = id; worn[free] = 0; foreach (var t in trails) { t.sum[free] = -2; if (t.owner == free) t.owner = -1; } } return free; }
        static float Cloth(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { float r = 0; var x = a - c; var y = b - d; r += (x.x * x.x + x.y * x.y) / .016f + x.z * x.z / .20f; r += (y.x * y.x + y.y * y.y) / .016f + y.z * y.z / .20f; return r * .5f; }

        // how well this trail fits a player in this one picture (0 perfect, below that worse)
        float Fit(Trail tr, in Look k, in Cand c, int slot, Vector3 eye)
        {
            var to = c.head - eye; to.y = 0; var o = Flat(k.dir); var n = new Vector3(o.z, 0, -o.x); float side = Vector3.Dot(to, n), along = Vector3.Dot(to, o); if (along < .35f) return -12;
            float d = to.magnitude, s = Mathf.Sqrt(c.sigma * c.sigma + .0025f + d * d * 1e-4f), a = side / s, l = -.5f * Mathf.Min(a * a, 24);
            if (k.range > 0) { float r = Mathf.Log(along / k.range) / k.rough; l -= .5f * Mathf.Min(r * r, 9); }
            if (tr.looks > 3) { float seen = Vector3.Dot(tr.vel, n) * d, net = Vector3.Dot(c.vel - eyeVel, n), v = (seen - net) / (.5f + .3f * Mathf.Abs(net)); l -= .3f * Mathf.Min(v * v, 6); }
            if (k.dressed && worn[slot] >= 4) l -= .4f * Mathf.Min(Cloth(k.top, k.low, top[slot], low[slot]), 9);
            return l;
        }

        // a new picture: the people in it, and where the network has every player at that moment
        public void See(double t, Vector3 eye, Look[] looks, int n, List<Cand> players)
        {
            n = Math.Min(n, owner.Length); if (eyeT > 0 && t > eyeT) { float el = (float)(t - eyeT); if (el < .5f) eyeVel = Vector3.Lerp(eyeVel, (eye - eyeWas) * (1 / Mathf.Max(.02f, el)), .5f); else eyeVel = Vector3.zero; } eyeWas = eye; eyeT = t;
            for (int i = 0; i < Slots; i++) if (idOf[i] >= 0) { bool here = false; foreach (var p in players) if (p.id == idOf[i]) here = true; if (!here) { idOf[i] = -1; worn[i] = 0; } }
            foreach (var x in trails) if (x.on && (t - x.t > 1.4 || t < x.t - 5)) x.on = false;
            // which trail goes on in which look: near where it was going, about as big, in the same clothes
            var of = new int[n]; for (int i = 0; i < n; i++) of[i] = -1; var used = new bool[MaxTrails];
            for (int round = 0; round < n; round++)
            {
                float best = 1; int bi = -1, bt = -1; for (int i = 0; i < n; i++) if (of[i] < 0) for (int k = 0; k < MaxTrails; k++)
                        {
                            var x = trails[k]; if (!x.on || used[k]) continue; float el = (float)(t - x.t); if (el <= 0) continue; var at = (x.dir + x.vel * Mathf.Min(el, .35f)).normalized; float w = Mathf.Max(looks[i].half, .02f), c = (looks[i].dir.normalized - at).magnitude / (w * 1.1f + .02f + .25f * Mathf.Min(el, .5f));
                            float z = looks[i].half / Mathf.Max(.005f, x.half); if (z < 1) z = 1 / Mathf.Max(.05f, z); c += .25f * Mathf.Max(0, z - 1.25f); if (looks[i].dressed && x.dressed) c += .035f * Mathf.Min(9, Cloth(looks[i].top, looks[i].low, x.top, x.low)); if (c < best) { best = c; bi = i; bt = k; }
                        }
                if (bi < 0) break; of[bi] = bt; used[bt] = true;
            }
            for (int i = 0; i < n; i++)
            {
                var k = looks[i]; k.dir = k.dir.normalized; int id = of[i]; if (id < 0) { for (int q = 0; q < MaxTrails && id < 0; q++) if (!trails[q].on) id = q; if (id < 0) { double old = double.MaxValue; for (int q = 0; q < MaxTrails; q++) if (!used[q] && trails[q].t < old) { old = trails[q].t; id = q; } } used[id] = true; of[i] = id; var y = trails[id]; y.on = true; y.looks = 0; y.owner = y.guess = -1; y.margin = 0; y.guest = 0; y.vel = Vector3.zero; y.dressed = false; for (int q = 0; q < Slots; q++) y.sum[q] = 0; }
                var x = trails[id]; float el = x.looks > 0 ? Mathf.Max(.02f, (float)(t - x.t)) : .1f; if (x.looks > 0) { var v = (k.dir - x.dir) * (1 / el); float vm = v.magnitude; if (vm > 3) v = v * (3 / vm); x.vel = x.looks == 1 ? v * .5f : Vector3.Lerp(x.vel, v, .4f); }
                // what earlier pictures said fades; a phone's map is off by the same amount in all of them, so they are no independent witnesses
                float keep = Mathf.Exp(-el / 1.5f), w = .24f * Mathf.Min(1.5f, el / .08f); x.guest = x.guest * keep + Guest * w;
                foreach (var p in players) { int s = SlotOf(p.id); if (s < 0) continue; x.sum[s] = x.sum[s] * keep + Fit(x, k, p, s, eye) * w; }
                x.looks++; x.t = t; x.dir = k.dir; x.half = x.half <= 0 || x.looks < 2 ? k.half : Mathf.Lerp(x.half, k.half, .4f); if (k.dressed) { if (!x.dressed) { x.top = k.top; x.low = k.low; } else { x.top = Vector3.Lerp(x.top, k.top, .2f); x.low = Vector3.Lerp(x.low, k.low, .2f); } x.dressed = true; }
            }
            Name(t, players);
            for (int i = 0; i < owner.Length; i++) { owner[i] = guess[i] = -1; sure[i] = stranger[i] = 0; }
            for (int i = 0; i < n; i++)
            {
                var x = trails[of[i]]; owner[i] = x.owner >= 0 ? idOf[x.owner] : -1; guess[i] = x.guess >= 0 ? idOf[x.guess] : -1; sure[i] = x.margin; stranger[i] = x.owner < 0 ? x.alien : 0;
                // sure of it, and nobody else close by: learn the clothes
                if (x.owner < 0 || x.margin < 2.5f || !looks[i].dressed) continue; bool alone = true; for (int j = 0; j < n; j++) if (j != i && (looks[j].dir.normalized - looks[i].dir.normalized).magnitude < (looks[i].half + looks[j].half) * 1.15f) alone = false; if (!alone) continue;
                int o = x.owner; if (worn[o] == 0) { top[o] = looks[i].top; low[o] = looks[i].low; } else { float a = worn[o] < 12 ? .2f : .05f; top[o] = Vector3.Lerp(top[o], looks[i].top, a); low[o] = Vector3.Lerp(low[o], looks[i].low, a); } worn[o]++;
            }
        }

        // all trails that are in view get their players together. The best sum wins; how sure: how much worse it gets without that name
        readonly int[] live = new int[MaxTrails], pick = new int[MaxTrails], pick2 = new int[MaxTrails]; int liveN;
        void Name(double t, List<Cand> players)
        {
            liveN = 0; for (int k = 0; k < MaxTrails; k++) if (trails[k].on && t - trails[k].t < .45) live[liveN++] = k; if (liveN == 0) return; int mask = 0; foreach (var p in players) { int s = SlotOf(p.id); if (s >= 0) mask |= 1 << s; }
            float all = Best(mask, -1, -1, pick); int taken = 0; for (int i = 0; i < liveN; i++) if (pick[i] >= 0) taken |= 1 << pick[i];
            for (int i = 0; i < liveN; i++)
            {
                var x = trails[live[i]]; int s = pick[i]; float m = s < 0 ? 0 : all - Best(mask, i, s, pick2); x.guess = s; if (s < 0) { x.guess = -1; float b = -1e9f; for (int q = 0; q < Slots; q++) if (((mask & ~taken) >> q & 1) != 0 && x.sum[q] > b) { b = x.sum[q]; x.guess = q; } x.owner = -1; x.margin = 0; x.alien = x.looks < 4 ? 0 : Mathf.Min(20, x.guest - b); continue; } x.alien = 0;
                // a name is given when it is clear, and kept a little longer than it is given
                x.margin = m; x.owner = m > (x.owner == s ? .35f : 1f) && x.looks >= 2 ? s : -1;
            }
        }
        readonly float[,] dp = new float[MaxTrails + 1, 1 << Slots]; readonly sbyte[,] from = new sbyte[MaxTrails + 1, 1 << Slots];
        float Best(int mask, int notTrail, int notSlot, int[] who)
        {
            int full = 1 << Slots; for (int b = 0; b < full; b++) dp[0, b] = b == 0 ? 0 : -1e9f;
            for (int i = 0; i < liveN; i++)
            {
                var x = trails[live[i]]; for (int b = 0; b < full; b++) { dp[i + 1, b] = dp[i, b] + x.guest; from[i + 1, b] = -1; }
                for (int s = 0; s < Slots; s++) { if ((mask >> s & 1) == 0 || i == notTrail && s == notSlot) continue; int bit = 1 << s; float v = x.sum[s]; for (int b = 0; b < full; b++) if ((b & bit) != 0 && dp[i, b ^ bit] + v > dp[i + 1, b]) { dp[i + 1, b] = dp[i, b ^ bit] + v; from[i + 1, b] = (sbyte)s; } }
            }
            int at = 0; float best = -2e9f; for (int b = 0; b < full; b++) if (dp[liveN, b] > best) { best = dp[liveN, b]; at = b; } for (int i = liveN; i > 0; i--) { int s = from[i, at]; who[i - 1] = s; if (s >= 0) at ^= 1 << s; } return best;
        }
    }

    // one shot against everybody: who gets it
    public static class Aim
    {
        // foe: may be hit. miss: how far beside the body (0 or less: on it). seen: the camera sees this very person under the
        // crosshair. outside: the camera has this person's outline, and the crosshair is not in it. sure: how sure the name is.
        // was: how far beside this person that same line passed in the camera's picture (asked when somebody else is seen there)
        public struct Man { public bool foe, seen, outside; public float miss, dist, sure, was; public Zone zone; }
        // stranger: a person who is no player stands under the crosshair, this far away (0: nobody). help: near misses that count.
        // Returns the one who gets it, or -1 nobody, -2 a friend's body stops it, -3 a stranger's
        public static int Who(Man[] m, int n, float help, float stranger)
        {
            int best = -1, f; for (int i = 0; i < n; i++) if (m[i].seen) best = i;
            if (best >= 0)
            {
                // somebody nearer has stepped into the line since that picture was taken
                f = -1; for (int i = 0; i < n; i++) if (i != best && !m[i].outside && m[i].miss <= -.04f && m[i].was > -.08f && m[i].dist < m[best].dist - .35f && (f < 0 || m[i].dist < m[f].dist)) f = i;
                if (f >= 0) return m[f].foe ? f : -2; if (m[best].foe) return best; if (m[best].sure > 2) return -2;          // a friend stands there: his body stops the shot
            }
            // exactly on somebody: the one in front, and a friend's body stops it too
            best = -1; for (int i = 0; i < n; i++) if (m[i].foe && m[i].miss <= 0 && !m[i].outside && (best < 0 || m[i].dist < m[best].dist)) best = i;
            f = -1; for (int i = 0; i < n; i++) if (!m[i].foe && m[i].miss <= -.05f && !m[i].outside && (f < 0 || m[i].dist < m[f].dist)) f = i;
            if (stranger > 0 && (best < 0 || m[best].dist > stranger - .4f)) return -3;
            if (best >= 0) return f >= 0 && m[f].dist < m[best].dist - .4f ? -2 : best; if (f >= 0) return -2;
            // beside somebody: the one it passes closest, never the one who is merely nearer
            float least = 1e9f; for (int i = 0; i < n; i++) { if (!m[i].foe || m[i].miss > (m[i].outside ? Mathf.Min(help, .03f) : help)) continue; float a = Mathf.Max(0, m[i].miss) / Mathf.Max(.5f, m[i].dist) + (m[i].outside ? .02f : 0); if (a < least) { least = a; best = i; } } return best;
        }
    }
}
