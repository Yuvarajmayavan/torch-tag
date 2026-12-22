// The gun in your hands: hip and aim poses, sway, recoil spring, muzzle flash, reload motion,
// hitscan shots with spread and pellets, bullet marks, and half-screen touch (left = AIM, right = FIRE).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TorchTag
{
    public class Weapon : MonoBehaviour
    {
        public const int ViewLayer = 31;
        Game g;
        Camera cam;
        Transform root;                     // child of the view camera
        class Gun
        {
            public GunModel m; public WeaponStats s;
            public Transform holder, pivot, model, slide, mag, flash;
            public Vector3 slide0, mag0, magOut; public MeshRenderer flashR;       // magOut: how a studio gun's magazine drops (its own units)
            public int ammo; public Vector3 hip, ads;
            public Hands hands;
            public Arms arms;
            public Light light;            // muzzle flash lights the hands, the gun and the robots for a moment
        }
        readonly List<Gun> guns = new List<Gun>();
        ViewFx vfx;
        public int Cur { get; private set; }
        Gun G => guns[Cur];
        public WeaponStats Stats => G.s;
        public int Ammo => G.ammo;
        public bool Reloading => reloadT > 0;
        public float ReloadK => reloadT > 0 ? 1 - reloadT / G.s.reload : 0;
        public float Aim { get; private set; }          // 0 hip .. 1 aiming
        public float Spread { get; private set; }
        public bool Firing { get; private set; }
        float cool, reloadT, swapT, flashT, bloom;
        int burstLeft; bool wasFire;
        Vector3 kickPos, kickVel; Vector3 kickRot, kickRotVel;
        Quaternion lastCamRot; Vector2 sway, swayVel;
        float bob, breath, climb;
        float idleT, inspT, inspK;                   // inspect: after a quiet spell the player turns the gun over to look at it
        int fireFinger = -1, aimFinger = -1;
        bool preview; float pvYaw = 200, pvPitch = 12, pvAuto = 1; int pvFinger = -1; Vector2 pvLast;
        static readonly int TintId = Shader.PropertyToID("_TintColor"), ColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock mpb;
        public bool HalfScreen = true;               // left half aims, right half fires
        public bool buttonFire, buttonAim;           // from on-screen buttons if half-screen is off
        public bool FloatButtons;
        public float BoostLeft;
        public static float BoostTime = 20, BoostRate = 2.2f;     // energy drink (live content can tune them)                      // energy drink: seconds of fast reload left                    // BUTTONS mode: same sides as split screen, the glass button follows the thumb
        public Vector2 FirePos, AimPos;              // where the fire / aim thumbs are (screen pixels)
        public bool FireDown => fireFinger >= 0; public bool AimDown => aimFinger >= 0;

        public void Init(Game game, Camera mainCam, Transform viewRoot, GunModel[] models, Material flashMat, Material gloveMat)
        {
            g = game; cam = mainCam; root = viewRoot; mpb = new MaterialPropertyBlock();
            lastCamRot = cam.transform.rotation;
            vfx = new GameObject("viewFx").AddComponent<ViewFx>(); vfx.Init(root, g.matGun, g.matParticle);
            flashMatI = new Material(flashMat) { mainTexture = TT.Star }; glove = gloveMat;
            for (int i = 0; i < TT.Weapons.Length; i++)
            {
                var s = TT.Weapons[i];
                GunModel m = null; foreach (var gm in models) if (gm != null && gm.id == s.id) m = gm;
                if (m == null || !m.prefab) continue;
                var gun = Build(m, s, null, s.id);
                if (m.fbx) FixColours(gun.model.gameObject, s.id);
                gun.holder.gameObject.SetActive(false);
                guns.Add(gun);
            }
            if (guns.Count == 0) Debug.LogError("Torch Tag: no gun models");
        }

        Material flashMatI, glove;
        static void Kill(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        // one gun in the hands: its model (from the prefab, or one read while playing), muzzle flash, light and arms
        Gun Build(GunModel m, WeaponStats s, GameObject inst, string poseId)
        {
            var gun = new Gun { m = m, s = s, ammo = s.mag };
            gun.holder = new GameObject("gun-" + s.id).transform; gun.holder.SetParent(root, false);
            gun.pivot = new GameObject("pivot").transform; gun.pivot.SetParent(gun.holder, false);
            // the model sits in a wrapper that turns, scales and places it; the file's own root transform is kept
            var wrap = new GameObject("model").transform; wrap.SetParent(gun.pivot, false);
            if (inst) { inst.transform.SetParent(wrap, false); inst.SetActive(true); }
            else inst = Instantiate(m.prefab, wrap, false);
            gun.model = wrap;
            gun.model.localRotation = Quaternion.Euler(0, m.rotY, 0);
            gun.model.localScale = Vector3.one * m.scale;
            gun.model.localPosition = m.offset;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Kill(c);
            gun.slide = FindDeep(inst.transform, "Slide"); if (gun.slide) gun.slide0 = gun.slide.localPosition;
            gun.mag = FindDeep(inst.transform, "Mag"); if (gun.mag) gun.mag0 = gun.mag.localPosition;
            // muzzle flash quad at the muzzle, facing the camera
            var f = GameObject.CreatePrimitive(PrimitiveType.Quad); Kill(f.GetComponent<Collider>());
            f.name = "flash"; f.transform.SetParent(gun.holder, false); f.transform.localPosition = m.muzzle + Vector3.forward * .03f;
            gun.flashR = f.GetComponent<MeshRenderer>(); gun.flashR.sharedMaterial = flashMatI; gun.flashR.enabled = false;
            gun.flashR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gun.flash = f.transform;
            var lgo = new GameObject("muzzleLight"); lgo.transform.SetParent(gun.holder, false); lgo.transform.localPosition = m.muzzle + Vector3.forward * .05f;
            gun.light = lgo.AddComponent<Light>(); gun.light.type = LightType.Point; gun.light.range = 3.5f; gun.light.color = new Color(1f, .72f, .42f);
            gun.light.intensity = 0; gun.light.shadows = LightShadows.None; gun.light.renderMode = LightRenderMode.ForcePixel; gun.light.enabled = false;
            bool pistol = s.cls == "pistol";
            gun.hip = pistol ? new Vector3(.13f, -.12f, .30f) : new Vector3(.15f, -.135f, .30f);
            gun.ads = pistol ? new Vector3(0, -.018f, .27f) : new Vector3(0, -.012f, .2f);
            var pose = m.fbx ? ArmPoses.Get(poseId) : null;
            if (pose != null && g.armsPrefab)
            {
                // 0.5: real rigged arms, posed on this gun (hip position comes with the pose)
                gun.hip = pose.hip;
                gun.ads = new Vector3(0, pistol ? -.022f : -.014f, pose.hip.z * (pistol ? .95f : 1.05f));
                try { gun.arms = new Arms(g.armsPrefab, gun.holder, poseId, s.cls); }
                catch (System.Exception e) { Debug.LogError("Room Wars: arms failed: " + e); }
            }
            else if (glove)
            {
                try { gun.hands = new Hands(gun.holder, root, s.cls == "smg" ? "rifle" : s.cls, glove, gun.hip); }
                catch (System.Exception e) { Debug.LogError("Torch Tag: hands failed: " + e); }
            }
            TT.SetLayer(gun.holder.gameObject, ViewLayer);
            return gun;
        }

        /* ---------- the player's own guns (Gun Studio, MyGuns) ---------- */
        // where the right palm of each baked pose is, in gun space (measured from the arm model): the studio gun's grip goes there
        static Vector2 Palm(string pose) => pose == "pistol" ? new Vector2(-.037f, .012f) : pose == "shotgun" ? new Vector2(-.064f, -.005f) : new Vector2(-.125f, .015f);
        public bool Picked { get; private set; }              // the player has chosen a gun since the app opened
        int IndexOf(string id) { for (int i = 0; i < guns.Count; i++) if (guns[i].s.id == id) return i; return -1; }
        public bool Mine(int i) => guns.Count > 0 && MyGuns.IsMine(IdOf(i));

        // adds a studio gun, or changes the one with the same id
        public bool AddCustom(MyGuns.Card c, GameObject model)
        {
            WeaponStats b = null; foreach (var x in TT.Weapons) if (x.id == c.@base) b = x;
            if (b == null) b = TT.Weapons[TT.WeaponIndex("rifle")];
            var s = b.Copy(); s.id = "my:" + c.id; s.from = b.id; s.snd = b.Snd;
            s.name = string.IsNullOrEmpty(c.name) ? "MY GUN" : c.name.ToUpperInvariant();
            s.type = "MY " + (string.IsNullOrEmpty(c.kind) ? "GUN" : c.kind).ToUpperInvariant();
            MyGuns.Tune(s, c);
            string pose = c.pose == "pistol" || c.pose == "shotgun" || c.pose == "smg" || c.pose == "sniper" ? c.pose : "rifle";
            float size = Mathf.Clamp(c.size, .3f, 2); var palm = Palm(pose);
            var m = new GunModel { id = s.id, rotY = 0, scale = size, offset = new Vector3(0, palm.x - c.gripY * size, palm.y - c.gripZ * size), fbx = true };
            LiveGun.Join(model, FindDeep(model.transform, "Mag"));
            Gun gun;
            // the smg, marksman rifle and assault rifle share the rifle arms, each with its own left hand (ArmHolds)
            string hands = pose == "rifle" ? (b.id == "smg" || b.id == "dmr" ? "my_" + b.id : "my_rifle") : pose == "shotgun" || pose == "pistol" ? "my_" + pose : pose;
            try { gun = Build(m, s, model, hands); } catch (System.Exception e) { Debug.LogError("Room Wars: own gun failed: " + e); return false; }
            var bb = BoundsIn(gun.model, gun.holder); if (bb.size.z < .02f || bb.size.z > 3) { model.transform.SetParent(null); Kill(gun.holder.gameObject); return false; }
            var tip = FindDeep(model.transform, "MuzzleTip");
            m.muzzle = tip ? gun.holder.InverseTransformPoint(tip.position) : new Vector3(0, m.offset.y, bb.max.z); m.low = bb.min.y;
            gun.flash.localPosition = m.muzzle + Vector3.forward * .03f; gun.light.transform.localPosition = m.muzzle + Vector3.forward * .05f;
            // aiming brings the sight itself to the middle of the screen
            gun.ads = new Vector3(0, -(m.offset.y + c.sightY * size), pose == "pistol" ? .34f : gun.hip.z * 1.05f);
            if (gun.mag) gun.magOut = gun.mag.parent.InverseTransformVector(gun.holder.TransformVector(Vector3.down * .16f));
            gun.holder.gameObject.SetActive(false);
            int at = IndexOf(s.id);
            if (at >= 0) { var old = guns[at]; guns[at] = gun; Kill(old.holder.gameObject); if (at == Cur) Select(Cur, true); }
            else guns.Add(gun);
            return true;
        }
        public void RemoveCustom(string id)
        {
            int at = IndexOf(id); if (at < 0 || !MyGuns.IsMine(id)) return;
            var old = guns[at]; guns.RemoveAt(at); Kill(old.holder.gameObject);
            Select(at <= Cur ? Mathf.Max(0, Cur - 1) : Cur, true); SetPreview(preview);
        }
#if UNITY_EDITOR
        // for the build's own check: hold gun i at the hip (0) or aim (1)
        public Transform CheckPose(int i, float aim) { Select(i, true); G.holder.localPosition = Vector3.Lerp(G.hip, G.ads, aim); G.holder.localRotation = Quaternion.identity; return G.holder; }
        // gun i as on the home screen, turned sideways (its widest)
        public void CheckHome(int i) { Select(i, true); SetPreview(true); G.holder.localPosition = new Vector3(0, -.012f, PreviewDist(G)); G.holder.localRotation = Quaternion.Euler(6, -90, 0); G.pivot.localPosition = new Vector3(0, 0, -G.m.muzzle.z * .5f); if (pvLight == null) MakePreviewLights(); pvLight.SetActive(true); }
        public void CheckHomeEnd() { SetPreview(false); if (pvLight) pvLight.SetActive(false); G.pivot.localPosition = Vector3.zero; }
        public string CheckInfo(int i) { var x = guns[i]; return x.s.name + " (" + x.s.type + ") mag " + x.s.mag + " dmg " + x.s.damage.ToString("0.#") + " muzzle " + x.m.muzzle.ToString("F3") + " box " + BoundsIn(x.model, x.holder).size.ToString("F3") + " magazine " + (x.mag ? "moves" : "fixed") + ", " + x.model.GetComponentsInChildren<Renderer>(false).Length + " pieces"; }
#endif
        public void SelectId(string id, bool instant) { int i = IndexOf(id); if (i >= 0) Select(i, instant); }
        // the last gun is remembered by name: the player's own guns load a moment after the built-in ones
        public void SaveChoice() { if (guns.Count == 0) return; PlayerPrefs.SetString("rw-gun-id", G.s.id); PlayerPrefs.SetInt("tt-gun", Cur); PlayerPrefs.Save(); }

        // 0.6: every part of a Quaternius gun gets the Room Wars gun paint (studio reflections, rim light, grain) and
        // can take a skin. Colours in the files are linear; this project renders in gamma, so they are converted.
        class Part { public Material m; public Color col; public bool paint; }
        readonly Dictionary<string, List<Part>> parts = new Dictionary<string, List<Part>>();
        void FixColours(GameObject inst, string gunId)
        {
            var list = new List<Part>(); parts[gunId] = list;
            var map = new Dictionary<Material, Part>();
            float darkest = 9; Material darkM = null;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    var src = ms[i]; if (!src) continue;
                    if (!map.TryGetValue(src, out var p))
                    {
                        var c = src.HasProperty("_Color") ? src.color : Color.grey;
                        c = new Color(Mathf.Pow(c.r, 1 / 2.2f), Mathf.Pow(c.g, 1 / 2.2f), Mathf.Pow(c.b, 1 / 2.2f), 1);
                        var dst = g.matGun ? new Material(g.matGun) : new Material(src);
                        dst.color = c;
                        p = new Part { m = dst, col = c, paint = !src.name.Contains("Glass") };
                        map[src] = p; list.Add(p);
                        float lum = c.r * .3f + c.g * .59f + c.b * .11f;
                        if (lum < darkest && !src.name.Contains("Glass")) { darkest = lum; darkM = src; }
                    }
                    ms[i] = p.m;
                }
                r.sharedMaterials = ms;
            }
            // the darkest part (barrel, bolt, trigger) stays bare metal; the rest takes the skin
            if (darkM && map.Count > 1) map[darkM].paint = false;
            ApplySkin(gunId);
        }
        public void ApplySkin(string gunId)
        {
            if (!g.matGun || !parts.TryGetValue(gunId, out var list)) return;
            int k = Skins.Of(gunId);
            foreach (var p in list) Skins.Apply(p.m, p.col, p.paint, k);
        }
        /* ---------- live-content guns (LiveGun) ---------- */
        public Material GunMaterial => g ? g.matGun : null;
        // a downloaded model takes the place of a built-in gun's model: same size and spot in the hands, new muzzle
        public bool SwapModel(LiveContent.GunDef d, GameObject src)
        {
            Gun gun = null; foreach (var x in guns) if (x.s.id == d.replace) gun = x;
            if (gun == null) return false;
            var pivot = gun.pivot; var wrap = gun.model;
            var oldB = BoundsIn(wrap, pivot);
            if (oldB.size.z < .05f) return false;
            float oldMuzzleY = pivot.InverseTransformPoint(gun.holder.TransformPoint(gun.m.muzzle)).y;

            // out with the old model
            for (int i = wrap.childCount - 1; i >= 0; i--) Destroy(wrap.GetChild(i).gameObject);
            wrap.localRotation = Quaternion.identity; wrap.localScale = Vector3.one; wrap.localPosition = Vector3.zero;
            src.transform.SetParent(wrap, false);
            src.SetActive(true);
            foreach (var c in src.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in src.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }

            // which way is the barrel: given in the pack, or the long side with the thinner end in front
            float rot;
            if (string.IsNullOrEmpty(d.rot) || d.rot == "auto" || !float.TryParse(d.rot, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rot))
            {
                var b0 = BoundsIn(wrap, pivot);
                bool alongX = b0.size.x > b0.size.z;
                int thin = ThinEnd(src.transform, wrap, alongX);     // +1 or -1 along that axis
                rot = alongX ? (thin > 0 ? -90 : 90) : (thin > 0 ? 0 : 180);
            }
            if (d.flip) rot += 180;
            wrap.localRotation = Quaternion.Euler(0, rot, 0);
            var b1 = BoundsIn(wrap, pivot);
            float len = d.length > 0 ? d.length : oldB.size.z;
            float sc = len / Mathf.Max(.001f, b1.size.z);
            wrap.localScale = Vector3.one * sc;
            var b2 = BoundsIn(wrap, pivot);
            // same spot as the old gun: centred, same top line, same back end
            wrap.localPosition += new Vector3(oldB.center.x - b2.center.x, oldB.max.y - b2.max.y, oldB.min.z - b2.min.z);
            var b3 = BoundsIn(wrap, pivot);

            var muzzle = gun.holder.InverseTransformPoint(pivot.TransformPoint(new Vector3(b3.center.x, Mathf.Clamp(oldMuzzleY, b3.min.y, b3.max.y), b3.max.z)));
            gun.m = new GunModel { id = gun.m.id, prefab = null, rotY = rot, scale = sc, offset = wrap.localPosition, muzzle = muzzle, low = b3.min.y, fbx = false };
            gun.slide = null; gun.mag = null;
            if (gun.flash) gun.flash.localPosition = muzzle + Vector3.forward * .03f;
            if (gun.light) gun.light.transform.localPosition = muzzle + Vector3.forward * .05f;
            if (!string.IsNullOrEmpty(d.name)) gun.s.name = d.name.ToUpperInvariant();
            if (!string.IsNullOrEmpty(d.type)) gun.s.type = d.type.ToUpperInvariant();

            // its paint takes skins like the others
            var list = new List<Part>(); var seen = new HashSet<Material>();
            foreach (var r in src.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m && seen.Add(m)) list.Add(new Part { m = m, col = m.color, paint = true });
            parts[gun.s.id] = list;
            ApplySkin(gun.s.id);
            TT.SetLayer(gun.holder.gameObject, ViewLayer);
            Debug.Log("Room Wars: live gun " + d.name + " replaces " + d.replace);
            return true;
        }
        // box around every mesh under t, in the space of 'space'
        static Bounds BoundsIn(Transform t, Transform space)
        {
            bool any = false; var b = new Bounds();
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                Bounds lb; Transform rt = r.transform;
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh) lb = sk.sharedMesh.bounds;
                else { var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue; lb = mf.sharedMesh.bounds; }
                for (int i = 0; i < 8; i++)
                {
                    var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = space.InverseTransformPoint(rt.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }
        // the end of the long axis whose last fifth is lowest in height: the barrel (a stock or grip is taller)
        static int ThinEnd(Transform src, Transform space, bool alongX)
        {
            var pts = new List<Vector3>();
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh; if (!mesh || !mesh.isReadable) continue;
                var v = mesh.vertices; int step = Mathf.Max(1, v.Length / 4000);
                for (int i = 0; i < v.Length; i += step) pts.Add(space.InverseTransformPoint(mf.transform.TransformPoint(v[i])));
            }
            if (pts.Count < 20) return 1;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in pts) { float a = alongX ? p.x : p.z; lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a); }
            float cut = (hi - lo) * .2f;
            float aMin = float.MaxValue, aMax = float.MinValue, bMin = float.MaxValue, bMax = float.MinValue;
            foreach (var p in pts)
            {
                float a = alongX ? p.x : p.z;
                if (a > hi - cut) { aMin = Mathf.Min(aMin, p.y); aMax = Mathf.Max(aMax, p.y); }
                if (a < lo + cut) { bMin = Mathf.Min(bMin, p.y); bMax = Mathf.Max(bMax, p.y); }
            }
            return (aMax - aMin) <= (bMax - bMin) ? 1 : -1;
        }

        public string IdOf(int i) => guns[(i % guns.Count + guns.Count) % guns.Count].s.id;

        static Transform FindDeep(Transform t, string n)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == n) return c;
            return null;
        }

        public int Count => guns.Count;
        public string NameOf(int i) => guns[(i % guns.Count + guns.Count) % guns.Count].s.name;
        public string TypeOf(int i) => guns[(i % guns.Count + guns.Count) % guns.Count].s.type;

        public void Select(int i, bool instant)
        {
            if (guns.Count == 0) return;
            i = (i % guns.Count + guns.Count) % guns.Count;
            for (int k = 0; k < guns.Count; k++) guns[k].holder.gameObject.SetActive(k == i);
            Cur = i; reloadT = 0; cool = .25f; swapT = instant ? 0 : 1;
            if (!instant) Sfx.I.Play("draw", .8f);
        }
        public void Next() { if (!preview && guns.Count > 1) Select(Cur + 1, false); }
        public void RefillAll() { foreach (var gun in guns) gun.ammo = gun.s.mag; reloadT = 0; }

        public void Reload()
        {
            if (preview || reloadT > 0 || G.ammo >= G.s.mag) return;
            reloadT = G.s.reload;
            Sfx.I.Play("rl_" + (G.s.cls == "smg" ? "rifle" : G.s.cls), .9f);
        }

        public void SetPreview(bool on)
        {
            preview = on;
            if (pvLight) pvLight.SetActive(on);
            if (guns.Count == 0) return;
            G.holder.gameObject.SetActive(true);
            foreach (var gun in guns) { gun.hands?.Show(!on); gun.arms?.Show(!on); }        // the menu shows the bare gun
            if (on) { pvAuto = 1; }
        }
        public void PreviewStep(int d) { Picked = true; Select(Cur + d, true); Sfx.I.Play("draw", .6f); SetPreview(true); }
        public string StatsOf(int i, out float dmg, out float rate, out float mag, out float range)
        {
            var s = guns[(i % guns.Count + guns.Count) % guns.Count].s;
            dmg = Mathf.Clamp01(s.damage * Mathf.Max(1, s.pellets) / 150f);
            rate = Mathf.Clamp01(.12f / s.rate);
            mag = Mathf.Clamp01(s.mag / 30f);
            range = s.range;
            return s.name;
        }

        void Update()
        {
            if (guns.Count == 0) return;
            float dt = Time.deltaTime;
            if (preview) { TickPreview(dt); return; }
        }

        // the menu: the gun sits in the middle of the showroom on a slow turntable (side-on most of the time, so its
        // shape reads); a drag turns it, and it eases back into the slow turn when you let go
        // distance that keeps every gun about the same size on screen (pistols closer, snipers further).
        // PreviewFar: bigger = smaller gun on the home screen
        const float PreviewFar = 2.4f;
        static float PreviewDist(Gun gun) => Mathf.Clamp(.38f + Mathf.Max(.15f, gun.m.muzzle.z - gun.m.offset.z * .2f) * .62f, .42f, 1.05f) * PreviewFar;
        void TickPreview(float dt)
        {
            bool dragging = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began && pvFinger < 0 && !OverUI(t.fingerId)) { pvFinger = t.fingerId; pvLast = t.position; }
                if (t.fingerId != pvFinger) continue;
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { pvFinger = -1; continue; }
                var d = t.position - pvLast; pvLast = t.position;
                pvYaw -= d.x * .3f; dragging = true; pvAuto = 0;
            }
            if (!dragging) { pvAuto = Mathf.MoveTowards(pvAuto, 1, dt * .6f); pvYaw += dt * 14 * pvAuto; }
            pvPitch = Mathf.Lerp(pvPitch, 6, dt * 3);
            var gun = G;
            gun.holder.localPosition = Vector3.Lerp(gun.holder.localPosition, new Vector3(0, -.012f, PreviewDist(gun)), Mathf.Min(1, dt * 6));
            gun.holder.localRotation = Quaternion.Slerp(gun.holder.localRotation, Quaternion.Euler(pvPitch, pvYaw, 0), Mathf.Min(1, dt * 8));
            gun.pivot.localPosition = new Vector3(0, 0, -gun.m.muzzle.z * .5f);     // spin around the middle of the gun
            if (pvLight == null) MakePreviewLights();
            pvLight.SetActive(true);
        }
        GameObject pvLight;
        // studio lights for the menu gun only: a warm key from the front left and a cool rim from behind
        void MakePreviewLights()
        {
            pvLight = new GameObject("previewLights"); pvLight.transform.SetParent(root, false);
            const float far = PreviewFar / 1.5f; pvLight.transform.localScale = Vector3.one * far;      // the lights stand off as far as the gun does
            void L(Vector3 pos, Color c, float k)
            {
                var go = new GameObject("l"); go.transform.SetParent(pvLight.transform, false); go.transform.localPosition = pos;
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 3 * far; l.color = c; l.intensity = k;
                l.cullingMask = 1 << ViewLayer; l.renderMode = LightRenderMode.ForcePixel; l.shadows = LightShadows.None;
            }
            L(new Vector3(-.6f, .5f, .1f), new Color(1f, .9f, .8f), 1.15f);
            L(new Vector3(.7f, .25f, 1.4f), new Color(.45f, .8f, 1f), 1.6f);
        }

        public static bool OverUI(int finger)
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject(finger);
        }

        // read half-screen touches: left half held = aim, right half held = fire
        void ReadInput(out bool fire, out bool aim)
        {
            fire = buttonFire; aim = buttonAim;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began && !OverUI(t.fingerId) && (HalfScreen || FloatButtons))
                {
                    if ((t.position.x >= Screen.width * .5f) != Settings.LeftHanded) { if (fireFinger < 0) fireFinger = t.fingerId; }
                    else if (aimFinger < 0) aimFinger = t.fingerId;
                }
                bool end = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                if (t.fingerId == fireFinger) { if (end) fireFinger = -1; else { fire = true; FirePos = t.position; } }
                if (t.fingerId == aimFinger) { if (end) aimFinger = -1; else { aim = true; AimPos = t.position; } }
            }
#if UNITY_EDITOR
            if (Input.GetMouseButton(0)) fire = true;
            if (Input.GetMouseButton(1)) aim = true;
#endif
        }
        public void ClearInput() { fireFinger = aimFinger = -1; buttonFire = buttonAim = false; Firing = false; }

        // called by Game every frame while playing
        public void Tick(float dt, bool canShoot)
        {
            if (guns.Count == 0 || preview) return;
            var gun = G; var s = gun.s;
            ReadInput(out bool fire, out bool aim);
            if (!canShoot) { fire = false; }
            Firing = fire;

            Aim = Mathf.MoveTowards(Aim, aim && reloadT <= 0 ? 1 : 0, dt * 6);
            BoostLeft = Mathf.Max(0, BoostLeft - dt);
            cool -= dt; swapT = Mathf.Max(0, swapT - dt * 3.5f);
            bloom = Mathf.Max(0, bloom - dt * (fire ? 1.2f : 4));

            if (reloadT > 0)
            {
                reloadT -= dt * (BoostLeft > 0 ? BoostRate : 1);
                if (reloadT <= 0) { gun.ammo = s.mag; Sfx.I.Play("rack", .7f); }
            }
            else if (s.burst > 0)
            {
                // burst rifle: one press fires a short burst, then a pause
                if (fire && !wasFire && burstLeft == 0 && cool <= 0 && swapT < .2f) burstLeft = s.burst;
                if (burstLeft > 0 && cool <= 0)
                {
                    if (gun.ammo > 0) { Shoot(gun); burstLeft--; if (burstLeft == 0 || gun.ammo == 0) { cool = .3f; burstLeft = 0; } }
                    else { burstLeft = 0; Sfx.I.Play("dryfire", .8f); cool = .35f; Reload(); }
                }
            }
            else if (fire && cool <= 0 && swapT < .2f)
            {
                if (gun.ammo > 0) Shoot(gun);
                else { Sfx.I.Play("dryfire", .8f); cool = .35f; Reload(); }
            }
            wasFire = fire;

            Spread = s.spread * (1 - Aim * .75f) + bloom * .02f + (s.pellets > 1 ? 0 : 0);
            Pose(gun, dt);
        }

        void Shoot(Gun gun)
        {
            var s = gun.s;
            gun.ammo--; cool = s.rate; Missions.Add("shots"); bloom = Mathf.Min(1, bloom + (s.auto ? .12f : .35f));
            Sfx.I.PlayVar("g_" + s.Snd, 3, 1, .05f);
            TT.Vibrate((long)Mathf.Clamp(12 + s.kick * 20, 14, 70));      // a felt thump: bigger guns kick the phone harder
            // recoil spring kick
            float k = s.kick * (1 - Aim * .45f);
            kickVel += new Vector3(Random.Range(-.06f, .06f), .08f, -1.35f) * k;
            kickRotVel += new Vector3(-38 * k, Random.Range(-8f, 8f) * k, Random.Range(-9f, 9f) * k);
            climb = Mathf.Min(climb + k * (s.auto ? 1.1f : 2.2f), 9);     // the muzzle walks up under sustained fire
            gun.hands?.Shot(); gun.arms?.Shot();
            // brass out of the port (not revolvers or the shotgun, whose shell comes out on the pump), smoke at the muzzle
            if (vfx)
            {
                var port = root.InverseTransformPoint(gun.holder.TransformPoint(new Vector3(.018f, -.02f, s.cls == "pistol" ? .03f : .07f)));
                var muz = root.InverseTransformPoint(gun.holder.TransformPoint(gun.m.muzzle));
                vfx.Shot(port, muz, s.Base != "magnum" && s.cls != "shotgun", s.cls == "shotgun" || s.cls == "sniper", s.quiet);
            }
            flashT = .05f; gun.flash.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
            if (gun.slide) gun.slide.localPosition = gun.slide0 + new Vector3(0, 0, .03f) / Mathf.Max(.001f, gun.m.scale);

            Vector3 muzzleW = gun.holder.TransformPoint(gun.m.muzzle);
            Physics.SyncTransforms();                          // robots moved this frame: test against where they are now, not up to 20 ms ago
            // shooting at real people is hard enough: single bullets fly straighter in player-against-player games
            float tight = g.Mp && g.Mp.Active && !g.Mp.IsCoop && s.pellets <= 1 ? .45f : 1;
            var mid = CenterRay; var right = cam.transform.right; var up = cam.transform.up;
            int pellets = Mathf.Max(1, s.pellets);
            int hits = 0, heads = 0, kills = 0;
            for (int p = 0; p < pellets; p++)
            {
                Vector2 jit = Random.insideUnitCircle * (Spread * tight + (pellets > 1 ? s.spread : 0));
                var ray = new Ray(mid.origin, (mid.direction + right * jit.x + up * jit.y).normalized);
                int r = Hit(ray, s, muzzleW, p == 0 || pellets == 1);
                if (r >= 1) hits++; if (r >= 2) heads++; if (r >= 3) kills++;
            }
            if (hits > 0) g.Hud.HitMarker(kills > 0 ? 2 : heads > 0 ? 1 : 0);
            if (gun.ammo == 0) Reload();
        }

        // exactly through the crosshair. The camera's lens centre is a little off the middle of the screen on most phones, so
        // straight ahead of the camera is not quite where the crosshair points
        public Ray CenterRay
        {
            get { var o = cam.transform.position; var r = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0)); return new Ray(o, r.direction); }
        }

        // another player was hit: the host checks it and keeps the score. Also called a moment later for a late hit
        public void PlayerHit(Remote who, Zone zone, float dmg, Vector3 at)
        {
            g.Mp.LocalHit(who, zone, dmg, at);
            g.Hud.DamageNumber(at, dmg * TT.ZoneMul(zone), zone == Zone.Weak);
            g.Hud.HitMarker(zone == Zone.Weak ? 1 : 0);
            Sfx.I.Play("hm_hit", .55f, Random.Range(.95f, 1.05f));
        }

        // returns 0 miss, 1 body, 2 weak spot, 3 kill
        int Hit(Ray ray, WeaponStats s, Vector3 muzzleW, bool tracer)
        {
            const int mask = ~(1 << ViewLayer);
            bool got = Physics.Raycast(ray, out var hit, 90, mask, QueryTriggerInteraction.Ignore);
            // other players: tested against where they were in the picture you aimed at (Mp), unless a robot is in front
            bool pvp = g.Mp && g.Mp.Fighting && !g.Mp.IsCoop;
            if (pvp && g.Mp.RayPlayers(ray, Settings.AimAssist ? Mp.AimHelp : 0, out var who, out var pz, out float pd))
            {
                var at = ray.origin + ray.direction * pd;
                Vector3 stop = at; bool wallHit = g.floor && g.floor.Blocked(ray, pd, out stop); if (wallHit) at = stop;
                if (tracer) { Fx.I.Tracer(muzzleW, at, new Color(1, .82f, .5f, .9f), s.cls == "sniper" ? .03f : .016f, s.cls == "sniper" ? .12f : .06f); g.Mp.LocalShot(muzzleW, at, TT.WeaponIndex(s.quiet ? "spectre" : s.Base)); }
                if (wallHit) { WallMark(at, ray, s, tracer); return 0; }
                PlayerHit(who, pz, s.damage, at);
                return pz == Zone.Weak ? 2 : 1;
            }
            if (pvp) g.Mp.Missed(ray, s.damage);
            // gentle aim help: a near miss that passes very close to a robot still counts
            if (!got || !hit.collider.GetComponent<HitBox>())
            {
                if (Settings.AimAssist && Physics.SphereCast(ray, .09f, out var h2, 45, mask, QueryTriggerInteraction.Ignore) && h2.collider.GetComponent<HitBox>())
                { hit = h2; got = true; }
            }
            Vector3 end = got ? hit.point : ray.origin + ray.direction * 60;
            if (tracer) Fx.I.Tracer(muzzleW, end, new Color(1, .82f, .5f, .9f), s.cls == "sniper" ? .03f : .016f, s.cls == "sniper" ? .12f : .06f);
            if (tracer && g.Mp && g.Mp.Active) g.Mp.LocalShot(muzzleW, end, TT.WeaponIndex(s.quiet ? "spectre" : s.Base));
            if (!got) return 0;

            var drink = hit.collider.GetComponent<EnergyDrink>();
            if (drink) { drink.Collect(); return 1; }
            var hb = hit.collider.GetComponent<HitBox>();
            // a real wall or door in the way stops the shot: it marks the wall instead
            if (hb && hb.enemy != null && hb.enemy.alive && g.floor && g.floor.Blocked(ray, hit.distance, out var wall)) { WallMark(wall, ray, s, tracer); return 0; }
            if (hb && hb.enemy != null && hb.enemy.alive)
            {
                var e = hb.enemy;
                // co-op: puppets tell the host; the host remembers who hit last (for the kill credit)
                if (e.puppet) g.Coop.LocalHit(e, hb.zone, s.damage);
                else if (g.Coop.On) { e.lastHitBy = g.Mp.myId; e.lastWeak = hb.zone == Zone.Weak; }
                if (hb.zone == Zone.Shield)
                {
                    g.Hud.DamageNumber(hit.point, s.damage, false, true);
                    Fx.I.Sparks(hit.point, hit.normal, 8, new Color(.45f, .8f, 1f), 3, .04f);
                    Fx.I.Flash(hit.point, .05f, .35f, new Color(.4f, .8f, 1f), .12f);
                    Sfx.I.PlayAt("shield", hit.point, .45f, 1.3f);
                    e.Damage(s.damage, Zone.Shield, hit.point, g);
                    return 1;
                }
                // exact spot on the posed body for the mark; falls back to the hit sphere
                Vector3 p = hit.point, n = hit.normal;
                if (e.RaySurface(ray, hit.distance + 2.5f, out var sp, out var sn)) { p = sp; n = sn; }
                float size = s.cls == "shotgun" ? .07f : s.cls == "sniper" ? .14f : .1f;
                Fx.I.AddMark(p, n, e.BoneNear(p), size * Mathf.Max(.8f, e.T.scale * .9f), false);
                Fx.I.Sparks(p, n, hb.zone == Zone.Weak ? 14 : 8, hb.zone == Zone.Weak ? new Color(1, .75f, .3f) : new Color(1, .85f, .6f), 3.5f, .04f);
                Fx.I.Flash(p, .04f, .22f, new Color(1, .7f, .35f), .07f);
                Sfx.I.PlayAt("metal" + Random.Range(1, 4), p, .55f, Random.Range(.92f, 1.08f));
                g.Hud.DamageNumber(p, s.damage * TT.ZoneMul(hb.zone), hb.zone == Zone.Weak);
                bool wasAlive = e.alive;
                e.Damage(s.damage, hb.zone, p, g);
                if (wasAlive && !e.alive) { g.OnKill(e, hb.zone == Zone.Weak); return 3; }
                return hb.zone == Zone.Weak ? 2 : 1;
            }
            // floor or anything else: dusty scar and sparks
            bool ground = hit.collider.GetComponent<FloorTag>() != null;
            Fx.I.AddMark(hit.point, hit.normal, null, s.cls == "shotgun" ? .09f : .13f, ground);
            Fx.I.Sparks(hit.point, hit.normal, 6, new Color(1, .8f, .55f), 2.5f, .035f);
            Fx.I.Smoke(hit.point, 1, .25f, new Color(.5f, .48f, .45f, .35f));
            return 0;
        }

        // a real wall or door stopped the shot
        void WallMark(Vector3 wall, Ray ray, WeaponStats s, bool tracer)
        {
            Fx.I.AddMark(wall, -ray.direction, null, s.cls == "shotgun" ? .08f : .11f, false);
            Fx.I.Sparks(wall, -ray.direction, 6, new Color(1, .8f, .55f), 2.5f, .035f);
            Fx.I.Smoke(wall, 1, .2f, new Color(.5f, .48f, .45f, .3f));
            if (tracer) Sfx.I.PlayAt("metal" + Random.Range(1, 4), wall, .35f, Random.Range(.8f, .9f));
        }

        void Pose(Gun gun, float dt)
        {
            // spring recoil
            kickVel += (-kickPos * 260 - kickVel * 22) * dt; kickPos += kickVel * dt;
            kickRotVel += (-kickRot * 240 - kickRotVel * 20) * dt; kickRot += kickRotVel * dt;
            if (gun.slide) gun.slide.localPosition = Vector3.Lerp(gun.slide.localPosition, gun.slide0, dt * 22);
            if (gun.slide && reloadT > 0)
            {
                float rt = 1 - reloadT / gun.s.reload;
                if (rt > .86f && rt < .96f) gun.slide.localPosition = gun.slide0 + new Vector3(0, 0, -.03f) / Mathf.Max(.001f, gun.m.scale) * Mathf.Sin((rt - .86f) / .1f * Mathf.PI);
            }

            // sway: the gun lags behind quick turns of the phone
            var cr = cam.transform.rotation; var dq = Quaternion.Inverse(lastCamRot) * cr; lastCamRot = cr;
            dq.ToAngleAxis(out float ang, out Vector3 ax); if (ang > 180) ang -= 360;
            Vector3 w = ax * ang; if (float.IsNaN(w.x)) w = Vector3.zero;
            Vector2 target = new Vector2(-w.y, w.x) * (1 - Aim * .8f) * .45f;
            swayVel += ((target - sway) * 120 - swayVel * 14) * dt; sway += swayVel * dt;
            sway = Vector2.ClampMagnitude(sway, 6);

            // movement bob (from camera motion)
            bob += dt * (g.CamSpeed > .25f ? 9 : 2);
            float bobAmt = Mathf.Clamp01(g.CamSpeed) * .006f * (1 - Aim);

            // reload: dip and tilt, magazine out and back
            float rk = 0;
            if (reloadT > 0) { float t = 1 - reloadT / gun.s.reload; rk = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI); }
            float magDrop = 0;
            if (gun.hands != null) gun.hands.Tick(dt, reloadT > 0 ? Mathf.Clamp01(1 - reloadT / gun.s.reload) : -1, out magDrop);
            gun.arms?.Tick(dt, reloadT > 0 ? Mathf.Clamp01(1 - reloadT / gun.s.reload) : -1);
            if (gun.mag && gun.hands != null)
            {
                // the magazine follows the left hand: out, gone while the hand is at the pouch, back in
                gun.mag.gameObject.SetActive(magDrop >= 0);
                gun.mag.localPosition = gun.mag0;
                if (magDrop > 0) gun.mag.position += gun.holder.TransformVector(Vector3.down * magDrop);
            }
            else if (gun.mag)
            {
                float t = reloadT > 0 ? 1 - reloadT / gun.s.reload : 1;
                float out_ = t < .2f ? t / .2f : t < .65f ? 1 : t < .85f ? 1 - (t - .65f) / .2f : 0;
                gun.mag.localPosition = gun.magOut != Vector3.zero ? gun.mag0 + gun.magOut * out_ : gun.mag0 + new Vector3(0, -.14f * out_, 0) / Mathf.Max(.001f, gun.m.scale * .01f + 1);
                gun.mag.gameObject.SetActive(!(t > .3f && t < .55f));
            }
            float sw = swapT * swapT;

            // inspect (like top shooters): after 8 s of just holding, turn the gun over to admire it; any action cancels
            bool busy = Firing || Aim > .05f || reloadT > 0 || swapT > .01f || g.CamSpeed > .6f;
            idleT = busy ? Mathf.Min(idleT, 0) : idleT + dt;
            if (idleT > 8 && inspT <= 0) { inspT = 2.8f; idleT = -6; }
            float inspTarget = 0;
            if (inspT > 0) { inspT -= dt; float t = 1 - inspT / 2.8f; inspTarget = busy ? 0 : Mathf.SmoothStep(0, 1, Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI)); if (busy) inspT = 0; }
            inspK = Mathf.MoveTowards(inspK, inspTarget, dt * (busy ? 6 : 1.6f));
            float ik = inspK, iw = Mathf.Sin(breath * 1.3f) * ik;          // a little wobble while it is held up

            Vector3 basePos = Vector3.Lerp(gun.hip, gun.ads, Aim * Aim * (3 - 2 * Aim));
            // breathing: a slow rise and fall, less while aiming
            breath += dt;
            float br = (1 - Aim * .7f);
            basePos += new Vector3(Mathf.Sin(breath * .9f) * .0012f, Mathf.Sin(breath * 1.8f) * .0018f, 0) * br;
            basePos += new Vector3(Mathf.Sin(bob) * bobAmt, Mathf.Abs(Mathf.Cos(bob)) * bobAmt, 0);
            basePos += kickPos * .03f + new Vector3(0, -.09f * rk - .25f * sw, -.02f * rk);
            basePos += new Vector3(-.05f, .035f, -.03f) * ik;
            gun.holder.localPosition = basePos + new Vector3(sway.x * .0035f, sway.y * .0035f, 0);
            climb = Mathf.MoveTowards(climb, 0, dt * (Firing ? 3 : 14));
            gun.holder.localRotation = Quaternion.Euler(kickRot.x * .4f - climb + rk * 18 + sw * 40 - ik * 8 + iw * 3, kickRot.y * .4f + sway.x * .6f + ik * 42, kickRot.z * .4f - rk * 28 + sway.x * 1.4f - ik * 30 + iw * 4);
            gun.pivot.localPosition = Vector3.zero;

            // muzzle flash
            if (flashT > 0)
            {
                flashT -= dt; gun.flashR.enabled = true;
                float fs = (gun.s.cls == "shotgun" ? .2f : gun.s.cls == "sniper" ? .22f : gun.s.cls == "pistol" ? .11f : gun.s.quiet ? .05f : .14f) * Random.Range(.8f, 1.2f);
                gun.flash.localScale = Vector3.one * fs;
                if (gun.light) { gun.light.enabled = true; gun.light.intensity = (gun.s.quiet ? .6f : gun.s.cls == "shotgun" ? 4.5f : 3f) * Random.Range(.8f, 1.2f); }
                mpb.SetColor(TintId, new Color(1, .7f, .35f, .9f)); mpb.SetColor(ColorId, new Color(1, .7f, .35f, 1)); gun.flashR.SetPropertyBlock(mpb);
            }
            else { gun.flashR.enabled = false; if (gun.light && gun.light.enabled) gun.light.enabled = false; }
            gun.flash.LookAt(gun.flash.position + cam.transform.forward, cam.transform.up);
        }
    }

    public class FloorTag : MonoBehaviour { }
}
