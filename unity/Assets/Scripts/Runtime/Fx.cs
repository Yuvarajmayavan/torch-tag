// Effects: sparks, smoke, glows, tracers, bullet marks (6 s, glowing hot then cooling), explosions.
// Everything is pooled and made at start, so shooting allocates nothing.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Fx : MonoBehaviour
    {
        public static Fx I;
        public Material matAdd, matAlpha, matParticle;
        Mesh quad;
        ParticleSystem sparks, smoke, debris;
        Camera cam;

        class Glow { public Transform t; public MeshRenderer r; public float life, age, s0, s1; public Color c; }
        class TracerLine { public LineRenderer l; public float age, life; }
        class Mark { public Transform t; public MeshRenderer r, hot; public float age, life, size; public bool ground; }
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
            var markMat = new Material(matAlpha) { mainTexture = TT.Mark };
            var groundMat = new Material(matAlpha) { mainTexture = TT.MarkGround };
            var hotMat = new Material(matAdd) { mainTexture = TT.Scorch };
            for (int i = 0; i < 70; i++)
            {
                var r = MakeQuad("mark", markMat);
                var h = MakeQuad("hot", hotMat); h.transform.SetParent(r.transform, false); h.transform.localPosition = new Vector3(0, 0, -.002f);
                r.gameObject.SetActive(false);
                marks.Add(new Mark { t = r.transform, r = r, hot = h });
            }
            groundMark = groundMat; bodyMark = markMat;

            var ringMat = new Material(matAdd) { mainTexture = TT.Ring };
            var discMat = new Material(matAdd) { mainTexture = TT.Glow };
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
            smoke = MakePS("smoke", TT.Glow, 120, 1.4f, false);
            debris = MakePS("debris", TT.Glow, 120, .9f, true);
        }
        Material groundMark, bodyMark;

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

        // bullet mark: a crater with a hot glowing rim that cools over the first seconds; parent = bone or floor
        public void AddMark(Vector3 p, Vector3 n, Transform parent, float size, bool ground)
        {
            var m = marks[mi = (mi + 1) % marks.Count];
            m.t.SetParent(parent ? parent : transform, true);
            m.t.position = p + n * (ground ? .006f : .004f);
            m.t.rotation = Quaternion.LookRotation(-n, Mathf.Abs(n.y) > .9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, Random.Range(0, 360f));
            var ls = parent ? parent.lossyScale : Vector3.one;
            float sc = size * Random.Range(.85f, 1.15f);
            m.t.localScale = new Vector3(sc / Mathf.Max(.0001f, ls.x), sc / Mathf.Max(.0001f, ls.y), sc / Mathf.Max(.0001f, ls.z));
            m.r.sharedMaterial = ground ? groundMark : bodyMark;
            m.age = 0; m.life = MarkLife; m.size = sc; m.ground = ground;
            m.t.gameObject.SetActive(true);
            m.hot.enabled = true;
        }

        public void Explosion(Vector3 p, float size, bool big)
        {
            Flash(p, size * .6f, size * 2.6f, new Color(1, .6f, .25f), .32f);
            Flash(p, size * .3f, size * 1.2f, Color.white, .12f);
            Sparks(p, Vector3.up, big ? 40 : 22, new Color(1, .7f, .3f), 6 * size, .07f);
            Debris(p, big ? 20 : 10, 3.5f * size);
            Smoke(p, big ? 10 : 6, size * 1.1f, new Color(.18f, .17f, .16f, .7f));
            Sfx.I?.PlayAt(big ? "blast1" : "blastSmall", p, big ? 1 : .8f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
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
                c.a = a * .45f; mpb.SetColor(TintId, c * .5f); mpb.SetColor(ColorId, c); o.rr2.SetPropertyBlock(mpb);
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
                if (m.age >= m.life) { m.t.gameObject.SetActive(false); m.t.SetParent(transform, true); continue; }
                float heat = Mathf.Clamp01(1 - m.age / 1.6f);                 // glowing rim cools over 1.6 s
                float fade = Mathf.Clamp01((m.life - m.age) / 1f);           // last second fades out
                if (heat <= 0) m.hot.enabled = false;
                else { mpb.SetColor(TintId, new Color(1, .5f, .15f, heat * .5f)); mpb.SetColor(ColorId, new Color(1, .5f, .15f, heat)); m.hot.SetPropertyBlock(mpb); }
                mpb.SetColor(ColorId, new Color(1, 1, 1, fade)); mpb.SetColor(TintId, new Color(.5f, .5f, .5f, fade * .5f)); m.r.SetPropertyBlock(mpb);
            }
        }

        // marks still stuck to a robot that is being recycled go back to the pool
        public void Detach(Transform root)
        {
            foreach (var m in marks) if (m.t.gameObject.activeSelf && m.t.IsChildOf(root)) { m.t.SetParent(transform, true); m.t.gameObject.SetActive(false); }
        }
    }
}
