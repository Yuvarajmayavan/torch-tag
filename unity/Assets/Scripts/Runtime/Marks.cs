// The bullet marks: up to 180 of them, all drawn in one go (three sheets: the marks, their glowing rims, hits on people), so a
// room full of holes costs no more than a single one. A mark stays where it belongs: on ARCore's surface as the phone corrects
// it, on a robot's bone, or on a thing or person that moves.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public enum MarkKind { Plaster, Stone, Wood, Metal, Glass, Cloth, Far, Person }

    public class Marks : MonoBehaviour
    {
        public const float Life = 24; const int Max = 180;
        class Mark
        {
            public bool on, held, bone, follow, loose; public int id, tint; public MarkKind kind; public float age, life, size, heat;
            public Vector3 p, lp, off; public Quaternion q, lq; public Transform hold; public Track track;
        }
        readonly Mark[] all = new Mark[Max]; int at, nextId, probe, busy; bool dirty; float drawnAt;
        // many small pictures in one mesh. Unused ones have no size
        class Sheet
        {
            readonly int max; readonly Vector3[] v; readonly Vector2[] uv; readonly Color[] c; readonly Mesh m; public readonly MeshRenderer r; int n, was;
            public Sheet(Transform p, string name, Material mat, int count)
            {
                max = count; v = new Vector3[max * 4]; uv = new Vector2[max * 4]; c = new Color[max * 4]; var t = new int[max * 6]; for (int i = 0; i < max; i++) { int a = i * 4, o = i * 6; t[o] = a; t[o + 1] = a + 2; t[o + 2] = a + 1; t[o + 3] = a; t[o + 4] = a + 3; t[o + 5] = a + 2; }
                m = new Mesh { name = name }; m.MarkDynamic(); m.vertices = v; m.uv = uv; m.SetColors(c); m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000);
                var go = new GameObject(name); go.transform.SetParent(p, false); go.AddComponent<MeshFilter>().sharedMesh = m; r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; r.enabled = false;
            }
            public void Begin() { n = 0; }
            public void Add(Vector3 p, Vector3 x, Vector3 y, Rect cell, Color col)
            {
                if (n >= max) return; int a = n++ * 4; v[a] = p - x - y; v[a + 1] = p + x - y; v[a + 2] = p + x + y; v[a + 3] = p - x + y;
                uv[a] = new Vector2(cell.xMin, cell.yMin); uv[a + 1] = new Vector2(cell.xMax, cell.yMin); uv[a + 2] = new Vector2(cell.xMax, cell.yMax); uv[a + 3] = new Vector2(cell.xMin, cell.yMax); c[a] = c[a + 1] = c[a + 2] = c[a + 3] = col;
            }
            public void End()
            {
                for (int i = n * 4; i < was * 4; i++) v[i] = Vector3.zero; if (n > 0 || was > 0) { m.vertices = v; m.uv = uv; m.SetColors(c); m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000); } was = n; if (r.enabled != n > 0) r.enabled = n > 0;
            }
        }
        Sheet marks, rims, people; Camera cam; public ARFloor Floor; static readonly Rect[] cell = new Rect[8]; static readonly Rect whole = new Rect(0, 0, 1, 1);
        public int Count { get { int n = 0; foreach (var m in all) if (m.on) n++; return n; } } public int Made => nextId;

        public void Init(Camera c, Material alpha, Material add)
        {
            cam = c; for (int i = 0; i < Max; i++) all[i] = new Mark(); const float e = .004f; for (int i = 0; i < 8; i++) cell[i] = new Rect((i % 4) / 4f + e, (i < 4 ? .5f : 0) + e, .25f - 2 * e, .5f - 2 * e);
            var sheet = Resources.Load<Texture2D>("rw_marks"); var ms = Shader.Find("RoomWars/Mark"); Material M(Material plain, Texture t) => new Material(ms ? ms : plain.shader) { mainTexture = t };
            var a = M(alpha, sheet); var h = M(add, TT.Glow); var p = M(add, sheet); if (ms) { foreach (var x in new[] { h, p }) { x.SetFloat("_Dst", 1); x.SetFloat("_Light", 0); } h.SetFloat("_Near", .062f); p.SetFloat("_Near", .12f); p.SetColor("_Color", new Color(4, 4, 4, 1)); h.renderQueue = a.renderQueue + 1; p.renderQueue = a.renderQueue + 2; }
            marks = new Sheet(transform, "marks", a, Max); rims = new Sheet(transform, "rims", h, 48); people = new Sheet(transform, "hits", p, 12);
        }

        // returns its number, so a shot that turns out to have hit a person can take it back
        public int Add(Vector3 p, Vector3 n, Transform bone, float size, MarkKind kind, Transform on, Track track, bool loose, float life, int tint = 0)
        {
            at = (at + 1) % Max; var m = all[at]; m.on = true; m.id = ++nextId; m.kind = kind; m.tint = tint; m.age = 0; m.life = life; m.size = size * Random.Range(.88f, 1.14f); m.heat = kind == MarkKind.Glass || kind == MarkKind.Person || kind == MarkKind.Cloth ? 0 : bone ? 1.3f : .32f;
            m.p = p + n * .004f; m.q = Quaternion.LookRotation(-n, Mathf.Abs(n.y) > .9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, kind == MarkKind.Wood ? Random.Range(-14f, 14f) : Random.Range(0, 360f));
            m.hold = bone ? bone : on; m.held = m.hold; m.bone = bone; if (m.held) { m.lp = m.hold.InverseTransformPoint(m.p); m.lq = Quaternion.Inverse(m.hold.rotation) * m.q; }
            m.track = track; m.follow = track != null && (track.Person || track.Moving); m.off = track != null && People.I ? m.p - track.At(People.I.Clock.T) : Vector3.zero; m.loose = loose; dirty = true;
#if UNITY_EDITOR
            if (!Application.isPlaying) Draw();
#endif
            return m.id;
        }
        public void TakeBack(int id) { if (id <= 0) return; foreach (var m in all) if (m.id == id && m.on) { Drop(m); } }
        // marks on a robot that goes away go with it
        public void Detach(Transform root) { foreach (var m in all) if (m.on && m.bone && (!m.hold || m.hold.IsChildOf(root))) Drop(m); }
        void Drop(Mark m) { m.on = false; m.hold = null; m.track = null; dirty = true; }
        // a door swings open: what was shot into it goes with it
        public void ClearDoor(Vector3 p, Vector3 o, float w, float h) { var side = Vector3.Cross(Vector3.up, o); foreach (var m in all) { if (!m.on) continue; var d = m.p - p; if (Mathf.Abs(Vector3.Dot(d, side)) < w * .5f + .06f && d.y > -.1f && d.y < h + .1f && Mathf.Abs(Vector3.Dot(d, o)) < .4f) Drop(m); } }
        public void Clear() { foreach (var m in all) if (m.on) Drop(m); }

        public void Tick(float dt)
        {
            busy = 0; int live = 0; foreach (var m in all)
            {
                if (!m.on) continue; live++; m.age += dt; if (m.age >= m.life || m.bone && !m.hold) { Drop(m); continue; }
                if (m.track != null)
                {
                    var tp = m.track.At(People.I.Clock.T); if (!m.follow && m.track.Moving) { m.follow = true; m.off = m.p - tp; }        // it started to move: the mark goes along
                    if (m.follow) { m.p = Vector3.Lerp(m.p, tp + m.off, Mathf.Min(1, dt * 18)); if (m.track.Person && cam) m.q = cam.transform.rotation; busy++; }
                }
                else if (m.held && m.hold) { m.p = m.hold.TransformPoint(m.lp); m.q = m.hold.rotation * m.lq; if (m.bone) busy++; }
                if (m.age < m.heat || m.life - m.age < 1.05f || m.kind == MarkKind.Person) busy++;
            }
            // a mark on something only the depth picture knew: if that thing has been taken away, the mark goes too
            if (live > 0 && Time.frameCount % 5 == 0 && cam && Floor)
            {
                for (int i = 0; i < Max; i++) { probe = (probe + 1) % Max; var m = all[probe]; if (!m.on || !m.loose || m.follow || m.age < .6f || m.life - m.age < .5f) continue; var to = m.p - cam.transform.position; float d = to.magnitude, now = Floor.DepthAt(cam.transform.position, to / d); if (now > d + .5f + d * .12f) { if (++m.tint > 2) m.life = m.age + .35f; } else m.tint = 0; break; }
            }
            // nothing moves, glows or fades: now and then is enough (ARCore corrects its surfaces a little)
            if (dirty || busy > 0 || live > 0 && Time.unscaledTime - drawnAt > .15f) Draw();
        }

        void Draw()
        {
            dirty = false; drawnAt = Time.unscaledTime; marks.Begin(); rims.Begin(); people.Begin();
            for (int i = 1; i <= Max; i++)            // the oldest first, so the newest lies on top
            {
                var m = all[(at + i) % Max]; if (!m.on) continue; Vector3 x = m.q * Vector3.right, y = m.q * Vector3.up;
                if (m.kind == MarkKind.Person)
                {
                    // breaks over the body: opens fast, then fades
                    float o = Mathf.Clamp01(m.age / .1f), s = m.size * (.45f + .55f * o + m.age * .12f) * .5f, f = Mathf.Clamp01((m.life - m.age) / m.life); var c = m.tint == 1 ? new Color(.3f, .8f, 3f) : m.tint == 2 ? new Color(1, 1.9f, .5f) : Color.white; people.Add(m.p, x * s, y * s, cell[7], new Color(c.r * .25f, c.g * .25f, c.b * .25f, f)); continue;
                }
                float h = m.size * .5f; marks.Add(m.p, x * h, y * h, cell[(int)m.kind], new Color(1, 1, 1, Mathf.Clamp01(m.life - m.age)));
                float heat = m.heat > 0 ? Mathf.Clamp01(1 - m.age / m.heat) : 0; if (heat > 0) rims.Add(m.p - m.q * Vector3.forward * .002f, x * h * .62f, y * h * .62f, whole, new Color(1, .42f, .1f, heat * heat * .8f));         // a glowing rim that cools
            }
            marks.End(); rims.End(); people.End();
        }
#if UNITY_EDITOR
        public void CheckCool() { foreach (var m in all) if (m.on) m.age = m.kind == MarkKind.Person ? .1f : 3; Draw(); }
#endif
    }
}
