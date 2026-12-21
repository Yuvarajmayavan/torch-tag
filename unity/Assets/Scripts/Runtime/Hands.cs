// First-person gloved hands and sleeves on every gun (ported from the web game's hand rig, original design):
// right hand on the grip with the index finger on the trigger, left hand on the foregrip (or cupping the pistol grip).
// The trigger finger squeezes on each shot; on reload the left hand pulls the magazine, goes to the pouch for a new one,
// inserts it with a slap and returns. Built from simple shapes with one glove material, so it costs little.
using UnityEngine;

namespace TorchTag
{
    public class Hands
    {
        // a hand placement in gun space: wrist position, rotation and 5 x [yaw, roll, curl1, curl2, curl3]
        class Pose { public Vector3 p; public Quaternion q = Quaternion.identity; public float[] f = new float[25]; }

        // finger rig (hand space: wrist at origin, fingers along +Z, back of the hand +Y, right thumb on -X)
        // index, middle, ring, pinky, thumb: knuckle x, y, z, segment lengths, width
        static readonly float[][] Knuckle =
        {
            new[] { -.0265f, .002f, .092f }, new[] { -.0085f, .003f, .096f }, new[] { .0095f, .002f, .093f }, new[] { .0265f, 0f, .085f }, new[] { -.031f, -.007f, .026f }
        };
        static readonly float[][] Len = { new[] { .041f, .025f, .021f }, new[] { .045f, .028f, .022f }, new[] { .042f, .026f, .021f }, new[] { .034f, .021f, .019f }, new[] { .042f, .032f, .027f } };
        static readonly float[] Wid = { .0205f, .021f, .0198f, .0178f, .0235f };
        static readonly float[] RestYaw = { .05f, 0, -.05f, -.13f, .72f };
        static readonly float[] RestRoll = { 0, 0, 0, 0, .95f };

        static float[] F(params float[] a) => a;
        // finger shapes: per finger [yaw, roll, curl1, curl2, curl3] (index, middle, ring, pinky, thumb)
        static readonly float[] Grip = F(.06f, 0, .45f, .7f, .45f, 0, 0, 1.45f, 1.6f, .95f, 0, 0, 1.5f, 1.6f, .95f, 0, 0, 1.55f, 1.5f, .9f, -.1f, .2f, .55f, .55f, .35f);
        static readonly float[] Wrap = F(0, 0, 1.05f, 1.15f, .75f, 0, 0, 1.1f, 1.2f, .8f, 0, 0, 1.15f, 1.2f, .8f, 0, 0, 1.2f, 1.2f, .8f, .1f, 0, .2f, .25f, .2f);
        static readonly float[] MagShape = F(0, 0, 1.0f, 1.25f, .8f, 0, 0, 1.15f, 1.35f, .85f, 0, 0, 1.25f, 1.35f, .85f, 0, 0, 1.3f, 1.35f, .85f, -.25f, .3f, .55f, .45f, .3f);
        static readonly float[] Cup = F(0, 0, .9f, 1.05f, .7f, 0, 0, 1.0f, 1.15f, .75f, 0, 0, 1.05f, 1.15f, .75f, 0, 0, 1.1f, 1.15f, .75f, .05f, 0, .1f, .15f, .1f);
        static readonly float[] Pull = { 0, 0, .18f, .42f, .3f };

        class Hand
        {
            public Transform wrist, sleeve, cuff;
            public Transform[] baseT = new Transform[5];
            public Transform[,] seg = new Transform[5, 3];
            public bool left;
        }

        readonly Transform holder, viewRoot;
        readonly Hand R, L;
        Pose poseR, poseL, magPose;
        readonly Pose pouchPose = new Pose(), downPose = new Pose(), tmp = new Pose();
        readonly Pose cur = new Pose(), curL = new Pose();
        Vector3 elbowR, elbowL;           // view-root space
        float trigger, actionT = -1;       // pump (shotgun) or bolt (sniper) after a shot
        Pose boltPose;
        readonly Pose targetR = new Pose();
        // reload props: the fresh magazine in the left hand, and old ones falling to the floor
        Transform freshMag; Vector3 magSize; Material mat;
        class Drop { public Transform t; public Vector3 v, w; public float life; }
        readonly System.Collections.Generic.List<Drop> drops = new System.Collections.Generic.List<Drop>();
        float lastReload = -1;
        readonly string id;
        static Mesh capsule, cylinder, cube;
        static Mesh cubeMesh() { if (!cube) { var c = GameObject.CreatePrimitive(PrimitiveType.Cube); cube = c.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(c); } return cube; }

        public Hands(Transform gunHolder, Transform root, string gunId, Material mat, Vector3 hip)
        {
            holder = gunHolder; viewRoot = root; id = gunId;
            if (!capsule) { var c = GameObject.CreatePrimitive(PrimitiveType.Capsule); capsule = c.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(c); }
            if (!cylinder) { var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cylinder = c.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(c); }
            R = Build(false, mat); L = Build(true, mat);
            this.mat = mat;
            magSize = gunId == "pistol" ? new Vector3(.024f, .1f, .032f) : gunId == "sniper" ? new Vector3(.032f, .085f, .07f) : new Vector3(.03f, .13f, .06f);
            if (gunId != "shotgun")
            {
                freshMag = Part(L.wrist, cubeMesh(), mat, new Vector3(0, -.045f, .085f), Quaternion.Euler(-15, 0, 0), magSize);
                freshMag.gameObject.SetActive(false);
            }

            // poses per weapon (gun space: sight line y = 0, muzzle +Z, grip near z = 0)
            switch (gunId)
            {
                case "shotgun":
                    poseR = MkPose(new Vector3(.022f, -.1f, -.045f), new Vector3(0, .6f, .8f), new Vector3(1, .2f, 0), Grip, false);
                    poseL = MkPose(new Vector3(-.017f, -.088f, .29f), new Vector3(0, 0, 1), new Vector3(-.55f, -.85f, 0), Wrap, true);
                    magPose = MkPose(new Vector3(-.006f, -.15f, .1f), new Vector3(0, 0, 1), new Vector3(0, -1, 0), MagShape, true);
                    break;
                case "sniper":
                    poseR = MkPose(new Vector3(.028f, -.13f, -.045f), new Vector3(0, .6f, .8f), new Vector3(1, .1f, 0), Grip, false);
                    poseL = MkPose(new Vector3(-.02f, -.14f, .36f), new Vector3(0, 0, 1), new Vector3(-.55f, -.85f, 0), Wrap, true);
                    magPose = MkPose(new Vector3(-.01f, -.19f, .16f), new Vector3(0, 0, 1), new Vector3(-.8f, -.5f, 0), MagShape, true);
                    break;
                case "pistol":
                    poseR = MkPose(new Vector3(.029f, -.088f, -.03f), new Vector3(0, .95f, .31f), new Vector3(1, 0, 0), Grip, false);
                    poseL = MkPose(new Vector3(-.027f, -.094f, -.02f), new Vector3(0, .9f, .45f), new Vector3(-1, .1f, -.1f), Cup, true);
                    magPose = MkPose(new Vector3(-.012f, -.16f, -.03f), new Vector3(0, 0, 1), new Vector3(-.8f, -.5f, 0), MagShape, true);
                    break;
                default:   // rifle
                    poseR = MkPose(new Vector3(.031f, -.2f, -.012f), new Vector3(0, .8f, .59f), new Vector3(1, .15f, 0), Grip, false);
                    poseL = MkPose(new Vector3(-.027f, -.13f, .34f), new Vector3(0, .15f, 1), new Vector3(-1, -.25f, 0), Wrap, true);
                    magPose = MkPose(new Vector3(-.012f, -.215f, .148f), new Vector3(0, 0, 1), new Vector3(-.8f, -.5f, 0), MagShape, true);
                    break;
            }
            boltPose = MkPose(new Vector3(.058f, -.052f, -.01f), new Vector3(0, .3f, 1), new Vector3(.6f, .8f, 0), MagShape, false);
            bool pistol = gunId == "pistol";
            // elbows sit behind and below the camera; the pouch is low on the left, out of view
            elbowR = hip + (pistol ? new Vector3(-.05f, -.3f, -.55f) : new Vector3(-.04f, -.385f, -.95f));
            elbowL = hip + (pistol ? new Vector3(-.28f, -.3f, -.55f) : new Vector3(-.44f, -.285f, -.75f));
            Copy(cur, poseR); Copy(curL, poseL);
            Apply(R, cur); Apply(L, curL);
        }

        // c = palm centre, k = knuckle line (pinky -> index), u = back of the hand; all in gun space
        static Pose MkPose(Vector3 c, Vector3 k, Vector3 u, float[] shape, bool left)
        {
            var y = u.normalized; var x = k.normalized; if (!left) x = -x;
            x = (x - y * Vector3.Dot(x, y)).normalized;
            var z = Vector3.Cross(x, y);
            var p = new Pose { q = Quaternion.LookRotation(z, y), p = c + y * .016f - z * .05f, f = (float[])shape.Clone() };
            return p;
        }
        static void Copy(Pose o, Pose a) { o.p = a.p; o.q = a.q; System.Array.Copy(a.f, o.f, 25); }

        Hand Build(bool left, Material mat)
        {
            var h = new Hand { left = left };
            float m = left ? -1 : 1;
            h.wrist = new GameObject(left ? "handL" : "handR").transform; h.wrist.SetParent(holder, false);
            // palm: a rounded slab from the wrist to the knuckles
            Part(h.wrist, capsule, mat, new Vector3(0, 0, .052f), Quaternion.Euler(90, 0, 0), new Vector3(.088f, .052f, .036f));
            // knuckle guard and back panel
            Part(h.wrist, capsule, mat, new Vector3(0, .014f, .085f), Quaternion.Euler(0, 0, 90), new Vector3(.02f, .042f, .02f));
            for (int i = 0; i < 5; i++)
            {
                var b = new GameObject("f" + i).transform; b.SetParent(h.wrist, false);
                b.localPosition = new Vector3(Knuckle[i][0] * m, Knuckle[i][1], Knuckle[i][2]);
                h.baseT[i] = b;
                Transform parent = b;
                for (int s = 0; s < 3; s++)
                {
                    var j = new GameObject("s" + s).transform; j.SetParent(parent, false);
                    if (s > 0) j.localPosition = new Vector3(0, 0, Len[i][s - 1]);
                    h.seg[i, s] = j;
                    float l = Len[i][s], w = Wid[i] * (s == 2 ? .9f : 1);
                    Part(j, capsule, mat, new Vector3(0, 0, l * .5f), Quaternion.Euler(90, 0, 0), new Vector3(w, l * .5f + w * .25f, w * .88f));
                    parent = j;
                }
            }
            // sleeve: cuff at the wrist, jacket sleeve towards the elbow (placed every frame)
            h.cuff = Part(h.wrist, cylinder, mat, new Vector3(0, .002f, -.012f), Quaternion.Euler(90, 0, 0), new Vector3(.082f, .018f, .074f));
            h.sleeve = Part(holder, cylinder, mat, Vector3.zero, Quaternion.identity, Vector3.one);
            return h;
        }

        static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = new GameObject("part"); go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go.transform;
        }

        void Apply(Hand h, Pose p)
        {
            h.wrist.localPosition = p.p; h.wrist.localRotation = p.q;
            float m = h.left ? -1 : 1;
            for (int i = 0; i < 5; i++)
            {
                float yaw = (RestYaw[i] + p.f[i * 5]) * Mathf.Rad2Deg, roll = (RestRoll[i] + p.f[i * 5 + 1]) * Mathf.Rad2Deg;
                h.baseT[i].localRotation = Quaternion.Euler(0, -yaw * m, roll * m);
                for (int s = 0; s < 3; s++) h.seg[i, s].localRotation = Quaternion.Euler(p.f[i * 5 + 2 + s] * Mathf.Rad2Deg, 0, 0);
            }
            // sleeve from the wrist back towards the elbow (at most 32 cm, it leaves the screen long before)
            var e = holder.InverseTransformPoint(viewRoot.TransformPoint(h.left ? elbowL : elbowR));
            var wr = p.p + p.q * new Vector3(0, .002f, -.02f);
            var d = e - wr; float len = Mathf.Min(.32f, d.magnitude); if (len < .01f) return;
            var dir = d / d.magnitude;
            h.sleeve.localPosition = wr + dir * len * .5f;
            h.sleeve.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            h.sleeve.localScale = new Vector3(.09f, len * .5f, .084f);
        }

        static void Mix(Pose o, Pose a, Pose b, float t)
        {
            o.p = Vector3.Lerp(a.p, b.p, t); o.q = Quaternion.Slerp(a.q, b.q, t);
            for (int i = 0; i < 25; i++) o.f[i] = Mathf.Lerp(a.f[i], b.f[i], t);
        }
        static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3 - 2 * k); }

        void DropMag()
        {
            var go = new GameObject("dropMag"); go.layer = holder.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = cubeMesh();
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = holder.TransformPoint(magPose.p + new Vector3(0, -.08f, 0));
            go.transform.rotation = holder.rotation; go.transform.localScale = magSize;
            drops.Add(new Drop { t = go.transform, v = holder.TransformVector(new Vector3(-.15f, -.6f, .1f)), w = new Vector3(Random.Range(-300, 300), Random.Range(-200, 200), Random.Range(-400, 400)), life = 1.1f });
        }
        void TickDrops(float dt)
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i]; d.life -= dt;
                if (d.life <= 0 || !d.t) { if (d.t) Object.Destroy(d.t.gameObject); drops.RemoveAt(i); continue; }
                d.v += Vector3.down * 9.8f * dt; d.t.position += d.v * dt; d.t.Rotate(d.w * dt, Space.Self);
            }
        }

        public void Show(bool on)
        {
            if (R.wrist.gameObject.activeSelf == on) return;
            R.wrist.gameObject.SetActive(on); L.wrist.gameObject.SetActive(on); R.sleeve.gameObject.SetActive(on); L.sleeve.gameObject.SetActive(on);
        }
        public void Shot() { trigger = 1; if (id == "shotgun" || id == "sniper") actionT = 0; }

        // reloadK: -1 not reloading, else 0..1 through the reload. magDrop: how far the magazine is out (gun space, metres)
        public void Tick(float dt, float reloadK, out float magDrop)
        {
            magDrop = 0;
            TickDrops(dt);
            if (freshMag) freshMag.gameObject.SetActive(reloadK >= .5f && reloadK < .78f);
            if (reloadK >= 0)
            {
                // the old magazine falls out as the hand pulls it (shotguns load shells instead)
                if (lastReload < .28f && reloadK >= .28f && id != "shotgun") DropMag();
                if (lastReload < .8f && reloadK >= .8f) Sfx.I?.Play("pickup", .6f, 1.3f);                 // slap it home
                if (lastReload < .88f && reloadK >= .88f && id != "shotgun") Sfx.I?.Play("rack", .75f);    // slide / charging handle
            }
            lastReload = reloadK;
            trigger = Mathf.Max(0, trigger - dt * 11);
            float pull = trigger > .6f ? 1 : trigger / .6f;

            // pump or bolt after a shot
            float pump = 0, bolt = 0;
            if (actionT >= 0)
            {
                float before = actionT; actionT += dt;
                if (id == "shotgun")
                {
                    // forend back and forward, 0.12 s in
                    if (before < .12f && actionT >= .12f) Sfx.I?.Play("pump", .8f);
                    pump = actionT < .12f ? 0 : actionT < .26f ? Ease((actionT - .12f) / .14f) : actionT < .42f ? 1 - Ease((actionT - .26f) / .16f) : 0;
                    if (actionT > .5f) actionT = -1;
                }
                else
                {
                    // right hand up to the bolt, lift, pull, push, back to the grip
                    if (before < .42f && actionT >= .42f) Sfx.I?.Play("rack", .8f);
                    bolt = actionT < .2f ? Ease(actionT / .2f) : actionT < .75f ? 1 : 1 - Ease((actionT - .75f) / .25f);
                    if (actionT > 1f) actionT = -1;
                }
            }

            // right hand: on the grip, index squeezes the trigger (or working the sniper bolt)
            Copy(targetR, poseR);
            for (int s = 0; s < 3; s++) targetR.f[2 + s] += Pull[2 + s] * pull;
            if (bolt > 0)
            {
                Mix(targetR, targetR, boltPose, bolt);
                float pullBack = actionT > .3f && actionT < .7f ? Mathf.Sin((actionT - .3f) / .4f * Mathf.PI) : 0;
                targetR.p += new Vector3(0, .015f * pullBack, -.07f * pullBack);
            }
            Mix(cur, cur, targetR, Mathf.Min(1, dt * 30));
            Apply(R, cur);

            // left hand: foregrip, or the reload
            if (reloadK < 0)
            {
                Mix(curL, curL, poseL, Mathf.Min(1, dt * 14));
                if (pump > 0) { Copy(tmp, curL); tmp.p += new Vector3(0, 0, -.075f * pump); Apply(L, tmp); }
                else Apply(L, curL);
                return;
            }
            float t = reloadK;
            // pouch: low on the left, below the screen (view-root space -> gun space)
            var pouchPos = holder.InverseTransformPoint(viewRoot.TransformPoint(new Vector3(-.2f, -.34f, .05f)));
            Copy(pouchPose, magPose); pouchPose.p = pouchPos; pouchPose.q = magPose.q * Quaternion.Euler(30, 0, 20);
            Copy(downPose, magPose); downPose.p += new Vector3(0, -.13f, 0);
            var down = downPose;
            if (t < .16f) Mix(tmp, poseL, magPose, Ease(t / .16f));                                 // hand to the magazine
            else if (t < .28f) { Mix(tmp, magPose, down, Ease((t - .16f) / .12f)); magDrop = .13f * Ease((t - .16f) / .12f); }   // pull it out
            else if (t < .5f) { Mix(tmp, down, pouchPose, Ease((t - .28f) / .22f)); magDrop = -1; } // away to the pouch (old one dropped)
            else if (t < .68f) { Mix(tmp, pouchPose, down, Ease((t - .5f) / .18f)); magDrop = .13f; }   // back with a new one
            else if (t < .8f) { float k = (t - .68f) / .12f; Mix(tmp, down, magPose, k * k); magDrop = .13f * (1 - k * k); }  // insert
            else if (t < .86f) { Copy(tmp, magPose); tmp.p += new Vector3(0, -.012f * Mathf.Sin((t - .8f) / .06f * Mathf.PI), 0); }  // slap
            else Mix(tmp, magPose, poseL, Ease((t - .86f) / .14f));                                // back to the foregrip
            Copy(curL, tmp);
            Apply(L, curL);
        }
    }
}
