// The same people in a real fight (SEVEN DOORS): they run, strafe, crouch, slide, jump and fall. The legs follow the way they go, the
// chest and the gun follow the eyes. Free motions by Quaternius (CC0), put on our skeletons by tools/fighters/ual.py.
using System;
using UnityEngine;

namespace TorchTag
{
    public struct FightPose { public float speed, dir, low, pitch, reload; public bool air, sprint, slide, lying, dead, gunUp; public Vector3 aim; public int fall; }

    public partial class Fighter
    {
        public static Fighter MakeFor(string id, Transform parent, int layer) { var d = FighterData.Get(id, true); if (d == null) return null; var go = new GameObject("fighter-" + id); go.transform.SetParent(parent, false); var f = go.AddComponent<Fighter>(); f.faceSize = 512; f.Build(d, layer); f.Ready(); return f; }
        static readonly string[] Gaits = { "sIdle", "sWalk", "sJog", "sSprint", "sLow", "sLowWalk", "sAir", "sSlide" }; const int Idle_ = 0, Walk_ = 1, Jog_ = 2, Sprint_ = 3, Low_ = 4, LowWalk_ = 5, Air_ = 6, Slide_ = 7;
        static Move[] gait; static Move die, die2, rise; int[] gm; readonly float[] gw = new float[8], want = new float[8]; Quaternion[] acc, one; float phase, idleT, turn, bodyT = -1, bodyK, flinchV, flinch, flinchY, flinchYV, landV, dip; Move body; bool wasLying, wasDead; float legYaw; int iThL, iCalf; Vector3 bodyHip;
        void Ready()
        {
            if (gait == null || gait[0] == null) { gait = new Move[8]; for (int i = 0; i < 8; i++) gait[i] = Move.Get(Gaits[i]); die = Move.Get("sDie"); die2 = Move.Get("sDie2"); rise = Move.Get("sRise"); }
            var m = gait[0]; if (m == null) return; gm = new int[m.nb]; for (int i = 0; i < m.nb; i++) gm[i] = D.B(m.bone[i]); acc = new Quaternion[m.nb]; one = new Quaternion[64]; gw[0] = 1; Skin.updateWhenOffscreen = false; Skin.localBounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(2.6f, 2.4f, 2.6f)); Skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Skin.receiveShadows = false; now = UnityEngine.Random.value * 9; holdK = 1;
        }
        // a bullet pushes the shoulder; a landing bends the knees
        public void Flinch(float a, float side) { flinchV += a; flinchYV += side; } public void Landed(float v) { landV = Mathf.Min(1, v * .12f); }
        static void Add(Quaternion[] a, Quaternion[] q, int n, float w, ref bool first) { if (first) { for (int i = 0; i < n; i++) { var x = q[i]; a[i] = new Quaternion(x.x * w, x.y * w, x.z * w, x.w * w); } first = false; return; } for (int i = 0; i < n; i++) { var x = q[i]; var y = a[i]; float s = x.x * y.x + x.y * y.y + x.z * y.z + x.w * y.w < 0 ? -w : w; a[i] = new Quaternion(y.x + x.x * s, y.y + x.y * s, y.z + x.z * s, y.w + x.w * s); } }

        // one step of a fight. near: somebody looks at him from close by (face and fingers are worth the time then)
        public void Fight(float dt, in FightPose f, bool near)
        {
            now += dt; int n = gait[0].nb; bool full = f.dead || f.lying || bodyT >= 0;
            if (f.dead && !wasDead) { body = f.fall == 1 ? die2 : die; bodyT = 0; bodyK = 0; } if (f.lying && !wasLying && !f.dead) { body = die; bodyT = 0; bodyK = 0; } if (!f.lying && !f.dead && (wasLying || wasDead)) { if (wasDead) { body = null; bodyT = -1; bodyK = 0; } else { body = rise; bodyT = 0; } } wasDead = f.dead; wasLying = f.lying;

            /* legs: which way, how fast */
            float s = f.speed, dir = f.dir; bool back = Mathf.Abs(dir) > 112; float legs = s < .3f ? 0 : back ? Mathf.DeltaAngle(0, dir + 180) : dir; legs = Mathf.Clamp(legs, -72, 72); turn = Mathf.Lerp(turn, legs, Mathf.Min(1, dt * 10));
            Array.Clear(want, 0, 8); if (f.slide) want[Slide_] = 1; else if (f.air) want[Air_] = 1; else if (f.low > .5f) { float k = Mathf.Clamp01(s / .9f); want[LowWalk_] = k; want[Low_] = 1 - k; } else if (s < .15f) want[Idle_] = 1; else if (f.sprint) { float k = Mathf.Clamp01((s - 2) / 3.5f); want[Sprint_] = .82f * k; want[Walk_] = 1 - .82f * k; } else { float k = Mathf.Clamp01((s - 1) / 3.2f); want[Jog_] = .62f * k; want[Walk_] = (1 - .62f * k) * Mathf.Clamp01(s / .8f); want[Idle_] = 1 - want[Jog_] - want[Walk_]; }
            float sum = 0; for (int i = 0; i < 8; i++) { gw[i] = Mathf.MoveTowards(gw[i], want[i], dt * (i == Air_ || i == Slide_ ? 9 : 6.5f)); sum += gw[i]; } if (sum < .01f) { gw[0] = 1; sum = 1; }
            float round = f.low > .5f ? Mathf.Lerp(1.5f, .72f, Mathf.Clamp01(s / 2.2f)) : f.sprint ? Mathf.Lerp(.95f, .60f, Mathf.Clamp01(s / 6.2f)) : Mathf.Lerp(1.25f, .70f, Mathf.Clamp01(s / 4.4f)); phase += dt / round * (back ? -1 : 1) * (s > .05f ? 1 : .6f); phase -= Mathf.Floor(phase); idleT += dt / 2.5f;
            var h = Vector3.zero; bool first = true; for (int i = 0; i < 8; i++) { if (gw[i] < .004f || gait[i] == null) continue; float w = gw[i] / sum; bool cyc = i == Walk_ || i == Jog_ || i == Sprint_ || i == LowWalk_; gait[i].Round(cyc ? phase : idleT, one, out var q); h += q * w; Add(acc, one, n, w, ref first); }

            /* falling, lying, getting up: the whole body follows one recorded motion */
            if (body != null) { bodyT += dt * (body == rise ? 1.5f : body == die2 ? 1.1f : 1.55f); bodyK = Mathf.MoveTowards(bodyK, 1, dt * 7); if (body == rise && bodyT > rise.Length - .2f) { bodyK = Mathf.Clamp01((rise.Length - bodyT) / .2f); if (bodyT >= rise.Length) { body = null; bodyT = -1; bodyK = 0; } } if (body != null) { body.Sample(Mathf.Min(bodyT, body.Length - .001f), false, one, out var bh); h = Vector3.Lerp(h, bh, bodyK); for (int i = 0; i < n; i++) { acc[i] = Quaternion.Slerp(acc[i].normalized, one[i], bodyK); } } } else bodyK = 0;
            for (int i = 0; i < n; i++) if (gm[i] >= 0) pose[gm[i]] = acc[i].normalized;
            for (int i = 0; i < bone.Length; i++) if (near || !IsSmall(i)) bone[i].localRotation = pose[i];
            landV = Mathf.Max(0, landV - dt * 3.2f); dip = Mathf.Lerp(dip, landV, Mathf.Min(1, dt * 18)); h.y -= dip * .16f; bone[iRoot].localPosition = D.pos[iRoot]; var at = transform.TransformPoint(h * leg); bone[iRoot].position += at - bone[iPelvis].position;

            /* chest and head: where he looks; the legs turned under them */
            float up = 1 - bodyK; var R = transform.rotation; if (up > .01f)
            {
                if (Mathf.Abs(turn) > .5f) { Turn(bone[iPelvis], R, Quaternion.Euler(0, turn * up, 0)); bone[iRoot].position += at - bone[iPelvis].position; }
                for (float rest = Mathf.Min(dt, .3f); rest > 0; rest -= .016f) { float h1 = Mathf.Min(rest, .016f); flinchV += (-flinch * 190 - flinchV * 17) * h1; flinch += flinchV * h1; flinchYV += (-flinchY * 190 - flinchYV * 17) * h1; flinchY += flinchYV * h1; }
                float p = f.sprint ? 4 : f.pitch * .34f, y = -turn * .5f, lean = f.gunUp ? 5 : 0; var q1 = Quaternion.Euler((p + lean - flinch * 6) * up, (y + flinchY * 7) * up, 0); if (iS1 < 0) { iS1 = D.B("Spine1"); } Turn(bone[iS1], R, q1); Turn(bone[iSpine2], R, q1); Turn(bone[iNeck], R, Quaternion.Euler((f.sprint ? -9 : f.pitch * .16f - lean) * up, 0, 0));
            }
            /* the gun */
            Aiming = f.gunUp && up > .5f && f.reload < 0; AimAt = f.aim; away = false; if (Gun != null && up > .35f) { foreReload = f.reload; HoldTick(dt); foreReload = -1; } else if (near) Relax();
        }
        int iS1 = -1; float foreReload = -1; bool[] small; bool IsSmall(int i) { if (small == null) { small = new bool[bone.Length]; for (int k = 0; k < bone.Length; k++) { string s = D.bone[k]; bool body_ = Array.IndexOf(gait[0].bone, s) >= 0 || s == "Root"; small[k] = !body_; } } return small[i]; }
        // the gun leaves the hands (he has fallen): the caller lets it drop
        public HeldGun LetGo() { var g = Gun; Gun = null; return g; }
    }
}
