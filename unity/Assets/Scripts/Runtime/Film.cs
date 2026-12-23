// The films of the story: places with real depth and lights that change, the game's own people, a hand-held camera, words at
// the bottom, black bars. A film is a list of shots; every shot says where the camera goes, who speaks and what happens.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    [DefaultExecutionOrder(-200)]           // the lens of a shot is chosen before the camera uses it
    public partial class Film : MonoBehaviour
    {
        public static Film I; public static bool On => I; public string Name { get; private set; }
        Game g; Hud hud; Camera cam; Action done; Transform rig; Light key; bool ending; int at = -1; float t, len, said; Shot now; List<Shot> shots; float black = 1, wantBlack = 1, blackSpeed = 3; float seed; string place = "";
        readonly Dictionary<string, SetPiece> sets = new Dictionary<string, SetPiece>(); readonly Dictionary<string, Actor> men = new Dictionary<string, Actor>(); SetPiece set; Lit lit;

        /* ---------- how a place lights people: a = always there, b = the light that changes ---------- */
        class Lit { public bool front; public Vector3 b = Vector3.forward, a = Vector3.up, f = Vector3.back; public Color bc, ac, fc, sa, ga, sb, gb; public float exp = 1, mirror = .2f, flatZ = 8; }
        static Vector3 D(float x, float y, float z) => new Vector3(x, y, z).normalized; static Color C(float r, float gr, float b) => new Color(r, gr, b);
        static readonly Dictionary<string, Lit> Lits = new Dictionary<string, Lit>
        {
            // front: the lamp above the people is the one that throws the shadows, the changing light comes from behind
            { "garage", new Lit { front = true, b = D(.06f, .32f, 1), a = D(-.46f, .74f, -.60f), f = D(.92f, .22f, -.42f), bc = C(1.25f, 1.25f, 1.25f), ac = C(1.00f, .82f, .63f), fc = C(.09f, .30f, .44f), sa = C(.21f, .19f, .26f), ga = C(.17f, .12f, .10f), sb = C(.10f, .10f, .11f), gb = C(.20f, .20f, .20f), mirror = .30f, flatZ = 12 } },
            { "home", new Lit { front = true, b = D(.2f, .155f, 1), a = D(-.50f, .72f, -.62f), f = D(.92f, .22f, -.42f), bc = C(1.15f, .56f, .26f), ac = C(1.02f, .93f, .84f), fc = C(.14f, .24f, .40f), sa = C(.36f, .33f, .40f), ga = C(.30f, .19f, .15f), mirror = .30f } },
            { "six", new Lit { b = D(.06f, .20f, 1), a = D(-1, .62f, -.25f), f = D(-.4f, .3f, -1), bc = C(1.35f, 1.30f, 1.22f), ac = C(.30f, .42f, .72f), fc = C(.05f, .07f, .11f), sa = C(.055f, .075f, .115f), ga = C(.05f, .025f, .03f), sb = C(.10f, .095f, .09f), gb = C(.16f, .10f, .09f), mirror = .26f } },
            { "sixb", new Lit { b = D(.06f, .16f, 1), a = D(-1, .62f, -.25f), f = D(1, .2f, .1f), bc = C(1.30f, 1.24f, 1.16f), ac = C(.26f, .37f, .66f), fc = C(.05f, .07f, .10f), sa = C(.05f, .07f, .11f), ga = C(.05f, .025f, .03f), sb = C(.12f, .11f, .10f), gb = C(.20f, .12f, .10f), mirror = .10f, flatZ = 5 } },
            { "van", new Lit { b = D(.62f, .30f, .75f), a = D(0, .15f, 1), f = D(-.4f, .5f, -1), bc = C(1.30f, .84f, .45f), ac = C(.62f, .21f, .09f), fc = C(.13f, .19f, .40f), sa = C(.05f, .045f, .06f), ga = C(.03f, .025f, .02f), sb = C(.07f, .05f, .035f), gb = C(.10f, .07f, .045f), mirror = 0, flatZ = 5 } },
            { "dawn", new Lit { b = D(-.74f, .225f, -.64f), a = D(.10f, .35f, 1), f = D(.9f, .3f, -.3f), bc = C(1.42f, .92f, .54f), ac = C(.80f, .42f, .17f), fc = C(.10f, .13f, .22f), sa = C(.17f, .21f, .33f), ga = C(.15f, .11f, .08f), sb = C(.30f, .26f, .27f), gb = C(.30f, .19f, .12f), mirror = 0, flatZ = 14 } },
            { "speaker", new Lit { flatZ = 1.35f } }, { "speakerb", new Lit { flatZ = .95f } }, { "black", new Lit() }, { "within", new Lit() },
        };

        /* ---------- a shot ---------- */
        class Shot
        {
            public string set, caption; public Vector3 a, b, la, lb; public float fov = 34, fov2 = -1, soft, soft2 = -1, dim, hand = 1, pre = .12f, hold = .35f, only = -1, flat = -1; public Color ka = Color.white, kb = Color.white; public Color? ka2, kb2; public float mixAt = 0, mixFor = 1; public Line say; public string who, move; public float mood; public string[] cast; public bool black, ring, cut = true; public Func<Film, Vector3> on;
            public readonly List<KeyValuePair<float, Action<Film>>> acts = new List<KeyValuePair<float, Action<Film>>>(); public int did;
            public Shot From(float x, float y, float z, float lx, float ly, float lz) { a = b = new Vector3(x, y, z); la = lb = new Vector3(lx, ly, lz); return this; }
            public Shot To(float x, float y, float z, float lx, float ly, float lz) { b = new Vector3(x, y, z); lb = new Vector3(lx, ly, lz); return this; }
            public Shot Lens(float f, float f2 = -1) { fov = f; fov2 = f2; return this; } public Shot Soft(float k, float k2 = -1) { soft = k; soft2 = k2; return this; } public Shot Dark(float k) { dim = k; return this; } public Shot Hand(float k) { hand = k; return this; }
            // a lamp of its own on the face, from the side of the camera (the open van in front of them, a phone)
            public Color? face; public Vector3 faceAt; public Shot Face(Color c, float x = -.55f, float y = .28f, float z = -.85f) { face = c; faceAt = new Vector3(x, y, z).normalized; return this; }
            // the two lights of the place, and how they change
            public Shot Light(Color a_, Color b_) { ka = a_; kb = b_; return this; } public Shot Turn(Color a_, Color b_, float from, float seconds) { ka2 = a_; kb2 = b_; mixAt = from; mixFor = seconds; return this; }
            public Shot Say(Line l, float before = .12f, float after = .35f) { say = l; pre = before; hold = after; return this; } public Shot For(float seconds) { only = seconds; return this; }
            // who plays the speaking person, and how; mood -1 grim .. 1 smile
            public Shot By(string id, string mv = null, float md = 0) { who = id; move = mv; mood = md; return this; } public Shot With(params string[] ids) { cast = ids; return this; } public Shot Cap(string c) { caption = c; return this; }
            public Shot Act(float when, Action<Film> f) { acts.Add(new KeyValuePair<float, Action<Film>>(when, f)); return this; } public Shot Ring() { ring = true; return this; } public Shot Flat(float k) { flat = k; return this; }
            // the camera is told from a thing that moves (a hand, a photo) instead of from the floor
            public Shot On(Func<Film, Vector3> f) { on = f; return this; }
        }
        static Shot S(string place) => new Shot { set = place }; static Shot Black() => new Shot { set = "black", black = true };
        static Color K(float k) => new Color(k, k, k); static Color K(float r, float gr, float b) => new Color(r, gr, b);

        /* ---------- people ---------- */
        public class Actor
        {
            public string id; public Fighter f; public Vector3 pos, goal; public float yaw, wantYaw, speed; public bool walks, seen = true; public string idle; public float turn = 180; public Transform eye;
        }
        Actor Man(string id)
        {
            if (men.TryGetValue(id, out var a)) return a; a = new Actor { id = id }; men[id] = a; a.f = Fighter.Make(id, rig, Weapon.ViewLayer, 1024); if (a.f) { a.f.SetFace(FacePic.Get(Hud.SlotOf(id))); a.eye = new GameObject("eye").transform; a.eye.SetParent(rig, false); a.f.LookAt = a.eye; a.f.LookK = .6f; } return a;
        }
        public void Put(string id, float x, float z, float yaw, string idle, string gun = null) { var a = Man(id); a.pos = a.goal = new Vector3(x, 0, z); a.yaw = a.wantYaw = yaw; a.walks = false; a.idle = idle; if (!a.f) return; if (gun != null && a.f.Gun == null && g.Weapon) a.f.Take(g.Weapon.Copy(gun, Skins.Story(id))); a.f.Play(idle, 0); LookAt(id, new Vector3(x, 1.5f, z) + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 4); }
        public void LookAt(string id, Vector3 p) { var a = Man(id); if (a.eye) a.eye.localPosition = p; } public void LookCam(string id) { var a = Man(id); if (a.f) a.f.LookAt = cam.transform; } public void LookFree(string id) { var a = Man(id); if (a.f) a.f.LookAt = a.eye; }
        public void Walk(string id, float x, float z, float speed, string move = "walk") { var a = Man(id); a.goal = new Vector3(x, 0, z); a.speed = speed; a.walks = true; if (a.f) a.f.Play(move, .3f); }
        public void Halt(string id, string idle = null) { var a = Man(id); a.walks = false; a.goal = a.pos; if (idle != null) a.idle = idle; if (a.f) a.f.Play(a.idle, .22f); }
        public void TurnTo(string id, float yaw, float speed = 180) { var a = Man(id); a.wantYaw = yaw; a.turn = speed; } public void Do(string id, string move, float soft = .35f, bool again = false) { var a = Man(id); if (!a.f) return; if (again) { a.idle = move; a.f.Play(move, soft); } else a.f.Play(move, soft, false, () => a.f.Play(a.idle, .5f)); }
        public void Mood(string id, float m) { var a = Man(id); if (a.f) a.f.Mood = m; }

        /* ---------- sounds and pictures over the film ---------- */
        public void Sound(string n, float v = 1, float p = 1) { if (Sfx.I) Sfx.I.Play(n, v, p); } public void Music(string n) { if (Sfx.I) Sfx.I.Music(n); } public void Buzz(int ms) => TT.Vibrate(ms); public void Card(string big, string small, string picture, float seconds) => hud.FilmCard(big, small, picture, seconds); public void Hit(float k) => jolt = Mathf.Max(jolt, k); float jolt; public void Fade(bool toBlack, float seconds = .4f) { wantBlack = toBlack ? 1 : 0; blackSpeed = 1 / Mathf.Max(.02f, seconds); }

        public static bool Seen => PlayerPrefs.GetInt("rw-intro", 0) == 1;
        // the opening, before the first home screen
        public static void First(Game g) { PlayerPrefs.SetInt("rw-intro", 1); PlayerPrefs.Save(); Play(g, "opening", () => { g.ToMenu(); if (g.Stage) g.Stage.Arrive(); }); }

        /* ---------- running ---------- */
        public static void Play(Game game, string name, Action after)
        {
            if (I || !game.viewCam) { after?.Invoke(); return; } I = new GameObject("film").AddComponent<Film>(); I.g = game; I.hud = game.Hud; I.cam = game.viewCam; I.done = after; I.Name = name; try { I.Dark(); } catch (Exception e) { Debug.LogError("Room Wars: film " + name + ": " + e); I.End(); }
        }
        // first the screen goes black, then everything is loaded: nobody sees the wait
        int boot; void Dark() { boot = 3; hud.Show("film"); hud.FilmStart(); hud.FilmFrame(0, 1, 0); if (Sfx.I) Sfx.I.Music("none"); }
        void Begin()
        {
            Report.Note("film " + Name);
#if UNITY_EDITOR
            CheckTime = 0;
#endif
            seed = UnityEngine.Random.value * 50; Time.timeScale = 1; rig = new GameObject("film rig").transform; rig.SetParent(cam.transform, false); g.FilmMode(true); shots = Script(Name);
            var lg = new GameObject("film key"); lg.transform.SetParent(rig, false); key = lg.AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1; key.shadows = LightShadows.Soft; key.shadowStrength = .8f; key.shadowBias = .015f; key.shadowNormalBias = .25f; key.cullingMask = 1 << Weapon.ViewLayer; key.renderMode = LightRenderMode.ForcePixel; key.shadowCustomResolution = 2048; ambWas = RenderSettings.ambientMode; ambC = RenderSettings.ambientLight; ambK = RenderSettings.ambientIntensity;
            var sc = Shader.Find("TorchTag/ShadowCatcher"); if (sc) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "film floor"; q.layer = Weapon.ViewLayer; q.transform.SetParent(rig, false); q.transform.localPosition = new Vector3(0, .004f, .2f); q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(10, 7, 1); var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = new Material(sc); r.sharedMaterial.SetFloat("_ShadowStrength", .55f); r.receiveShadows = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; floor = q; }
            // everything this film needs is made while the screen is black
            foreach (var s in shots) Use(s.set, false); Ready(); black = wantBlack = 1; Next();
        }
        GameObject floor; UnityEngine.Rendering.AmbientMode ambWas; Color ambC; float ambK;
        // skin is not as orange as the lamp: the eye corrects it
        static Color Skin(Color k) { float m = k.maxColorComponent; return k.g > .3f * m ? Color.Lerp(k, new Color(m, m * .84f, m * .70f), .56f) * .95f : k; }
        void Use(string n, bool show)
        {
            if (n != "black" && n != "within" && !sets.ContainsKey(n)) { var p = SetPiece.Make(n, rig); sets[n] = p; if (p != null) { TT.SetLayer(p.go, Weapon.ViewLayer); p.go.SetActive(false); if (!p.old) { p.m.SetFloat("_FlatZ", Lits.TryGetValue(n, out var q) ? q.flatZ : 8); if (n.StartsWith("six")) p.m.SetFloat("_Calm", 2.1f); } } }
            if (!show) return; place = n; foreach (var kv in sets) if (kv.Value != null && kv.Value.go.activeSelf != (kv.Key == n)) kv.Value.go.SetActive(kv.Key == n); sets.TryGetValue(n, out set); lit = Lits.TryGetValue(n, out var l) ? l : Lits["black"]; Placed(n);
        }
        void Next()
        {
            if (now != null) while (now.did < now.acts.Count) now.acts[now.did++].Value(this); at++; if (at >= shots.Count) { End(); return; } now = shots[at]; t = 0; said = 0; now.acts.Sort((x, y) => x.Key.CompareTo(y.Key)); Use(now.set, true); wantBlack = now.black ? 1 : 0; if (!now.black && blackSpeed > 50) black = 0; if (now.black && now.cut) black = 1;
            foreach (var a in men.Values) if (a.f) { a.seen = !now.black && (now.cast == null || Array.IndexOf(now.cast, a.id) >= 0); if (a.f.gameObject.activeSelf != a.seen) a.f.gameObject.SetActive(a.seen); }
            float far = 0; foreach (var a in men.Values) if (a.f && a.seen) far = Mathf.Max(far, Mathf.Max((a.pos - now.a).magnitude, (a.pos - now.b).magnitude)); QualitySettings.shadowDistance = Mathf.Clamp(far + 1.1f, 3.2f, 14); len = now.only > 0 ? now.only : now.say != null ? now.pre + Guess(now.say) + now.hold : 2; hud.FilmWords(null, null); if (now.caption != null) hud.FilmCaption(now.caption); Tick(0);
        }
        static float Guess(Line l) => 1.2f + l.text.Length * .055f;
        void Speak()
        {
            said = 1; var l = now.say; float v = Voice.I ? Voice.I.Say(l.who, l.text) : 0; if (now.only <= 0) len = Mathf.Max(t, now.pre) + (v > 0 ? v : Guess(l)) + now.hold; hud.FilmWords(Story.Names[l.who], l.text, l.who); if (now.who == null) return; var a = Man(now.who); if (!a.f) return; a.f.Speak(Voice.I ? Voice.I.Source : null); a.f.Mood = now.mood; if (now.move != null) Do(now.who, now.move, .4f);
        }
        public void Skip() { if (!ending) { hud.FilmCardOff(); End(); } }
        void End() { if (ending) return; ending = true; if (Voice.I) Voice.I.Stop(); Clean(); ViewSync.Lens = ViewSync.HomeFov; Shader.SetGlobalColor("_RWEnv", new Color(1, 1, 1, 0)); Shader.SetGlobalFloat("_RWSoft", g.Stage && g.Stage.On ? 1 : 0); if (key) { RenderSettings.ambientMode = ambWas; RenderSettings.ambientLight = ambC; RenderSettings.ambientIntensity = ambK; } if (rig) g.FilmMode(false); foreach (var s in sets.Values) if (s != null) s.Destroy(); if (rig) Destroy(rig.gameObject); I = null; Destroy(gameObject); hud.FilmEnd(); Resources.UnloadUnusedAssets(); done?.Invoke(); }

        void LateUpdate()
        {
            if (ending || !g) return; if (boot > 0) { boot--; if (boot == 0) { try { Begin(); } catch (Exception e) { Debug.LogError("Room Wars: film " + Name + ": " + e); End(); } } return; } Tick(Mathf.Min(.05f, Time.unscaledDeltaTime));
        }
        void Tick(float dt)
        {
            if (now == null || boot > 0) return; t += dt; while (now.did < now.acts.Count && t >= now.acts[now.did].Key) { var act = now.acts[now.did++].Value; act(this); if (ending) return; } if (now.say != null && said == 0 && t >= now.pre) Speak();
            black = Mathf.MoveTowards(black, wantBlack, dt * blackSpeed); float q = Mathf.Clamp01(t / Mathf.Max(.1f, len)), e = Mathf.Lerp(q, q * q * (3 - 2 * q), .55f);
            // a person holds this camera: it breathes, and it is never quite still
            float T = Time.unscaledTime + seed, h = now.hand; jolt = Mathf.Max(0, jolt - dt * 2.6f); h += jolt * 6; Vector3 N(float f, float k) => new Vector3(Mathf.PerlinNoise(T * f, 1.7f) - .5f, Mathf.PerlinNoise(3.1f, T * f) - .5f, 0) * k; var pos = Vector3.Lerp(now.a, now.b, e) + N(.33f, .030f * h) + N(1.3f, .006f * h); var lk = Vector3.Lerp(now.la, now.lb, e); if (now.on != null) { var o = now.on(this); pos += o; lk += o; } float fov = now.fov2 > 0 ? Mathf.Lerp(now.fov, now.fov2, e) : now.fov; var turnQ = Quaternion.LookRotation(lk - pos) * Quaternion.Euler(N(.41f, .8f * h).y, N(.37f, .8f * h).x, (Mathf.PerlinNoise(T * .21f, 7.7f) - .5f) * .7f * h);
            var iq = Quaternion.Inverse(turnQ); rig.localRotation = iq; rig.localPosition = -(iq * pos); ViewSync.Lens = fov;
            // the lights of the place
            float mk = now.ka2.HasValue ? Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - now.mixAt) / Mathf.Max(.01f, now.mixFor))) : 0; var ka = now.ka2.HasValue ? Color.Lerp(now.ka, now.ka2.Value, mk) : now.ka; var kb = now.kb2.HasValue ? Color.Lerp(now.kb, now.kb2.Value, mk) : now.kb; if (now.ring) { loud = Mathf.Lerp(loud, Voice.I ? Voice.I.Loud : 0, Mathf.Min(1, dt * 14)); kb *= .55f + loud * 1.5f + .06f * Mathf.Sin(T * 2.2f); } kb *= lampK; if (place == "garage" && sky) kb = sky.Glow * (.92f + .16f * Mathf.PerlinNoise(T * 11, 3.3f));
            float sf = now.soft2 >= 0 ? Mathf.Lerp(now.soft, now.soft2, e) : now.soft, fl = now.flat >= 0 ? now.flat : set != null && set.old ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .75f, (pos - set.eye).magnitude)) : 0; if (set != null) set.Look(ka, kb, lit.exp, sf, now.dim, fl);
            Shader.SetGlobalFloat("_RWSoft", 1); var R = rig.rotation; { bool fr = lit.front; var d1 = now.face.HasValue ? now.faceAt : fr ? lit.a : lit.b; var c1 = now.face ?? (fr ? Mul(lit.ac, ka) : Mul(lit.bc, Skin(kb))); key.transform.rotation = Quaternion.LookRotation(-(R * d1)); key.shadowStrength = .8f * Mathf.Clamp01(c1.maxColorComponent * 1.4f); key.color = c1; var am = (Mul(lit.sa, ka) + Mul(lit.sb, kb)) * 1.3f; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientIntensity = 1; RenderSettings.ambientLight = am; var ec = place == "home" ? Color.white : Mul(lit.ac, ka) * (fr ? .62f : .40f) + Mul(lit.bc, kb) * (fr ? .25f : .34f); Shader.SetGlobalColor("_RWEnv", new Color(Mathf.Min(1, ec.r), Mathf.Min(1, ec.g), Mathf.Min(1, ec.b), 1)); } if (floor && floor.activeSelf == (set == null || place.StartsWith("speaker"))) floor.SetActive(!floor.activeSelf);
            foreach (var a in men.Values) Move(a, dt, R, ka, kb); Extra(dt, ka, kb);
            hud.FilmFrame(dt, black, now.ring && now.black ? .3f + loud : 0);
            if (t >= len) Next();
        }
        float loud, lampK = 1; static Color Mul(Color x, Color y) => new Color(x.r * y.r, x.g * y.g, x.b * y.b);
        void Move(Actor a, float dt, Quaternion R, Color ka, Color kb)
        {
            if (!a.f) return; if (a.walks) { var d = a.goal - a.pos; float m = d.magnitude, s = a.speed * dt; if (m <= s) { a.pos = a.goal; Halt(a.id); } else { a.pos += d / m * s; a.wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; } }
            a.yaw = Mathf.MoveTowardsAngle(a.yaw, a.wantYaw, a.turn * dt * Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(a.yaw, a.wantYaw)) / 25 + .12f)); if (!a.seen) return; a.f.transform.localPosition = a.pos; a.f.transform.localRotation = Quaternion.Euler(0, a.yaw, 0); a.f.Tick(dt); var up = rig.up; a.f.Floor(up, Vector3.Dot(up, rig.position), lit.mirror, 0); a.f.Dim(now.dim * .4f);
            bool fr = lit.front; Vector3 d1 = fr ? lit.a : lit.b, d2 = fr ? lit.b : lit.a; Color c1 = fr ? Mul(lit.ac, ka) : Mul(lit.bc, Skin(kb)), c2 = fr ? Mul(lit.bc, kb) : Mul(lit.ac, ka); if (now.face.HasValue) { d1 = now.faceAt; c1 = now.face.Value; } a.f.Light(R * d1, c1, R * d2, c2, R * lit.f, Mul(lit.fc, ka), Mul(lit.sa, ka) + Mul(lit.sb, kb), Mul(lit.ga, ka) + Mul(lit.gb, kb));
        }
#if UNITY_EDITOR
        public static float CheckTime; public bool CheckShows => now != null && (black < .5f || hud.CardOn || now.ring || now.acts.Count > 2);
        // runs on to this part of the shot without drawing anything
        public void CheckRun(float part) { int here = at; for (int i = 0; i < 4000 && !ending && at == here && t < len * part; i++) { CheckTime += .066f; Tick(.066f); hud.CheckCard(.066f); } }
        public int CheckAt => at; public int CheckCount => shots != null ? shots.Count : 0; public void CheckNext() { t = len; } public float CheckT => t; public float CheckLen => len; public string CheckSay => now != null && now.say != null ? now.say.text : now != null ? now.set : "";
#endif
    }
}
