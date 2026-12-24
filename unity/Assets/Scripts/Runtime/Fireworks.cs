// Deepavali: rockets that climb, open like flowers and fall in glowing threads. Far away behind a place, with the sound a
// moment after the light. Used behind the garage on the home screen and in the morning film.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Fireworks : MonoBehaviour
    {
        // how far out of focus the place is: the sparks turn into soft discs
        public float Blur; public Vector2[] Gaps; int gap;          // the open pieces of sky between the palms: most rockets burst there
        public static readonly Vector2[] Garage = { new Vector2(5.1f, 6.9f), new Vector2(-6.3f, 6.7f), new Vector2(3.6f, 5.4f), new Vector2(6.6f, 7.6f) };
        Material sparkM; ParticleSystemRenderer sparks; bool masked;
        // the picture this sky belongs to: the fireworks show only through its sky (its camera: eye, look, a lens of 37 degrees)
        public void Behind(string set, Vector3 at, Vector3 look)
        {
            var sh = Shader.Find("RoomWars/Sky"); var mask = Resources.Load<Texture2D>("Stage/" + set + "_m"); if (!sh || !mask) return; mask.wrapMode = TextureWrapMode.Clamp; masked = true; float tan = Mathf.Tan(18.5f * Mathf.Deg2Rad); var f = (look - at).normalized; var r = Vector3.Cross(Vector3.up, f).normalized; var u = Vector3.Cross(f, r);
            foreach (var m in new[] { sparkM, flashM }) { m.shader = sh; m.renderQueue = -1; m.SetTexture("_Mask", mask); m.SetVector("_Eye", at); m.SetVector("_R", r / (tan * 1600f / 667)); m.SetVector("_U", u / tan); m.SetVector("_F", f); }
        }
        public bool On, Whistle = true; public float Every = 1, Volume = 1, Fat = 1; public Transform Eye { set => eye = value; } ParticleSystem ps; Vector3 mid, size; float scale, next = .4f; bool loud; class Rocket { public Vector3 p, v; public float fuse; public Color c, c2; public int kind; } readonly List<Rocket> up = new List<Rocket>(); class Boom { public float t, v; public string s; } readonly List<Boom> later = new List<Boom>(); float emit; Transform flash, eye; Material flashM; float flashK; Color flashC;
        static readonly Color[] Paint = { new Color(1f, .74f, .30f), new Color(1f, .34f, .20f), new Color(.45f, 1f, .52f), new Color(.45f, .75f, 1f), new Color(1f, .42f, .78f), new Color(1f, .93f, .78f), new Color(.72f, .5f, 1f) };
        // the light every rocket throws on the world below it
        public Color Glow { get; private set; } = Color.black;
        public static Color Any => Paint[Random.Range(0, Paint.Length)];
        public void Init(Game g, int layer, Vector3 center, Vector3 box, float k, bool sound)
        {
            eye = g.viewCam ? g.viewCam.transform : null; mid = center; size = box; scale = k; loud = sound; gameObject.layer = layer; ps = gameObject.AddComponent<ParticleSystem>(); ps.Stop(); var m = ps.main; m.loop = true; m.startSpeed = 0; m.maxParticles = 1500; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.gravityModifier = .16f * k; m.playOnAwake = false; var e = ps.emission; e.enabled = false; var sh = ps.shape; sh.enabled = false; var l = ps.limitVelocityOverLifetime; l.enabled = true; l.dampen = .075f; l.limit = .4f * k; var c = ps.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, .5f), new GradientColorKey(new Color(1, .7f, .4f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.95f, .45f), new GradientAlphaKey(.45f, .75f), new GradientAlphaKey(0, 1) }); c.color = gr; var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .45f));
            var r = GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sparkM = new Material(g.matAdd) { mainTexture = TT.Glow }; sparks = r; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .075f; r.lengthScale = 1; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.maxParticleSize = .3f; ps.Play();
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); var col = q.GetComponent<Collider>(); if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); q.layer = layer; q.transform.SetParent(transform, false); flashM = new Material(g.matAdd) { mainTexture = TT.Glow }; var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = flashM; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; flash = q.transform; flash.localScale = Vector3.one * 16 * k; flash.gameObject.SetActive(false);
        }
        void Say(string s, float v, float after) { if (loud) later.Add(new Boom { s = s, v = v * Volume, t = after }); }
        public void Tick(float dt)
        {
            if (!ps) return;
            // sharp threads, or soft discs when the lens looks at a face
            if (masked) { var w = transform.parent.worldToLocalMatrix; sparkM.SetMatrix("_ToRig", w); flashM.SetMatrix("_ToRig", w); float bl = Mathf.Clamp01(Blur * 1.5f); var how = bl > .15f ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch; if (sparks.renderMode != how) sparks.renderMode = how; sparks.minParticleSize = .019f * bl; sparkM.SetColor("_TintColor", new Color(.5f, .5f, .5f, Mathf.Lerp(.62f, .15f, bl))); }
            if (On) { next -= dt; if (next <= 0) { next = Random.Range(.35f, 1.5f) * Every; var to = mid + new Vector3(Random.Range(-.5f, .5f) * size.x, Random.Range(-.5f, .5f) * size.y, Random.Range(-.5f, .5f) * size.z); if (Gaps != null && Random.value < .72f) { var w = Gaps[gap++ % Gaps.Length]; to.x = w.x + Random.Range(-1.5f, 1.5f); to.y = w.y + Random.Range(-.8f, .8f); } float f = Random.Range(.85f, 1.25f); var a = new Vector3(to.x + Random.Range(-2f, 2f), 0, to.z); int c = Random.Range(0, Paint.Length); up.Add(new Rocket { p = a, v = (to - a) / f, fuse = f, c = Paint[c], c2 = Paint[(c + Random.Range(0, 4)) % Paint.Length], kind = Random.Range(0, 4) }); if (Whistle) Say("rocket", Random.Range(.10f, .22f), .1f); } }
            for (int i = up.Count - 1; i >= 0; i--)
            {
                var r = up[i]; r.fuse -= dt; float k = Mathf.Clamp01(r.fuse); r.p += r.v * dt * (.55f + .9f * k); emit += dt * 70; while (emit > 1) { emit--; ps.Emit(new ParticleSystem.EmitParams { position = r.p + Random.insideUnitSphere * .06f, velocity = -r.v * .06f + Random.insideUnitSphere * .5f, startColor = new Color(1, .72f, .38f, .8f), startSize = .13f * scale * Fat * Random.Range(.6f, 1.2f), startLifetime = Random.Range(.25f, .6f) }, 1); }
                if (r.fuse > 0) continue; up.RemoveAt(i); Burst(r);
            }
            Glow *= Mathf.Exp(-dt * 1.9f); if (flashK > 0) { flashK = Mathf.Max(0, flashK - dt * 2.8f); flashM.SetColor("_TintColor", new Color(flashC.r, flashC.g, flashC.b, .16f * flashK * flashK)); if (flashK <= 0) flash.gameObject.SetActive(false); } for (int i = later.Count - 1; i >= 0; i--) { later[i].t -= dt; if (later[i].t <= 0) { if (Sfx.I) Sfx.I.Play(later[i].s, later[i].v, Random.Range(.85f, 1.12f)); later.RemoveAt(i); } }
        }
        public static int Bursts;
        void Burst(Rocket r)
        {
            Bursts++; int n = r.kind == 3 ? 46 : 78; float sp = Random.Range(8.5f, 12.5f) * scale, life = r.kind == 1 ? 2.3f : 1.6f; for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere; float s = r.kind == 2 ? (i % 2 == 0 ? 1 : .55f) : Random.Range(.88f, 1.05f); if (r.kind == 3) d = Quaternion.Euler(20, 0, 25) * new Vector3(Mathf.Cos(i * 6.283f / n), .05f, Mathf.Sin(i * 6.283f / n)); var c = r.kind == 2 && i % 2 == 1 ? r.c2 : r.c; ps.Emit(new ParticleSystem.EmitParams { position = r.p, velocity = d * sp * s, startColor = Color.Lerp(c, Color.white, .15f), startSize = .24f * scale * Fat * Random.Range(.75f, 1.2f), startLifetime = life * Random.Range(.75f, 1.15f) }, 1);
            }
            flash.localPosition = r.p; flash.gameObject.SetActive(true); flashK = 1; flashC = r.c; Glow = Color.Lerp(Glow, r.c * Random.Range(.85f, 1.25f), .85f); Say("firework" + Random.Range(1, 4), Random.Range(.22f, .5f), Random.Range(.12f, .3f));
        }
        void LateUpdate() { if (flash && flash.gameObject.activeSelf) flash.rotation = eye ? eye.rotation : Quaternion.identity; }
#if UNITY_EDITOR
        public void Check() { On = true; for (int i = 0; i < 130; i++) { Tick(.03f); ps.Simulate(.03f, true, false); } ps.Pause(); }
#endif
    }
}
