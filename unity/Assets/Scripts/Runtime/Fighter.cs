// One person on the screen: body, clothes, face, recorded motion with soft changes between moves, breathing, blinking, a look
// towards the camera, lips that follow a voice, and any gun of the game held properly in both hands (or carried on the back).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TorchTag
{
    // a gun for a fighter's hands: a copy of the model and where it is held (gun space, metres)
    public class HeldGun { public GameObject go; public string id; public bool pistol; public Vector3 grip, fore; public float muzzle; }

    public partial class Fighter : MonoBehaviour
    {
        public FighterData D { get; private set; } public string Id => D.id; public SkinnedMeshRenderer Skin { get; private set; } public FacePic Face { get; private set; }
        Transform[] bone; readonly List<Material> mats = new List<Material>(); Material headMat; RenderTexture headRt; Mesh own; Texture headTex, headMask; int faceSize = 1024;
        float leg = 1, t, fade = 1, fadeLen = .35f, now; Move move; bool loop; Quaternion[] from, pose, sample; Vector3 hip, fromHip; int[] map; string idleMove; float backTo; Action onEnd;
        int iPelvis, iRoot, iNeck, iHead, iSpine2;

        public static Fighter Make(string id, Transform parent, int layer, int faceSize = 1024)
        {
            var d = FighterData.Get(id); if (d == null) return null; var go = new GameObject("fighter-" + id); go.transform.SetParent(parent, false); var f = go.AddComponent<Fighter>(); f.faceSize = faceSize; f.Build(d, layer); return f;
        }
        static Texture2D Tex(string id, string part, string k) => Resources.Load<Texture2D>("Fighters/" + id + "_" + part + "_" + k);
        void Build(FighterData d, int layer)
        {
            D = d; int n = d.bone.Length; bone = new Transform[n]; for (int i = 0; i < n; i++) { bone[i] = new GameObject(d.bone[i]).transform; bone[i].SetParent(d.parent[i] < 255 ? bone[d.parent[i]] : transform, false); bone[i].localPosition = d.pos[i]; bone[i].localRotation = d.rot[i]; }
            var sh = Shader.Find("RoomWars/Fighter"); foreach (var p in d.part)
            {
                var m = new Material(sh) { name = d.id + "-" + p }; var c = Tex(d.id, p, "c"); m.mainTexture = c; var b = Tex(d.id, p, "n"); if (b) m.SetTexture("_BumpMap", b); else m.SetFloat("_Bump", 0); var s = Tex(d.id, p, "s"); if (s) m.SetTexture("_SpecMap", s);
                if (p == "opacity") { m.SetFloat("_Cut", .42f); m.SetFloat("_Cull", 0); m.SetFloat("_Bump", 0); m.renderQueue = 2450; } if (p == "head") { headMat = m; headTex = c; headMask = s; m.SetFloat("_Gloss", .42f); } mats.Add(m);
            }
            var go = new GameObject("body"); go.transform.SetParent(transform, false); Skin = go.AddComponent<SkinnedMeshRenderer>(); Skin.sharedMesh = d.mesh; Skin.bones = bone; Skin.rootBone = bone[0]; Skin.sharedMaterials = mats.ToArray(); Skin.quality = SkinQuality.Bone4; Skin.updateWhenOffscreen = true; Skin.lightProbeUsage = LightProbeUsage.Off; Skin.reflectionProbeUsage = ReflectionProbeUsage.Off; Skin.shadowCastingMode = ShadowCastingMode.On; Skin.receiveShadows = true;
            if (!Application.isPlaying) Skin.forceMatrixRecalculationPerRender = true;
            TT.SetLayer(gameObject, layer); iPelvis = d.B("Pelvis"); iRoot = d.B("Root"); iNeck = d.B("Neck"); iHead = d.B("Head"); iSpine2 = d.B("Spine2"); pose = new Quaternion[n]; from = new Quaternion[n]; sample = new Quaternion[64]; Array.Copy(d.rot, pose, n);
            var idle = Move.Get("idle"); leg = bone[iPelvis].position.y - transform.position.y; leg = transform.InverseTransformPoint(bone[iPelvis].position).y / idle.hip[0].y; HandsAtRest(); idleMove = FighterData.Female(d.id) ? "fIdle" : "idle"; blinkAt = UnityEngine.Random.Range(.6f, 3f); seed = UnityEngine.Random.value * 100; Play(idleMove, 0);
        }
        void OnDestroy() { foreach (var m in mats) Kill(m); if (headRt) { headRt.Release(); Kill(headRt); } if (own) Kill(own); DropGun(); }
        static void Kill(UnityEngine.Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        public Transform Bone(string n) { int i = D.B(n); return i < 0 ? transform : bone[i]; }
        public IEnumerable<Material> Mats => mats;
        public Vector3 HeadAt => bone[iHead].position + transform.up * .09f;

        /* ---------- motion ---------- */
        public void Play(string name, float soft = .35f, bool again = true, Action end = null)
        {
            var m = Move.Get(name); if (m == null) return; if (soft > 0) { Array.Copy(pose, from, pose.Length); fromHip = hip; fade = 0; fadeLen = soft; } else fade = 1; backTo = 1e9f; move = m; t = again ? UnityEngine.Random.value * m.Length * .5f : 0; loop = again; onEnd = end; map = new int[m.nb]; for (int i = 0; i < m.nb; i++) map[i] = D.B(m.bone[i]); Now = name;
        }
        public string Now { get; private set; }
        public void Idle(float soft = .45f) { away = false; Play(idleMove, soft); }
        // one emote, then back to standing. The gun goes to the back while both hands are busy
        public void Emote(string name, bool gunAway = true) { away = gunAway; float len = Mathf.Min(Move.Get(name)?.Length ?? 0, 9); Play(name, .3f, false, () => { away = false; Idle(); }); backTo = len; }
        // goes on until Idle() is called
        public void Dance(string name) { away = true; Play(name, .35f); }
        public bool Emoting => !loop; bool away;

        public void Tick(float dt)
        {
            if (move == null) return; now += dt; t += dt; if (!loop && (t >= move.Length - .3f || t >= backTo - .3f)) { var e = onEnd; onEnd = null; loop = true; if (e != null) e(); }
            move.Sample(t, loop, sample, out var h); fade = Mathf.Min(1, fade + dt / Mathf.Max(.01f, fadeLen)); float k = fade * fade * (3 - 2 * fade);
            for (int i = 0; i < move.nb; i++) { int b = map[i]; if (b < 0) continue; pose[b] = fade < 1 ? Quaternion.Slerp(from[b], sample[i], k) : sample[i]; } hip = fade < 1 ? Vector3.Lerp(fromHip, h, k) : h;
            for (int i = 0; i < bone.Length; i++) bone[i].localRotation = pose[i];
            bone[iRoot].localPosition = D.pos[iRoot]; var want = transform.TransformPoint(hip * leg); bone[iRoot].position += want - bone[iPelvis].position;
            Relax(); LookTo(dt); HoldTick(dt); if (BraceL.HasValue || BraceR.HasValue) Brace(); FaceTick(dt);
        }
        // the hands hang half closed, not flat
        static readonly float[] Loose = { 6, 16, 20, 23, 26 };
        void Relax() { foreach (var h in hands) foreach (var f in h.fingers) bone[f.b].localRotation = D.rot[f.b] * Quaternion.AngleAxis(Loose[f.finger] * (f.joint == 0 ? .8f : 1.1f), f.axis); }

        /* ---------- looking at the camera ---------- */
        public Transform LookAt; public float LookK = .55f; Quaternion lookQ = Quaternion.identity; float seed;
        void LookTo(float dt)
        {
            if (!LookAt) return; var head = bone[iHead]; var dir = transform.InverseTransformDirection((LookAt.position - head.position).normalized); float yaw = Mathf.Clamp(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, -55, 55), pit = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.y, -1, 1)) * Mathf.Rad2Deg, -18, 18); if (Mathf.Abs(Mathf.Atan2(dir.x, dir.z)) > 1.9f) yaw = 0;
            float busy = Emoting ? .25f : 1; yaw += (Mathf.PerlinNoise(now * .23f, seed) - .5f) * 16 * busy; pit += (Mathf.PerlinNoise(seed, now * .19f) - .5f) * 8 * busy; var q = Quaternion.Euler(pit * LookK * busy, yaw * LookK * busy, 0); lookQ = dt > .5f ? q : Quaternion.Slerp(lookQ, q, Mathf.Min(1, dt * 3.2f));
            var R = transform.rotation; Turn(bone[iNeck], R, Quaternion.Slerp(Quaternion.identity, lookQ, .4f)); Turn(head, R, Quaternion.Slerp(Quaternion.identity, lookQ, .6f));
        }
        static void Turn(Transform b, Quaternion R, Quaternion q) { b.rotation = R * q * Quaternion.Inverse(R) * b.rotation; }

        /* ---------- hands: worked out from the skeleton, so every gun fits every person ---------- */
        class Finger { public int b, finger, joint; public Vector3 axis; }
        class Hand { public int arm, fore, hand; public Vector3 f, p; public float len; public readonly List<Finger> fingers = new List<Finger>(); }
        readonly List<Hand> hands = new List<Hand>();       // left, right
        void HandsAtRest()
        {
            var keep = transform.rotation; foreach (var s in new[] { "L", "R" })
            {
                var h = new Hand { arm = D.B(s + "UpperArm"), fore = D.B(s + "Forearm"), hand = D.B(s + "Hand") }; if (h.hand < 0) continue; var w = bone[h.hand]; var iq = Quaternion.Inverse(w.rotation); Vector3 at(string x) => bone[D.B(s + x)].position;
                var f = at("Finger2") - w.position; h.len = f.magnitude; f.Normalize(); var p = Vector3.Cross(f, at("Finger1") - at("Finger4")) * (s == "R" ? 1 : -1); p = Vector3.ProjectOnPlane(p, f).normalized; h.f = iq * f; h.p = iq * p;
                for (int a = 0; a < 5; a++) for (int j = 0; j < 3; j++)
                    {
                        int b = D.B(s + "Finger" + a + (j == 0 ? "" : j.ToString())); if (b < 0) continue; int c = j < 2 ? D.B(s + "Finger" + a + (j + 1)) : -1; var d = c >= 0 ? bone[c].position - bone[b].position : bone[b].position - bone[b].parent.position; h.fingers.Add(new Finger { b = b, finger = a, joint = j, axis = Quaternion.Inverse(bone[b].rotation) * Vector3.Cross(d.normalized, p).normalized });
                    }
                hands.Add(h);
            }
        }
        class Grip { public Vector3 at, dir, up, gf, gp, lf, lp, rh, lh; public float[,] rc, lc; }
        static readonly Grip Long = new Grip { at = new Vector3(.10f, -.235f, .20f), dir = new Vector3(-.70f, -.50f, .40f), up = new Vector3(-.32f, .80f, .42f), gf = new Vector3(0, -.42f, .92f), gp = new Vector3(-1, -.05f, 0), lf = new Vector3(.55f, 0, .84f), lp = new Vector3(-.25f, 1, .1f), rh = new Vector3(.75f, -.62f, -.35f), lh = new Vector3(-.62f, -.75f, -.1f), rc = new float[,] { { 18, 22, 18 }, { 8, 30, 34 }, { 58, 68, 40 }, { 62, 70, 42 }, { 66, 70, 42 } }, lc = new float[,] { { -6, 10, 8 }, { 42, 52, 34 }, { 48, 56, 36 }, { 52, 58, 36 }, { 54, 60, 38 } } };
        static readonly Grip Short = new Grip { at = new Vector3(.03f, -.335f, .255f), dir = new Vector3(-.16f, -.72f, .68f), up = new Vector3(0, .70f, .72f), gf = new Vector3(0, -.30f, .95f), gp = new Vector3(-1, -.05f, 0), lf = new Vector3(.62f, -.25f, .74f), lp = new Vector3(1, .05f, -.35f), rh = new Vector3(.8f, -.6f, -.2f), lh = new Vector3(-.8f, -.6f, -.2f), rc = new float[,] { { 10, 20, 18 }, { 6, 16, 16 }, { 56, 66, 40 }, { 60, 68, 42 }, { 64, 68, 42 } }, lc = new float[,] { { -8, 8, 6 }, { 40, 46, 30 }, { 44, 50, 30 }, { 46, 52, 32 }, { 48, 54, 34 } } };

        public HeldGun Gun { get; private set; } float holdK; readonly Quaternion[] keepQ = new Quaternion[128];
        public void Take(HeldGun g) { DropGun(); Gun = g; if (g == null) return; g.go.transform.SetParent(transform, false); TT.SetLayer(g.go, gameObject.layer); foreach (var r in g.go.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = false; } if (now < .01f) holdK = 1; }
        public void DropGun() { if (Gun != null && Gun.go) Kill(Gun.go); Gun = null; }
        void HoldTick(float dt)
        {
            holdK = Mathf.MoveTowards(holdK, Gun != null && !away ? 1 : 0, dt * 3.4f); if (Gun == null || !Gun.go) return; var R = transform.rotation; var g = Gun.go.transform;
            // carried on the back while the hands do something else
            if (holdK < .45f) { var sp = bone[iSpine2]; float back = D.id == "major" || D.id == "ghost" ? .215f : .165f; var up = R * new Vector3(.42f, .90f, 0); var look = R * new Vector3(0, .1f, -1); g.rotation = Quaternion.LookRotation(up, Vector3.Cross(up, look)); var mid = sp.position + R * new Vector3(0, .02f, -back); g.position = mid - g.rotation * new Vector3(0, -.06f, Gun.muzzle * .30f); if (Gun.pistol) { var th = Bone("RThigh"); g.rotation = R * Quaternion.LookRotation(new Vector3(.03f, -1, .1f), new Vector3(0, .1f, 1)); g.position = th.position + R * new Vector3(.115f, -.09f, .02f); } if (holdK <= 0) return; }
            var c = Gun.pistol ? Short : Long; int n = bone.Length; foreach (var h in hands) { keepQ[h.arm] = bone[h.arm].localRotation; keepQ[h.fore] = bone[h.fore].localRotation; keepQ[h.hand] = bone[h.hand].localRotation; foreach (var f in h.fingers) keepQ[f.b] = bone[f.b].localRotation; }
            var chest = bone[iNeck].position; var gq = R * Quaternion.LookRotation(c.dir, c.up); float breath = Mathf.Sin(now * 1.7f) * .004f; var hold = c.at; Vector3 rh = c.rh, lh = c.lh;
            // up to the shoulder: the gun looks at its target, and every shot pushes it back
            aimK = Mathf.MoveTowards(aimK, Aiming ? 1 : 0, dt * 3.2f); kick = Mathf.Max(0, kick - dt * 9); if (aimK > 0) { float a = aimK * aimK * (3 - 2 * aimK); var to = AimAt - (chest + R * new Vector3(.08f, -.06f, 0)); if (to.sqrMagnitude > .01f) gq = Quaternion.Slerp(gq, Quaternion.LookRotation(to, transform.up) * Quaternion.Euler(-kick * 2.6f, kick * .6f, 0), a); hold = Vector3.Lerp(hold, Gun.pistol ? new Vector3(.02f, -.03f, .43f - kick * .05f) : new Vector3(.085f, -.085f, .23f - kick * .045f), a); rh = Vector3.Lerp(rh, new Vector3(.74f, -.62f, -.12f), a); lh = Vector3.Lerp(lh, new Vector3(-.42f, -.92f, .12f), a); }
            var grip = chest + R * (hold + new Vector3(0, breath, 0)); var gp = grip - gq * Gun.grip; if (holdK >= .45f) g.SetPositionAndRotation(gp, gq);
            HandTo(hands[1], gp + gq * Gun.grip, gq * c.gf, gq * c.gp, .62f, .022f, R * rh, c.rc); HandTo(hands[0], gp + gq * (Gun.fore + ForeMove()), gq * c.lf, gq * c.lp, .66f, .026f, R * lh, c.lc);
            if (holdK < 1) { float k = holdK * holdK * (3 - 2 * holdK); foreach (var h in hands) { Mix(h.arm, k); Mix(h.fore, k); Mix(h.hand, k); foreach (var f in h.fingers) Mix(f.b, k); } }
        }
        Vector3 ForeMove() { if (foreReload < 0) return Vector3.zero; float k = Mathf.Sin(Mathf.Clamp01(foreReload) * Mathf.PI), w = Mathf.Sin(foreReload * 19) * .02f; return new Vector3(-.03f, -.13f + w, -Gun.fore.z * .55f) * Mathf.Clamp01(k * 1.8f); }
        public bool Aiming; public Vector3 AimAt; float aimK, kick; public void Kick() { kick = 1; } public Vector3 MuzzleAt => Gun != null && Gun.go ? Gun.go.transform.position + Gun.go.transform.rotation * new Vector3(0, .03f, Gun.muzzle) : bone[iHead].position;
        // hands pressed flat against something (a door frame), world places
        public Vector3? BraceL, BraceR; static readonly float[,] Flat = { { 4, 8, 6 }, { 6, 10, 8 }, { 6, 10, 8 }, { 7, 11, 8 }, { 8, 12, 9 } };
        void Brace() { var R = transform.rotation; for (int i = 0; i < 2; i++) { var at = i == 0 ? BraceL : BraceR; if (!at.HasValue || hands.Count < 2) continue; float s = i == 0 ? -1 : 1; HandTo(hands[i], at.Value, R * new Vector3(s * .18f, .95f, .12f), R * new Vector3(s, -.1f, .12f), .5f, .02f, R * new Vector3(s * .35f, -.9f, -.25f), Flat); } }
        void Mix(int b, float k) { bone[b].localRotation = Quaternion.Slerp(keepQ[b], bone[b].localRotation, k); }
        void HandTo(Hand h, Vector3 palmAt, Vector3 fwd, Vector3 palm, float along, float deep, Vector3 hint, float[,] curl)
        {
            var q = Quaternion.LookRotation(fwd, palm) * Quaternion.Inverse(Quaternion.LookRotation(h.f, h.p)); var wrist = palmAt - q * (h.f * (h.len * along) + h.p * deep); Transform a = bone[h.arm], b = bone[h.fore], c = bone[h.hand];
            // two bones reach for the wrist, the elbow points to the hint
            float l1 = (b.position - a.position).magnitude, l2 = (c.position - b.position).magnitude; var d = wrist - a.position; float D1 = Mathf.Min(d.magnitude, (l1 + l2) * .995f); d.Normalize(); float an = Mathf.Acos(Mathf.Clamp((l1 * l1 + D1 * D1 - l2 * l2) / (2 * l1 * D1), -1, 1)); var hi = Vector3.ProjectOnPlane(hint, d).normalized; var elbow = a.position + d * (Mathf.Cos(an) * l1) + hi * (Mathf.Sin(an) * l1);
            a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation; b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + d * D1 - b.position) * b.rotation;
            // the forearm takes most of the hand's twist, so the wrist doesn't wring
            var ax = (c.position - b.position).normalized; var rel = q * Quaternion.Inverse(c.rotation); float s = rel.x * ax.x + rel.y * ax.y + rel.z * ax.z; var tw = new Quaternion(ax.x * s, ax.y * s, ax.z * s, rel.w); float m = Mathf.Sqrt(s * s + rel.w * rel.w); if (m > 1e-5f) { m = rel.w < 0 ? -m : m; tw = new Quaternion(tw.x / m, tw.y / m, tw.z / m, tw.w / m); b.rotation = Quaternion.Slerp(Quaternion.identity, tw, .6f) * b.rotation; } c.rotation = q;
            foreach (var f in h.fingers) bone[f.b].localRotation = D.rot[f.b] * Quaternion.AngleAxis(curl[f.finger, f.joint], f.axis);
        }

        /* ---------- the face ---------- */
        float blinkAt, blink; public float Mood;                    // 0 calm .. 1 smile, -1 grim
        AudioSource voice; readonly float[] buf = new float[512]; float loud, sharp, vis; int vowel; float vowelT; readonly float[] mouth = new float[6]; static readonly string[] Vowels = { "AA", "EE", "OO", "II", "OU", "SS" };
        public void Speak(AudioSource a) { voice = a; } public bool Speaking => voice && voice.isPlaying;
        void Shape(string n, float v) { if (D.shapes.TryGetValue(n, out int i)) Skin.SetBlendShapeWeight(i, Mathf.Clamp01(v) * 100); }
        void FaceTick(float dt)
        {
            blinkAt -= dt; if (blinkAt <= 0) { blink = 1; blinkAt = UnityEngine.Random.value < .15f ? .28f : UnityEngine.Random.Range(1.8f, 5f); } blink = Mathf.Max(0, blink - dt * 6.5f); float bl = blink > .5f ? (1 - blink) * 2 : blink * 2; bl = Mathf.Clamp01(bl * 1.25f); Shape("blinkL", bl); Shape("blinkR", bl);
            // small quick eye movements
            float ex = (Mathf.PerlinNoise(Mathf.Floor(now * .9f) * 3.1f, seed) - .5f) * 9, ey = (Mathf.PerlinNoise(seed, Mathf.Floor(now * .7f) * 2.7f) - .5f) * 5; eye = Vector2.Lerp(eye, new Vector2(ex, ey), Mathf.Min(1, dt * 26)); int re = D.B("REye"), le = D.B("LEye"); var q = Quaternion.Euler(eye.y, eye.x, 0); if (re >= 0) Turn(bone[re], transform.rotation, q); if (le >= 0) Turn(bone[le], transform.rotation, q);
            float tgt = 0; if (Speaking) { voice.GetOutputData(buf, 0); float e = 0, z = 0; for (int i = 1; i < buf.Length; i++) { e += buf[i] * buf[i]; float dd = buf[i] - buf[i - 1]; z += dd * dd; } e /= buf.Length; float vol = Mathf.Max(.05f, voice.volume); tgt = Mathf.Clamp01(Mathf.Sqrt(e) / vol * 5.5f); sharp = Mathf.Lerp(sharp, e > 1e-7f ? Mathf.Clamp01(z / buf.Length / e * 1.6f) : 0, .35f); }
            Mouth(dt, tgt, sharp); float sm = Mathf.Max(0, Mood), gr = Mathf.Max(0, -Mood); Shape("smileL", sm * .75f); Shape("smileR", sm * .7f); Shape("squintL", sm * .3f + gr * .3f); Shape("squintR", sm * .3f + gr * .3f); Shape("browDownL", gr * .6f + loud * .12f); Shape("browDownR", gr * .6f + loud * .12f); Shape("browUp", Mathf.Clamp01(sm * .2f + browUp)); browUp = Mathf.MoveTowards(browUp, Speaking && Mathf.PerlinNoise(now * .8f, seed + 9) > .62f ? .45f : 0, dt * 2);
        }
        Vector2 eye; float browUp;
        // open and shape the mouth by how loud and how sharp the voice is right now
        void Mouth(float dt, float tgt, float sh)
        {
            loud = Mathf.Lerp(loud, tgt, Mathf.Min(1, dt * (tgt > loud ? 26 : 15))); vowelT -= dt; if (vowelT <= 0) { vowelT = UnityEngine.Random.Range(.075f, .15f); vowel = sh > .55f ? 5 : sh > .3f ? (UnityEngine.Random.value < .5f ? 1 : 3) : UnityEngine.Random.value < .5f ? 0 : UnityEngine.Random.value < .5f ? 2 : 4; }
            for (int i = 0; i < 6; i++) { mouth[i] = Mathf.Lerp(mouth[i], i == vowel ? Mathf.Clamp01(loud * 1.15f) : 0, Mathf.Min(1, dt * 20)); Shape(Vowels[i], mouth[i] * (i == 0 ? .95f : .85f)); } Shape("jaw", loud * .22f);
        }
#if UNITY_EDITOR
        public void CheckTalk(float k) { loud = k; vowel = 0; for (int i = 0; i < 6; i++) mouth[i] = i == 0 ? k : 0; Shape("AA", k); Shape("jaw", k * .22f); Mood = .4f; Shape("smileL", .3f); Shape("smileR", .3f); }
        public void CheckAt(string mv, float time) { Play(mv, 0); t = time; holdK = Gun != null && !away ? 1 : 0; Tick(1); }
#endif

        /* ---------- somebody's own face ---------- */
        public void SetFace(FacePic f)
        {
            if (f != null && FighterData.Covered(D.id)) f = null; if (ReferenceEquals(f, Face) && f != null && headRt && headRt.IsCreated()) return; Face = f;
            if (f == null) { headMat.mainTexture = headTex; foreach (var m in mats) m.SetColor("_SkinTint", Color.white); Skin.sharedMesh = D.mesh; if (own) { Kill(own); own = null; } return; }
            try
            {
                Rebake(); var v = f.Shape(D); if (v != null) { if (!own) { own = Instantiate(D.mesh); own.name = "own-" + D.id; } own.vertices = v; own.RecalculateNormalsKeepSeams(D.mesh); own.bounds = D.mesh.bounds; Skin.sharedMesh = own; }
                var tint = f.Tint(D.id); foreach (var m in mats) m.SetColor("_SkinTint", tint); if (headRt) headMat.SetColor("_SkinTint", Color.white);
            }
            catch (Exception e) { Debug.LogError("Room Wars: face: " + e); }
        }
        void Rebake() { headRt = Face.Bake(D.id, headTex, headMask, headRt, faceSize); if (headRt) headMat.mainTexture = headRt; }
        // the phone may throw the picture away while the app is in the background
        public void Refresh() { if (Face != null && headRt && !headRt.IsCreated()) Rebake(); }

        /* ---------- light ---------- */
        public void Light(Vector3 key, Color keyC, Vector3 sun, Color sunC, Vector3 fill, Color fillC, Color sky, Color ground) { foreach (var m in mats) { m.SetVector("_KeyDir", key); m.SetColor("_KeyCol", keyC); m.SetVector("_SunDir", sun); m.SetColor("_SunCol", sunC); m.SetVector("_FillDir", fill); m.SetColor("_FillCol", fillC); m.SetColor("_SkyCol", sky); m.SetColor("_GroundCol", ground); } }
        public void Floor(Vector3 up, float d, float mirror, float shadow) { foreach (var m in mats) { m.SetVector("_Floor", new Vector4(up.x, up.y, up.z, d)); m.SetFloat("_Mirror", mirror); m.SetFloat("_LongShadow", shadow); } }
        public void Dim(float k) { foreach (var m in mats) m.SetFloat("_Dim", k); }
        public void Glow(Color c, float k) { foreach (var m in mats) m.SetColor("_Flash", new Color(c.r, c.g, c.b, k)); }
    }

    static class MeshX
    {
        // new normals after bending the head: every vertex turns with the change of the smooth surface around it
        public static void RecalculateNormalsKeepSeams(this Mesh m, Mesh rest)
        {
            var n0 = rest.normals; var a = Smooth(rest); var b = Smooth(m); for (int i = 0; i < n0.Length; i++) if ((a[i] - b[i]).sqrMagnitude > 1e-6f) n0[i] = (Quaternion.FromToRotation(a[i], b[i]) * n0[i]).normalized; m.normals = n0;
        }
        static Vector3[] Smooth(Mesh m) { var v = m.vertices; var n = new Vector3[v.Length]; for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) { var c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); n[t[i]] += c; n[t[i + 1]] += c; n[t[i + 2]] += c; } } for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized; return n; }
    }
}
