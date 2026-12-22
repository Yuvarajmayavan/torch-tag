// The home screen's world: the player's own fighter in the "Door Seven" garage, with their gun, their shadow and their mirror
// image on the floor. The camera glides between views (home, close-up, gun table, squad), and the room moves a little with
// the phone. In a multiplayer lobby everyone who is connected stands here.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TorchTag
{
    public enum StageView { Home, Hero, Face, Guns, Squad, SquadLeft, SquadRight, Win, Plain }

    public class Stage : MonoBehaviour
    {
        public class Person { public string key, name, fighter, gun; public int skin; public FacePic face; public bool me, ready, host, still; public Color team = Color.white; public int level; }
        class Spot { public Person p; public Fighter f; public string shows; public Vector3 at, from; public float yaw, t; public bool gone; }
        Game g; Camera cam; Transform rig; Material back; readonly List<Spot> spots = new List<Spot>(); Light key; Transform glare; Material glareM, dustM; ParticleSystem dust; public bool On { get; private set; } public StageView View { get; private set; } = StageView.Home;
        Vector3 cp, cl, cpV, clV; float blur, dim, side, sideV; Vector2 par, parBase; float now, turn, turnV; int finger = -1; Vector2 last; float dragged; public Action<string> OnTap;
        static readonly Vector3 KeyDir = new Vector3(-.50f, .72f, -.62f).normalized, SunDir = new Vector3(.2f, .155f, 1).normalized, FillDir = new Vector3(.92f, .22f, -.42f).normalized;
        static readonly Color KeyC = new Color(1.02f, .93f, .84f), SunC = new Color(1.15f, .56f, .26f), FillC = new Color(.14f, .24f, .40f), SkyC = new Color(.36f, .33f, .40f), GroundC = new Color(.30f, .19f, .15f);
        public Vector3 HomeCam = new Vector3(0, 1.22f, -4.2f), HomeLook = new Vector3(0, 1.02f, 0);

        public void Init(Game game, Camera view)
        {
            g = game; cam = view; rig = new GameObject("rig").transform; rig.SetParent(transform, false); cp = HomeCam; cl = HomeLook; Room("home");
            // the key light also throws the soft shadows on the person and the floor
            var lg = new GameObject("key"); lg.transform.SetParent(rig, false); lg.transform.localRotation = Quaternion.LookRotation(-KeyDir); key = lg.AddComponent<Light>(); key.type = LightType.Directional; key.color = KeyC; key.intensity = 1.0f; key.shadows = LightShadows.Soft; key.shadowStrength = .85f; key.shadowBias = .015f; key.shadowNormalBias = .25f; key.cullingMask = 1 << Weapon.ViewLayer; key.renderMode = LightRenderMode.ForcePixel;
            var sc = Shader.Find("TorchTag/ShadowCatcher"); if (sc) { var fl = Quad("floor", new Material(sc)); fl.localPosition = new Vector3(0, .003f, .4f); fl.localRotation = Quaternion.Euler(90, 0, 0); fl.localScale = new Vector3(9, 5, 1); fl.GetComponent<MeshRenderer>().sharedMaterial.SetFloat("_ShadowStrength", .5f); fl.GetComponent<MeshRenderer>().receiveShadows = true; }
            glareM = new Material(g.matAdd) { mainTexture = TT.Glow }; glare = Quad("glare", glareM); glare.localPosition = SunDir * 34; glare.localScale = Vector3.one * 15;
            Dust(); TT.SetLayer(gameObject, Weapon.ViewLayer); Place(true); Show(false);
        }
        Transform Quad(string n, Material m) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Kill(q.GetComponent<Collider>()); q.name = n; q.transform.SetParent(rig, false); var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return q.transform; }
        static void Kill(UnityEngine.Object o) { if (!o) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        // the picture, laid on a surface with the room's depth (made by tools/stage)
        void Room(string n)
        {
            var tx = Resources.Load<Texture2D>("Stage/" + n + "_c"); var ta = Resources.Load<TextAsset>("Stage/" + n + "_d"); var sh = Shader.Find("RoomWars/Backdrop"); if (!tx || !ta || !sh) { Debug.LogError("Room Wars: no stage " + n); return; }
            using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
            {
                int w = r.ReadUInt16(), h = r.ReadUInt16(); float tan = r.ReadSingle(), asp = r.ReadSingle(); var z = new float[w * h]; for (int i = 0; i < z.Length; i++) z[i] = r.ReadUInt16() / 1000f * 1.012f; var mv = r.ReadBytes(w * h); var ne = r.ReadBytes(w * h);
                // two more rings of points outside the picture: the floor and walls go on when the camera steps back. The first is a mirror
                // of the edge, the second only stretches it, far enough for the widest view (result of a match)
                int W = w + 4, H = h + 4; var v = new Vector3[W * H]; var uv = new Vector2[W * H]; var co = new Color32[W * H]; var eye = HomeCam; var q = Quaternion.LookRotation(HomeLook - HomeCam);
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                    {
                        int i = Mathf.Clamp(y - 2, 0, h - 1) * w + Mathf.Clamp(x - 2, 0, w - 1); float u = x == 0 ? -1.4f : x == 1 ? -.35f : x == W - 2 ? 1.35f : x == W - 1 ? 2.4f : (x - 2) / (float)(w - 1), t0 = y == 0 ? -.8f : y == 1 ? -.35f : y == H - 2 ? 1.12f : y == H - 1 ? 1.95f : (y - 2) / (float)(h - 1), d0 = z[i];
                        float uu = x == 0 ? -.45f : x == W - 1 ? 1.45f : u, tt = y == 0 ? -.40f : y == H - 1 ? 1.20f : t0; var dir = q * new Vector3((u * 2 - 1) * tan * asp, (1 - t0 * 2) * tan, 1);
                        if (y >= H - 2 && dir.y < -.01f) d0 = Mathf.Min(d0, eye.y / -dir.y); v[y * W + x] = eye + dir * d0; uv[y * W + x] = new Vector2(uu, 1 - tt); co[y * W + x] = x < 2 || y < 2 || x > W - 3 || y > H - 3 ? new Color32(0, 0, 0, 255) : new Color32(mv[i], ne[i], 0, 255);
                    }
                tx.wrapMode = TextureWrapMode.Mirror; w = W; h = H; var t = new int[(w - 1) * (h - 1) * 6]; int o = 0; for (int y = 0; y < h - 1; y++) for (int x = 0; x < w - 1; x++) { int i = y * w + x; t[o++] = i; t[o++] = i + 1; t[o++] = i + w; t[o++] = i + 1; t[o++] = i + w + 1; t[o++] = i + w; }
                var m = new Mesh { name = "stage-" + n, vertices = v, uv = uv, colors32 = co, triangles = t }; m.bounds = new Bounds(new Vector3(0, 0, 20), Vector3.one * 200); var go = new GameObject("room"); go.transform.SetParent(rig, false); go.AddComponent<MeshFilter>().sharedMesh = m; back = new Material(sh) { mainTexture = tx }; foreach (var (nm, su) in new[] { ("_Mid", "_m"), ("_Far", "_b") }) { var so = Resources.Load<Texture2D>("Stage/" + n + su); if (so) so.wrapMode = TextureWrapMode.Mirror; back.SetTexture(nm, so); } back.SetVector("_Eye", eye); var fw = q * Vector3.forward; back.SetVector("_Fwd", fw); var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = back; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
        }
        void Dust()
        {
            if (!g.matParticle) return; var go = new GameObject("dust"); go.transform.SetParent(rig, false); go.transform.localPosition = new Vector3(0, 1.3f, .6f); dust = go.AddComponent<ParticleSystem>(); dust.Stop(); var m = dust.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(6, 12); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(.006f, .02f); m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .72f, .42f, .5f), new Color(1, .5f, .3f, .22f)); m.maxParticles = 60; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.prewarm = true;
            var e = dust.emission; e.rateOverTime = 6; var s = dust.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(6, 2.6f, 4.6f); var n = dust.noise; n.enabled = true; n.strength = .05f; n.frequency = .3f; var v = dust.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local; v.x = new ParticleSystem.MinMaxCurve(-.03f, .03f); v.y = new ParticleSystem.MinMaxCurve(-.01f, .03f); v.z = new ParticleSystem.MinMaxCurve(-.05f, .01f); var c = dust.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(1, .75f), new GradientAlphaKey(0, 1) }); c.color = gr; var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = new Material(g.matParticle) { mainTexture = TT.Glow }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /* ---------- who stands here ---------- */
        static readonly Vector3[] Line = { new Vector3(0, 0, 0), new Vector3(1.02f, 0, .42f), new Vector3(-1.02f, 0, .42f), new Vector3(1.98f, 0, .95f), new Vector3(-1.98f, 0, .95f), new Vector3(.52f, 0, 1.75f), new Vector3(-.52f, 0, 1.75f), new Vector3(1.5f, 0, 2.1f) };
        public IEnumerable<Person> Everyone { get { foreach (var s in spots) yield return s.p; } }
        public Fighter Me { get { foreach (var s in spots) if (s.p.me && !s.gone) return s.f; return null; } }
        static string LookOf(Person p) => p.fighter + "|" + p.gun + "|" + p.skin + "|" + (p.face != null ? p.face.Id : 0);
        // the people to show; those who left walk off, new ones step in
        public void People(List<Person> list)
        {
            if (party) { party = false; foreach (var s in spots) if (s.f) s.f.Idle(); }
            foreach (var s in spots) { bool still = false; foreach (var p in list) if (p.key == s.p.key) still = true; if (!still) s.gone = true; }
            for (int i = spots.Count - 1; i >= 0; i--) if (spots[i].gone) { Kill(spots[i].f ? spots[i].f.gameObject : null); spots.RemoveAt(i); }
            int side = 1; foreach (var p in list)
            {
                Spot s = null; foreach (var q in spots) if (q.p.key == p.key) s = q; bool fresh = s == null; if (fresh) { s = new Spot(); spots.Add(s); } s.p = p; int at = p.me ? 0 : Mathf.Min(side++, Line.Length - 1); s.at = p.still ? new Vector3(-1.38f + (side - 2) * .92f, 0, (side == 3 || side == 4 ? 0 : .35f)) : Line[at]; s.yaw = 180 - s.at.x * 9;
                string look = LookOf(p); if (s.shows != look) { Dress(s, p); s.shows = look; }
                if (fresh) { s.t = p.me || p.still || !Application.isPlaying ? 1 : 0; s.from = s.at + new Vector3(s.at.x >= 0 ? .9f : -.9f, 0, 2.2f); if (s.t < 1 && s.f) { s.f.Play("run", 0); } }
            }
            Place(true);
        }
        void Dress(Spot s, Person p)
        {
            bool same = s.f && s.f.Id == p.fighter; if (!same) { if (s.f) Kill(s.f.gameObject); s.f = Fighter.Make(p.fighter, rig, Weapon.ViewLayer, p.me ? 2048 : 1024); if (!s.f) return; s.f.LookAt = cam.transform; s.f.Light(KeyDir, KeyC, SunDir, SunC, FillDir, FillC, SkyC, GroundC); }
            s.f.SetFace(p.face); var h = g.Weapon ? g.Weapon.Copy(p.gun, p.skin) : null; if (h == null && g.Weapon) h = g.Weapon.Copy("rifle", 0); s.f.Take(h); s.f.Light(KeyDir, KeyC, SunDir, SunC, FillDir, FillC, SkyC, GroundC);
        }
        // only the player: their fighter, face and first gun
        public void Solo()
        {
            var p = new Person { key = "me", me = true, name = Mp.MyName, fighter = Loadout.Fighter, face = Loadout.WearFace ? FacePic.Mine : null, gun = Loadout.Gun(0), skin = Skins.Of(Loadout.Gun(0)) }; People(new List<Person> { p });
        }
        public void Emote(string key, string move) { foreach (var s in spots) if (s.f && (s.p.key == key || (key == "me" && s.p.me)) && s.t >= 1) { s.f.Emote(move); s.f.Mood = .8f; moodT = 4; } }
        float moodT;
        // after a match: the winners dance, the others clap
        public void Party(Func<Person, bool> won) { foreach (var s in spots) if (s.f) { bool f = FighterData.Female(s.f.Id); if (won(s.p)) { s.f.Dance(f ? "fDance" : "dance" + UnityEngine.Random.Range(1, 4)); s.f.Mood = 1; } else { s.f.Emote(f ? "fCheer" : "clap"); s.f.Mood = .2f; } } moodT = 9; party = true; } bool party;
        static readonly string[] Emotes = { "wave", "cheer4", "clap", "dance1", "dance2", "arms", "cheer3", "wave2", "dance3", "stretch" }, EmotesF = { "fWave", "fCheer", "fDance" };
        int emoteAt; public string NextEmote(string fighter) { var a = FighterData.Female(fighter) ? EmotesF : Emotes; return a[emoteAt++ % a.Length]; }

        /* ---------- views ---------- */
        // the opening scene moves the camera itself, and may show one person alone in the middle
        public bool Free; public string Only; Vector3 fp, fl; float fb, fd; public void Aim(Vector3 p, Vector3 l, float soft, float dark) { fp = p; fl = l; fb = soft; fd = dark; }
        public Fighter Of(string key) { foreach (var s in spots) if (s.p.key == key) return s.f; return null; }
        public void Look(StageView v, bool snap = false) { View = v; if (snap) Place(true); }
        void Want(out Vector3 p, out Vector3 l, out float bl, out float dk, out float sx)
        {
            p = HomeCam; l = HomeLook; bl = 0; dk = 0; sx = 0; if (Free) { p = fp; l = fl; bl = fb; dk = fd; return; } switch (View)
            {
                case StageView.Hero: p = new Vector3(.62f, 1.30f, -2.9f); l = new Vector3(.62f, 1.08f, 0); bl = .5f; dk = .18f; break;
                case StageView.Face: p = new Vector3(.40f, 1.66f, -1.36f); l = new Vector3(.40f, 1.60f, 0); bl = .9f; dk = .3f; break;
                case StageView.Guns: p = new Vector3(0, 1.25f, -3.6f); l = new Vector3(0, 1.1f, 0); bl = 1; dk = .5f; break;
                case StageView.Squad: p = new Vector3(0, 1.30f, -4.75f); l = new Vector3(0, .92f, 0); break;
                case StageView.SquadLeft: p = new Vector3(1.75f, 1.30f, -6.1f); l = new Vector3(1.75f, .80f, 0); break;
                case StageView.SquadRight: p = new Vector3(-1.72f, 1.30f, -5.9f); l = new Vector3(-1.72f, .84f, 0); break;
                case StageView.Win: p = new Vector3(-1.16f, 1.22f, -3.75f); l = new Vector3(-1.16f, .98f, 0); bl = .34f; dk = .1f; break;
                case StageView.Plain: bl = 1; dk = .55f; break;
            }
        }
        void Place(bool snap)
        {
            Want(out var p, out var l, out float bl, out float dk, out float _); float dt = snap ? 1 : Time.unscaledDeltaTime; if (snap || Free || !Application.isPlaying) { cp = p; cl = l; blur = bl; dim = dk; } else { slow = Mathf.Max(0, slow - dt); float st = slow > 0 ? .78f : .32f; cp = Vector3.SmoothDamp(cp, p, ref cpV, st, 99, dt); cl = Vector3.SmoothDamp(cl, l, ref clV, st, 99, dt); blur = Mathf.MoveTowards(blur, bl, dt * (slow > 0 ? .55f : 2.6f)); dim = Mathf.MoveTowards(dim, dk, dt * 1.8f); }
            var q = Quaternion.LookRotation(cl - cp); var eye = cp + q * new Vector3(par.x * .13f, par.y * .06f, 0); q = Quaternion.LookRotation(cl - eye); var iq = Quaternion.Inverse(q); rig.localRotation = iq; rig.localPosition = -(iq * eye); if (back) { back.SetFloat("_Blur", blur); back.SetFloat("_Dim", dim); back.SetFloat("_Flat", Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .75f, (eye - HomeCam).magnitude))); }
        }
        // the camera stands where this view wants it (no longer on its way)
        public bool Settled { get { Want(out var p, out _, out _, out _, out _); return (cp - p).sqrMagnitude < .06f; } }
        public void Show(bool on)
        {
            if (On == on && gameObject.activeSelf == on) return; On = on; gameObject.SetActive(on); if (g.sun) g.sun.enabled = !on; if (on) { QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.High; QualitySettings.shadowDistance = 9; QualitySettings.skinWeights = SkinWeights.FourBones; if (dust) dust.Play(); foreach (var s in spots) if (s.f) s.f.Refresh(); } else if (g.floor) g.floor.ShadowsAgain();
        }

        public void Tick(float dt)
        {
            if (!On) return; now += dt; Tilt(dt); Drag(dt); bool people = View != StageView.Guns && View != StageView.Plain; float live = 1;
            foreach (var s in spots)
            {
                if (!s.f) continue; bool here = Free ? Only == null || Only == s.p.key : people; if (s.f.gameObject.activeSelf != here) s.f.gameObject.SetActive(here); if (!here) continue;
                if (s.t < 1) { s.t = Mathf.Min(1, s.t + dt / 1.05f); float k = s.t; var a = s.from; var b = s.at; s.f.transform.localPosition = Vector3.Lerp(a, b, k * (2 - k) * .5f + k * .5f); var d = b - a; s.f.transform.localRotation = Quaternion.Slerp(Quaternion.LookRotation(new Vector3(d.x, 0, d.z)), Quaternion.Euler(0, s.yaw, 0), Mathf.Clamp01(k * 3 - 2)); if (s.t >= 1) { s.f.Emote(FighterData.Female(s.f.Id) ? "fWave" : "wave", false); s.f.Mood = .8f; moodT = 3; } }
                else { bool alone = Free && Only != null; s.f.transform.localPosition = alone ? Vector3.zero : s.at; s.f.transform.localRotation = Quaternion.Euler(0, alone ? 180 : s.yaw + (s.p.me ? turn : 0), 0); }
                s.f.Tick(dt * live); var up = rig.up; s.f.Floor(up, Vector3.Dot(up, rig.position), blur > .3f ? 0 : .34f, blur > .3f ? 0 : .5f);
                // the lights are fixed to the room, not to the phone
                s.f.Light(rig.rotation * KeyDir, KeyC, rig.rotation * SunDir, SunC, rig.rotation * FillDir, FillC, SkyC, GroundC);
            }
            if (moodT > 0) { moodT -= dt; if (moodT <= 0) foreach (var s in spots) if (s.f) s.f.Mood = .12f; }
            Place(false); if (back) { back.SetFloat("_Warm", .5f + .5f * Mathf.Sin(now * .5f)); back.SetFloat("_T", now); back.SetFloat("_Neon", Neon(dt)); } if (glare) { glare.rotation = cam.transform.rotation; glareM.SetColor("_TintColor", new Color(.5f, .24f, .10f, (.20f + .035f * Mathf.Sin(now * .9f)) * (1 - dim * 1.3f))); }
        }
        // an old neon sign: steady, and now and then a few quick drops
        float neonAt = 4, neon = 1; int drops;
        float Neon(float dt) { neonAt -= dt; if (neonAt <= 0) { if (drops > 0) { drops--; neon = drops % 2 == 1 ? UnityEngine.Random.Range(.25f, .6f) : 1.12f; neonAt = UnityEngine.Random.Range(.03f, .11f); } else { neon = 1; drops = UnityEngine.Random.Range(1, 4) * 2; neonAt = UnityEngine.Random.Range(3.5f, 9f); } } return neon * (1 + .03f * Mathf.Sin(now * 7.3f)); }
        // the way in: starts close to the player's face and draws back while the menu slides in
        float slow; public void Arrive() { Want(out _, out _, out _, out _, out _); cp = new Vector3(-.34f, 1.60f, -1.5f); cl = new Vector3(-.10f, 1.56f, 0); cpV = clV = Vector3.zero; blur = .85f; dim = .25f; slow = 3.4f; Place(false); }
        // the phone's own tilt, measured against how it is usually held
        void Tilt(float dt)
        {
            var a = Input.acceleration; var v = new Vector2(a.x, a.y); if (v.sqrMagnitude < .0001f) v = parBase; if (now < .3f) parBase = v; parBase = Vector2.Lerp(parBase, v, Mathf.Min(1, dt * .45f)); var k = Vector2.ClampMagnitude((v - parBase) * 3.2f, 1); k += new Vector2(Mathf.Sin(now * .27f) * .28f, Mathf.Sin(now * .36f) * .2f); par = Vector2.Lerp(par, k, Mathf.Min(1, dt * 3.5f));
        }
        void Drag(float dt)
        {
            bool held = false; for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i); if (t.phase == TouchPhase.Began && finger < 0 && !Weapon.OverUI(t.fingerId) && View != StageView.Guns) { finger = t.fingerId; last = t.position; dragged = 0; } if (t.fingerId != finger) continue;
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { finger = -1; if (dragged < Screen.width * .012f && t.phase == TouchPhase.Ended) Tapped(t.position); continue; } var d = t.position - last; last = t.position; dragged += d.magnitude; turnV = -d.x * 420f / Screen.width / Mathf.Max(.004f, dt); turn -= d.x * 420f / Screen.width; held = true;
            }
            if (!held) { turn += turnV * dt; turnV *= Mathf.Exp(-dt * 4); if (finger < 0 && Mathf.Abs(turnV) < 12) turn = Mathf.LerpAngle(turn, 0, Mathf.Min(1, dt * .7f)); }
        }
        void Tapped(Vector2 at) { float best = 1e9f; Spot hit = null; foreach (var s in spots) { if (!s.f || !s.f.gameObject.activeSelf) continue; var v = cam.WorldToScreenPoint(s.f.transform.position + rig.up * .95f); var top = cam.WorldToScreenPoint(s.f.transform.position + rig.up * 1.8f); float h = Mathf.Abs(top.y - v.y); float d = Mathf.Abs(at.x - v.x) / h + Mathf.Max(0, Mathf.Abs(at.y - v.y) / h - 1); if (d < .55f && d < best) { best = d; hit = s; } } if (hit != null) OnTap?.Invoke(hit.p.key); }
        public Vector2 ScreenOf(Vector3 at) => cam.WorldToViewportPoint(rig.TransformPoint(at));
        // where a person's head is on the screen (0..1), for name tags
        public bool TagAt(string key, out Vector2 v) { v = Vector2.zero; foreach (var s in spots) if (s.f && s.p.key == key && s.f.gameObject.activeSelf) { var q = cam.WorldToViewportPoint(s.f.HeadAt + rig.up * .20f); v = q; return q.z > 0 && s.t >= .9f; } return false; }
#if UNITY_EDITOR
        public void CheckShow(StageView v) { On = false; Show(true); View = v; par = Vector2.zero; foreach (var s in spots) { s.t = 1; if (s.f) { s.f.gameObject.SetActive(v != StageView.Guns && v != StageView.Plain); s.f.transform.localPosition = s.at; s.f.transform.localRotation = Quaternion.Euler(0, s.yaw, 0); } } Place(true); foreach (var s in spots) if (s.f && s.f.gameObject.activeSelf) { s.f.Tick(1); var up = rig.up; s.f.Floor(up, Vector3.Dot(up, rig.position), blur > .3f ? 0 : .34f, blur > .3f ? 0 : .5f); s.f.Light(rig.rotation * KeyDir, KeyC, rig.rotation * SunDir, SunC, rig.rotation * FillDir, FillC, SkyC, GroundC); } if (glare) { glare.rotation = cam.transform.rotation; glareM.SetColor("_TintColor", new Color(.5f, .24f, .10f, .2f * (1 - dim * 1.3f))); } if (dust && Application.isPlaying == false) { dust.Simulate(8, true, true); } }
#endif
    }

    // what the player wears and carries
    public static class Loadout
    {
        public static string Fighter { get { string s = PlayerPrefs.GetString("rw-fighter", "seven"); return Array.IndexOf(FighterData.Ids, s) >= 0 ? s : "seven"; } set { PlayerPrefs.SetString("rw-fighter", value); PlayerPrefs.Save(); } }
        public static bool WearFace { get => PlayerPrefs.GetInt("rw-face-on", 1) == 1; set => PlayerPrefs.SetInt("rw-face-on", value ? 1 : 0); }
        public static string Gun(int slot) => PlayerPrefs.GetString("rw-slot-" + slot, slot == 0 ? PlayerPrefs.GetString("rw-gun-id", "rifle") : "pistol");
        public static void SetGun(int slot, string id) { int o = 1 - slot; if (Gun(o) == id) PlayerPrefs.SetString("rw-slot-" + o, Gun(slot)); PlayerPrefs.SetString("rw-slot-" + slot, id); PlayerPrefs.Save(); }
        // a gun that no longer exists (deleted in Gun Studio) gives its place to a built-in one
        public static void Check(Weapon w) { if (!w.Has(Gun(0))) PlayerPrefs.SetString("rw-slot-0", Gun(1) == "rifle" ? "smg" : "rifle"); if (!w.Has(Gun(1))) PlayerPrefs.SetString("rw-slot-1", Gun(0) == "pistol" ? "shotgun" : "pistol"); }
    }

    // round pictures of people's heads, taken once by a small camera of their own
    public static class Portraits
    {
        const int Layer = 30; static readonly Dictionary<string, RenderTexture> done = new Dictionary<string, RenderTexture>(); static Camera cam;
        public static readonly Vector3 Far = new Vector3(0, -900, 0);
        public static Camera Eye { get { if (!cam) { var go = new GameObject("portrait camera"); if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(go); cam = go.AddComponent<Camera>(); cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.nearClipPlane = .05f; cam.farClipPlane = 6; cam.fieldOfView = 19; cam.allowHDR = false; cam.allowMSAA = true; } return cam; } }
        public static Texture Get(string fighter, FacePic face)
        {
            string k = fighter + "|" + (face != null ? face.Id : 0); if (done.TryGetValue(k, out var rt) && rt && rt.IsCreated()) return rt; var f = Fighter.Make(fighter, null, Layer, 1024); if (!f) return null; f.transform.position = Far; f.SetFace(face); Lit(f); f.Mood = .15f; f.Tick(1); rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "portrait " + k }; Shoot(f, rt, new Color(.16f, .13f, .20f)); if (Application.isPlaying) UnityEngine.Object.Destroy(f.gameObject); else UnityEngine.Object.DestroyImmediate(f.gameObject); done[k] = rt; return rt;
        }
        // their own light, and no shadows: switching shadows off for one small picture would make the whole game wait for the graphics chip
        public static void Lit(Fighter f) { f.Skin.receiveShadows = false; f.Skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; f.Light(new Vector3(-.5f, .55f, .75f).normalized, new Color(1.02f, .94f, .86f), new Vector3(.8f, .35f, -.6f).normalized, new Color(1.1f, .5f, .24f), new Vector3(.9f, .1f, .5f).normalized, new Color(.16f, .24f, .42f), new Color(.38f, .36f, .44f), new Color(.28f, .2f, .18f)); }
        public static readonly Vector3 From = new Vector3(-.16f, .02f, 1.16f); public static Vector3 HeadOf(Fighter f) => f.HeadAt - f.transform.up * .045f;
        public static void Shoot(Fighter f, RenderTexture rt, Color bg) { var c = Eye; var h = HeadOf(f); c.transform.position = h + f.transform.rotation * From; c.transform.rotation = Quaternion.LookRotation(h - c.transform.position); c.backgroundColor = bg; c.targetTexture = rt; c.aspect = 1; c.Render(); c.targetTexture = null; }
        public static void Clear() { foreach (var r in done.Values) if (r) r.Release(); done.Clear(); }
    }
}
