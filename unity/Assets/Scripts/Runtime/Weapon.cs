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
            public Transform holder, pivot, model, slide, mag, flash, jet;
            public MeshRenderer flashR, jetR; public MeshFilter flashF, jetF;
            public GunCard card; public Transform pump;                        // moving parts and where they rest, in gun space
            public Vector3 slide0, mag0, pump0; public Quaternion magR0; public float heat; public List<Material> hot = new List<Material>();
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
        public bool Reloading => reloadT > 0; public bool ReloadEmpty => reloadEmpty; public float ReloadLeft => reloadT;
        public float ReloadK => reloadT > 0 ? 1 - reloadT / reloadLen : 0;
        float reloadLen = 1, lastR, boltT = -1, pumpT = -1, slideKick, jolt; bool reloadEmpty, dropped;
        public float Kick { get; private set; }         // how hard the last shot shook the view (the HUD and camera use it)
        public float Aim { get; private set; }          // 0 hip .. 1 aiming
        public float Spread { get; private set; }
        public bool Firing { get; private set; }
        float cool, reloadT, swapT, flashT, bloom;
        int burstLeft; bool wasFire;
        Vector3 kickPos, kickVel; Vector3 kickRot, kickRotVel;
        Quaternion lastCamRot; Vector2 sway, swayVel; public Vector3 Go; Vector3 lag, lagV;       // Go: how you walk (right, up, ahead; 1 = running). The gun is heavy: it comes a little late and swings back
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
            TT.Noise(); g = game; cam = mainCam; root = viewRoot; mpb = new MaterialPropertyBlock();
            lastCamRot = cam.transform.rotation;
            vfx = new GameObject("viewFx").AddComponent<ViewFx>(); vfx.Init(root, g.matGun, g.matParticle);
            var ft = Resources.Load<Texture2D>("rw_flash"); flashMatI = new Material(flashMat) { mainTexture = ft ? ft : TT.Star }; if (ft) FlashMeshes(); glove = gloveMat;
            for (int i = 0; i < TT.Weapons.Length; i++)
            {
                var s = TT.Weapons[i];
                GunModel m = null; foreach (var gm in models) if (gm != null && gm.id == s.id) m = gm;
                if (m == null || !m.prefab) continue;
                var gun = Build(m, s, null, Arsenal.Get(s.id)?.Hands ?? s.id);
                building = gun; if (m.fbx) FixColours(gun.model.gameObject, s.id); building = null;
                gun.holder.gameObject.SetActive(false);
                guns.Add(gun);
            }
            if (guns.Count == 0) Debug.LogError("Torch Tag: no gun models");
        }

        Material flashMatI, glove; readonly Mesh[] starM = new Mesh[4], jetM = new Mesh[2]; float flashRoll, flashSize;
        // the flash sheet: four stars seen from behind the gun, two flames seen from the side
        void FlashMeshes()
        {
            for (int i = 0; i < 4; i++) { float u = (i % 2) * .5f, v = i < 2 ? 2 / 3f : 1 / 3f; starM[i] = new Mesh { name = "star" + i, vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) }, uv = new[] { new Vector2(u, v), new Vector2(u + .5f, v), new Vector2(u + .5f, v + 1 / 3f), new Vector2(u, v + 1 / 3f) }, triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 } }; starM[i].RecalculateBounds(); }
            for (int i = 0; i < 2; i++)
            {
                float u = i * .5f; var v = new Vector3[12]; var t = new Vector2[12]; var tr = new int[36];
                for (int k = 0; k < 3; k++)
                {
                    float an = k * Mathf.PI / 3; var d = new Vector3(Mathf.Cos(an), Mathf.Sin(an)) * .5f; v[k * 4] = -d; v[k * 4 + 1] = -d + Vector3.forward; v[k * 4 + 2] = d + Vector3.forward; v[k * 4 + 3] = d;
                    t[k * 4] = new Vector2(u + .01f, 0); t[k * 4 + 1] = new Vector2(u + .49f, 0); t[k * 4 + 2] = new Vector2(u + .49f, 1 / 3f); t[k * 4 + 3] = new Vector2(u + .01f, 1 / 3f); int q = k * 12, o = k * 4; foreach (var n in new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }) tr[q++] = o + n;
                }
                jetM[i] = new Mesh { name = "jet" + i, vertices = v, uv = t, triangles = tr }; jetM[i].RecalculateBounds();
            }
        }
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
            gun.slide = FindDeep(inst.transform, "Slide"); gun.mag = FindDeep(inst.transform, "Mag"); gun.pump = FindDeep(inst.transform, "Pump");
            var inv = Quaternion.Inverse(gun.holder.rotation);
            if (gun.slide) gun.slide0 = gun.holder.InverseTransformPoint(gun.slide.position);
            if (gun.pump) gun.pump0 = gun.holder.InverseTransformPoint(gun.pump.position);
            if (gun.mag) { gun.mag0 = gun.holder.InverseTransformPoint(gun.mag.position); gun.magR0 = inv * gun.mag.rotation; }
            gun.card = m.card ?? Arsenal.Get(m.id) ?? Arsenal.Measure(s.cls == "pistol" ? "pistol" : s.cls == "shotgun" ? "shotgun" : "rifle", s.Base, gun.holder, gun.mag, gun.slide, 0);
            // muzzle flash quad at the muzzle, facing the camera
            var f = GameObject.CreatePrimitive(PrimitiveType.Quad); Kill(f.GetComponent<Collider>());
            f.name = "flash"; f.transform.SetParent(gun.holder, false); f.transform.localPosition = m.muzzle + Vector3.forward * .03f;
            gun.flashR = f.GetComponent<MeshRenderer>(); gun.flashR.sharedMaterial = flashMatI; gun.flashR.enabled = false;
            gun.flashR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gun.flash = f.transform; gun.flashF = f.GetComponent<MeshFilter>();
            if (jetM[0])
            {
                // the flame that leaves the barrel, seen from the side
                var j = new GameObject("jet"); j.transform.SetParent(gun.holder, false); j.transform.localPosition = m.muzzle; gun.jet = j.transform; gun.jetF = j.AddComponent<MeshFilter>(); gun.jetF.sharedMesh = jetM[0]; gun.jetR = j.AddComponent<MeshRenderer>(); gun.jetR.sharedMaterial = flashMatI; gun.jetR.enabled = false; gun.jetR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var lgo = new GameObject("muzzleLight"); lgo.transform.SetParent(gun.holder, false); lgo.transform.localPosition = m.muzzle + Vector3.forward * .05f;
            gun.light = lgo.AddComponent<Light>(); gun.light.type = LightType.Point; gun.light.range = 3.5f; gun.light.color = new Color(1f, .72f, .42f);
            gun.light.intensity = 0; gun.light.shadows = LightShadows.None; gun.light.renderMode = LightRenderMode.ForceVertex; gun.light.enabled = false;      // (per dot, every shot had the gun, the arms and every near robot drawn a second time. The gun has its own light for it: _Flash)
            bool pistol = s.cls == "pistol";
            gun.hip = pistol ? new Vector3(.13f, -.12f, .30f) : new Vector3(.15f, -.135f, .30f);
            gun.ads = pistol ? new Vector3(0, -.018f, .27f) : new Vector3(0, -.012f, .2f);
            var pose = m.fbx ? ArmPoses.Get(poseId) : null;
            if (pose != null && g.armsPrefab)
            {
                // 0.5: real rigged arms, posed on this gun (hip position comes with the pose)
                gun.hip = pose.hip;
                gun.ads = new Vector3(0, -gun.card.sight, pistol ? .34f : pose.hip.z * 1.05f);
                try { gun.arms = new Arms(g.armsPrefab, gun.holder, poseId, s.cls, gun.card); }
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
            LiveGun.Join(model, FindDeep(model.transform, "Mag"), FindDeep(model.transform, "Slide"), FindDeep(model.transform, "Pump"));
            // place it first, so its magazine and handle can be measured in the player's hands
            {
                var probe = new GameObject("probe").transform; var keep = model.transform.parent; model.transform.SetParent(probe, false); model.transform.localPosition = m.offset; model.transform.localScale = Vector3.one * size;
                m.card = Arsenal.Measure(pose, b.id, probe, FindDeep(model.transform, "Mag"), FindDeep(model.transform, "Slide"), m.offset.y + c.sightY * size);
                model.transform.SetParent(keep, false); model.transform.localPosition = Vector3.zero; model.transform.localScale = Vector3.one; Kill(probe.gameObject);
            }
            Gun gun;
            // the smg, marksman rifle and assault rifle share the rifle arms, each with its own left hand (ArmHolds)
            string hands = pose == "rifle" ? (b.id == "smg" || b.id == "dmr" ? "my_" + b.id : "my_rifle") : pose == "shotgun" || pose == "pistol" ? "my_" + pose : pose;
            try { gun = Build(m, s, model, hands); } catch (System.Exception e) { Debug.LogError("Room Wars: own gun failed: " + e); return false; }
            var bb = BoundsIn(gun.model, gun.holder); if (bb.size.z < .02f || bb.size.z > 3) { model.transform.SetParent(null); Kill(gun.holder.gameObject); return false; }
            var tip = FindDeep(model.transform, "MuzzleTip");
            m.muzzle = tip ? gun.holder.InverseTransformPoint(tip.position) : new Vector3(0, m.offset.y, bb.max.z); m.low = bb.min.y;
            if (gun.jet) gun.jet.localPosition = m.muzzle; gun.flash.localPosition = m.muzzle + Vector3.forward * .03f; gun.light.transform.localPosition = m.muzzle + Vector3.forward * .05f;
            // aiming brings the sight itself to the middle of the screen
            gun.ads = new Vector3(0, -(m.offset.y + c.sightY * size), pose == "pistol" ? .34f : gun.hip.z * 1.05f);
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
        // gun i in the middle of a reload
        public void CheckReload(int i, float r, bool empty)
        {
            Select(i, true); foreach (var x in guns) x.arms?.Show(true); G.ammo = empty ? 0 : 9; reloadEmpty = empty; reloadLen = 2; reloadT = Mathf.Max(.001f, (1 - r / (empty ? 1 : Arms.TShort)) * 2); lastR = 1; swapT = 0; Aim = 0; jolt = 0; Pose(G, .0001f);
        }
        public void CheckFire(int i) { CheckIdle(i, 9); FlashOn(G); Pose(G, .0001f); }
        public void CheckIdle(int i, int ammo) { Select(i, true); foreach (var x in guns) x.arms?.Show(true); G.ammo = ammo; reloadT = 0; swapT = 0; Aim = 0; jolt = 0; Pose(G, .0001f); }
        // gun i as on the home screen, turned sideways (its widest)
        public void CheckHome(int i) { Select(i, true); SetPreview(true); G.holder.localPosition = new Vector3(0, .055f, PreviewDist(G)); G.holder.localRotation = Quaternion.Euler(6, -90, 0); G.pivot.localPosition = new Vector3(0, 0, -G.m.muzzle.z * .5f); if (pvLight == null) MakePreviewLights(); pvLight.SetActive(true); }
        // how far (metres) any moving part of gun i is from where it belongs on its gun
        public float CheckParts(int i) { var x = guns[i]; float m = 0; if (x.slide) m = Mathf.Max(m, (x.slide.position - x.pivot.TransformPoint(x.slide0)).magnitude); if (x.pump) m = Mathf.Max(m, (x.pump.position - x.pivot.TransformPoint(x.pump0)).magnitude); if (x.mag) m = Mathf.Max(m, (x.mag.position - x.pivot.TransformPoint(x.mag0)).magnitude); return m; }
        public Vector3 CheckMag(int i) => guns[i].mag ? guns[i].model.InverseTransformPoint(guns[i].mag.position) : Vector3.zero;
        public int CheckShoot(Ray ray) { return Hit(ray, G.s, ray.origin, true); }
        public void CheckHide(bool hide) { G.pivot.gameObject.SetActive(!hide); }
        public void CheckHomeEnd() { SetPreview(false); if (pvLight) pvLight.SetActive(false); G.pivot.localPosition = Vector3.zero; }
        public string CheckInfo(int i) { var x = guns[i]; return x.s.name + " (" + x.s.type + ") mag " + x.s.mag + " dmg " + x.s.damage.ToString("0.#") + " muzzle " + x.m.muzzle.ToString("F3") + " box " + BoundsIn(x.model, x.holder).size.ToString("F3") + " magazine " + (x.mag ? "moves" : "fixed") + ", " + x.model.GetComponentsInChildren<Renderer>(false).Length + " pieces"; }
#endif
        public void SelectId(string id, bool instant) { int i = IndexOf(id); if (i >= 0) Select(i, instant); }
        // the last gun is remembered by name: the player's own guns load a moment after the built-in ones
        public void SaveChoice() { if (guns.Count == 0) return; Loadout.SetGun(0, G.s.id); }

        // 0.6: every part of a Quaternius gun gets the Room Wars gun paint (studio reflections, rim light, grain) and
        // can take a skin. Colours in the files are linear; this project renders in gamma, so they are converted.
        class Part { public Material m; public Color col; public bool paint; public float metal = -1, gloss; }
        Gun building;
        static float Num(Material m, string a, string b, float d) => m.HasProperty(a) ? m.GetFloat(a) : m.HasProperty(b) ? m.GetFloat(b) : d;
        // one zone of an arsenal gun: painted steel, polymer, bare metal, rubber, glass or a light
        Part ZonePart(Material src, Gun gun)
        {
            string z = src.name.Substring(2); int cut = z.IndexOf(' '); if (cut > 0) z = z.Substring(0, cut);
            var lc = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.color : Color.grey;
            var c = new Color(Mathf.LinearToGammaSpace(lc.r), Mathf.LinearToGammaSpace(lc.g), Mathf.LinearToGammaSpace(lc.b), 1);
            if (z == "glass" || z == "clear")
            {
                var gs = Shader.Find("RoomWars/GunGlass");
                if (gs) return new Part { m = new Material(gs) { name = z, color = new Color(c.r, c.g, c.b, z == "glass" ? .16f : .42f) }, col = new Color(0, 0, 0, 0) };
            }
            var m = g.matGun ? new Material(g.matGun) : new Material(src); m.name = z; m.color = c;
            float metal = Num(src, "metallicFactor", "_Metallic", .3f), rough = Num(src, "roughnessFactor", "_Roughness", .5f);
            m.SetFloat("_Metal", metal * .85f); m.SetFloat("_Gloss", Mathf.Clamp(1 - rough, .08f, .85f)); m.SetFloat("_AO", 1); m.SetFloat("_Skin", 0); m.SetFloat("_Paint", 0);
            if (z == "glow") m.SetColor("_Glow", c * 1.3f); else if (z == "lamp") m.SetColor("_Glow", c * .55f);
            if ((z == "metal" || z == "add") && gun != null) { m.SetFloat("_HeatZ", gun.m.muzzle.z); gun.hot.Add(m); }
            return new Part { m = m, col = c, paint = z == "body" || z == "furn", metal = metal * .85f, gloss = Mathf.Clamp(1 - rough, .08f, .85f) };
        }
        readonly Dictionary<string, List<Part>> parts = new Dictionary<string, List<Part>>();
        void FixColours(GameObject inst, string gunId)
        {
            var list = new List<Part>(); parts[gunId] = list;
            var map = new Dictionary<Material, Part>();
            float darkest = 9; Material darkM = null;
            Gun mine = null; foreach (var x in guns) if (x.s.id == gunId) mine = x; if (mine == null) mine = building;
            // guns from tools/arsenal name their materials by zone
            bool zones = false; foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) foreach (var m0 in r.sharedMaterials) if (m0 && m0.name.StartsWith("Z_")) zones = true;
            if (zones)
            {
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var src = r.sharedMaterial; if (!src) continue;
                    if (!map.TryGetValue(src, out var p)) { p = ZonePart(src, mine); map[src] = p; if (p.col.a > 0) list.Add(p); }
                    r.sharedMaterial = p.m;
                }
                ApplySkin(gunId); return;
            }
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
            foreach (var p in list) { Skins.Apply(p.m, p.col, p.paint, k); if (p.metal >= 0 && (k == 0 || !p.paint)) { p.m.SetColor("_Color", p.col); p.m.SetFloat("_Metal", p.metal); p.m.SetFloat("_Gloss", p.gloss); } }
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
            if (gun.flash) gun.flash.localPosition = muzzle + Vector3.forward * .03f; if (gun.jet) gun.jet.localPosition = muzzle;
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

        public int Count => guns.Count; public bool Has(string id) => IndexOf(id) >= 0; public int At(string id) => IndexOf(id);
        // a copy of a gun for a person's hands (home screen, lobby), in the paint of its owner
        public HeldGun Copy(string id, int skin)
        {
            int at = IndexOf(id); if (at < 0) return null; var x = guns[at]; Still(x); var go = new GameObject("held-" + id); var m = Instantiate(x.model.gameObject, go.transform, false); m.transform.localPosition = x.model.localPosition; m.transform.localRotation = x.model.localRotation; m.transform.localScale = x.model.localScale; m.SetActive(true);
            if (skin != Skins.Of(id) && parts.TryGetValue(id, out var ps)) { var map = new Dictionary<Material, Material>(); foreach (var r in m.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) { if (!ms[i]) continue; if (!map.TryGetValue(ms[i], out var n)) { n = new Material(ms[i]); foreach (var p in ps) if (p.m == ms[i]) Skins.Apply(n, p.col, p.paint, skin); map[ms[i]] = n; } ms[i] = n; } r.sharedMaterials = ms; } }
            var c = x.card; bool shotgun = x.s.cls == "shotgun" && !x.s.id.StartsWith("my:") || c.pose == "shotgun"; var h = new HeldGun { go = go, id = id, pistol = x.s.cls == "pistol", muzzle = x.m.muzzle.z }; h.grip = h.pistol ? new Vector3(0, -.045f, .006f) : shotgun ? new Vector3(0, -.06f, -.012f) : new Vector3(0, -.118f, .004f);
            h.fore = h.pistol ? new Vector3(-.012f, -.062f, .016f) : new Vector3(0, shotgun ? -.052f : -.062f, c.pump.z > .1f ? c.pump.z - .01f : Mathf.Clamp(Mathf.Min(c.magFront + .1f, h.muzzle * .62f), .18f, .36f));
            if (x.mag) h.mag = FindDeep(go.transform, "Mag"); h.spots = new GunSpots { pistol = h.pistol, bolt = c.Bolt, pump = c.pump.z > .1f, drum = c.drum, grip = h.grip, fore = h.fore, mag = c.mag, handle = c.handle, muzzle = h.muzzle, magLow = c.magLow, magFront = c.magFront, magBack = c.magBack, magTilt = c.magTilt }; return h;
        }
        public string NameOf(int i) => guns[(i % guns.Count + guns.Count) % guns.Count].s.name;
        public string TypeOf(int i) => guns[(i % guns.Count + guns.Count) % guns.Count].s.type;

        public void Select(int i, bool instant)
        {
            if (guns.Count == 0) return;
            i = (i % guns.Count + guns.Count) % guns.Count;
            for (int k = 0; k < guns.Count; k++) guns[k].holder.gameObject.SetActive(k == i);
            Cur = i; reloadT = 0; cool = .25f; swapT = instant ? 0 : 1; boltT = pumpT = -1; slideKick = 0; Still(G);
            if (!instant) Sfx.I.Play("draw", .8f);
        }
        // the gun in front of the lens is never seen on the stage (results, menus); the armory shows it
        public void Hide(bool on) { if (hid == on || !root) return; hid = on; root.localPosition = on ? new Vector3(0, 0, -60) : Vector3.zero; } bool hid;       // far behind the lens
        // put away while the floor is scanned, so nothing covers the view; comes back with the draw move
        public void Stow(bool on) { if (guns.Count == 0) return; if (on) G.holder.gameObject.SetActive(false); else Select(Cur, false); }
        // the two guns you carry (Loadout). Slot = the one in your hands
        public int Slot { get; private set; }
        public void Take(int slot, bool instant = false) { Loadout.Check(this); slot = Mathf.Clamp(slot, 0, 1); int i = IndexOf(Loadout.Gun(slot)); if (i < 0) return; Slot = slot; Select(i, instant); }
        public void Next() { if (!preview) Take(1 - Slot); }
        public WeaponStats StatsIn(int slot, out int ammo, out string id) { ammo = 0; id = Loadout.Gun(slot); int i = IndexOf(id); if (i < 0) return null; ammo = guns[i].ammo; return guns[i].s; }
        public void RefillAll() { foreach (var gun in guns) gun.ammo = gun.s.mag; reloadT = 0; }

        public void Reload()
        {
            Report.Note("reload");
            if (preview || reloadT > 0 || G.ammo >= G.s.mag) return;
            // rounds left: the magazine is swapped by hand and the gun needn't be racked, so it is quicker
            reloadEmpty = G.ammo == 0; reloadLen = G.s.reload * (reloadEmpty ? 1 : .8f); reloadT = reloadLen; lastR = 0; dropped = false; boltT = pumpT = -1;
            Sfx.I.Play("cloth", .5f, Random.Range(.95f, 1.05f));
        }
        public void StopReload() { if (reloadT > 0) { reloadT = 0; Still(G); } } public float ReloadPhase => ReloadR; float ReloadR => reloadT > 0 ? Mathf.Clamp01(1 - reloadT / reloadLen) * (reloadEmpty ? 1 : Arms.TShort) : -1;
        // the sounds and jolts of the reload, exactly when the hands do the thing
        void ReloadBeats(Gun gun)
        {
            float r = ReloadR; var S = Sfx.I; if (r < 0 || !S) return; bool heavy = gun.card.drum || gun.s.cls == "sniper", small = gun.card.Pistol;
            float p = small ? 1.14f : heavy ? .84f : 1; bool At(float t) => lastR < t && r >= t;
            if (At(reloadEmpty ? .07f : .1f)) S.Play("mag_release", .8f, p);
            if (At(reloadEmpty ? .09f : Arms.TOut)) { S.Play("mag_out", .95f, p); jolt += .5f; TT.Vibrate(12); }
            if (reloadEmpty && !dropped && (r - .1f) * reloadLen > .5f) { dropped = true; S.Play("mag_drop", .5f, p * Random.Range(.94f, 1.06f)); }
            if (At(.36f)) S.Play("cloth", .55f, 1.08f);
            if (At(.555f)) S.Play("mag_touch", .55f, p);
            if (At(Arms.TIn)) { S.Play("mag_in", 1, p); jolt += 1.2f; TT.Vibrate(22); }
            if (At(Arms.TSlap)) { S.Play("mag_slap", .9f, p); jolt += .9f; TT.Vibrate(18); }
            if (reloadEmpty)
            {
                float back = gun.card.Bolt ? .775f : .79f, fwd = gun.card.Bolt ? .86f : Arms.TBack - .005f;
                if (gun.card.Bolt && At(.755f)) S.Play("bolt_up", .8f);
                if (At(back)) S.Play("rack_back", .95f, p);
                if (At(fwd)) { S.Play("rack_fwd", 1, p); jolt += 1; TT.Vibrate(26); }
            }
            lastR = r;
        }
        // every moving part back where it belongs
        void Still(Gun gun)
        {
            if (gun.slide) gun.slide.position = gun.pivot.TransformPoint(gun.slide0);           // the pivot, not the holder: on the home screen the gun turns around its middle
            if (gun.pump) gun.pump.position = gun.pivot.TransformPoint(gun.pump0);
            if (gun.mag) { gun.mag.gameObject.SetActive(true); gun.mag.SetPositionAndRotation(gun.pivot.TransformPoint(gun.mag0), gun.pivot.rotation * gun.magR0); }
        }

        // behind the loading picture of the street: the flash at the muzzle is drawn once, so the first shot does not stop the picture
        public void RehearseFlash(bool on) { if (guns.Count == 0) return; var gun = G; if (on && starM[0]) { gun.flashF.sharedMesh = starM[0]; if (gun.jetF) gun.jetF.sharedMesh = jetM[0]; } gun.flashR.enabled = on; if (gun.jetR) gun.jetR.enabled = on; if (gun.light) gun.light.enabled = on; }
        public void SetPreview(bool on)
        {
            preview = on; if (!on) foreach (var x in guns) x.pivot.localPosition = Vector3.zero;
            if (pvLight) pvLight.SetActive(on);
            if (guns.Count == 0) return;
            G.holder.gameObject.SetActive(true);
            foreach (var gun in guns) { gun.hands?.Show(!on); gun.arms?.Show(!on); if (!on) gun.pivot.gameObject.SetActive(true); gun.flashR.enabled = false; if (gun.jetR) gun.jetR.enabled = false; if (gun.light) gun.light.enabled = false; }        // the menu shows the bare gun
            if (on) { pvAuto = 1; }
        }
        public string BaseOf(int i) => guns[(i % guns.Count + guns.Count) % guns.Count].s.Base;
        public void PreviewTo(int i) { Picked = true; Select(i, true); Sfx.I.Play("draw", .6f); SetPreview(true); }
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
            var gun = G; { bool show = !(g.Hud && g.Hud.CoversGun); if (gun.pivot.gameObject.activeSelf != show) gun.pivot.gameObject.SetActive(show); }      // no gun behind the campaign map and the results
            gun.holder.localPosition = Vector3.Lerp(gun.holder.localPosition, new Vector3(0, .055f, PreviewDist(gun)), Mathf.Min(1, dt * 6));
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

        // SEVEN DOORS has its own buttons, its own world for bullets, and legs: running lowers the gun
        public bool Direct, wantFire, wantAim; public System.Func<Ray, WeaponStats, Vector3, bool, int> Arena; public float RunK, StepK, FallK; public Vector3 LastMuzzle { get; private set; }
        // read half-screen touches: left half held = aim, right half held = fire
        void ReadInput(out bool fire, out bool aim)
        {
            if (Direct) { fire = wantFire; aim = wantAim; return; }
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
            if (Input.GetMouseButton(0) || AutoPlay.Fire) fire = true;
            if (Input.GetMouseButton(1)) aim = true;
#endif
        }
        public void ClearInput() { fireFinger = aimFinger = -1; buttonFire = buttonAim = false; Firing = false; }

        // the robot under the crosshair (its crosshair turns red, and friends see your name on it)
        public Enemy AimRobot { get; private set; }
        void FindAim() { AimRobot = null; float best = 60; var ray = CenterRay; foreach (var x in g.Enemies) if (x.RayHit(ray, .05f, .008f, out float d, out _) && d < best) { best = d; AimRobot = x; } }
        // called by Game every frame while playing
        public void Tick(float dt, bool canShoot)
        {
            if (guns.Count == 0 || preview) return;
            var gun = G; var s = gun.s; FindAim();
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
                if (reloadT <= 0) { gun.ammo = s.mag; reloadT = 0; }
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
            else if (fire && cool <= 0 && swapT < .2f && boltT < 0 && pumpT < 0)
            {
                if (gun.ammo > 0) Shoot(gun);
                else { Sfx.I.Play("dryfire", .8f); cool = .35f; Reload(); }
            }
            // out of rounds while the bolt or pump was still moving
            wasFire = fire;

            Spread = s.spread * (1 - Aim * .75f) + bloom * .02f + (s.pellets > 1 ? 0 : 0);
            Pose(gun, dt);
        }

        void Shoot(Gun gun)
        {
            Report.Note("shot"); shotN++;
            var s = gun.s;
            gun.ammo--; cool = s.rate; Missions.Add("shots"); Report.Fired(); bloom = Mathf.Min(1, bloom + (s.auto ? .12f : .35f));
            Sfx.I.Gun(s.Snd, s.quiet);
            gun.heat = Mathf.Min(1, gun.heat + (s.auto ? .035f : .07f) * (s.pellets > 1 ? 1.6f : 1)); slideKick = 1; Kick = s.kick;
            if (gun.card.Bolt && s.cls == "sniper") boltT = 0; else if (gun.pump && !s.auto) pumpT = 0;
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
            FlashOn(gun);

            Vector3 muzzleW = MuzzleWorld(gun);
            Physics.SyncTransforms();                          // gates and drinks moved this frame: test against where they are now
            // shooting at real people is hard enough: single bullets fly straighter in player-against-player games
            float tight = g.Mp && g.Mp.Active && !g.Mp.IsCoop && s.pellets <= 1 ? .45f : 1;
            var mid = CenterRay; var right = cam.transform.right; var up = cam.transform.up;
            int pellets = Mathf.Max(1, s.pellets);
            int hits = 0, heads = 0, kills = 0; surfOk = false; surfN = 0;
            for (int p = 0; p < pellets; p++)
            {
                Vector2 jit = Random.insideUnitCircle * (Spread * tight + (pellets > 1 ? s.spread : 0));
                var ray = new Ray(mid.origin, (mid.direction + right * jit.x + up * jit.y).normalized);
                int r = Hit(ray, s, muzzleW, p == 0 || pellets == 1);
                if (r < 0) continue;                               // a person in front of the camera: their own marker is shown
                if (r >= 1) hits++; if (r >= 2) heads++; if (r >= 3) kills++;
            }
            if (hits > 0) g.Hud.HitMarker(kills > 0 ? 2 : heads > 0 ? 1 : 0);
            if (gun.ammo == 0) { if (boltT < 0 && pumpT < 0) Reload(); }
        }

#if UNITY_EDITOR
        public void CheckAim() => FindAim();
        public void CheckShot(bool wild = false) { G.ammo = 20; if (wild) { bloom = 1; Spread = G.s.spread + .02f; } Shoot(G); }
#endif

        void FlashOn(Gun gun)
        {
            flashT = .05f; flashRoll = Random.Range(0, 360f); var s = gun.s; flashSize = (s.quiet ? .035f : s.cls == "shotgun" ? .2f : s.cls == "sniper" ? .21f : s.cls == "pistol" ? .1f : .13f) * Random.Range(.85f, 1.2f);
            if (starM[0]) { gun.flashF.sharedMesh = starM[Random.Range(0, 4)]; gun.jetF.sharedMesh = jetM[Random.Range(0, 2)]; gun.jet.localRotation = Quaternion.Euler(0, 0, flashRoll); }
        }

        // the gun has its own lens (ViewSync), so where its muzzle shows on the screen is turned into a point in the room
        Vector3 MuzzleWorld(Gun gun)
        {
            var p = gun.holder.TransformPoint(gun.m.muzzle); if (!g.viewCam) return p;
            var v = g.viewCam.WorldToViewportPoint(p); if (v.z < .02f) return p;
            return cam.ViewportToWorldPoint(new Vector3(v.x, v.y, Mathf.Max(.4f, v.z)));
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

        // the nearest robot this shot meets
        bool Robot(Ray ray, float slack, float more, out Enemy e, out float ed, out Zone ez) { e = null; ed = 1e9f; ez = Zone.Body; foreach (var x in g.Enemies) if (x.RayHit(ray, slack, more, out float d, out var z) && d < ed) { ed = d; e = x; ez = z; } return e != null; }

        // Is a robot hidden behind a real wall? Nobody goes on shooting at a robot he can't see: if the phone says "wall" shot after
        // shot, the phone is wrong, and the wall is not believed for a while
        int shotN, wallN, wallShot = -1; float wallAt = -9, wallOff = -9;
        bool Wall(Ray ray, float d)
        {
            if (Time.time < wallOff || !g.floor || !g.floor.Covered(ray, d, out _)) return false; if (wallShot == shotN) return true;
            wallShot = shotN; wallN = Time.time - wallAt > 1.6f ? 1 : wallN + 1; wallAt = Time.time; if (wallN < 3) return true; wallOff = Time.time + 15; wallN = 0; Report.Doubt(); return false;
        }

        // returns 0 miss, 1 body, 2 weak spot, 3 kill
        int Hit(Ray ray, WeaponStats s, Vector3 muzzleW, bool tracer)
        {
            if (Arena != null) return Arena(ray, s, muzzleW, tracer);
            // gates and drinks have a body of their own, nothing else has
            const int mask = ~(1 << ViewLayer); bool got = Physics.Raycast(ray, out var hit, 90, mask, QueryTriggerInteraction.Ignore);
            // other players: tested against where they were in the picture you aimed at (Mp), unless a robot is in front
            bool pvp = g.Mp && g.Mp.Fighting && !g.Mp.IsCoop;
            if (pvp && g.Mp.RayPlayers(ray, Settings.AimAssist ? Mp.AimHelp : 0, out var who, out var pz, out float pd, out bool seen))
            {
                // the camera sees this very person under the crosshair: then there is no wall in between, whatever the depth says
                var at = ray.origin + ray.direction * pd; Vector3 stop = at; bool wallHit = !seen && !g.Mp.Someone(ray) && g.floor && g.floor.Blocked(ray, pd, out stop); if (wallHit) at = stop;
                if (tracer) { if (!wallHit) Trace(muzzleW, at, s); g.Mp.LocalShot(muzzleW, at, TT.WeaponIndex(s.quiet ? "spectre" : s.Base)); }
                if (wallHit) { Room(ray, s, tracer, muzzleW, false); return 0; }
                Report.Player(false); g.Mp.Counted(ray); PlayerHit(who, pz, s.damage, at);
                return pz == Zone.Weak ? 2 : 1;
            }
            // a friend or somebody who doesn't play stands in the way: his body stops the shot, and nobody is hurt
            if (pvp && g.Mp.Stopped > 0)
            {
                var at = ray.origin + ray.direction * g.Mp.StoppedAt; if (tracer) { Trace(muzzleW, at, s); Fx.I.Person(null, at, -ray.direction, Zone.Body, g.Mp.StoppedAt, true); g.Hud.PersonHit(g.Mp.StoppedName, Zone.Body, true); } return -1;
            }
            if (pvp) { Report.PlayerMiss(); g.Mp.Missed(ray, s.damage); }
            // robots: tested against the shape of their own body, from any distance, even when they stand right in front of the lens
            bool straight = Robot(ray, .015f, .002f, out var e, out float ed, out var ez);
            // what the crosshair lies on gets hit: a single bullet's spread never carries it past the robot you aim at
            if (!straight && s.pellets <= 1 && AimRobot != null) { var c = CenterRay; if (Robot(c, .015f, .002f, out e, out ed, out ez)) { ray = c; straight = true; got = Physics.Raycast(ray, out hit, 90, mask, QueryTriggerInteraction.Ignore); } }
            // gentle aim help: a near miss that passes very close to a robot still counts
            if (!straight && Settings.AimAssist && Robot(ray, .06f, .011f, out e, out ed, out ez) && ez == Zone.Weak) ez = Zone.Body;
            if (!got && e == null && Settings.AimAssist && Physics.SphereCast(ray, .09f, out var h2, 45, mask, QueryTriggerInteraction.Ignore)) { hit = h2; got = true; }
            if (got && hit.distance < ed) e = null; else if (e != null) got = false;
            bool wall = e != null && Wall(ray, ed);
            // a real person takes the shot only where no robot is seen: what you see is what you hit
            if ((e == null || !straight || wall) && g.People.Working && g.People.Playing && g.People.Hit(ray, g.People.Clock.T, Settings.AimAssist ? .03f : .01f, e != null ? Mathf.Max(0, ed - .3f) : got ? hit.distance : 14, out var man, out var mz, out float md) && !(g.floor && g.floor.Surface(ray, out var cover) && cover.d < md - .65f))
            {
                var mp = ray.origin + ray.direction * md; if (tracer) Trace(muzzleW, mp, s); Report.Person(false); ManHit(man, mz, s.damage, mp); return -1;
            }
            if (e == null && !got) { if (AimRobot != null && s.pellets <= 1) Report.AimedMiss(); Room(ray, s, tracer, muzzleW, true); return 0; }
            if (e == null) { if (tracer) Trace(muzzleW, hit.point, s); var drink = hit.collider.GetComponent<EnergyDrink>(); if (drink) { drink.Collect(); return 1; } var tgt = hit.collider.GetComponent<Target>(); return tgt ? tgt.Shot(s.damage, hit.point, hit.normal, ray, g) : 0; }
            // a real wall or door clearly in front of it stops the shot: it marks the wall instead
            if (wall) { Report.Robot(ed, false); Room(ray, s, tracer, muzzleW, false); return 0; }
            Report.Robot(ed, true);
            Vector3 p = ray.origin + ray.direction * ed, n = -ray.direction; bool exact = false; if (ez != Zone.Shield && e.RaySurface(ray, ed + 3, out var sp, out var sn)) { exact = true; p = sp; n = sn; } if (tracer) Trace(muzzleW, p, s, e);
            // co-op: puppets tell the host; the host remembers who hit last (for the kill credit)
            float dmg = s.damage * (g.Coop.On ? g.Coop.Together(e) : 1); if (e.puppet) g.Coop.LocalHit(e, ez, s.damage); else if (g.Coop.On) { e.lastHitBy = g.Mp.myId; e.lastWeak = ez == Zone.Weak; g.Coop.Struck(e, g.Mp.myId); }
            if (ez == Zone.Shield) { g.Hud.DamageNumber(p, s.damage, false, true); Fx.I.Sparks(p, n, 8, new Color(.45f, .8f, 1f), 3, .04f); Fx.I.Flash(p, .05f, .35f, new Color(.4f, .8f, 1f), .12f); Sfx.I.PlayAt("shield", p, .45f, 1.3f); e.Damage(s.damage, Zone.Shield, p, g); return 1; }
            float size = s.cls == "shotgun" ? .07f : s.cls == "sniper" ? .14f : .1f; if (exact) Fx.I.AddMark(p, n, e.BoneNear(p), size * 2.1f * Mathf.Max(.8f, e.T.scale * .9f), MarkKind.Metal);
            Fx.I.Sparks(p, n, ez == Zone.Weak ? 14 : 8, ez == Zone.Weak ? new Color(1, .75f, .3f) : new Color(1, .85f, .6f), 3.5f, .04f); Fx.I.Flash(p, .04f, .22f, new Color(1, .7f, .35f), .07f); Sfx.I.PlayAt("metal" + Random.Range(1, 4), p, .55f, Random.Range(.92f, 1.08f));
            g.Hud.DamageNumber(p, dmg * TT.ZoneMul(ez), ez == Zone.Weak); bool wasAlive = e.alive; e.Damage(dmg, ez, p, g); if (wasAlive && !e.alive) { g.OnKill(e, ez == Zone.Weak); return 3; } return ez == Zone.Weak ? 2 : 1;
        }

        void Trace(Vector3 from, Vector3 to, WeaponStats s, Enemy at = null)
        {
            Fx.I.Tracer(from, to, new Color(1, .82f, .5f, .9f), s.cls == "sniper" ? .03f : .016f, s.cls == "sniper" ? .12f : .06f);
            if (g.Mp && g.Mp.Active) g.Mp.LocalShot(from, to, TT.WeaponIndex(s.quiet ? "spectre" : s.Base), at);
        }

        /* ---------- the real room ---------- */
        ARFloor.Hit surf; bool surfOk; int surfN;
        // the bullet meets a real wall, floor, sofa, screen... late = if nobody was hit, look again when the exact picture is in
        void Room(Ray ray, WeaponStats s, bool tracer, Vector3 muzzleW, bool late)
        {
            ARFloor.Hit h = default; bool ok = false;
            // a shotgun asks the phone three times and lays the other pellets on the same surface
            if (surfN < 3) { ok = g.floor && g.floor.Surface(ray, out h); surfN++; if (ok) { surf = h; surfOk = true; } }
            else if (surfOk) { float k = Vector3.Dot(ray.direction, surf.n); if (k < -.05f) { h = surf; h.guess = h.wild = false; h.d = Vector3.Dot(surf.p - ray.origin, surf.n) / k; h.p = ray.origin + ray.direction * h.d; ok = h.d > .2f && h.d < 40; } }
            // nothing measured there: the wall goes on beyond the part the phone has seen. Every shot at the room leaves its mark
            if (!ok && g.floor) { h = g.floor.Beyond(ray); ok = true; }
            if (tracer) Trace(muzzleW, ok ? h.p : ray.origin + ray.direction * 40, s);
            int id = 0; float power = s.cls == "sniper" ? 1.55f : s.pellets > 1 ? .62f : s.cls == "pistol" ? .95f : 1;
            if (ok)
            {
                int kind = -1; Track thing = null; if (g.People.Working && g.People.Playing) thing = g.People.Thing(ray, out kind);
                var k = h.d > 6.5f && !h.ground ? MarkKind.Far : Of(kind, h);
                id = Fx.I.Impact(k, h.p, h.n, h.d, power, h.plane ? h.plane.transform : null, thing, h.thing && thing == null, tracer || Random.value < .4f, h.wild ? 1.6f : h.guess ? 8 : h.thing ? 15 : Marks.Life); Report.Marked(h.guess);
            }
            if (late) g.People.Missed(ray, s.damage, ok ? h.d + .9f : 14, id);
        }
        // what a thing is made of: named by the finder (COCO classes), or guessed from the surface
        static MarkKind Of(int c, ARFloor.Hit h)
        {
            switch (c)
            {
                case 1: case 2: case 3: case 5: case 6: case 7: case 9: case 10: case 12: case 77: case 78: case 79: case 80: case 81: return MarkKind.Metal;      // vehicles, oven, fridge, sink
                case 43: case 45: case 46: case 71: case 72: case 76: case 84: case 85: return MarkKind.Glass;                                               // bottle, glass, cup, TV, laptop, phone, clock, vase
                case 26: case 30: case 32: case 62: case 64: case 87: return MarkKind.Cloth;                                                                  // bags, sofa, bed, soft toy
                case 14: case 61: case 66: case 83: return MarkKind.Wood;                                                                                     // bench, chair, table, book
                case 69: return MarkKind.Plaster;
            }
            if (h.ground) return MarkKind.Stone; if (h.plane) return h.upright ? MarkKind.Plaster : MarkKind.Wood;
            return h.upright ? MarkKind.Plaster : MarkKind.Wood;
        }

        // a real person in front of the camera (solo, story, training, co-op): a clear "that was a person", no score for it
        public void ManHit(Track who, Zone z, float dmg, Vector3 at)
        {
            var to = (cam.transform.position - at).normalized; bool friend = g.Mp && g.Mp.Active; float d = Vector3.Distance(cam.transform.position, at);
            Fx.I.Person(who, at, to, z, d, friend); who.aimT = .8f;
            if (friend) { g.Hud.PersonHit("FRIEND", z, true); return; }
            if (who.downT > 0) { g.Hud.PersonHit("ALREADY DOWN", z, true); return; }
            float real = dmg * TT.ZoneMul(z); who.hp -= real; g.Hud.DamageNumber(at, real, z == Zone.Weak); g.Hud.HitMarker(3); TT.Vibrate(28);
            if (who.hp <= 0) { who.hp = 0; who.downT = 4; g.Hud.PersonHit("PERSON DOWN", z, false); Sfx.I.Play("hm_kill", .9f); g.Hud.Call("person", 60); }
            else g.Hud.PersonHit(z == Zone.Weak ? "HEAD HIT" : z == Zone.Legs ? "LEG HIT" : "BODY HIT", z, false);
        }
        public void LateMan(Track who, Zone z, float dmg, Vector3 at, People.Late l) { Report.Person(true); Fx.I.TakeBack(l.mark); ManHit(who, z, dmg, at); }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        /* ---------- a bomb in the right hand (SEVEN DOORS). Toss: the same moments as SdMan.toss ---------- */
        public float Toss = -1; float tossDown; Vector3 handHip; Transform handRoot, handBomb; Arms handArms;
        static readonly float[] TT_ = { 0, .10f, .30f, .36f, .42f, .47f, .53f, .70f }, TC = { 1.35f, 1.35f, 1.35f, 1.35f, 1.35f, .45f, .18f, .3f };
        static readonly Vector3[] TP = { new Vector3(.20f, -.46f, .28f), new Vector3(.19f, -.40f, .30f), new Vector3(.145f, -.095f, .375f), new Vector3(.145f, -.095f, .375f), new Vector3(.25f, -.035f, .255f), new Vector3(.10f, .015f, .45f), new Vector3(.02f, -.09f, .48f), new Vector3(-.04f, -.50f, .38f) },
            TN = { new Vector3(-.9f, -.1f, -.35f), new Vector3(-.9f, -.1f, -.35f), new Vector3(-.9f, -.1f, -.35f), new Vector3(-.9f, -.1f, -.35f), new Vector3(-.62f, 0, .75f), new Vector3(-.25f, -.40f, .86f), new Vector3(-.25f, -.90f, .25f), new Vector3(-.3f, -.9f, .1f) },
            TF = { new Vector3(-.1f, .70f, .7f), new Vector3(-.1f, .80f, .6f), new Vector3(-.1f, .92f, .30f), new Vector3(-.1f, .92f, .30f), new Vector3(-.05f, .97f, -.15f), new Vector3(-.15f, .82f, .5f), new Vector3(-.3f, 0, .95f), new Vector3(-.3f, -.5f, .8f) };
        void Hand(float dt)
        {
            bool on = Direct && Toss >= 0 && Toss < .70f; if (!on) { if (handRoot && handRoot.gameObject.activeSelf) handRoot.gameObject.SetActive(false); return; } if (handHip.z == 0) handHip = ArmPoses.Get("pistol").hip; var hip = handHip;
            if (!handRoot) { if (!g.armsPrefab || SdBombShow.I == null) return; handRoot = new GameObject("hand with a bomb").transform; handRoot.SetParent(root, false); try { handArms = new Arms(g.armsPrefab, handRoot, "pistol", "pistol", Arsenal.Get("pistol")) { OneHand = true }; } catch (System.Exception e) { Debug.LogError("Room Wars: the hand with the bomb: " + e); } handBomb = new GameObject("bomb").transform; handBomb.SetParent(handRoot, false); handBomb.gameObject.AddComponent<MeshFilter>(); var r = handBomb.gameObject.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; handBomb.localScale = Vector3.one * 1.15f; TT.SetLayer(handRoot.gameObject, ViewLayer); }
            if (SdBombShow.I != null) { handBomb.GetComponent<MeshFilter>().sharedMesh = SdBombShow.I.mesh; handBomb.GetComponent<MeshRenderer>().sharedMaterial = SdBombShow.I.mat; } if (!handRoot.gameObject.activeSelf) handRoot.gameObject.SetActive(true); bool held = Toss > .05f && Toss < .455f; if (handBomb.gameObject.activeSelf != held) handBomb.gameObject.SetActive(held);
            int k = 0; while (k < TT_.Length - 2 && Toss > TT_[k + 1]) k++; float q = Mathf.Clamp01((Toss - TT_[k]) / (TT_[k + 1] - TT_[k])); if (k < 3) q = Ease(q); handRoot.localRotation = Quaternion.identity; handRoot.localPosition = hip + new Vector3(Mathf.Sin(breath * 1.7f) * .003f - lag.x * .01f, Mathf.Sin(breath * 2.3f) * .004f - lag.y * .02f, 0);
            var p = Vector3.Lerp(TP[k], TP[k + 1], q) - hip; var n = Vector3.Lerp(TN[k], TN[k + 1], q).normalized; var f = Vector3.Lerp(TF[k], TF[k + 1], q).normalized; if (handArms != null) { handArms.HandP = p; handArms.HandN = n; handArms.HandF = f; handArms.HandC = Mathf.Lerp(TC[k], TC[k + 1], q); handArms.Tick(dt, -1, false, -1, -1, -1); }
            var l = Quaternion.LookRotation(f, n); handBomb.localPosition = p + l * new Vector3(0, .040f, .012f); handBomb.localRotation = l * Quaternion.Euler(90, 0, 0);
        }
        static readonly int HeatId = Shader.PropertyToID("_Heat");
        void Pose(Gun gun, float dt)
        {
            // spring recoil, in short steps: one long one (after a hitch) would throw the gun out of the hands
            for (float rest = Mathf.Min(dt, .25f); rest > 0; rest -= .0167f)
            {
                float h = Mathf.Min(rest, .0167f); kickVel += (-kickPos * 260 - kickVel * 22) * h; kickPos += kickVel * h; kickRotVel += (-kickRot * 240 - kickRotVel * 20) * h; kickRot += kickRotVel * h;
            }
            // sway: the gun lags behind quick turns of the phone
            var cr = cam.transform.rotation; var dq = Quaternion.Inverse(lastCamRot) * cr; lastCamRot = cr;
            dq.ToAngleAxis(out float ang, out Vector3 ax); if (ang > 180) ang -= 360;
            Vector3 w = ax * ang; if (float.IsNaN(w.x)) w = Vector3.zero;
            Vector2 target = new Vector2(-w.y, w.x) * (1 - Aim * .8f) * .45f;
            for (float rest = Mathf.Min(dt, .25f); rest > 0; rest -= .0167f) { float h = Mathf.Min(rest, .0167f); swayVel += ((target - sway) * 120 - swayVel * 14) * h; sway += swayVel * h; }
            if (float.IsNaN(kickPos.x + kickRot.x + sway.x)) { kickPos = kickVel = kickRot = kickRotVel = Vector3.zero; sway = swayVel = Vector2.zero; }
            sway = Vector2.ClampMagnitude(sway, 6); if (!Direct) Go = Vector3.zero; for (float rest = Mathf.Min(dt, .25f); rest > 0; rest -= .0167f) { float h = Mathf.Min(rest, .0167f); lagV += ((Go - lag) * 95 - lagV * 11) * h; lag += lagV * h; } if (float.IsNaN(lag.x + lag.y + lag.z)) lag = lagV = Vector3.zero; lag = Vector3.ClampMagnitude(lag, 1.8f); float hv = Direct ? 1 - Aim * .78f : 0;

            // movement bob (from camera motion)
            bob += dt * (g.CamSpeed > .25f ? 9 : 2); if (Direct) bob = StepK * Mathf.PI;
            float bobAmt = Mathf.Clamp01(g.CamSpeed) * .006f * (1 - Aim); if (Direct) bobAmt = Mathf.Clamp01(g.CamSpeed / 5) * Mathf.Lerp(.011f, .024f, RunK) * (1 - Aim * .9f);

            // the reload: the gun comes up and turns its left side to you while the hands work
            float rr = ReloadR, up = 0; ReloadBeats(gun);
            if (rr >= 0) { float end = reloadEmpty ? 1 : Arms.TShort; up = Ease(rr / .12f) * (1 - Ease((rr - end + .14f) / .14f)); }
            jolt = Mathf.MoveTowards(jolt, 0, dt * (3 + jolt * 14)); float jo = Mathf.Sin(Mathf.Clamp01(jolt) * Mathf.PI * .5f) * jolt;
            // a bolt or pump action after the shot; an empty gun reloads when it is done
            float bolt = -1, pump = -1;
            if (boltT >= 0)
            {
                float was = boltT; boltT += dt; const float T0 = .22f, Len = .8f; bolt = Mathf.Clamp01((boltT - T0) / Len);
                bool At(float q) => (was - T0) / Len < q && (boltT - T0) / Len >= q;
                if (At(.16f)) Sfx.I.Play("bolt_up", .75f); if (At(.26f)) Sfx.I.Play("rack_back", .8f, .92f); if (At(.5f)) { Sfx.I.Play("rack_fwd", .9f, .92f); jolt += .6f; }
                if (boltT > T0 + Len) { boltT = -1; if (gun.ammo == 0) Reload(); }
            }
            if (pumpT >= 0)
            {
                float was = pumpT; pumpT += dt; const float T0 = .1f, Len = .46f; pump = Mathf.Clamp01((pumpT - T0) / Len);
                if (was < T0 + .06f && pumpT >= T0 + .06f) Sfx.I.Play("pump_back", .95f); if (was < T0 + .24f && pumpT >= T0 + .24f) { Sfx.I.Play("pump_fwd", 1); jolt += .7f; }
                if (pumpT > T0 + Len) { pumpT = -1; if (gun.ammo == 0) Reload(); }
            }
            slideKick = Mathf.Max(0, slideKick - dt * (gun.card.Pistol ? 13 : 18));
            if (gun.arms != null)
            {
                gun.arms.Tick(dt, rr, reloadEmpty, rr < 0 ? -1 : (rr - .1f) * reloadLen, bolt, pump);
                float sl = gun.arms.Slide; if (rr < 0 && !(gun.card.Bolt && gun.s.cls == "sniper")) sl = Mathf.Max(sl, slideKick * (gun.card.Pistol ? .8f : .45f)); if (rr < 0 && gun.card.Pistol && gun.ammo == 0) sl = .85f;
                if (gun.slide) gun.slide.position = gun.holder.TransformPoint(gun.slide0 + new Vector3(0, 0, (gun.card.Bolt ? -.055f : gun.card.Pistol ? -.04f : -.05f) * sl));
                if (gun.pump) gun.pump.position = gun.holder.TransformPoint(gun.pump0 + new Vector3(0, 0, pump >= 0 ? -.075f * Arms.PumpK(pump) : 0));
                if (gun.mag)
                {
                    if (gun.mag.gameObject.activeSelf != gun.arms.MagShown) gun.mag.gameObject.SetActive(gun.arms.MagShown);
                    if (gun.arms.MagHeld) gun.mag.SetPositionAndRotation(gun.holder.TransformPoint(gun.arms.MagPos + gun.mag0 - gun.card.mag), gun.holder.rotation * gun.arms.MagRot * gun.magR0);
                    else gun.mag.SetPositionAndRotation(gun.holder.TransformPoint(gun.mag0), gun.holder.rotation * gun.magR0);
                }
            }
            else if (gun.hands != null) gun.hands.Tick(dt, rr, out _);
            // a barrel that has fired a lot glows
            gun.heat = Mathf.Max(0, gun.heat - dt * (Firing && gun.ammo > 0 ? .06f : .22f));
            foreach (var hm in gun.hot) hm.SetFloat(HeatId, gun.heat * gun.heat);
            float sw = swapT * swapT; if (Toss >= 0 || tossDown > 0) { tossDown = Mathf.MoveTowards(tossDown, Toss >= 0 && Toss < .74f ? 1 : 0, dt * (Toss >= 0 && Toss < .74f ? 7 : 4.5f)); sw = Mathf.Max(sw, Ease(tossDown) * 1.15f); } Hand(dt);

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
            var rp = gun.card.Pistol ? new Vector3(-.02f, .055f, .04f) : gun.card.pose == "shotgun" ? new Vector3(0, .05f, .22f) : new Vector3(0, .095f, .17f);
            var re = gun.card.Pistol ? new Vector3(-24, -30, 14) : new Vector3(-16, -40, 8);
            basePos += kickPos * .03f + rp * up + new Vector3(0, -.25f * sw + jo * .008f, -jo * .004f);
            basePos += new Vector3(-.05f, .035f, -.03f) * ik;
            gun.holder.localPosition = basePos + new Vector3(sway.x * .0035f - lag.x * .011f * hv, sway.y * .0035f - lag.y * .020f * hv, -lag.z * .012f * hv);
            climb = Mathf.MoveTowards(climb, 0, dt * (Firing ? 3 : 14));
            gun.holder.localRotation = Quaternion.Euler(lag.y * 3.2f * hv + kickRot.x * .4f - climb + re.x * up - jo * 2.2f + sw * 40 - ik * 8 + iw * 3, kickRot.y * .4f + sway.x * .6f + re.y * up + ik * 42, kickRot.z * .4f + re.z * up + jo * .8f + sway.x * 1.4f - lag.x * 3.6f * hv - ik * 30 + iw * 4);
            if (Direct)
            {
                // running: the gun is held across the chest and swings with the steps, a pistol points up beside the head
                float rk = RunK * RunK * (3 - 2 * RunK) * (1 - Aim) * (1 - up) * (1 - sw), s1 = Mathf.Sin(bob), c2 = Mathf.Cos(bob * 2); bool pi = gun.card.Pistol; var ro = pi ? new Vector3(-20, -18, 12) : new Vector3(-5, -40, 14);
                gun.holder.localPosition += (pi ? new Vector3(-.012f, -.004f, 0) : new Vector3(0, -.016f, .08f)) * rk + new Vector3(0, -.03f * FallK, 0); gun.holder.localRotation *= Quaternion.Euler((ro.x + 2.4f * c2) * rk + 5 * FallK, (ro.y + 4.5f * s1) * rk, (ro.z + 3.2f * s1) * rk);
            }
            gun.pivot.localPosition = Vector3.zero;

            // muzzle flash
            if (flashT > 0)
            {
                flashT -= dt; gun.flashR.enabled = true; float ft = Mathf.Clamp01(flashT / .05f), fs = flashSize * (.7f + .45f * ft);
                gun.flash.localScale = Vector3.one * fs * (starM[0] ? 1.5f : 1); if (gun.jetR) { gun.jetR.enabled = true; gun.jet.localScale = new Vector3(fs * .62f, fs * .62f, fs * 1.25f); }
                if (gun.light) { gun.light.enabled = true; gun.light.intensity = (gun.s.quiet ? .6f : gun.s.cls == "shotgun" ? 4.5f : 3f) * Random.Range(.8f, 1.2f); }
                var fc = starM[0] ? new Color(.62f, .56f, .5f, .35f + .3f * ft) : new Color(1, .7f, .35f, .9f); mpb.SetColor(TintId, fc); mpb.SetColor(ColorId, fc); gun.flashR.SetPropertyBlock(mpb); if (gun.jetR) gun.jetR.SetPropertyBlock(mpb);
            }
            else { gun.flashR.enabled = false; if (gun.jetR) gun.jetR.enabled = false; if (gun.light && gun.light.enabled) gun.light.enabled = false; }
            gun.flash.LookAt(gun.flash.position + cam.transform.forward, cam.transform.up); gun.flash.Rotate(0, 0, flashRoll, Space.Self);
        }
    }

}
