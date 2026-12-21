// 0.5 first-person arms: a rigged, gloved and sleeved arm model (PSX First Person Arms, CC0) posed on each gun.
// The hold pose of every finger and both arms was solved offline for each gun (ArmPoses.cs); here the left arm
// blends between baked poses for the reload (hand to the magazine well, down out of view, back, slap) and the
// shotgun pump, and the trigger finger squeezes on each shot. The whole rig rides on the gun holder, so recoil,
// sway and aiming move hands and gun together.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Arms
    {
        readonly Transform rig;
        readonly Transform[] bones;
        readonly ArmPoses.Set set;
        readonly string cls;
        readonly List<int> left = new List<int>();          // left arm + left hand bones
        readonly int[] trig;                                  // right index finger joints
        float trigger, actionT = -1, lastReload = -1;
        readonly Quaternion[] cur;

        public static Material Mat;

        public Arms(GameObject prefab, Transform holder, string gunId, string gunCls)
        {
            set = ArmPoses.Get(gunId); cls = gunCls;
            var inst = Object.Instantiate(prefab, holder, false);
            inst.name = "arms";
            rig = inst.transform;
            // the rig's camera bone sits on the view camera when the gun is at its hip position
            rig.localPosition = -set.hip - new Vector3(0, ArmPoses.CamY, 0);
            rig.localRotation = Quaternion.identity; rig.localScale = Vector3.one;
            var all = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (!all.ContainsKey(t.name)) all[t.name] = t;
            bones = new Transform[ArmPoses.Bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                all.TryGetValue(ArmPoses.Bones[i], out bones[i]);
                var n = ArmPoses.Bones[i];
                if (n.EndsWith(".L") && (n.StartsWith("upper_arm") || n.StartsWith("forearm") || n.StartsWith("hand") || n.StartsWith("f_") || n.StartsWith("thumb") || n.StartsWith("palm"))) left.Add(i);
            }
            trig = new[] { System.Array.IndexOf(ArmPoses.Bones, "f_index.01.R"), System.Array.IndexOf(ArmPoses.Bones, "f_index.02.R") };
            cur = (Quaternion[])set.hold.Clone();
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (Mat) r.sharedMaterial = Mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                if (r is SkinnedMeshRenderer sk) { sk.updateWhenOffscreen = true; sk.quality = SkinQuality.Bone2; }
            }
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Object.Destroy(a);
            foreach (var a in inst.GetComponentsInChildren<Animation>(true)) Object.Destroy(a);
            Apply(set.hold);
        }

        void Apply(Quaternion[] q) { for (int i = 0; i < bones.Length; i++) if (bones[i]) bones[i].localRotation = q[i]; }

        public void Show(bool on) { if (rig.gameObject.activeSelf != on) rig.gameObject.SetActive(on); }
        public void Shot() { trigger = 1; if (cls == "shotgun" || cls == "sniper") actionT = 0; }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        // reloadK: -1 not reloading, else 0..1 through the reload
        public void Tick(float dt, float reloadK)
        {
            // left arm: where along the reload are we (0 hold, 1 magazine well, 2 low)
            Quaternion[] a = set.hold, b = set.hold; float k = 0;
            if (reloadK >= 0)
            {
                float r = reloadK;
                if (r < .14f) { a = set.hold; b = set.mag; k = Ease(r / .14f); }
                else if (r < .3f) { a = set.mag; b = set.low; k = Ease((r - .14f) / .16f); }
                else if (r < .52f) { a = set.low; b = set.low; k = 0; }
                else if (r < .72f) { a = set.low; b = set.mag; k = Ease((r - .52f) / .2f); }
                else if (r < .86f) { a = set.mag; b = set.mag; k = 0; }
                else { a = set.mag; b = set.hold; k = Ease((r - .86f) / .14f); }
                if (lastReload < .2f && r >= .2f && cls != "shotgun") Sfx.I?.Play("pin", .5f, .8f);              // magazine out
                if (lastReload < .76f && r >= .76f) Sfx.I?.Play("pickup", .6f, 1.3f);                              // slap it home
                if (lastReload < .88f && r >= .88f && cls != "shotgun") Sfx.I?.Play("rack", .75f);                 // charging handle
            }
            lastReload = reloadK;

            // shotgun pump / sniper bolt after a shot
            float pump = 0;
            if (actionT >= 0)
            {
                float before = actionT; actionT += dt;
                if (cls == "shotgun")
                {
                    if (before < .12f && actionT >= .12f) Sfx.I?.Play("pump", .8f);
                    pump = actionT < .12f ? 0 : actionT < .26f ? Ease((actionT - .12f) / .14f) : actionT < .42f ? 1 - Ease((actionT - .26f) / .16f) : 0;
                    if (actionT > .5f) actionT = -1;
                }
                else
                {
                    if (before < .42f && actionT >= .42f) Sfx.I?.Play("rack", .8f);
                    if (actionT > .6f) actionT = -1;
                }
            }

            float follow = Mathf.Min(1, dt * 30);
            foreach (int i in left)
            {
                var target = Quaternion.Slerp(a[i], b[i], k);
                if (pump > 0 && set.pump != null && reloadK < 0) target = Quaternion.Slerp(target, set.pump[i], pump);
                cur[i] = Quaternion.Slerp(cur[i], target, follow);
                if (bones[i]) bones[i].localRotation = cur[i];
            }
            // trigger finger: a short squeeze on each shot
            trigger = Mathf.Max(0, trigger - dt * 11);
            float pull = trigger > .6f ? 1 : trigger / .6f;
            for (int t = 0; t < trig.Length; t++)
            {
                int i = trig[t]; if (i < 0 || !bones[i]) continue;
                bones[i].localRotation = set.hold[i] * Quaternion.Euler(pull * (t == 0 ? 14 : 22), 0, 0);
            }
        }
    }
}
