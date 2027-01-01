// SEVEN DOORS: bombs and leaning out. Two bombs in every life; they fly, bounce and go off three seconds after they have left the hand.
// Walls stop the blast. Who leans out shows only his head and a shoulder, and only what shows can be hit. Plain C#, like the match itself:
// the phone that leads decides what a bomb does, every other phone lets the same bomb fly for the eye.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class SdBomb { public int id, by, team; public Vector3 p, v; public float t = SdMatch.Fuse, acc, born; public bool rest, gone; public int knocks; public float knock; public readonly byte[] seen = new byte[8]; }

    public partial class SdMatch
    {
        public const float Fuse = 3, Blast = 6.5f, Ball_ = .055f, Pull = 13; public const int BombsALife = 2; public readonly List<SdBomb> bombs = new List<SdBomb>(); int bombId; public readonly float[] nextBomb = new float[2]; public int thrown, blasted;

        /* ---------- leaning out ---------- */
        public static Vector3 Right(float yaw) { float a = yaw * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)); }
        public const float LeanFar = .40f;
        // the wish becomes a lean; a wall beside the head stops it
        public void Lean(SdMan m, float dt) { float w = m.Up && !m.air && !m.sprint && m.slide <= 0 ? Mathf.Clamp(m.leanTo, -1, 1) : 0; if (w != 0) { var d = Right(m.yaw) * (w > 0 ? 1 : -1); var o = m.p + new Vector3(0, Mathf.Lerp(1.05f, 1.62f, m.stand), 0); if (W.Ray(o, d, LeanFar + .2f, out float t, out _, out _)) w *= Mathf.Clamp01((t - .2f) / LeanFar); } m.lean = Mathf.MoveTowards(m.lean, w, dt * 5.5f); }
        // what the arm does: up with the bomb, thrown, back to the gun
        public static void Arm(SdMan m, float dt) { if (!m.Up) { m.hold = false; m.toss = -1; return; } if (m.hold) m.toss = Mathf.MoveTowards(Mathf.Max(0, m.toss), .35f, dt * 1.5f); else if (m.toss >= .36f) { m.toss += dt * 1.25f; if (m.toss >= 1) m.toss = -1; } else if (m.toss >= 0) { m.toss -= dt * 2; if (m.toss <= 0) m.toss = -1; } }

        /* ---------- bombs ---------- */
        public bool CanThrow(SdMan m) => phase == SdPhase.Play && m.Up && m.bombs > 0 && !School;
        // the hand that throws, and the speed: a bit upwards, farther when you look up
        public static Vector3 HandAt(SdMan m) => m.Eye + Right(m.yaw) * .20f + Dir(m.yaw, 0) * .25f + new Vector3(0, .06f, 0); public static Vector3 Speed(float yaw, float pitch, Vector3 vel) { var d = Dir(yaw, Mathf.Clamp(pitch - 10, -72, 60)); return d * 15.5f + new Vector3(vel.x, 0, vel.z) * .35f; }
        // from where it really can start: not behind a wall that the hand reaches through
        public Vector3 From(SdMan m) { var h = HandAt(m); var e = m.Eye; return W.Sees(e, h) ? h : e; }
        public bool Throw(SdMan m, Vector3 p, Vector3 v)
        {
            if (!CanThrow(m)) return false; m.hold = false; m.toss = .36f; if (Mirror) { m.bombs--; Net.Throw(p, v); return true; } m.bombs--; thrown++; m.safe = 0; nextBomb[m.team] = clock + 18; var b = new SdBomb { id = ++bombId & 127, by = m.id, team = m.team, p = p, v = v, born = clock }; bombs.Add(b); Say(SdEv.Toss, m.id, -1, b.id, 0, p, v); return true;
        }
        // one small step of a flying bomb, the same on every phone
        public void Fly(SdBomb b)
        {
            const float h = 1 / 60f; b.t -= h; if (b.rest) return; b.v.y -= Pull * h; var d = b.v * h; float l = d.magnitude; if (l < 1e-5f) return; var n1 = d * (1 / l);
            // the ball touches a wall before its middle does: it stops in front of it, bounces, and never ends nearer than its own half
            bool hit = W.Ray(b.p, n1, l + Ball_ * 1.6f, out float t, out var n, out _); if (hit) n = n.normalized; bool sea = W.Harbour && (b.p.z > 12.95f || b.p.y < -.1f); if (sea && b.p.y < -1.65f) { b.gone = b.rest = true; return; } if (d.y < 0 && !sea) { float g = (b.p.y - 0) / -d.y * l; if (b.p.y + d.y < Ball_ && (!hit || g < t)) { hit = true; t = Mathf.Max(0, g); n = Vector3.up; } }
            if (hit && Vector3.Dot(n, n1) > 0) n = -n; float cos = hit ? -Vector3.Dot(n, n1) : 1, free = hit ? t - Ball_ / Mathf.Max(.12f, cos) : l; if (hit && free < l)
            {
                var at = b.p + n1 * t; b.p += n1 * Mathf.Max(0, free); float beside = Vector3.Dot(b.p - at, n); if (beside < Ball_) { var q = b.p + n * (Ball_ - beside + .001f); var w = q - b.p; float wl = w.magnitude; if (wl > 1e-5f && !W.Ray(b.p, w * (1 / wl), wl, out _, out _, out _)) b.p = q; }
                float vn = Vector3.Dot(b.v, n); if (vn < 0) { bool floor = n.y > .6f; b.v = (b.v - n * vn) * (floor ? .68f : .74f) - n * (vn * (floor ? .36f : .42f)); b.knocks++; b.knock = Mathf.Min(1, -vn / 7); } if (n.y > .6f && b.v.sqrMagnitude < 1.1f) { b.rest = true; b.v = Vector3.zero; }
            }
            else b.p += d;
        }
        void Bombs(float dt)
        {
            for (int i = bombs.Count - 1; i >= 0; i--) { var b = bombs[i]; b.acc += dt; while (b.acc >= 1 / 60f) { b.acc -= 1 / 60f; Fly(b); } if (b.gone) { bombs.RemoveAt(i); if (!Mirror) Say(SdEv.Dust, -1, -1, 3, 0, new Vector3(b.p.x, -1.6f, b.p.z)); } else if (b.t <= 0 && !Mirror) { bombs.RemoveAt(i); Bang(b); if (phase == SdPhase.Over) return; } else if (b.t < -1.2f) bombs.RemoveAt(i); }
        }
        // how much of somebody the blast reaches, 0..1
        public float Reach(Vector3 p, SdMan m) { var a = p + new Vector3(0, .22f, 0); return (W.Sees(a, m.Chest) ? .5f : 0) + (W.Sees(a, m.Eye) ? .3f : 0) + (W.Sees(a, m.p + new Vector3(0, .25f, 0)) ? .2f : 0); }
        void Bang(SdBomb b)
        {
            blasted++; Say(SdEv.Boom, b.by, -1, b.id, 0, b.p); var by = men[b.by]; foreach (var m in men)
            {
                if (!m.alive || m.team == b.team && m != by) continue; float d = (m.Chest - b.p).magnitude; if (d > Blast) continue; float r = Reach(b.p, m); if (r <= 0) continue; float k = 1 - Mathf.Clamp01((d - 1.5f) / (Blast - 1.5f)); k = k * (2 - k); Hurt(m, by, 170 * k * r * (m == by ? .5f : by.bot && m.Person ? .7f : 1), Zone.Body, m.Chest, "bomb"); if (phase != SdPhase.Play) return;
            }
            foreach (var m in men) if (m.brain != null && m.team != b.team && (m.p - b.p).magnitude < 24) m.brain.Heard(by, 12);
        }
        // the line a bomb would take: places at every twelfth of a second, for the line on the screen and for the computer players
        readonly SdBomb trial = new SdBomb(); public int Path(Vector3 p, Vector3 v, Vector3[] line, out Vector3 end, int knocks = 2) { var b = trial; b.p = p; b.v = v; b.t = Fuse; b.rest = b.gone = false; b.knocks = 0; int n = 0; for (int i = 0; i < 180; i++) { if (i % 3 == 0 && n < line.Length && b.knocks < knocks) line[n++] = b.p; Fly(b); if (b.rest) break; } end = b.p; return n; }
        static readonly Vector3[] none = new Vector3[0];
        // a throw that lands near a place: two heights are tried
        public bool Lob(Vector3 from, Vector3 to, out Vector3 v, out Vector3 end)
        {
            v = end = Vector3.zero; var d = to - from; float y = d.y; d.y = 0; float l = d.magnitude; if (l < 4) return false; d *= 1 / l; for (int i = 0; i < 2; i++) { float a = (i == 0 ? 32 : 56) * Mathf.Deg2Rad, c = Mathf.Cos(a), q = (l * .86f) * Mathf.Tan(a) - y; if (q <= .1f) continue; float s = Mathf.Sqrt(Pull * l * l * .74f / (2 * c * c * q)); if (s > 16.5f) continue; v = d * (s * c) + new Vector3(0, s * Mathf.Sin(a), 0); Path(from, v, none, out end, 0); if ((end - to).sqrMagnitude < 9 && Mathf.Abs(end.y - to.y) < 1.4f) return true; } return false;
        }
    }
}
