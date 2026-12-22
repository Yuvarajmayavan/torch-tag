// Effects: sparks, smoke, chips, glows, tracers, explosions, and bullet marks. A mark looks like what was hit (wall, floor,
// wood, metal, glass, cloth, something far away, a person) and stays where it belongs: on ARCore's surface as it is
// corrected, on a robot's bone, or on a thing or person that moves.
// Everything is pooled and made at start, so shooting allocates nothing.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public enum MarkKind { Plaster, Stone, Wood, Metal, Glass, Cloth, Far, Person }

    public class Fx : MonoBehaviour
    {
        public static Fx I;
        public Material matAdd, matAlpha, matParticle;
        Mesh quad;
        ParticleSystem sparks, smoke, debris, chips, boom;
        Camera cam;

        class Glow { public Transform t; public MeshRenderer r; public float life, age, s0, s1; public Color c; }
        class TracerLine { public LineRenderer l; public float age, life; }
        class Mark
        {
            public Transform t; public MeshRenderer r, hot; public MeshFilter f; public float age, life, size, heat; public MarkKind kind; public int id;
            public Transform on; public Vector3 lp; public Quaternion lq;        // a surface it follows (not a parent: ARCore may delete the surface)
            public Track track; public Vector3 off; public bool follow, loose;   // a person or thing it stays on; loose = on something only the depth picture knows
        }
        readonly Mesh[] cell = new Mesh[8]; Material markMat, markAdd; int nextMark, probe; bool whirl;
        // arrival portal: a spinning ring of light on the floor (or in the air for drones) and a column of light
        class PortalFx { public Transform root, ring, ring2, beam; public MeshRenderer rr, rr2, br; public float age, life, r; public bool flat; public Color c; }
        readonly List<PortalFx> portals = new List<PortalFx>();
        int pi;
        readonly List<Glow> glows = new List<Glow>();
        readonly List<TracerLine> tracers = new List<TracerLine>();
        readonly List<Mark> marks = new List<Mark>();
        int gi, ti, mi;
        MaterialPropertyBlock mpb;
        static readonly int ColorId = Shader.PropertyToID("_Color"), TintId = Shader.PropertyToID("_TintColor");
        public const float MarkLife = 6f;

        public void Init(Camera c)
        {
            I = this; cam = c; mpb = new MaterialPropertyBlock();
            quad = new Mesh { name = "fxquad" };
            quad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateNormals(); quad.RecalculateBounds();

            var glowMat = new Material(matAdd) { mainTexture = TT.Glow };
            for (int i = 0; i < 24; i++)
            {
                var g = MakeQuad("glow", glowMat); g.gameObject.SetActive(false);
                glows.Add(new Glow { t = g.transform, r = g });
            }
            var trMat = new Material(matAdd) { mainTexture = TT.Glow };
            for (int i = 0; i < 12; i++)
            {
                var go = new GameObject("tracer"); go.transform.SetParent(transform);
                var l = go.AddComponent<LineRenderer>(); l.sharedMaterial = trMat; l.positionCount = 2; l.useWorldSpace = true;
                l.numCapVertices = 2; l.alignment = LineAlignment.View; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false;
                l.enabled = false; tracers.Add(new TracerLine { l = l });
            }
            for (int i = 0; i < 8; i++)
            {
                float u = (i % 4) / 4f, v = i < 4 ? .5f : 0; const float e = .004f; var q = new Mesh { name = "mark" + i };
                q.vertices = quad.vertices; q.uv = new[] { new Vector2(u + e, v + e), new Vector2(u + .25f - e, v + e), new Vector2(u + .25f - e, v + .5f - e), new Vector2(u + e, v + .5f - e) }; q.triangles = quad.triangles; q.RecalculateBounds(); cell[i] = q;
            }
            var sheet = Resources.Load<Texture2D>("rw_marks"); var ms = Shader.Find("RoomWars/Mark");
            markMat = ms ? new Material(ms) { mainTexture = sheet } : new Material(matAlpha) { mainTexture = sheet };
            markAdd = ms ? new Material(ms) { mainTexture = sheet } : new Material(matAdd) { mainTexture = sheet };
            if (ms) { markAdd.SetFloat("_Dst", 1); markAdd.SetFloat("_Light", 0); markAdd.SetFloat("_Near", .12f); }
            var hotMat = ms ? new Material(ms) { mainTexture = TT.Glow } : new Material(matAdd) { mainTexture = TT.Glow }; if (ms) { hotMat.SetFloat("_Dst", 1); hotMat.SetFloat("_Light", 0); hotMat.SetFloat("_Near", .062f); }
            for (int i = 0; i < 70; i++)
            {
                var r = MakeQuad("mark", markMat);
                var h = MakeQuad("hot", hotMat); h.transform.SetParent(r.transform, false); h.transform.localPosition = new Vector3(0, 0, -.002f); h.transform.localScale = Vector3.one * .62f;
                r.gameObject.SetActive(false);
                marks.Add(new Mark { t = r.transform, r = r, hot = h, f = r.GetComponent<MeshFilter>() });
            }

            var ringMat = new Material(matAdd) { mainTexture = TT.Ring };
            var rs = Shader.Find("RoomWars/Rift"); var discMat = rs ? new Material(rs) : new Material(matAdd) { mainTexture = TT.Glow }; whirl = rs;
            var beamMat = new Material(matAdd) { mainTexture = TT.Beam };
            for (int i = 0; i < 6; i++)
            {
                var root = new GameObject("portal").transform; root.SetParent(transform, false);
                var r1 = MakeQuad("ring", ringMat); r1.transform.SetParent(root, false);
                var r2 = MakeQuad("disc", discMat); r2.transform.SetParent(root, false); r2.transform.localPosition = new Vector3(0, 0, .001f);
                var b = MakeQuad("beam", beamMat); b.transform.SetParent(transform, false);
                root.gameObject.SetActive(false); b.gameObject.SetActive(false);
                portals.Add(new PortalFx { root = root, ring = r1.transform, ring2 = r2.transform, beam = b.transform, rr = r1, rr2 = r2, br = b });
            }

            sparks = MakePS("sparks", TT.Glow, 400, .35f, true);
            smoke = MakePS("smoke", Resources.Load<Texture2D>("rw_smoke") ?? TT.Glow, 160, 1.4f, false); Sheet(smoke, 2, 2, false);
            debris = MakePS("debris", TT.Glow, 120, .9f, true);
            // chips of whatever was hit: small solid bits that fall
            chips = MakePS("chips", TT.White, 240, .8f, false);
            { var m = chips.main; m.gravityModifier = 1.5f; var z = chips.sizeOverLifetime; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .7f)); var ro = chips.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-9, 9); }
            boom = MakePS("boom", Resources.Load<Texture2D>("rw_boom") ?? TT.Glow, 40, 1.1f, false); Sheet(boom, 8, 8, true);
            { var bc = boom.colorOverLifetime; bc.enabled = false; var z = boom.sizeOverLifetime; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .85f, 1, 1.25f)); var m = boom.main; m.gravityModifier = -.06f; }
        }
        static void Sheet(ParticleSystem ps, int x, int y, bool play)
        {
            var a = ps.textureSheetAnimation; a.enabled = true; a.mode = ParticleSystemAnimationMode.Grid; a.numTilesX = x; a.numTilesY = y; a.animation = ParticleSystemAnimationType.WholeSheet;
            a.frameOverTime = play ? new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .999f)) : new ParticleSystem.MinMaxCurve(0); a.startFrame = play ? new ParticleSystem.MinMaxCurve(0) : new ParticleSystem.MinMaxCurve(0, .999f);
        }

        MeshRenderer MakeQuad(string n, Material m)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }

        ParticleSystem MakePS(string n, Texture2D tex, int max, float life, bool gravity)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.maxParticles = max; main.startLifetime = life;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = gravity ? 1.2f : -.05f; main.startSpeed = 0;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, gravity ? AnimationCurve.Linear(0, 1, 1, .2f) : AnimationCurve.Linear(0, .6f, 1, 1.6f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(gravity ? matAdd : matParticle) { mainTexture = tex };
            r.renderMode = gravity ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (gravity) { r.velocityScale = .04f; r.lengthScale = 1.2f; }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        public void Sparks(Vector3 p, Vector3 n, int count, Color c, float speed = 4, float size = .05f)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p;
                ep.velocity = (n * .8f + Random.insideUnitSphere).normalized * speed * Random.Range(.4f, 1.2f);
                ep.startColor = Color.Lerp(c, Color.white, Random.value * .4f);
                ep.startSize = size * Random.Range(.6f, 1.4f);
                ep.startLifetime = Random.Range(.18f, .45f);
                sparks.Emit(ep, 1);
            }
        }
        public void Smoke(Vector3 p, int count, float size, Color c)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p + Random.insideUnitSphere * size * .3f;
                ep.velocity = Random.insideUnitSphere * .5f + Vector3.up * .5f;
                ep.startColor = c; ep.startSize = size * Random.Range(.7f, 1.3f); ep.startLifetime = Random.Range(.9f, 1.6f);
                ep.rotation = Random.Range(0, 360);
                smoke.Emit(ep, 1);
            }
        }
        public void Chips(Vector3 p, Vector3 n, int count, Color a, Color b, float speed, float size)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p + n * .01f; ep.velocity = (n * 1.1f + Random.insideUnitSphere * .9f + Vector3.up * .35f) * speed * Random.Range(.35f, 1.1f);
                var c = Color.Lerp(a, b, Random.value) * Mathf.Clamp(light, .45f, 1.1f); c.a = 1; ep.startColor = c; ep.startSize = size * Random.Range(.35f, 1.3f); ep.startLifetime = Random.Range(.35f, .8f); ep.rotation = Random.Range(0, 360); chips.Emit(ep, 1);
            }
        }
        float light = 1;
        public void RoomLight(float k) { light = k; Shader.SetGlobalFloat("_RWLight", Mathf.Clamp(k, .4f, 1.15f)); }
        void Fireball(Vector3 p, float size, float life)
        {
            var ep = new ParticleSystem.EmitParams { position = p, velocity = Vector3.up * .25f, startColor = Color.white, startSize = size, startLifetime = life, rotation = Random.Range(0, 360) }; boom.Emit(ep, 1);
        }
        public void Debris(Vector3 p, int count, float speed)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p; ep.velocity = (Random.insideUnitSphere + Vector3.up * .7f) * speed;
                ep.startColor = new Color(1, .55f, .2f); ep.startSize = Random.Range(.04f, .1f); ep.startLifetime = Random.Range(.5f, 1.1f);
                debris.Emit(ep, 1);
            }
        }

        public void Flash(Vector3 p, float s0, float s1, Color c, float life)
        {
            var g = glows[gi = (gi + 1) % glows.Count];
            g.t.position = p; g.s0 = s0; g.s1 = s1; g.c = c; g.life = life; g.age = 0;
            g.t.gameObject.SetActive(true);
        }

        public void Tracer(Vector3 a, Vector3 b, Color c, float width = .018f, float life = .07f)
        {
            var t = tracers[ti = (ti + 1) % tracers.Count];
            t.l.SetPosition(0, a); t.l.SetPosition(1, b); t.l.startColor = c; t.l.endColor = c * .6f;
            t.l.startWidth = width * .5f; t.l.endWidth = width; t.age = 0; t.life = life; t.l.enabled = true;
        }

        // a robot arrives: ring of light opens on the floor (flat) or facing you in the air, with a beam of light
        public void Portal(Vector3 p, float r, bool flat, Color c)
        {
            if (portals.Count == 0) return;
            var o = portals[pi = (pi + 1) % portals.Count];
            o.age = 0; o.life = 1.25f; o.r = r; o.flat = flat; o.c = c;
            o.root.position = p + (flat ? Vector3.up * .01f : Vector3.zero);
            o.root.gameObject.SetActive(true);
            o.beam.gameObject.SetActive(flat);
            o.beam.position = p + Vector3.up * r * 1.6f;
        }

        // a mark; returns its number so a shot that turns out to have hit a person can take it back
        public int AddMark(Vector3 p, Vector3 n, Transform bone, float size, MarkKind kind, Transform on = null, Track track = null, bool loose = false, float life = MarkLife)
        {
            mi = (mi + 1) % marks.Count; var m = marks[mi];
            m.t.SetParent(bone ? bone : transform, true); m.kind = kind; m.id = ++nextMark; m.f.sharedMesh = cell[(int)kind]; m.r.sharedMaterial = kind == MarkKind.Person ? markAdd : markMat;
            m.t.position = p + n * .004f; bool grain = kind == MarkKind.Wood;
            m.t.rotation = Quaternion.LookRotation(-n, Mathf.Abs(n.y) > .9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, grain ? Random.Range(-14f, 14f) : Random.Range(0, 360f));
            var ls = bone ? bone.lossyScale : Vector3.one; float sc = size * Random.Range(.88f, 1.14f);
            m.t.localScale = new Vector3(sc / Mathf.Max(.0001f, ls.x), sc / Mathf.Max(.0001f, ls.y), sc / Mathf.Max(.0001f, ls.z));
            m.age = 0; m.life = life; m.size = sc; m.heat = kind == MarkKind.Glass || kind == MarkKind.Person || kind == MarkKind.Cloth ? 0 : bone ? 1.3f : .32f;
            m.on = on; if (on) { m.lp = on.InverseTransformPoint(m.t.position); m.lq = Quaternion.Inverse(on.rotation) * m.t.rotation; }
            m.track = track; m.follow = track != null && (track.Person || track.Moving); m.off = track != null && People.I ? m.t.position - track.At(People.I.Clock.T) : Vector3.zero; m.loose = loose;
            m.hot.enabled = m.heat > 0; m.t.gameObject.SetActive(true); Paint(m);
            return m.id;
        }
#if UNITY_EDITOR
        public void CheckCool() { foreach (var m in marks) if (m.t.gameObject.activeSelf) { m.age = m.kind == MarkKind.Person ? .1f : 3; Paint(m); } }
#endif
        public void TakeBack(int id) { foreach (var m in marks) if (m.id == id && m.t.gameObject.activeSelf) { m.t.gameObject.SetActive(false); m.track = null; m.on = null; } }

        // everything that happens when a bullet meets something in the real room
        public int Impact(MarkKind k, Vector3 p, Vector3 n, float dist, float power, Transform on = null, Track track = null, bool loose = false, bool sound = true)
        {
            // far marks grow with distance, so a hit across the hall can still be seen; near ones are the size of a real hole
            float size = (k == MarkKind.Far ? .05f * dist : .085f + .036f * dist) * power * (k == MarkKind.Glass ? 1.7f : 1); int id = AddMark(p, n, null, Mathf.Clamp(size, .08f, .95f), k, on, track, loose);
            float far = Mathf.Clamp(dist / 3, .7f, 3); Color dust = new Color(.78f, .76f, .72f, .5f);
            switch (k)
            {
                case MarkKind.Plaster: Chips(p, n, 9, new Color(.9f, .89f, .85f), new Color(.6f, .58f, .55f), 1.7f, .016f * far); Smoke2(p + n * .03f, n, 3, .16f * far, dust); Sparks(p, n, 3, new Color(1, .8f, .55f), 2.2f, .02f * far); break;
                case MarkKind.Stone: Chips(p, n, 8, new Color(.4f, .39f, .37f), new Color(.2f, .2f, .2f), 1.9f, .015f * far); Smoke2(p + n * .03f, n, 2, .17f * far, new Color(.45f, .43f, .4f, .5f)); Sparks(p, n, 6, new Color(1, .75f, .45f), 2.8f, .024f * far); break;
                case MarkKind.Wood: Chips(p, n, 11, new Color(.85f, .66f, .42f), new Color(.45f, .28f, .15f), 1.8f, .017f * far); Smoke2(p + n * .02f, n, 1, .13f * far, new Color(.6f, .48f, .34f, .4f)); break;
                case MarkKind.Metal: Sparks(p, n, 16, new Color(1, .82f, .5f), 4.6f, .026f * far); Flash(p + n * .02f, .03f, .24f * far, new Color(1, .8f, .5f), .07f); break;
                case MarkKind.Glass: Chips(p, n, 14, new Color(.92f, .97f, 1f), new Color(.6f, .8f, .9f), 2, .012f * far); Sparks(p, n, 6, new Color(.8f, .95f, 1f), 2.6f, .02f * far); break;
                case MarkKind.Cloth: Chips(p, n, 5, new Color(.75f, .72f, .7f), new Color(.5f, .48f, .46f), .8f, .02f * far); Smoke2(p + n * .03f, n, 2, .14f * far, new Color(.6f, .58f, .56f, .35f)); break;
                default: Flash(p + n * .05f, .05f * far, .34f * far, new Color(1, .75f, .4f), .11f); Smoke2(p + n * .08f, n, 4, .24f * far, dust); Sparks(p, n, 9, new Color(1, .8f, .5f), 3.4f, .03f * far); break;
            }
            if (sound && Sfx.I)
            {
                int v = Random.Range(1, 4); float pit = Random.Range(.92f, 1.08f);
                string name = k == MarkKind.Far || dist > 7 ? "imp_far" : k == MarkKind.Plaster ? "imp_wall" : k == MarkKind.Stone ? "imp_floor" : k == MarkKind.Wood || k == MarkKind.Cloth ? "imp_wood" : "metal";
                if (k == MarkKind.Cloth) { name = "imp_floor"; pit *= 1.2f; } if (k == MarkKind.Glass) { name = "metal"; pit *= 1.7f; }
                Sfx.I.Later(name + v, p, .75f, pit, dist / 340f + (dist > 5 ? .02f : 0));
                if ((k == MarkKind.Metal || k == MarkKind.Stone) && Random.value < .3f) Sfx.I.Later("ric" + v, p, .35f, pit, .03f);
            }
            return id;
        }
        void Smoke2(Vector3 p, Vector3 n, int count, float size, Color c)
        {
            var ep = new ParticleSystem.EmitParams(); float k = Mathf.Clamp(light, .4f, 1.1f); c = new Color(c.r * k, c.g * k, c.b * k, c.a);
            for (int i = 0; i < count; i++) { ep.position = p; ep.velocity = n * Random.Range(.25f, .8f) + Random.insideUnitSphere * .25f; ep.startColor = c; ep.startSize = size * Random.Range(.7f, 1.4f); ep.startLifetime = Random.Range(.5f, 1.1f); ep.rotation = Random.Range(0, 360); smoke.Emit(ep, 1); }
        }

        // a person is hit: plates of light break over the spot and stay on the body for a moment. Nothing else marks them
        public void Person(Track who, Vector3 p, Vector3 toMe, Zone z, float dist, bool friendly)
        {
            var c = friendly ? new Color(.3f, .75f, 1f) : z == Zone.Weak ? new Color(1, .78f, .2f) : new Color(1, .2f, .22f); float k = Mathf.Clamp(dist / 3, .8f, 2.6f);
            AddMark(p + toMe * .12f, toMe, null, (z == Zone.Weak ? .4f : .5f) * Mathf.Sqrt(k), MarkKind.Person, null, who, false, 1.1f); if (friendly || z == Zone.Weak) marks[mi].kind = friendly ? MarkKind.Far : MarkKind.Glass;
            Sparks(p + toMe * .1f, toMe, z == Zone.Weak ? 20 : 12, c, 2.6f, .03f * k); Flash(p + toMe * .12f, .1f * k, .75f * k, c, .2f); Flash(p + toMe * .12f, .04f * k, .22f * k, Color.white, .08f);
            if (Sfx.I) { Sfx.I.PlayAt("imp_body" + Random.Range(1, 4), p, 1, Random.Range(.94f, 1.05f)); if (z == Zone.Weak) Sfx.I.PlayAt("imp_head", p, .8f); }
        }

        // one of everything, so the graphics chip knows each before the fight (see Warm)
        public void Once(Vector3 p)
        {
            Fireball(p, .5f, .5f); Chips(p, Vector3.up, 3, Color.gray, Color.black, .3f, .08f); Sparks(p, Vector3.up, 4, Color.white, .3f, .08f); Debris(p, 3, .3f); Smoke(p, 2, .4f, Color.gray); Flash(p, .2f, .4f, Color.white, .3f); Tracer(p, p + Vector3.right * .5f, Color.white, .03f, .3f); Wreck(p, 4, .2f, Color.gray);
            Portal(p + Vector3.down, .6f, true, Color.cyan); Portal(p + Vector3.up * .6f, .4f, false, Color.cyan); AddMark(p + Vector3.left * .5f, Vector3.back, null, .3f, MarkKind.Plaster, null, null, false, .6f); AddMark(p + Vector3.right * .5f, Vector3.back, null, .3f, MarkKind.Person, null, null, false, .6f);
        }
        public void Explosion(Vector3 p, float size, bool big)
        {
            for (int i = 0; i < (big ? 3 : 1); i++) Fireball(p + Random.insideUnitSphere * size * (big ? .35f : .05f), size * (big ? 2.1f : 1.9f) * Random.Range(.85f, 1.15f), Random.Range(.85f, 1.2f));
            Chips(p, Vector3.up, big ? 22 : 12, new Color(.35f, .36f, .4f), new Color(.1f, .1f, .12f), 3.2f * Mathf.Sqrt(size), .05f * size);
            Flash(p, size * .6f, size * 2.6f, new Color(1, .6f, .25f), .32f);
            Flash(p, size * .3f, size * 1.2f, Color.white, .12f);
            Sparks(p, Vector3.up, big ? 40 : 22, new Color(1, .7f, .3f), 6 * size, .07f);
            Debris(p, big ? 20 : 10, 3.5f * size);
            Smoke(p, big ? 7 : 4, size * 1.1f, new Color(.18f, .17f, .16f, .6f));
            TT.Step("explosion"); Sfx.I?.PlayAt(big ? "blast1" : "blastSmall", p, big ? 1 : .8f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime; TickBits(dt);
            var cq = cam ? cam.transform.rotation : Quaternion.identity;
            foreach (var g in glows)
            {
                if (!g.t.gameObject.activeSelf) continue;
                g.age += dt; float k = g.age / g.life;
                if (k >= 1) { g.t.gameObject.SetActive(false); continue; }
                g.t.rotation = cq; g.t.localScale = Vector3.one * Mathf.Lerp(g.s0, g.s1, Mathf.Sqrt(k));
                var c = g.c; c.a = 1 - k; mpb.SetColor(TintId, c * .5f); mpb.SetColor(ColorId, c); g.r.SetPropertyBlock(mpb);
            }
            foreach (var o in portals)
            {
                if (!o.root.gameObject.activeSelf) continue;
                o.age += dt; float k = o.age / o.life;
                if (k >= 1) { o.root.gameObject.SetActive(false); o.beam.gameObject.SetActive(false); continue; }
                // opens fast, holds while the robot grows out of it, then closes to a point
                float open = k < .25f ? 1 - Mathf.Pow(1 - k / .25f, 3) : k > .75f ? 1 - Mathf.Pow((k - .75f) / .25f, 2) : 1;
                float a = Mathf.Clamp01(open * 1.2f);
                if (o.flat) o.root.rotation = Quaternion.Euler(90, o.age * 160, 0);
                else o.root.rotation = cq * Quaternion.Euler(0, 0, o.age * 160);
                o.ring.localScale = Vector3.one * o.r * 2.2f * open;
                o.ring2.localScale = Vector3.one * o.r * 2.6f * open;
                var c = o.c; c.a = a;
                mpb.SetColor(TintId, c * .5f); mpb.SetColor(ColorId, c); o.rr.SetPropertyBlock(mpb);
                c.a = whirl ? 1 : a * .45f; mpb.SetColor(TintId, c * .5f); mpb.SetColor(ColorId, c); o.rr2.SetPropertyBlock(mpb);
                if (o.flat)
                {
                    // the column always faces you, turning only around the vertical
                    var to = cam ? cam.transform.position - o.beam.position : Vector3.forward; to.y = 0;
                    if (to.sqrMagnitude > 1e-4f) o.beam.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
                    float h = o.r * 3.2f * Mathf.Clamp01(k * 3);
                    o.beam.localScale = new Vector3(o.r * 1.5f * open, h, 1);
                    o.beam.position = o.root.position + Vector3.up * h * .5f;
                    c.a = a * (1 - k) * .9f; mpb.SetColor(TintId, c * .5f); mpb.SetColor(ColorId, c); o.br.SetPropertyBlock(mpb);
                }
            }
            foreach (var t in tracers)
            {
                if (!t.l.enabled) continue;
                t.age += dt; if (t.age >= t.life) { t.l.enabled = false; continue; }
                var c = t.l.startColor; c.a = 1 - t.age / t.life; t.l.startColor = c; t.l.endColor = c * .6f;
            }
            foreach (var m in marks)
            {
                if (!m.t.gameObject.activeSelf) continue;
                if (!m.t.parent || !m.t.parent.gameObject.activeInHierarchy) { m.t.SetParent(transform, true); }
                m.age += dt;
                if (m.age >= m.life) { m.t.gameObject.SetActive(false); m.t.SetParent(transform, true); m.track = null; m.on = null; continue; }
                if (m.track != null)
                {
                    var tp = m.track.At(People.I.Clock.T);
                    if (!m.follow && m.track.Moving) { m.follow = true; m.off = m.t.position - tp; }        // it started to move: the mark goes along
                    if (m.follow) { m.t.position = Vector3.Lerp(m.t.position, tp + m.off, Mathf.Min(1, dt * 18)); if (m.track.Person && cam) m.t.rotation = cq; }
                }
                else if (m.on) m.t.SetPositionAndRotation(m.on.TransformPoint(m.lp), m.on.rotation * m.lq);
                Paint(m);
            }
            // a mark on something only the depth picture knew: if that thing has been taken away, the mark goes too
            probe = (probe + 1) % Mathf.Max(1, marks.Count); var pm = marks[probe];
            if (pm.loose && !pm.follow && pm.t.gameObject.activeSelf && pm.age > .6f && pm.life - pm.age > .5f && cam && Floor)
            {
                var to = pm.t.position - cam.transform.position; float d = to.magnitude, now = Floor.DepthAt(cam.transform.position, to / d);
                if (now > d + .35f + d * .08f) pm.life = pm.age + .35f;
            }
        }
        // robots and gates break into pieces that tumble, bounce on your floor and fade
        class Bit { public Transform t; public Vector3 v, w; public float life; public MeshRenderer r; public float size; }
        readonly List<Bit> bits = new List<Bit>(); int bi; public Material bitMat; Mesh[] bitMesh;
        public void Wreck(Vector3 p, int n, float speed, Color c)
        {
            if (!bitMat) return; TT.Step("before wreck");
            if (bitMesh == null)
            {
                bitMesh = new Mesh[4];
                for (int k = 0; k < 4; k++)
                {   // bent plates and shards
                    var rnd = new System.Random(k + 3); float F() => (float)rnd.NextDouble(); var pts = new Vector3[8]; for (int i = 0; i < 8; i++) pts[i] = new Vector3(((i & 1) == 0 ? -.5f : .5f) * (.6f + .4f * F()), ((i & 2) == 0 ? -.12f : .12f) * (.5f + F()), ((i & 4) == 0 ? -.35f : .35f) * (.5f + .5f * F()));
                    int[] q = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 }; var v = new Vector3[24]; var tr = new int[36]; for (int f = 0; f < 6; f++) { for (int j = 0; j < 4; j++) v[f * 4 + j] = pts[q[f * 4 + j]]; int b = f * 4, o = f * 6; tr[o] = b; tr[o + 1] = b + 1; tr[o + 2] = b + 2; tr[o + 3] = b; tr[o + 4] = b + 2; tr[o + 5] = b + 3; }
                    var m = new Mesh { name = "bit" + k, vertices = v, triangles = tr }; m.RecalculateNormals(); m.RecalculateBounds(); bitMesh[k] = m;
                }
                for (int i = 0; i < 44; i++) { var go = new GameObject("bit"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = bitMesh[i % 4]; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = bitMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = false; go.SetActive(false); bits.Add(new Bit { t = go.transform, r = r }); }
            }
            for (int i = 0; i < n; i++)
            {
                var b = bits[bi = (bi + 1) % bits.Count]; b.size = Random.Range(.09f, .26f); b.t.position = p + Random.insideUnitSphere * .25f; b.t.rotation = Random.rotation; b.v = (Random.insideUnitSphere + Vector3.up * .8f) * speed * Random.Range(.5f, 1.1f); b.w = Random.insideUnitSphere * 720; b.life = Random.Range(1.6f, 2.8f);
                b.t.localScale = Vector3.one * b.size; mpb.Clear(); mpb.SetColor(ColorId, c * Random.Range(.6f, 1.1f)); b.r.SetPropertyBlock(mpb); b.t.gameObject.SetActive(true);
            }
        }
        void TickBits(float dt)
        {
            float y = Floor && Floor.Ready ? Floor.Y : -99;
            foreach (var b in bits)
            {
                if (!b.t.gameObject.activeSelf) continue; b.life -= dt; if (b.life <= 0) { b.t.gameObject.SetActive(false); continue; }
                b.v += Vector3.down * 9.2f * dt; var p = b.t.position + b.v * dt; if (p.y < y + .02f && b.v.y < 0) { p.y = y + .02f; b.v = new Vector3(b.v.x * .55f, -b.v.y * .34f, b.v.z * .55f); b.w *= .45f; if (b.v.y > .7f && Sfx.I && Random.value < .35f) Sfx.I.PlayAt("metal" + Random.Range(1, 4), p, .16f, Random.Range(1.1f, 1.6f)); }
                b.t.position = p; b.t.rotation = Quaternion.Euler(b.w * dt) * b.t.rotation; if (b.life < .4f) b.t.localScale = Vector3.one * b.size * b.life / .4f;
            }
        }
        public ARFloor Floor;
        void Paint(Mark m)
        {
            float fade = Mathf.Clamp01((m.life - m.age) / (m.r.sharedMaterial == markAdd ? m.life : 1f));
            if (m.r.sharedMaterial == markAdd)
            {
                // breaks over the body: opens fast, then fades
                float o = Mathf.Clamp01(m.age / .1f); m.t.localScale = Vector3.one * m.size * (.45f + .55f * o + m.age * .12f); var c = m.kind == MarkKind.Far ? new Color(.3f, .8f, 3f) : m.kind == MarkKind.Glass ? new Color(1, 1.9f, .5f) : Color.white;
                mpb.Clear(); mpb.SetColor(ColorId, new Color(c.r, c.g, c.b, fade)); m.r.SetPropertyBlock(mpb); return;
            }
            float heat = m.heat > 0 ? Mathf.Clamp01(1 - m.age / m.heat) : 0;                 // a glowing rim that cools
            if (heat <= 0) m.hot.enabled = false; else { mpb.Clear(); mpb.SetColor(ColorId, new Color(1, .42f, .1f, heat * heat * .8f)); m.hot.SetPropertyBlock(mpb); }
            mpb.Clear(); mpb.SetColor(ColorId, new Color(1, 1, 1, fade)); m.r.SetPropertyBlock(mpb);
        }

        // marks still stuck to a robot that is being recycled go back to the pool
        public void Detach(Transform root)
        {
            foreach (var m in marks) if (m.t.gameObject.activeSelf && m.t.IsChildOf(root)) { m.t.SetParent(transform, true); m.t.gameObject.SetActive(false); }
        }
    }
}
