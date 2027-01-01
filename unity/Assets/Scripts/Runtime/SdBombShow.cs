// The bombs of SEVEN DOORS for the eye: the thing itself (flying, in a hand, in your own hand), the line of your throw with the place where it
// will lie, and the moment when it goes off. What a bomb does is decided in SdBomb.cs.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class SdBombShow
    {
        public static SdBombShow I; public readonly Mesh mesh; public readonly Material mat; readonly SdStreet S; readonly Transform on; readonly Game g; class One { public Transform t; public int id, knocks; public SdBomb b; public Quaternion q; public Vector3 spin; } readonly List<One> pool = new List<One>(); float lit;
        static readonly int AX = Shader.PropertyToID("_AX"), BX = Shader.PropertyToID("_BX"), AY = Shader.PropertyToID("_AY"), BY = Shader.PropertyToID("_BY"), AZ = Shader.PropertyToID("_AZ"), BZ = Shader.PropertyToID("_BZ"), Lamp = Shader.PropertyToID("_Lamp"), LampC = Shader.PropertyToID("_LampC");

        public SdBombShow(SdStreet s, Transform root, Game game)
        {
            S = s; on = root; g = game; mesh = Make(); mat = new Material(Shader.Find("RoomWars/SdGun")); I = this; Light(S.W.starts[0].p + Vector3.up); for (int i = 0; i < 6; i++) pool.Add(New());
            line = new Mesh { name = "throw" }; line.MarkDynamic(); var t = new int[Dots * 6]; for (int i = 0; i < Dots; i++) { int a = i * 4, b = i * 6; t[b] = a; t[b + 1] = a + 1; t[b + 2] = a + 2; t[b + 3] = a; t[b + 4] = a + 2; t[b + 5] = a + 3; uv[a] = uv[a + 3] = new Vector2(.5f, 0); uv[a + 1] = uv[a + 2] = new Vector2(.5f, 1); }
            line.vertices = lv; line.uv = uv; line.colors = lc; line.triangles = t; line.bounds = new Bounds(Vector3.zero, Vector3.one * 200); lineGo = Thing("throw", line, lineM = new Material(g.matAlpha) { mainTexture = lineX = Edge(4, 32, (u, v) => Mathf.Abs(v - .5f) * 2, .42f) }); var ring = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(ring.GetComponent<Collider>()); ring.name = "where it lies"; ringT = ring.transform; ringT.SetParent(on, false); ringM = new Material(g.matAlpha) { mainTexture = ringX = Edge(128, 128, (u, v) => Mathf.Abs(Mathf.Sqrt((u - .5f) * (u - .5f) + (v - .5f) * (v - .5f)) * 2 - .80f) / .17f, .48f) }; var r = ring.GetComponent<MeshRenderer>(); r.sharedMaterial = ringM; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lineGo.SetActive(false); ring.SetActive(false);
        }
        // a light core with a dark edge: it can be seen in front of a bright sky and on a dark road. d = 0 in the middle, 1 at the rim
        Texture2D lineX, ringX; static Texture2D Edge(int w, int h, System.Func<float, float, float> far, float core) { var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "edge" }; var p = new Color32[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float d = far((x + .5f) / w, (y + .5f) / h), c = 1 - Mathf.SmoothStep(0, 1, (d - core) / .16f), a = Mathf.Max(c, .62f * (1 - Mathf.SmoothStep(0, 1, (d - core - .12f) / (.88f - core)))); byte k = (byte)(c * 255); p[y * w + x] = new Color32(k, k, k, (byte)(Mathf.Clamp01(a) * 255)); } t.SetPixels32(p); t.Apply(true, true); return t; }
        GameObject Thing(string n, Mesh m, Material x) { var go = new GameObject(n); go.transform.SetParent(on, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = x; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return go; }
        One New() { var go = Thing("bomb", mesh, mat); go.SetActive(false); return new One { t = go.transform, id = -99 }; }
        public void Kill() { if (I == this) I = null; foreach (var x in new Object[] { mesh, mat, line, lineM, ringM, lineX, ringX }) if (x) Object.Destroy(x); }

        // a round body with grooves, the head, the lever and the ring; the colours stand in the corners
        static Mesh Make()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var green = new Color(.31f, .43f, .17f, .34f); var dark = new Color(.15f, .21f, .09f, .2f); var steel = new Color(.46f, .48f, .50f, .8f); var gold = new Color(.95f, .70f, .22f, .9f);
            void Turn(Vector2[] p, int k, System.Func<int, int, Color> col) { int b = v.Count; for (int i = 0; i < p.Length; i++) { var d = p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(0, i - 1)]; var nn = new Vector2(d.y, -d.x).normalized; for (int j = 0; j <= k; j++) { float a = j * Mathf.PI * 2 / k; v.Add(new Vector3(Mathf.Cos(a) * p[i].x, p[i].y, Mathf.Sin(a) * p[i].x)); n.Add(new Vector3(Mathf.Cos(a) * nn.x, nn.y, Mathf.Sin(a) * nn.x)); c.Add(col(i, j)); } } for (int i = 0; i + 1 < p.Length; i++) for (int j = 0; j < k; j++) { int q = b + i * (k + 1) + j, w = q + k + 1; t.Add(q); t.Add(w); t.Add(w + 1); t.Add(q); t.Add(w + 1); t.Add(q + 1); } }
            void Box(Vector3 mid, Vector3 h, float turn, Color col) { var q = Quaternion.Euler(0, 0, turn); foreach (var a in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back }) { var u = new Vector3(a.y, a.z, a.x); var w = Vector3.Cross(a, u); int b = v.Count; for (int k = 0; k < 4; k++) { var s = a + u * (k == 0 || k == 3 ? -1 : 1) + w * (k < 2 ? -1 : 1); v.Add(mid + q * Vector3.Scale(s, h)); n.Add(q * a); c.Add(col); } t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); } }
            var body = new List<Vector2> { new Vector2(0, -.040f), new Vector2(.014f, -.040f) }; for (int i = 0; i < 15; i++) { float a = Mathf.Lerp(-1.1f, 1.15f, i / 14f); body.Add(new Vector2(Mathf.Cos(a) * .031f * (i % 4 == 2 ? .955f : 1), Mathf.Sin(a) * .036f - .004f)); } body.Add(new Vector2(.012f, .029f)); Turn(body.ToArray(), 16, (i, j) => i % 4 == 0 || j % 4 == 0 ? dark : green);
            Turn(new[] { new Vector2(0, .028f), new Vector2(.0115f, .028f), new Vector2(.0115f, .038f), new Vector2(.0085f, .041f), new Vector2(.0085f, .047f), new Vector2(0, .047f) }, 10, (i, j) => steel); Box(new Vector3(.014f, .047f, 0), new Vector3(.017f, .0018f, .0042f), -5, steel); Box(new Vector3(.0325f, .024f, 0), new Vector3(.0018f, .023f, .0042f), 7, steel); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; Box(new Vector3(-.018f + Mathf.Cos(a) * .0085f, .041f + Mathf.Sin(a) * .0085f, 0), new Vector3(.0038f, .0011f, .0011f), a * Mathf.Rad2Deg + 90, gold); }
            var m = new Mesh { name = "bomb" }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
        public void Light(Vector3 p) { var a = S.At(p); var d = a.dir; if (d.y < .3f) { d.y = .3f; d = d.normalized; } mat.SetVector(AX, a.ax); mat.SetVector(BX, a.bx); mat.SetVector(AY, a.ay); mat.SetVector(BY, a.by); mat.SetVector(AZ, a.az); mat.SetVector(BZ, a.bz); mat.SetVector(Lamp, d); mat.SetColor(LampC, a.key); }

        /* ---------- flying and lying ---------- */
        public void Tick(float dt, SdMatch M, Vector3 eye, int me, bool third)
        {
            lit -= dt; if (lit <= 0) { lit = .15f; SdBomb nb = null; foreach (var b in M.bombs) if (nb == null || (b.p - eye).sqrMagnitude < (nb.p - eye).sqrMagnitude) nb = b; Light(nb != null ? nb.p + Vector3.up * .3f : eye); }
            foreach (var o in pool) { if (o.b == null) continue; if (!M.bombs.Contains(o.b)) { o.b = null; o.t.gameObject.SetActive(false); } }
            foreach (var b in M.bombs)
            {
                One o = null; foreach (var x in pool) if (x.b == b) o = x; if (o == null) { foreach (var x in pool) if (x.b == null) { o = x; break; } if (o == null) pool.Add(o = New()); o.b = b; o.knocks = 0; o.q = Random.rotation; o.spin = new Vector3(Random.Range(260, 520), Random.Range(-90, 90), Random.Range(-160, 160)); }
                bool there = M.clock - b.born > (b.by == me && !third ? .07f : .06f); if (o.t.gameObject.activeSelf != there) o.t.gameObject.SetActive(there); if (b.rest) { var f = o.q * Vector3.right; f.y = 0; o.q = Quaternion.Slerp(o.q, Quaternion.LookRotation(f.sqrMagnitude > .01f ? Vector3.Cross(f, Vector3.up) : Vector3.forward, f.sqrMagnitude > .01f ? f : Vector3.right), dt * 9); } else o.q = Quaternion.Euler(o.spin * (dt * Mathf.Clamp01(b.v.magnitude / 6 + .15f))) * o.q; var at = b.p; if (b.rest) at.y -= SdMatch.Ball_ - .031f; o.t.SetPositionAndRotation(at + b.v * b.acc, o.q); o.t.localScale = Vector3.one * 1.25f;
                if (b.knocks != o.knocks) { o.knocks = b.knocks; if (b.knock > .08f) Sfx.I.PlayAt("metal" + Random.Range(1, 4), b.p, b.knock * .55f, Random.Range(1.25f, 1.5f)); }
            }
        }

        /* ---------- the line of your throw ---------- */
        const int Dots = 56; readonly Vector3[] way = new Vector3[Dots], lv = new Vector3[Dots * 4]; readonly Color[] lc = new Color[Dots * 4]; readonly Vector2[] uv = new Vector2[Dots * 4]; readonly Mesh line; readonly GameObject lineGo; readonly Material lineM, ringM; readonly Transform ringT; bool lineOn;
        public void Line(SdMatch M, bool on_, Vector3 p, Vector3 v, Camera cam)
        {
            if (on_ != lineOn) { lineOn = on_; lineGo.SetActive(on_); ringT.gameObject.SetActive(on_); } if (!on_) return; int n = M.Path(p, v, way, out var end, 2); var eye = cam.transform.position; float run = Mathf.Repeat(Time.time * 1.1f, 1);
            // one ribbon from the hand to the ground: its edges meet from piece to piece, a light runs along it
            Vector3 w0 = Vector3.zero; for (int i = 0; i < Dots; i++)
            {
                int o = i * 4; if (i >= n) { lv[o] = lv[o + 1] = lv[o + 2] = lv[o + 3] = Vector3.zero; continue; } var a = way[i]; var b = i + 1 < n ? way[i + 1] : end; var d = (i + 2 < n ? way[i + 2] : end) - a; if (d.sqrMagnitude < 1e-5f) d = Vector3.up * .01f; var w = Vector3.Cross(d, b - eye); w = w.sqrMagnitude > 1e-8f ? w.normalized * Mathf.Max(.004f, (b - eye).magnitude * .0082f) : w0; if (i == 0) w0 = w; lv[o] = a - w0; lv[o + 1] = a + w0; lv[o + 2] = b + w; lv[o + 3] = b - w; w0 = w;
                float k = i / (float)Mathf.Max(1, n - 1), lit1 = Mathf.Pow(.5f + .5f * Mathf.Cos((i * .22f - run * 2 * Mathf.PI)), 6); var c = Color.Lerp(new Color(1, .93f, .74f, .85f), new Color(1, .50f, .12f, 1), k); c = Color.Lerp(c, new Color(1, 1, .92f, 1), lit1 * .8f); c.a *= Mathf.Clamp01((i + .4f) / 2f); lc[o] = lc[o + 1] = lc[o + 2] = lc[o + 3] = c;
            }
            line.vertices = lv; line.colors = lc; float gy = S.W.Floor(end, .3f, .05f, out _); ringT.SetPositionAndRotation(new Vector3(end.x, gy + .03f, end.z), Quaternion.Euler(90, 0, 0)); ringT.localScale = Vector3.one * (1.9f + .14f * Mathf.Sin(Time.time * 7)); ringM.color = new Color(1, .52f, .14f, 1);
        }

        /* ---------- it goes off ---------- */
        public void Bang(Vector3 p, Vector3 eye)
        {
            float d = (p - eye).magnitude; var up = p + Vector3.up * .55f; var F = Fx.I; F.Explosion(up, 1.45f, false); F.Flash(up, 2.4f, 7.5f, new Color(1, .74f, .42f), .16f); if (d < 30) { F.Sparks(p + Vector3.up * .1f, Vector3.up, 26, new Color(1, .76f, .38f), 9, .06f); F.Smoke(p + Vector3.up * .3f, 3, 1.9f, new Color(.42f, .38f, .34f, .5f)); } F.Impact(MarkKind.Stone, p, Vector3.up, d, 4.5f); S.Flash(up, new Color(1f, .66f, .32f) * 7, 16); Sfx.I.PlayAt("blast2", p, 1, Random.Range(.92f, 1.04f)); Sfx.I.PlayAt("tail_big", p, .8f, .8f);
        }
    }
}
