// First-person arms: a rigged, gloved and sleeved arm model (PSX First Person Arms, CC0) on every gun.
// The normal hold of every finger is baked (ArmPoses, ArmHolds). Everything that moves is solved live: each hand is given a
// target (where the palm goes, which way it faces, where the fingers point) and shoulder, elbow, wrist and thumb follow.
// Reload: the hand takes the magazine out (or the empty one falls), fetches a new one from the pouch, pushes it in, slaps
// it and racks the gun. Bolt rifles are worked by the right hand, the pump by the left.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Arms
    {
        // a palm target in gun space, and the same thing as a place for the hand bone
        struct Palm { public Vector3 p, n, f; public float c; public Palm(Vector3 p, Vector3 n, Vector3 f, float c) { this.p = p; this.n = n; this.f = f; this.c = c; } }
        struct Spot { public Vector3 p; public Quaternion q; public Spot Off(Vector3 v) => new Spot { p = p + v, q = q }; }
        class Side
        {
            public Transform upper, fore, hand; public Transform[] finger = new Transform[12], thumb = new Transform[3]; public Transform tip;
            public Vector3 pm, f, n; public Spot hold; public Quaternion rest;
        }
        readonly Transform rig, holder;
        readonly Transform[] bones; readonly Quaternion[] hold;
        readonly GunCard card; readonly string cls;
        readonly Side L, R; readonly int[] trig;
        float trigger, magOff;
        // what the gun's moving parts should do now (Weapon moves them)
        public float Slide { get; private set; }                 // 0 closed .. 1 pulled back
        public bool MagHeld { get; private set; }                // the magazine is in the hand
        public bool MagShown { get; private set; } = true;
        public Vector3 MagPos { get; private set; } public Quaternion MagRot { get; private set; } = Quaternion.identity;

        public static Material Mat;
        // moments of the reload (0..1): Weapon plays the sounds and the jolts at these
        public const float TOut = .12f, TIn = .61f, TSlap = .69f, TRack = .80f, TBack = .86f, TShort = .9f;

        public Arms(GameObject prefab, Transform holder, string gunId, string gunCls, GunCard card)
        {
            var set = ArmPoses.Get(gunId); cls = gunCls; this.holder = holder; this.card = card;
            var inst = Object.Instantiate(prefab, holder, false);
            inst.name = "arms";
            rig = inst.transform;
            // the rig's camera bone sits on the view camera when the gun is at its hip position
            rig.localPosition = -set.hip - new Vector3(0, ArmPoses.CamY, 0);
            rig.localRotation = Quaternion.identity; rig.localScale = Vector3.one;
            var all = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (!all.ContainsKey(t.name)) all[t.name] = t;
            bones = new Transform[ArmPoses.Bones.Length]; flat = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) { all.TryGetValue(ArmPoses.Bones[i], out bones[i]); if (bones[i]) { flat[i] = bones[i].localRotation; bones[i].localRotation = set.hold[i]; } }
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (Mat) r.sharedMaterial = Mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                if (r is SkinnedMeshRenderer sk) { sk.updateWhenOffscreen = true; sk.quality = SkinQuality.Bone2; if (!Application.isPlaying) sk.forceMatrixRecalculationPerRender = true; }
            }
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Kill(a);
            foreach (var a in inst.GetComponentsInChildren<Animation>(true)) Kill(a);

            Transform B(string n) => all.TryGetValue(n, out var t) ? t : null;
            // the trigger finger lies along the right side of the wider receivers instead of going through them
            if (card != null && !card.Pistol && B("f_index.02.R") && B("f_index.03.R"))
            {
                Aim(B("f_index.02.R"), Pos(B("f_index.03.R")) - Pos(B("f_index.02.R")), new Vector3(-.12f, -.1f, 1));
                Aim(B("f_index.03.R"), Rot(B("f_index.03.R")) * Vector3.up, new Vector3(-.35f, -.15f, 1));
            }
            hold = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) hold[i] = bones[i] ? bones[i].localRotation : Quaternion.identity;
            L = Make(".L"); R = Make(".R");
            trig = new[] { System.Array.IndexOf(ArmPoses.Bones, "f_index.01.R"), System.Array.IndexOf(ArmPoses.Bones, "f_index.02.R") };

            Side Make(string s)
            {
                var o = new Side { upper = B("upper_arm" + s), fore = B("forearm" + s), hand = B("hand" + s), tip = B("f_middle.03" + s) };
                if (!o.upper || !o.fore || !o.hand) return null;
                string[] nm = { "f_index", "f_middle", "f_ring", "f_pinky" };
                Vector3 kn = Vector3.zero;
                for (int i = 0; i < 4; i++) { for (int k = 0; k < 3; k++) o.finger[i * 3 + k] = B(nm[i] + ".0" + (k + 1) + s); kn += Pos(o.finger[i * 3]) * .25f; }
                for (int k = 0; k < 3; k++) o.thumb[k] = B("thumb.0" + (k + 1) + s);
                Vector3 h = Pos(o.hand), f = (kn - h).normalized, ac = (Pos(o.finger[0]) - Pos(o.finger[9])).normalized, n = Vector3.Cross(f, ac).normalized;
                if (Vector3.Dot(Pos(o.tip) - kn, n) < 0) n = -n;
                var q = Rot(o.hand); var inv = Quaternion.Inverse(q);
                o.pm = inv * ((kn - h) * .62f); o.f = inv * f; o.n = inv * n; o.hold = new Spot { p = h, q = q }; o.rest = o.hand.localRotation;
                return o;
            }
        }
        static void Kill(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        public void Show(bool on) { if (rig.gameObject.activeSelf != on) rig.gameObject.SetActive(on); }
        public void Shot() { trigger = 1; } public bool OneHand; public Vector3 HandP, HandN, HandF; public float HandC; readonly Quaternion[] flat;       // only the right hand is in the picture and holds a bomb: where the palm is, where it faces, where the fingers point, how much they close

        /* ---------- gun-space helpers ---------- */
        Vector3 Pos(Transform t) => holder.InverseTransformPoint(t.position);
        Quaternion Rot(Transform t) => Quaternion.Inverse(holder.rotation) * t.rotation;
        void SetRot(Transform t, Quaternion q) => t.rotation = holder.rotation * q;
        void Aim(Transform t, Vector3 from, Vector3 to) => SetRot(t, Quaternion.FromToRotation(from, to) * Rot(t));
        static float E(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        static float K(float r, float a, float b) => E((r - a) / (b - a));

        Spot Place(Side s, Palm t)
        {
            var q = Quaternion.LookRotation(t.f, t.n) * Quaternion.Inverse(Quaternion.LookRotation(s.f, s.n));
            return new Spot { p = t.p - q * s.pm, q = q };
        }
        static Spot Mix(Spot a, Spot b, float k, Vector3 lift) => new Spot { p = Vector3.Lerp(a.p, b.p, k) + lift * Mathf.Sin(Mathf.PI * k), q = Quaternion.Slerp(a.q, b.q, k) };

        void Solve(Side s, Spot t, Vector3 pole)
        {
            Vector3 u = Pos(s.upper), f = Pos(s.fore), h = Pos(s.hand); float l1 = (f - u).magnitude, l2 = (h - f).magnitude;
            var dir = t.p - u; float d = Mathf.Min(dir.magnitude, (l1 + l2) * .995f); dir.Normalize();
            pole = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float c = (l1 * l1 + d * d - l2 * l2) / (2 * l1 * Mathf.Max(.001f, d)); var e = u + dir * l1 * c + pole * l1 * Mathf.Sqrt(Mathf.Max(0, 1 - c * c));
            Aim(s.upper, f - u, e - u);
            var f1 = Pos(s.fore); Aim(s.fore, Pos(s.hand) - f1, t.p - f1);
            // the wrist's turn is shared with the forearm, so the sleeve doesn't wring
            var ax = s.hand.localPosition.normalized; var rel = Quaternion.Inverse(Rot(s.fore)) * t.q * Quaternion.Inverse(s.rest);
            float tw = 2 * Mathf.Atan2(rel.x * ax.x + rel.y * ax.y + rel.z * ax.z, rel.w); if (tw > Mathf.PI) tw -= 2 * Mathf.PI; if (tw < -Mathf.PI) tw += 2 * Mathf.PI;
            s.fore.localRotation = s.fore.localRotation * Quaternion.AngleAxis(tw * .6f * Mathf.Rad2Deg, ax);
            SetRot(s.hand, t.q);
        }
        static readonly float[] Bend = { 31.5f, 43f, 28.6f };
        void Curl(Side s, float k)
        {
            if (Mathf.Abs(k) < .001f) return;
            for (int i = 0; i < 12; i++) if (s.finger[i]) s.finger[i].localRotation = s.finger[i].localRotation * Quaternion.Euler(Bend[i % 3] * k, 0, 0);
        }
        void Thumb(Side s, float k)
        {
            if (k <= 0) return; var h = Rot(s.hand);
            for (int i = 0; i < 3; i++)
            {
                if (!s.thumb[i]) return;
                var to = h * (i == 0 ? s.f * .35f + s.n * .9f : i == 1 ? s.f * .95f + s.n * .35f : s.f);
                var cur = i < 2 ? (Pos(s.thumb[i + 1]) - Pos(s.thumb[i])).normalized : Rot(s.thumb[i]) * Vector3.up;
                Aim(s.thumb[i], cur, Vector3.Lerp(cur, to.normalized, k * (i == 0 ? .45f : .8f)));
            }
        }

        // reloadK: -1 = not reloading, else 0..1. empty: the old magazine falls out and the gun is racked at the end.
        // fall: seconds since the empty magazine was let go. bolt / pump: 0..1 through the action after a shot, else -1
        public void Tick(float dt, float reloadK, bool empty, float fall, float bolt, float pump)
        {
            Slide = 0; MagHeld = false; MagShown = true;
            if (card == null || L == null || R == null) return;
            for (int i = 0; i < bones.Length; i++) if (bones[i]) bones[i].localRotation = hold[i];
            trigger = Mathf.Max(0, trigger - dt * 11);
            if (OneHand)
            {
                Solve(L, L.hold.Off(new Vector3(-.35f, -.85f, -.45f)), LPole); Solve(R, Place(R, new Palm(HandP, HandN, HandF, 0)), RPole);
                for (int i = 0; i < 12; i++) { var b = R.finger[i]; int k = b ? System.Array.IndexOf(bones, b) : -1; if (k >= 0) b.localRotation = flat[k] * Quaternion.Euler(Bend[i % 3] * HandC, 0, 0); } return;
            }
            if (reloadK >= 0) Reload(reloadK, empty, fall);
            else if (pump >= 0) Solve(L, L.hold.Off(new Vector3(0, 0, -.075f * PumpK(pump))), LPole);
            if (reloadK < 0 && bolt >= 0) Bolt(bolt);
            // trigger finger: a short squeeze on each shot
            float pull = trigger > .6f ? 1 : trigger / .6f;
            if (pull > 0) for (int t = 0; t < trig.Length; t++) { int i = trig[t]; if (i >= 0 && bones[i]) bones[i].localRotation = hold[i] * Quaternion.Euler(pull * (t == 0 ? 10 : 16), 0, 0); }
        }
        public static float PumpK(float t) => t < .4f ? E(t / .4f) : 1 - E((t - .45f) / .55f);
        static readonly Vector3 LPole = new Vector3(-.75f, -1, -.1f), RPole = new Vector3(.8f, -1, -.1f);

        void Reload(float r, bool empty, float fall)
        {
            var a = card; bool pistol = a.Pistol; float mz = (a.magBack + a.magFront) * .5f, low = a.magLow;
            var grabP = pistol || a.drum ? new Palm(new Vector3(-.004f, low - .006f, mz - (pistol ? .004f : 0)), new Vector3(.15f, 1, -.1f), new Vector3(.75f, .1f, .65f), .1f)
                                         : new Palm(new Vector3(-.012f, low + .045f, a.magFront + .004f), new Vector3(.3f, .25f, -1), new Vector3(1, .1f, .12f), .35f);
            var slapP = new Palm(new Vector3(-.004f, low - .012f, mz), new Vector3(.05f, 1, 0), new Vector3(.8f, 0, .6f), -.35f);
            var pouchP = new Palm(new Vector3(-.2f, -.46f, .12f), new Vector3(.4f, .6f, -.7f), new Vector3(.9f, .2f, .3f), .35f);
            var h = a.handle;
            var rackP = pistol ? new Palm(new Vector3(-.004f, h.y + .026f, -.022f), new Vector3(0, -1, .1f), new Vector3(1, -.05f, .15f), .25f)
                               : new Palm(new Vector3(h.x - .012f, h.y + .004f, h.z + .026f), new Vector3(.35f, -.05f, -1), new Vector3(.75f, .62f, .1f), .35f);
            Spot hold = L.hold, grab = Place(L, grabP), slap = Place(L, slapP), pouch = Place(L, pouchP), rack = Place(L, rackP);
            var down = new Vector3(0, -1, pistol ? .3f : .12f + Mathf.Tan(a.magTilt)).normalized;
            var under = grab.Off(down * (pistol ? .12f : .11f)); var back = new Vector3(0, 0, -.05f); var rackB = rack.Off(back); var slapD = slap.Off(new Vector3(0, -.055f, 0)); var free = rackB.Off(new Vector3(-.03f, .01f, -.02f));
            Spot t = hold; float c = 0, g = grabP.c;
            void Seg(float x, float y, Spot A, Spot Z, float ca, float cb, Vector3 lift) { if (r >= x && r <= y) { float q = K(r, x, y); t = Mix(A, Z, q, lift); c = ca + (cb - ca) * q; } }
            var no = Vector3.zero;
            if (empty) Seg(.02f, .34f, hold, pouch, 0, g, new Vector3(-.03f, -.05f, 0));
            else { Seg(0, .12f, hold, grab, 0, g, new Vector3(-.05f, -.04f, 0)); Seg(.12f, .24f, grab, under, g, g, no); Seg(.24f, .34f, under, pouch, g, g, no); }
            Seg(.34f, .38f, pouch, pouch, g, g, no); Seg(.38f, .55f, pouch, under, g, g, new Vector3(-.03f, .02f, .04f)); Seg(.55f, .62f, under, grab, g, g, no);
            Seg(.62f, .67f, grab, slapD, g, -.35f, no); Seg(.67f, .70f, slapD, slap, -.35f, -.35f, no);
            if (empty && !a.Bolt)
            {
                Seg(.70f, .78f, slap, rack, -.35f, rackP.c, new Vector3(-.05f, 0, .02f)); Seg(.78f, .85f, rack, rackB, rackP.c, rackP.c, no); Seg(.85f, .88f, rackB, free, rackP.c, 0, no); Seg(.88f, 1.01f, free, hold, 0, 0, new Vector3(-.04f, -.03f, 0));
                Slide = r < .78f ? 0 : r < .85f ? K(r, .78f, .85f) : r < .875f ? 1 - (r - .85f) / .025f : 0;
                if (pistol && r < .78f) Slide = 1;                 // an empty pistol stays open until it is racked
                else if (pistol && r < .85f) Slide = 1;
            }
            else { Seg(.70f, .9f, slap, hold, -.35f, 0, new Vector3(-.04f, -.02f, 0)); if (r > .9f) { t = hold; c = 0; } }
            Solve(L, t, LPole); Curl(L, c); Thumb(L, Mathf.Clamp01(c * 2.6f));

            // the magazine
            if (empty && r > .08f && r < .36f)
            {
                MagHeld = true; MagShown = fall < .75f;
                var dn = Quaternion.Inverse(holder.localRotation) * Vector3.down; float s = fall < 0 ? 0 : fall;
                MagPos = a.mag + down * Mathf.Min(.12f, s * 1.1f) + dn * (3.6f * s * s); MagRot = Quaternion.Euler(s * 210, 0, s * 90);
            }
            else if (r > TOut && r < .62f)
            {
                var dq = t.q * Quaternion.Inverse(grab.q);
                MagHeld = true; MagShown = !(r > .33f && r < .385f); MagRot = dq; MagPos = dq * (a.mag - grab.p) + t.p;
            }
            if (empty && a.Bolt && r > .7f) Bolt((r - .7f) / .3f);
        }

        // the right hand works a rifle bolt: lift, pull back, push home
        void Bolt(float q)
        {
            if (q >= 1) return; var h = card.handle;
            var knob = Place(R, new Palm(new Vector3(h.x + .03f, h.y + .01f, h.z - .03f), new Vector3(-.25f, -.1f, 1), new Vector3(-.55f, .75f, .25f), .5f));
            var b = new Vector3(0, 0, -.055f); Spot t; float c;
            if (q < .22f) { float w = E(q / .22f); t = Mix(R.hold, knob, w, new Vector3(.03f, .02f, 0)); c = .5f * w; }
            else if (q < .45f) { float w = E((q - .22f) / .23f); t = knob.Off(b * w); c = .5f; Slide = w; }
            else if (q < .68f) { float w = 1 - E((q - .45f) / .23f); t = knob.Off(b * w); c = .5f; Slide = w; }
            else { float w = E((q - .68f) / .32f); t = Mix(knob, R.hold, w, new Vector3(.03f, .01f, 0)); c = .5f * (1 - w); }
            Solve(R, t, RPole); Curl(R, c);
        }
    }
}
