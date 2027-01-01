// One computer player of SEVEN DOORS: sees only what is in front of his eyes, needs a moment to react, aims like a person (a little beside,
// then better), takes keys, brings them to the door, guards it, goes round another way, hides while he reloads, and plays dead himself.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class SdBrain
    {
        readonly SdMatch M; readonly SdMan me; readonly SdWorld W; public float skill; readonly System.Random R; public string job = "";
        readonly List<Vector3> way = new List<Vector3>(); int wi; Vector3 goal, wayTo; float wayT, thinkT, eyeT, now, stuckT; Vector3 was; SdMan foe; bool vis; float react, visT, lost = 99; float ey, ep, wy, wp, errT, tight; float burst, rest, side = 1, sideT, clickT; Vector3 noiseAt; float noiseT, glanceT, glance; int lane; float lieT, hideT, seekT; bool stop; readonly bool[] doubt = new bool[8];
        public static float BotK = .62f, BotBot = .7f, Loose = 2.3f, Slowly = 1.75f;      // how hard computer players hit people
        public SdBrain(SdMatch m, SdMan who, float s) { M = m; me = who; W = m.W; skill = s; R = m.R; eyeT = who.id * .017f; thinkT = who.id * .06f; me.gun = Pick(); me.ammo = me.gun.mag; lane = R.Next(4); }
        WeaponStats Pick() { string[] g = { "rifle", "rifle", "smg", "burst", "lmg", "shotgun", "spectre", "dmr" }; return TT.Weapons[TT.WeaponIndex(g[(me.id % 4 * 3 + R.Next(3)) % g.Length])]; }
        float F() => (float)R.NextDouble(); float F(float a, float b) => a + (b - a) * F();
        public void Fresh() { bombAt = null; me.leanTo = 0; peekT = 0; foe = null; vis = false; way.Clear(); goal = me.p; thinkT = F(0, .3f); lost = 99; noiseT = 0; hideT = lieT = fleeT = 0; lane = R.Next(4); if (F() < .35f) { me.gun = Pick(); me.ammo = me.gun.mag; } }

        /* ---------- what he gets to know ---------- */
        public void Felt(SdMan by) { if (foe == null || !vis) { noiseAt = by.p; noiseT = 1.6f; if (!vis) { foe = by; M.Know(me.team, by); react = Mathf.Lerp(.5f, .2f, skill); } } }
        public void Heard(SdMan by, float d) { if (by.team == me.team || vis) return; noiseAt = by.p + new Vector3(F(-2, 2), 0, F(-2, 2)); noiseT = 1.2f; if (F() < .5f) M.Know(me.team, by); }
        public void Told(SdMan b) { M.Know(me.team, b); if (foe == null && F() < .75f) { goal = b.p; job = "hunt"; thinkT = 2.5f; wayT = 0; } }
        // an enemy falls although nobody shot him: is he really dead?
        public void SawFall(SdMan m) { doubt[m.id] = F() < .10f + skill * .35f && (m.p - me.p).magnitude < 26 && W.Sees(me.Eye, m.Chest); if (foe == m && !doubt[m.id]) { foe = null; vis = false; } }

        public void Tick(float dt)
        {
            if (!me.alive) { if (me.air) M.Walk(me, Vector3.zero, false, dt); return; } now += dt; noiseT -= dt; hideT -= dt; seekT -= dt; fleeT -= dt; Look(dt); if (M.phase != SdPhase.Play) { M.Walk(me, Vector3.zero, false, dt); return; }
            if (me.lying) { Lying(dt); return; }
            thinkT -= dt; Watch(dt); if (thinkT <= 0) { thinkT = F(.35f, .6f); Think(); } if (me.hold) Toss(dt);
            Peek(dt); var wish = Move(dt, out bool jump); if (me.leanTo != 0 && job != "door" && job != "key" && fleeT <= 0) { wish *= foe != null ? .15f : 0; jump = false; } Aim(dt); Shoot(dt); M.Walk(me, wish, jump, dt);
        }

        /* ---------- seeing ---------- */
        void Look(float dt)
        {
            eyeT -= dt; lost += dt; if (foe != null && (!foe.alive || foe.lying && !doubt[foe.id])) { foe = null; vis = false; } if (vis) visT += dt; react -= dt; if (eyeT > 0) return; eyeT = .11f + F() * .03f;
            SdMan b = null; float bk = 0; var eye = me.Eye; var f = me.Look; foreach (var o in M.men)
            {
                if (o.team == me.team || !o.alive || o.lying && !doubt[o.id] || o.safe > 0 && !o.me) continue; var d = o.Chest - eye; float l = d.magnitude; if (l > 46) continue; bool front = l < 2.6f || Vector3.Dot(d, f) > l * (vis && foe == o ? .2f : .52f); if (!front && !(noiseT > 0 && (o.p - noiseAt).sqrMagnitude < 9 && F() < .4f)) continue;
                if (!W.Sees(eye, o.Chest) && !W.Sees(eye, o.Eye)) continue; M.Know(me.team, o); float k = 30 / (4 + l) + (o.keys > 0 ? .8f * o.keys : 0) + (o.gold ? 6 : 0) + (o == foe ? 1.2f : 0) + (o.hp < 50 ? .8f : 0); if (k > bk) { bk = k; b = o; }
            }
            if (b != null) { if (b != foe || !vis) { var d = b.Chest - eye; float off = Vector3.Dot(d.normalized, f); if (b != foe || lost > 1.2f) { react = Mathf.Max(react, Slowly * Mathf.Lerp(.85f, .34f, skill) * F(.8f, 1.35f) + (1 - Mathf.Clamp01(off)) * .3f); Miss(1); visT = 0; tight = 0; } } foe = b; vis = true; lost = 0; }
            else vis = false; if (foe != null && lost > 6) foe = null;
        }
        // an enemy is known behind a corner: he leans out instead of walking into the open
        void Peek(float dt)
        {
            peekIn -= dt; if (me.leanTo != 0) { peekT -= dt; if (peekT <= 0 || me.sprint || me.hold || fleeT > 0 || foe == null && job != "hold") { me.leanTo = 0; peekIn = F(1.2f, 3); } return; }
            if (peekIn > 0 || me.sprint || me.air || me.hold || fleeT > 0 || me.reload > 0) return; peekIn = .25f; Vector3? at = foe != null && !vis && lost < 3 ? M.lastAt[me.team, foe.id] + new Vector3(0, 1.3f, 0) : (Vector3?)null; if (!at.HasValue) { if (job == "hold" && wi >= way.Count && !vis && F() < .10f) { me.leanTo = F() < .5f ? -1 : 1; peekT = F(.8f, 1.8f); } return; }
            var eye = me.Eye; if (W.Sees(eye, at.Value)) return; for (int s = -1; s < 2; s += 2) { var o = eye + SdMatch.Right(me.yaw) * (s * SdMatch.LeanFar); if (W.Sees(eye, o) && W.Sees(o, at.Value)) { me.leanTo = s; peekT = F(1.4f, 3); return; } }
        }
        void Miss(float k) { float s = Mathf.Lerp(6.5f, 3.2f, skill) * k; wy = F(-s, s); wp = F(-s * .6f, s * .45f); ey = wy; ep = wp; }

        /* ---------- what to do ---------- */
        void Go(Vector3 g, string why) { if ((g - goal).sqrMagnitude > 1 || why != job) wayT = 0; goal = g; job = why; }
        void Think()
        {
            if (Bombing()) return;
            // badly hurt: away from his guns, and wait until it stops hurting
            if (fleeT > 0 && job == "flee") { if ((goal - me.p).sqrMagnitude < 1 && me.hp > 95) fleeT = 0; else return; }
            if (me.hp < 62 && me.hurtT < 1.2f && foe != null && fleeT < -4 && F() < Mathf.Lerp(.35f, .8f, skill) && !me.gold) { var h = Hide(foe); if (h.HasValue) { fleeT = F(3.5f, 6); Go(h.Value, "flee"); return; } }
            var dr = M.Door; stop = false; if (dr == null) { Go(me.p, "wait"); return; } int need = M.Need - M.locks[me.team]; var spot = dr.Front;
            if (me.gold) { Go(spot, "door"); return; }
            if (me.keys > 0 && !M.Last) { bool now_ = me.keys >= need || me.keys >= 2 || me.hp < 70 || (me.p - spot).magnitude < 12 || F() < .55f; if (now_ && !(vis && foe != null && (foe.p - me.p).magnitude < 9 && me.hp > 50 && F() < .5f)) { Go(spot, "door"); return; } }
            // the nearest key, unless a friend is nearer
            SdKey bk = null; float bd = M.Last ? 90 : 24; foreach (var k in M.keys) { if (k.fake && M.men[k.by].team == me.team) continue; if (k.fake && doubt[k.by] || M.Kept(k, me)) continue; float d = (k.p - me.p).magnitude + Mathf.Abs(k.p.y - me.p.y) * 3; bool other = false; foreach (var o in M.men) if (o != me && o.team == me.team && o.Up && (o.p - k.p).magnitude + 1 < d && (!o.Person || (o.p - k.p).magnitude < 4)) other = true; if (other && !k.gold) continue; if (other) d += 6; if (d < bd) { bd = d; bk = k; } }
            if (bk != null) { Go(bk.p, "key"); return; }
            if (me.hp < 55 && !vis) { int bt = -1; float td = 16; for (int i = 0; i < 3; i++) { float d = (M.TeaAt[i] - me.p).magnitude; if (M.tea[i] <= 1 && d < td) { td = d; bt = i; } } if (bt >= 0) { Go(M.TeaAt[bt], "tea"); return; } }
            // rule 1: hurt and unseen? then he falls over and waits for somebody to come for the key
            if (M.rule == SdRule.Dead && !vis && lost > 1.5f && M.ruleT > 8 && F() < (me.hp < 80 ? .16f : .045f) && M.CanLie(me)) { bool free = true; foreach (var o in M.men) if (o != me && o.team == me.team && o.lying) free = false; if (free) { M.Lie(me); lieT = F(6, 13); return; } }
            // somebody of them carries keys, and we know where
            SdMan pr = null; float pd = 30; foreach (var o in M.men) if (o.team != me.team && o.Up && (o.keys > 0 || o.gold) && M.Knows(me.team, o.id, 3.5f)) { float d = (M.lastAt[me.team, o.id] - me.p).magnitude - (o.gold ? 20 : 0); if (d < pd) { pd = d; pr = o; } }
            if (pr != null && (pr.gold || pd < 16 && F() < .5f)) { Go(M.lastAt[me.team, pr.id], "hunt"); return; }
            if (vis) return;
            // two of the four watch the door from a place with a free look at it, longer when the others are about to open it
            int slot = me.id % 4; bool danger = M.locks[1 - me.team] >= M.Need - 1; if (holdT > 0 && job == "hold" && (goal - dr.p).magnitude < 17) { if ((goal - me.p).sqrMagnitude < 1.5f) holdT -= .47f; return; }
            if (slot < 2 && (danger || F() < .75f)) { holdT = F(4, 9); Go(Near(dr.p + dr.o * 3, 5, 14, true), "hold"); return; }
            int kn = -1; float kd = 20; for (int i = 0; i < 8; i++) if (M.men[i].team != me.team && M.men[i].Up && M.Knows(me.team, i, 2.5f)) { float d = (M.lastAt[me.team, i] - me.p).magnitude; if (d < kd) { kd = d; kn = i; } }
            if (kn >= 0 && F() < .3f) { Go(M.lastAt[me.team, kn], "hunt"); return; }
            if (job != "roam" || (goal - me.p).sqrMagnitude < 2 || seekT <= 0) { if (job == "roam" && (goal - me.p).sqrMagnitude < 2 && F() < .6f) { holdT = F(2, 6); Go(me.p, "hold"); return; } seekT = F(8, 14); if (F() < .3f) lane = R.Next(4); Go(F() < .62f ? Near(dr.p + dr.o * 3, 4, 15, false) : Near(new Vector3(me.team == 0 ? F(-8, 12) : F(-12, 8), 0, F(-9, 12)), 0, 6, false), "roam"); }
        }
        float holdT;

        /* ---------- bombs ---------- */
        // he throws where he knows somebody behind a wall, or two of them together; and he runs when one lies near him
        Vector3? bombAt; Vector3 bombV; float bombT, peekT, peekIn;
        bool Bombing()
        {
            if (me.hold) return true; if (me.bombs <= 0 || !M.CanThrow(me) || me.reload > 0 || me.air || me.gold || M.clock < 12 || M.clock < M.nextBomb[me.team] || fleeT > 0 && job == "flee") return false; var from = M.From(me); SdMan b = null; float bk = 0; foreach (var o in M.men)
            {
                if (o.team == me.team || !o.Up || !M.Knows(me.team, o.id, 2.4f)) continue; var at = M.lastAt[me.team, o.id]; var d = at - me.p; float l = Mathf.Sqrt(d.x * d.x + d.z * d.z); if (l < 8.5f || l > 23 || Mathf.Abs(d.y) > 4) continue; int near = 0; foreach (var q in M.men) if (q != o && q.team == o.team && q.Up && M.Knows(me.team, q.id, 2.4f) && (M.lastAt[me.team, q.id] - at).sqrMagnitude < 16) near++; bool seen = vis && foe == o; float k = (seen ? .05f : .42f) + near * .35f + (o.keys > 1 ? .2f : 0); if (k > bk) { bk = k; b = o; }
            }
            if (b == null || F() > bk * Mathf.Lerp(.35f, .8f, skill)) return false; var to = M.lastAt[me.team, b.id] + new Vector3(F(-1.2f, 1.2f), .1f, F(-1.2f, 1.2f)); if (!M.Lob(from, to, out var v, out var end) || (end - me.p).sqrMagnitude < 42) return false; foreach (var q in M.men) if (q != me && q.team == me.team && q.Up && (q.p - from).sqrMagnitude < 2.2f && Vector3.Dot(q.p - from, v) > 0) return false;
            bombV = v; bombAt = to; bombT = F(.5f, .75f); me.hold = true; me.leanTo = 0; M.nextBomb[me.team] = M.clock + 3; thinkT = 1; return true;
        }
        void Toss(float dt) { bombT -= dt; if (bombT > 0) return; var from = M.From(me); if (bombAt.HasValue && M.Lob(from, bombAt.Value, out var v, out _)) bombV = v; if (!M.Throw(me, from, bombV)) me.hold = false; bombAt = null; thinkT = .3f; }
        void Watch(float dt)
        {
            foreach (var b in M.bombs)
            {
                if (b.team == me.team && b.by != me.id || b.seen[me.id] == 2 || b.t < .25f) continue; var d = b.p - me.p; if (d.sqrMagnitude > 52 || Mathf.Abs(d.y) > 3) continue; if (b.seen[me.id] == 0) { if (M.clock - b.born < Mathf.Lerp(1.5f, .7f, skill) || !W.Sees(me.Eye, b.p + new Vector3(0, .1f, 0))) continue; b.seen[me.id] = (byte)(F() < .25f + skill * .7f ? 1 : 2); if (b.seen[me.id] == 2) continue; }
                // away: behind something, or as far as the time allows
                b.seen[me.id] = 2; me.hold = false; Vector3 best = me.p; float bk = -1e9f; for (int i = 0; i < 16; i++) { float an = i * .3927f + F(0, .3f), q = F(3, 7.5f); int j = W.Closest(me.p + new Vector3(Mathf.Sin(an) * q, 0, Mathf.Cos(an) * q)); if (j < 0) continue; var p = W.NodeAt(j); if (Mathf.Abs(p.y - me.p.y) > 1.2f) continue; float far = (p - b.p).magnitude, run = (p - me.p).magnitude, k = Mathf.Min(far, 8) + (W.Sees(b.p + new Vector3(0, .25f, 0), p + new Vector3(0, 1, 0)) ? 0 : 5) - Mathf.Max(0, run - 6 * b.t) * 2; if (k > bk) { bk = k; best = p; } } fleeT = b.t + .25f; thinkT = b.t + .1f; me.leanTo = 0; Go(best, "flee"); wayT = 0; return;
            }
        }
        // a place to stand near something; sees: with a free look at it
        Vector3 Near(Vector3 c, float a, float b, bool sees) { var best = c; float bk = -1e9f; for (int i = 0; i < 14; i++) { var p = W.Somewhere(R); if (i % 2 == 0) { float an = F(0, 6.283f), q = F(a, b); int j = W.Closest(c + new Vector3(Mathf.Sin(an) * q, 0, Mathf.Cos(an) * q)); if (j < 0) continue; p = W.NodeAt(j); } float d = (p - c).magnitude, k = -Mathf.Max(0, d - b) - Mathf.Max(0, a - d) * .5f + F() * 2; if (sees && !W.Sees(p + Vector3.up * 1.5f, c + Vector3.up * 1.2f)) k -= 5; foreach (var o in M.men) if (o != me && o.team == me.team && o.alive && (o.p - p).sqrMagnitude < 9) k -= 2; if (k > bk) { bk = k; best = p; } } return best; }

        /* ---------- going ---------- */
        float Lane(int j) { var p = W.NodeAt(j); int l = p.y > 2.4f ? 3 : p.z > 11.5f ? 1 : p.z < -8.8f ? 2 : Mathf.Abs(p.z) < 5 ? 0 : 4; return l == lane ? 0 : l == 4 ? .25f : .8f; }
        Vector3 Move(float dt, out bool jump)
        {
            jump = false; me.ads = me.sprint = false; bool flee = fleeT > 0 && job == "flee"; bool fight = vis && foe != null && react < .15f && !flee; float dist = foe != null ? (foe.p - me.p).magnitude : 99; bool carry = job == "door" && (me.gold || me.keys > 0), key = job == "key";
            if (wayT <= 0 && M.paths > 0) { M.paths--; wayT = F(2.2f, 3.4f); wayTo = goal; if (W.Path(me.p, goal, way, me.gold || key && M.Last ? null : (Func<int, float>)Lane) < 0) { way.Clear(); thinkT = 0; } wi = 1; } wayT -= dt;
            if ((wayTo - goal).sqrMagnitude > 2.5f) wayT = Mathf.Min(wayT, .15f);
            // the next corner
            var to = Vector3.zero; float left = 0; if (wi < way.Count) { to = way[wi] - me.p; to.y = 0; left = to.magnitude; if (left < .35f || wi + 1 < way.Count && left < .8f && W.Line(me.p, way[wi + 1])) { wi++; if (wi < way.Count) { to = way[wi] - me.p; to.y = 0; left = to.magnitude; } } }
            var wish = left > .12f ? to * (1 / Mathf.Max(.001f, left)) : Vector3.zero; if (wi >= way.Count) wish = Vector3.zero;
            if (fight && !carry && !(key && (goal - me.p).magnitude < 5))
            {
                // side steps, forward when far, back when very near or badly hurt
                sideT -= dt; if (sideT <= 0) { sideT = F(.45f, 1.25f); side = F() < .5f ? -side : side; if (F() < .18f) side = 0; crouchT = F() < .16f + (dist > 16 ? .22f : 0) ? F(.5f, 1.4f) : 0; if (F() < .05f + skill * .07f && dist < 16) jump = true; } crouchT -= dt; me.crouch = crouchT > 0;
                var d = foe.p - me.p; d.y = 0; d = d.normalized; var r = new Vector3(d.z, 0, -d.x); float want = me.gun.cls == "shotgun" ? 5 : me.gun.cls == "smg" ? 8 : 12, fwd = dist > want * 1.35f ? .75f : dist < want * .55f ? -.55f : .1f; if (me.hp < 38 && foe.hp > 60) fwd = -.8f;
                var w2 = r * side + d * fwd; if (w2.sqrMagnitude > 1) w2 = w2.normalized; var pr = me.p + w2 * .75f; if (!W.Free(pr, SdWorld.R, me.Tall) || Mathf.Abs(W.Floor(pr, SdWorld.Step, .1f, out _) - me.p.y) > .5f) { side = -side; w2 = wish * .7f; } wish = w2; me.ads = dist > 7 && burst > 0;
            }
            else
            {
                me.crouch = flee && wi >= way.Count; if (me.reload > 0 && lost < 3 && !carry && foe != null) { if (hideT <= 0) { hideT = 3; var h = Hide(foe); if (h.HasValue) { goal = h.Value; job = "hide"; wayT = 0; thinkT = me.reload + .2f; } } }
                float rest_ = 0; for (int i = wi; i < way.Count; i++) rest_ += i == wi ? left : (way[i] - way[i - 1]).magnitude; me.sprint = wish != Vector3.zero && rest_ > 3.5f && (flee || !vis && (lost > 2.2f || carry || key));
                if (vis && foe != null && !carry && !key) wish *= .55f;
            }
            // friends give way to each other
            foreach (var o in M.men) if (o != me && o.Up) { var d = me.p - o.p; if (Mathf.Abs(d.y) > 1) continue; d.y = 0; float q = d.sqrMagnitude; if (q < .72f && q > 1e-4f) wish += d * (.55f / Mathf.Sqrt(q)); }
            if (wish.sqrMagnitude > 1) wish = wish.normalized;
            // stuck: another way, and a jump
            if (wish.sqrMagnitude > .2f && me.leanTo == 0) { stuckT += dt; if (stuckT > .7f) { if ((me.p - was).sqrMagnitude < .09f) { wayT = 0; jump = !me.air; side = -side; stuckN++; if (stuckN > 3) { thinkT = 0; job = ""; stuckN = 0; } } else stuckN = 0; was = me.p; stuckT = 0; } } else { stuckT = 0; was = me.p; }
            return wish;
        }
        float crouchT, fleeT; int stuckN; public int Stuck => stuckN;
        Vector3? Hide(SdMan from) { Vector3? b = null; float bd = 9; for (int i = 0; i < 12; i++) { float an = F(0, 6.283f), q = F(1.5f, 7); int j = W.Closest(me.p + new Vector3(Mathf.Sin(an) * q, 0, Mathf.Cos(an) * q)); if (j < 0) continue; var p = W.NodeAt(j); float d = (p - me.p).magnitude; if (d < bd && Mathf.Abs(p.y - me.p.y) < 1 && !W.Sees(from.Eye, p + Vector3.up * 1.1f)) { bd = d; b = p; } } return b; }

        /* ---------- aiming ---------- */
        void Aim(float dt)
        {
            float ty, tp, fast; if (me.hold && bombAt.HasValue) { ty = Mathf.Atan2(bombV.x, bombV.z) * Mathf.Rad2Deg; tp = -14; fast = 420; }
            else if (foe != null && (vis || lost < 1.1f || me.leanTo != 0 && lost < 3))
            {
                // beside at first, then nearer and nearer; a running enemy is harder
                errT -= dt; tight = Mathf.MoveTowards(tight, 1, dt * Mathf.Lerp(.55f, 1.4f, skill)); float still = Loose * Mathf.Lerp(3.9f, 1.35f, skill) * (me.hurtT < .5f ? 1.5f : 1), run = Loose * foe.vel.magnitude * Mathf.Lerp(.62f, .26f, skill) * (10 / Mathf.Max(5, (foe.p - me.p).magnitude)); if (errT <= 0) { errT = F(.16f, .36f); float s = (still + run) * Mathf.Lerp(3.0f, 1, tight); wy = Gauss() * s; wp = Gauss() * s * .62f; } ey = Mathf.Lerp(ey, wy, Mathf.Min(1, dt * 9)); ep = Mathf.Lerp(ep, wp, Mathf.Min(1, dt * 9));
                var at = vis ? (F() < .02f ? foe.Eye : foe.Chest + (headish ? new Vector3(0, .26f, 0) : Vector3.zero)) : M.lastAt[me.team, foe.id] + Vector3.up * 1.2f; var d = at - me.Eye; float h = Mathf.Sqrt(d.x * d.x + d.z * d.z); ty = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + ey; tp = -Mathf.Atan2(d.y, h) * Mathf.Rad2Deg + ep; fast = Mathf.Lerp(230, 480, skill);
            }
            else
            {
                Vector3 d; if (noiseT > 0) d = noiseAt - me.p; else if (wi < way.Count) { d = way[wi] - me.p; if (d.sqrMagnitude < 2 && wi + 1 < way.Count) d = way[wi + 1] - me.p; } else if (job == "guard" && M.Door != null) d = Vector3.zero; else d = Vector3.zero; d.y = 0; glanceT -= dt; if (glanceT <= 0) { glanceT = F(.8f, 2.4f); glance = F() < .45f ? F(-55, 55) : 0; if (d.sqrMagnitude < .5f) glance = F(-120, 120); }
                ty = (d.sqrMagnitude > .3f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : me.yaw + (glanceT > .7f ? 0 : glance * dt * 2)) + (me.sprint || d.sqrMagnitude <= .3f ? 0 : glance); tp = 2; fast = noiseT > 0 ? 330 : 210;
            }
            float dy = Mathf.DeltaAngle(me.yaw, ty), dp = tp - me.pitch, max = fast * dt; me.yaw += Mathf.Clamp(dy * Mathf.Min(1, dt * 13), -max, max); me.pitch = Mathf.Clamp(me.pitch + Mathf.Clamp(dp * Mathf.Min(1, dt * 11), -max, max), -70, 70);
        }
        float Gauss() { float a = 0; for (int i = 0; i < 4; i++) a += F(); return (a - 2) * 1.05f; }
        bool headish; public float Wants;

        /* ---------- shooting ---------- */
        void Shoot(float dt)
        {
            var s = me.gun; if (me.toss >= 0) return; me.cool -= dt; clickT -= dt; rest -= dt; burst -= dt; if (me.reload > 0) { me.reload -= dt * (me.boost > 0 ? 1.8f : 1); if (me.reload <= 0) me.ammo = s.mag; return; }
            if (me.ammo <= 0 || !vis && lost > 2.5f && me.ammo < s.mag * .55f) { me.reload = s.reload * 1.15f; hideT = 0; return; }
            if (foe == null || react > 0 || !vis || M.phase != SdPhase.Play || me.safe > 1.2f || me.sprint) return; var d = foe.Chest - me.Eye; float l = d.magnitude; float off = Vector3.Dot(d, me.Look) / Mathf.Max(.01f, l); float lim = Mathf.Cos(Mathf.Min(.5f, .45f / Mathf.Max(1, l) + .035f)); if (off < lim) return;
            if (s.cls == "shotgun" && l > 14) return; if (rest > 0) return; if (burst <= 0) { if (burst > -90) { rest = Slowly * F(.25f, .75f) * Mathf.Lerp(1.5f, .8f, skill); burst = -99; headish = F() < .1f + skill * .2f; return; } burst = l < 7 ? F(.6f, 1.2f) : F(.22f, .62f); }
            if (me.cool > 0 || !s.auto && clickT > 0) return;
            // no shot through a friend
            foreach (var o in M.men) if (o != me && o.team == me.team && o.Up) { float q = l; if (M.Meets(o, me.Eye, me.Look, .12f, ref q, out _)) { rest = .15f; return; } }
            if (me.me) { me.brain.Wants = .12f; return; }
            me.cool = Mathf.Max(me.cool, -dt) + s.rate; clickT = F(.19f, .34f); me.ammo--; int n = Mathf.Max(1, s.pellets); float sp = s.spread * (me.ads ? .5f : 1) + me.vel.magnitude * .0016f; SdMatch.Trace r = default; float sum = 0; SdMan got = null; Zone gz = Zone.Body; Vector3 ga = default;
            for (int i = 0; i < n; i++) { var dir = SdMatch.Dir(me.yaw + F(-1, 1) * sp * 57.3f, me.pitch + F(-1, 1) * sp * 57.3f); var tr = M.Line(me, me.Eye, dir, 0); if (i == 0 || tr.man != null) r = tr; if (tr.man != null) { got = tr.man; gz = tr.zone; ga = tr.end; sum += s.damage * SdMatch.FarK(s, (tr.end - me.Eye).magnitude) * SdMatch.ZoneK(tr.zone); } }
            M.Shot(me, me.Eye, r); if (got != null) M.Hurt(got, me, sum / SdMatch.ZoneK(gz) * (got.me || got.remote ? BotK : BotBot), gz, ga);
        }

        /* ---------- playing dead ---------- */
        void Lying(float dt)
        {
            lieT -= dt; SdMan n = null; float nd = 99; foreach (var o in M.men) if (o.team != me.team && o.Up) { float d = (o.p - me.p).magnitude; if (d < nd && W.Sees(me.p + Vector3.up * .4f, o.Chest)) { nd = d; n = o; } }
            if (n != null && lieT > .3f) { var look = me.p - n.p; look.y = 0; bool away = Vector3.Dot(look.normalized, SdMatch.Dir(n.yaw, 0)) < .35f; if (nd < 2.6f || nd < 9 && away) { M.Rise(me); foe = n; vis = true; lost = 0; react = Mathf.Lerp(.55f, .3f, skill); tight = .5f; ey = ep = 0; M.Know(me.team, n); return; } if (nd < 14) lieT = Mathf.Max(lieT, .6f); }
            if (lieT <= 0) M.Rise(me); M.Walk(me, Vector3.zero, false, dt);
        }
    }
}
