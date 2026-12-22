// What missions put into the player's room: rift gates to shoot, data cores to fetch, the circle to stand in, and the helpers
// that build machine shapes.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    /* ---------- things in the room ---------- */
    static class Prop
    {
        public static Material Paint(Game g, int skin, Color a, Color b) { var m = new Material(g.matGun); m.SetFloat("_Skin", skin); m.SetFloat("_Paint", 1); m.SetColor("_C1", a); m.SetColor("_C2", b); m.SetColor("_Color", a); m.SetFloat("_Gloss", .55f); m.SetFloat("_Metal", .6f); return m; }
        public static Transform Part(Transform p, PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Quaternion q = default)
        {
            var go = GameObject.CreatePrimitive(t); var c = go.GetComponent<Collider>(); if (c) { if (Application.isPlaying) UnityEngine.Object.Destroy(c); else UnityEngine.Object.DestroyImmediate(c); } go.transform.SetParent(p, false); go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = q.w == 0 && q.x == 0 && q.y == 0 && q.z == 0 ? Quaternion.identity : q;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go.transform;
        }
        public static Material Rift(Color c, Color hot) { var s = Shader.Find("RoomWars/Rift"); var m = new Material(s ? s : Shader.Find("Sprites/Default")); m.SetColor("_Color", c); m.SetColor("_Hot", hot); return m; }
    }

    // builds machine shapes out of boxes with cut edges, all in one mesh
    class Solid
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<int> t = new List<int>();
        void Poly(Matrix4x4 m, Vector3 mid, params Vector3[] p)
        {
            var no = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized; Vector3 c = Vector3.zero; foreach (var q in p) c += q / p.Length; bool flip = Vector3.Dot(no, c - mid) < 0; if (flip) no = -no; int o = v.Count; no = m.MultiplyVector(no).normalized;
            foreach (var q in p) { v.Add(m.MultiplyPoint3x4(q)); n.Add(no); } for (int i = 2; i < p.Length; i++) { t.Add(o); t.Add(flip ? o + i : o + i - 1); t.Add(flip ? o + i - 1 : o + i); }
        }
        public void Box(Matrix4x4 m, Vector3 c, Vector3 size, float cut)
        {
            var h = size * .5f; cut = Mathf.Min(cut, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .9f); var s = h - Vector3.one * cut;
            // the point of corner (x,y,z) that lies on the face of axis a
            Vector3 P(int a, int x, int y, int z) => c + new Vector3(x * (a == 0 ? h.x : s.x), y * (a == 1 ? h.y : s.y), z * (a == 2 ? h.z : s.z));
            for (int i = -1; i < 2; i += 2)
            {
                Poly(m, c, P(0, i, -1, -1), P(0, i, 1, -1), P(0, i, 1, 1), P(0, i, -1, 1)); Poly(m, c, P(1, -1, i, -1), P(1, 1, i, -1), P(1, 1, i, 1), P(1, -1, i, 1)); Poly(m, c, P(2, -1, -1, i), P(2, 1, -1, i), P(2, 1, 1, i), P(2, -1, 1, i));
                for (int k = -1; k < 2; k += 2)
                {
                    Poly(m, c, P(0, i, k, -1), P(0, i, k, 1), P(1, i, k, 1), P(1, i, k, -1)); Poly(m, c, P(0, i, -1, k), P(0, i, 1, k), P(2, i, 1, k), P(2, i, -1, k)); Poly(m, c, P(1, -1, i, k), P(1, 1, i, k), P(2, 1, i, k), P(2, -1, i, k));
                    Poly(m, c, P(0, i, k, 1), P(1, i, k, 1), P(2, i, k, 1)); Poly(m, c, P(0, i, k, -1), P(1, i, k, -1), P(2, i, k, -1));
                }
            }
        }
        public Transform Make(Transform p, Material m)
        {
            var me = new Mesh { name = "solid" }; me.SetVertices(v); me.SetNormals(n); me.SetTriangles(t, 0); me.RecalculateBounds(); var go = new GameObject("solid"); go.transform.SetParent(p, false); go.AddComponent<MeshFilter>().sharedMesh = me; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go.transform;
        }
    }

    // a rift gate: a standing ring on a machine base. Robots come out of it until it is shot to pieces
    public class Gate : Target
    {
        Game g; float hp, max, open, hurt, pulse; Material rift, light; Transform ring; public float wait; bool dead; float deadT; public bool Alive => !dead;
        static readonly int OpenId = Shader.PropertyToID("_Open"), HurtId = Shader.PropertyToID("_Hurt"), SpinId = Shader.PropertyToID("_Spin");
        public static Gate Make(Game g, Vector3 p, float hp)
        {
            var go = new GameObject("gate"); go.transform.position = p; var to = g.Cam.transform.position - p; to.y = 0; go.transform.rotation = Quaternion.LookRotation(to.sqrMagnitude > .01f ? to : Vector3.forward);
            var x = go.AddComponent<Gate>(); x.g = g; x.hp = x.max = hp; x.rift = Prop.Rift(new Color(1f, .33f, .16f), new Color(1f, .9f, .7f)); x.rift.SetFloat(OpenId, 0);
            var steel = Prop.Paint(g, 0, new Color(.2f, .21f, .25f), Color.black); var plate = Prop.Paint(g, 0, new Color(.42f, .43f, .48f), Color.black); x.light = new Material(g.matAdd) { mainTexture = Texture2D.whiteTexture }; x.light.SetColor("_TintColor", new Color(1f, .42f, .14f, .8f)); var t = go.transform;
            x.ring = Prop.Part(t, PrimitiveType.Quad, new Vector3(0, .92f, 0), Vector3.one * 1.75f, x.rift, Quaternion.Euler(0, 180, 0));
            // a ring of armoured segments with a plate and a hot slit on each, on a heavy foot
            var A = new Solid(); var B = new Solid(); var C = new Solid();
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36 * Mathf.Deg2Rad; var q = Quaternion.Euler(0, 0, -i * 36); var m = Matrix4x4.TRS(new Vector3(Mathf.Sin(a) * .82f, .92f + Mathf.Cos(a) * .82f, -.03f), q, Vector3.one); bool big = i % 5 == 0;
                A.Box(m, Vector3.zero, new Vector3(.43f, .15f, .17f), .03f); B.Box(m, new Vector3(0, .015f, .085f), new Vector3(big ? .3f : .22f, .085f, .045f), .016f); C.Box(m, new Vector3(0, .015f, .112f), new Vector3(big ? .2f : .12f, .018f, .01f), .003f);
                B.Box(m, new Vector3(-.17f, .085f, 0), new Vector3(.05f, .05f, .12f), .012f); B.Box(m, new Vector3(.17f, .085f, 0), new Vector3(.05f, .05f, .12f), .012f); C.Box(m, new Vector3(0, -.078f, 0), new Vector3(.3f, .008f, .05f), .002f);
            }
            var f = Matrix4x4.identity; A.Box(f, new Vector3(0, .05f, -.03f), new Vector3(1.1f, .1f, .5f), .035f); B.Box(f, new Vector3(0, .115f, -.03f), new Vector3(.72f, .05f, .32f), .018f); C.Box(f, new Vector3(0, .06f, .222f), new Vector3(.5f, .014f, .01f), .002f);
            for (int k = -1; k < 2; k += 2) { A.Box(Matrix4x4.TRS(new Vector3(k * .56f, .24f, -.03f), Quaternion.Euler(0, 0, k * 24), Vector3.one), Vector3.zero, new Vector3(.15f, .46f, .24f), .035f); B.Box(Matrix4x4.TRS(new Vector3(k * .56f, .24f, -.03f), Quaternion.Euler(0, 0, k * 24), Vector3.one), new Vector3(0, .02f, .12f), new Vector3(.08f, .3f, .04f), .014f); }
            A.Make(t, steel); B.Make(t, plate); C.Make(t, x.light);
            var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, .92f, 0); bc.size = new Vector3(1.75f, 1.75f, .2f); go.transform.localScale = Vector3.one * .01f; return x;
        }
        public void Pulse() { pulse = 1; }
#if UNITY_EDITOR
        public void CheckOpen() { transform.localScale = Vector3.one; rift.SetFloat(OpenId, .92f); }
#endif
        public override int Shot(float dmg, Vector3 at, Vector3 n, Ray ray, Game g)
        {
            if (dead) return 0; hp -= dmg; hurt = 1; g.Hud.DamageNumber(at, dmg, false); Fx.I.Sparks(at, n, 9, new Color(1, .55f, .25f), 3.4f, .04f); Fx.I.Flash(at, .05f, .3f, new Color(1, .5f, .2f), .09f); Sfx.I.PlayAt("metal" + UnityEngine.Random.Range(1, 4), at, .5f, .8f);
            if (hp > 0) return 1; dead = true; Report.Note("gate closed"); deadT = 0; Fx.I.Explosion(transform.position + Vector3.up * .9f, 1.3f, true); Fx.I.Wreck(transform.position + Vector3.up * .8f, 14, 3.4f, new Color(.2f, .21f, .25f)); Sfx.I.PlayAt("powerdown", at, 1, .8f); TT.Vibrate(80); TT.Step("gate gone"); g.StoryPoints(500, "GATE CLOSED"); GetComponent<Collider>().enabled = false; TT.Step("gate points"); return 3;
        }
        void Update()
        {
            float dt = Time.deltaTime; if (wait > 0) { wait -= dt; if (wait <= 0) Sfx.I.PlayAt("warp", transform.position, .9f, .7f); return; }
            if (dead) { deadT += dt * 2.4f; transform.localScale = new Vector3(1 - deadT, 1 + deadT * .4f, 1) * Mathf.Max(.01f, 1 - deadT); if (deadT >= 1) Destroy(gameObject); return; }
            open = Mathf.MoveTowards(open, 1, dt * 1.3f); float s = 1 - Mathf.Pow(1 - open, 3); transform.localScale = Vector3.one * Mathf.Max(.01f, s); hurt = Mathf.Max(0, hurt - dt * 5); pulse = Mathf.Max(0, pulse - dt * 1.6f);
            rift.SetFloat(OpenId, (.9f + .05f * Mathf.Sin(Time.time * 2.3f)) * s + pulse * .1f); rift.SetFloat(HurtId, hurt * .8f); rift.SetFloat(SpinId, 1 + (1 - hp / max) * 2.5f + pulse * 3);
            light.SetColor("_TintColor", Color.Lerp(new Color(1f, .42f, .14f, .8f), Color.white, hurt) * (.8f + .2f * Mathf.Sin(Time.time * 5) + pulse * .6f));
        }
        void OnDestroy() { if (rift) Destroy(rift); if (light) Destroy(light); foreach (var f in GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh && f.sharedMesh.name == "solid") Destroy(f.sharedMesh); }
    }

    // a data core: you have to walk to it
    public class Core : MonoBehaviour
    {
        Game g; float t; bool got; Transform gem, beam, halo; Material glow, beamM, haloM;
        public static Core Make(Game g, Vector3 p)
        {
            var go = new GameObject("core"); go.transform.position = p; var x = go.AddComponent<Core>(); x.g = g; var c = new Color(.25f, .8f, 1f); x.glow = Prop.Paint(g, 6, new Color(.2f, .75f, 1f), new Color(.03f, .05f, .08f)); x.glow.SetColor("_C3", new Color(.8f, 1f, 1f));
            x.gem = new GameObject("gem").transform; x.gem.SetParent(go.transform, false); x.gem.localPosition = Vector3.up * .95f; Prop.Part(x.gem, PrimitiveType.Cube, Vector3.zero, Vector3.one * .13f, x.glow, Quaternion.Euler(45, 0, 35.3f)); Prop.Part(x.gem, PrimitiveType.Cube, Vector3.zero, Vector3.one * .1f, x.glow, Quaternion.Euler(0, 45, 45));
            x.beamM = new Material(g.matAdd) { mainTexture = TT.Beam }; x.beam = Prop.Part(go.transform, PrimitiveType.Quad, new Vector3(0, 1.1f, 0), new Vector3(.34f, 2.2f, 1), x.beamM); x.beamM.SetColor("_TintColor", c * .4f);
            x.haloM = Prop.Rift(c, Color.white); x.halo = Prop.Part(go.transform, PrimitiveType.Quad, new Vector3(0, .015f, 0), Vector3.one * .85f, x.haloM, Quaternion.Euler(90, 0, 0)); if (Sfx.I) Sfx.I.PlayAt("warp", p, .6f, 1.5f); return x;
        }
        void Update()
        {
            t += Time.deltaTime; var cam = g.Cam.transform.position; float s = Mathf.Clamp01(t * 2); transform.localScale = Vector3.one * s; gem.localPosition = Vector3.up * (.95f + .05f * Mathf.Sin(t * 2.2f)); gem.localRotation = Quaternion.Euler(0, t * 80, 0);
            var to = cam - transform.position; to.y = 0; if (to.sqrMagnitude > .001f) beam.rotation = Quaternion.LookRotation(-to); if (got || t < .6f || to.magnitude > .62f) return;
            got = true; var p = gem.position; Fx.I.Flash(p, .1f, .9f, new Color(.3f, .85f, 1f), .3f); Fx.I.Sparks(p, Vector3.up, 26, new Color(.4f, .9f, 1f), 3, .04f); Sfx.I.Play("pickup", 1); TT.Vibrate(45); g.StoryPoints(250, "CORE COLLECTED"); Story.GotCore(this); Destroy(gameObject);
        }
        public Vector3 Top => gem.position;
        void OnDestroy() { if (glow) Destroy(glow); if (beamM) Destroy(beamM); if (haloM) Destroy(haloM); }
    }

    // the uplink circle: runs only while you stand in it
    public class Circle : MonoBehaviour
    {
        public float k; Material ringM, fillM; Transform ring, fill, wall; Material wallM; float t, on; const float R = .85f;
        public static Circle Make(Game g, Vector3 p)
        {
            var go = new GameObject("uplink"); go.transform.position = p + Vector3.up * .012f; var x = go.AddComponent<Circle>(); x.ringM = Prop.Rift(new Color(.25f, 1f, .6f), Color.white); x.ring = Prop.Part(go.transform, PrimitiveType.Quad, Vector3.zero, Vector3.one * R * 2.4f, x.ringM, Quaternion.Euler(90, 0, 0));
            x.fillM = new Material(g.matAdd) { mainTexture = TT.Glow }; x.fill = Prop.Part(go.transform, PrimitiveType.Quad, Vector3.up * .004f, Vector3.one * .1f, x.fillM, Quaternion.Euler(90, 0, 0)); x.wallM = new Material(g.matAdd) { mainTexture = TT.Beam };
            x.wall = new GameObject("wall").transform; x.wall.SetParent(go.transform, false); for (int i = 0; i < 16; i++) { float a = i * 22.5f; Prop.Part(x.wall, PrimitiveType.Quad, Quaternion.Euler(0, a, 0) * Vector3.forward * R + Vector3.up * .35f, new Vector3(.36f, .7f, 1), x.wallM, Quaternion.Euler(0, a, 0)); } return x;
        }
#if UNITY_EDITOR
        public void CheckLook() { var c = new Color(.25f, 1f, .6f); wallM.SetColor("_TintColor", c * .28f); fillM.SetColor("_TintColor", c * .35f); fill.localScale = Vector3.one * R * 1.8f; }
#endif
        public bool Inside(Vector3 eye) { eye.y = transform.position.y; return (eye - transform.position).magnitude < R + .12f; }
        public void Show(bool inside) { on = Mathf.MoveTowards(on, inside ? 1 : 0, Time.deltaTime * 4); }
        void Update()
        {
            t += Time.deltaTime; wall.localRotation = Quaternion.Euler(0, t * 14, 0); var c = Color.Lerp(new Color(1f, .45f, .2f), new Color(.25f, 1f, .6f), on); ringM.SetColor("_Color", c); wallM.SetColor("_TintColor", c * (.16f + .1f * on + .05f * Mathf.Sin(t * 5))); fillM.SetColor("_TintColor", c * .35f); fill.localScale = Vector3.one * R * 2.6f * Mathf.Sqrt(Mathf.Clamp01(k));
        }
        void OnDestroy() { foreach (var m in new[] { ringM, fillM, wallM }) if (m) Destroy(m); }
    }
}
