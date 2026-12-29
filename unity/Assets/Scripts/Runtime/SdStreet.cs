// The street of SEVEN DOORS on the screen: shapes, pictures and light made by tools/street, halos, the sky with rockets, the seven doors
// that open, golden keys, and the light for people and guns at any place.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace TorchTag
{
    public class SdStreet : MonoBehaviour
    {
        public static SdStreet I; public SdWorld W; public float Part { get; private set; } public bool Ready { get; private set; } public string Broken { get; private set; }
        Material street, sky, glow, decal, gold; Texture2DArray tiles, relief; Texture2D lit, ways, skyT, sheet; readonly List<UnityEngine.Object> own = new List<UnityEngine.Object>();
        public class Leaf { public Transform t; public MeshRenderer r; public float sign; } public readonly Leaf[,] leaves = new Leaf[8, 2]; readonly float[] open = new float[8], want = new float[8]; readonly MeshRenderer[] inside = new MeshRenderer[8]; readonly Material[] insideM = new Material[8];
        Vector4[] cube; int nx, ny, nz; static readonly float[] Levels = { .45f, 1.45f, 2.6f, 3.95f, 5.0f };
        Fireworks fire; Transform dome; Mesh lampM; Color[] lampC; MeshRenderer lampR; int lampDoor = -1; Material addM; Transform beam; Material beamM; float beamK, pulse; public Mesh KeyMesh { get; private set; } public Mesh GlassMesh { get; private set; } public Material Gold => gold; public Material Tea { get; private set; }
        static readonly int Rocket_ = Shader.PropertyToID("_SdRocket"), Flash_ = Shader.PropertyToID("_SdFlash"), FlashC_ = Shader.PropertyToID("_SdFlashC"), Kolam_ = Shader.PropertyToID("_SdKolam"), KolamAt_ = Shader.PropertyToID("_SdKolamAt"), Look_ = Shader.PropertyToID("_SdLook"), Own_ = Shader.PropertyToID("_Own");
        // what is different from map to map: its files, its air (colour, how thick, how far, where the light comes from), how open the eye is
        public class Kind { public string dir, name; public Vector4 a, b; public float sun, far, look, lift, sky; public bool night; public Vector3 pic; }       // pic: the small map, width and depth in metres and its middle
        public static readonly Kind[] Kinds = {
            new Kind { dir = "Street/", name = "THE STREET", a = new Vector4(.040f, .038f, .092f, .34f), b = new Vector4(.30f, .11f, .08f, 1), sun = 78, far = 34, look = 3.1f, lift = 1, sky = .17f, night = true, pic = new Vector3(54, 31.5f, 1.25f) },
            new Kind { dir = "Harbour/", name = "THE HARBOUR", a = new Vector4(.36f, .44f, .54f, .36f), b = new Vector4(.80f, .60f, .42f, 1), sun = 58, far = 95, look = 1.7f, lift = .5f, sky = .62f, pic = new Vector3(74, 43, -.5f) } };
        public static int Force = -1; public int Map { get; private set; } public Kind K => Kinds[Map]; static Kind Now => Kinds[I ? I.Map : 0];
        // the map that is wanted now: loads it when another one (or none) is there
        public static SdStreet Need(Game g, int map) { if (I && I.Map == map && I.Broken == null) return I; if (I) { Destroy(I.gameObject); I = null; } return Make(g, map); }
        public static bool Plain;       // a weak phone: no relief on the walls

        static readonly VertexAttributeDescriptor[] Shape = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm16, 2) };

        static SdStreet Make(Game g, int map) { var s = new GameObject("Street").AddComponent<SdStreet>(); s.Map = map; I = s; s.StartCoroutine(s.Load(g)); return s; }
        TextAsset File(string n) { var t = Resources.Load<TextAsset>(K.dir + n); if (!t) t = Resources.Load<TextAsset>("Street/" + n); if (!t) throw new Exception("no " + n); return t; }
        T Keep<T>(T o) where T : UnityEngine.Object { own.Add(o); return o; }

        // phones with little memory take the pictures in half size (a computer that pretends to be a phone too: it has to unpack them itself)
        static bool Small => SystemInfo.systemMemorySize < 3000 || SystemInfo.graphicsDeviceName.Contains("SwiftShader");
        // a stack of pictures or a single one, already in the graphics chip's own format
        Texture2DArray Stack(string n)
        {
            var ta = File(n); var d = ta.GetData<byte>(); int At(int i) => d[i * 4] | d[i * 4 + 1] << 8 | d[i * 4 + 2] << 16 | d[i * 4 + 3] << 24; int size = At(0), count = At(1), b = At(2), mips = At(3), skip = Small ? 1 : 0; var t = Keep(new Texture2DArray(size >> skip, size >> skip, count, b == 6 ? TextureFormat.ASTC_6x6 : b == 5 ? TextureFormat.ASTC_5x5 : TextureFormat.ASTC_8x8, mips - skip, true) { name = n, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }); int o = 16;
            for (int k = 0; k < count; k++) for (int m = 0, w = size; m < mips; m++) { int c = (w + b - 1) / b; c *= c * 16; if (m >= skip) t.SetPixelData(d, m - skip, k, o); o += c; w = Mathf.Max(1, w / 2); } t.Apply(false, true); Resources.UnloadAsset(ta); return t;
        }
        Texture2D One(string n, TextureWrapMode wrap, bool mip)
        {
            var ta = File(n); var d = ta.GetData<byte>(); int At(int i) => d[i * 4] | d[i * 4 + 1] << 8 | d[i * 4 + 2] << 16 | d[i * 4 + 3] << 24; int w = At(0), h = At(1) > 1 ? At(1) : w, b = At(2), mips = At(3); var t = Keep(new Texture2D(w, h, b == 6 ? TextureFormat.ASTC_6x6 : b == 5 ? TextureFormat.ASTC_5x5 : TextureFormat.ASTC_8x8, mips, true) { name = n, wrapMode = wrap, filterMode = FilterMode.Bilinear }); int o = 16;
            for (int m = 0; m < mips; m++) { int c = ((w + b - 1) / b) * ((h + b - 1) / b) * 16; t.SetPixelData(d, m, o); o += c; w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2); } t.Apply(false, true); Resources.UnloadAsset(ta); return t;
        }
        IEnumerator Load(Game g)
        {
            // one piece per picture, so the loading screen goes on moving
            IEnumerator Rest() { int n = 0; do yield return null; while (Time.unscaledDeltaTime > .25f && ++n < 6); }
            Exception bad = null; void Try(Action a) { if (bad != null) return; try { a(); } catch (Exception e) { bad = e; } }
            Try(() => { W = SdWorld.Read(File("world").bytes); var bt = File("bullets"); W.Shell = SdShell.Read(bt.bytes); Resources.UnloadAsset(bt); }); Part = .04f; yield return null; Try(() => W.Map()); Part = .1f; yield return null;
            Material M(string n) { var sh = Shader.Find("RoomWars/" + n); if (!sh) throw new Exception("no shader " + n); return Keep(new Material(sh)); }
            Try(() => { street = M("SdStreet"); sky = M("SdSky"); glow = M("SdGlow"); decal = M("SdDecal"); gold = M("SdGold"); Tea = M("SdGold"); Tea.SetColor("_Color", new Color(.62f, .30f, .10f)); Tea.SetColor("_Dark", new Color(.20f, .07f, .02f)); });
            Try(() => tiles = Stack("street_t")); Part = .4f; yield return Rest(); if (!Plain) Try(() => relief = Stack("street_r")); Part = .5f; yield return Rest(); Try(() => lit = One("street_l", TextureWrapMode.Clamp, false)); Part = .62f; yield return Rest(); Try(() => ways = One("street_d", TextureWrapMode.Clamp, false)); Part = .72f; yield return Rest(); Try(() => { skyT = One("street_s", TextureWrapMode.Clamp, false); skyT.wrapModeU = TextureWrapMode.Repeat; sheet = One("street_k", TextureWrapMode.Clamp, true); }); Part = .78f; yield return null;
            Try(() => { street.SetTexture("_Tiles", tiles); if (relief) street.SetTexture("_Relief", relief); street.SetTexture("_Lit", lit); street.SetTexture("_Ways", ways); if (Plain) street.EnableKeyword("SD_PLAIN"); sky.mainTexture = skyT; decal.mainTexture = sheet; Shapes(); }); Part = .92f; yield return null;
            Try(() => { Air(); Dome(); Doors(g); Things(); if (!K.night) { Sea(); return; } fire = new GameObject("fireworks").AddComponent<Fireworks>(); fire.transform.SetParent(transform, false); fire.transform.position = new Vector3(0, 0, 0); fire.Init(g, 0, new Vector3(30, 44, 10), new Vector3(150, 16, 150), 3.1f, true); fire.Eye = g.cam.transform; fire.On = true; fire.Whistle = false; fire.Every = 2.1f; fire.Volume = .30f; });
            if (bad != null) { Broken = bad.Message; Debug.LogError("Room Wars: street: " + bad); } Part = 1; Ready = bad == null;
        }
        public void Flat(bool on) { if (on) street.EnableKeyword("SD_PLAIN"); else if (!Plain) street.DisableKeyword("SD_PLAIN"); }
        void OnDestroy() { foreach (var o in own) if (o) Destroy(o); own.Clear(); if (I == this) I = null; }

        void Shapes()
        {
            var ta = File("street"); var d = ta.GetData<byte>(); var raw = ta.bytes; int o = 0; byte U8() => raw[o++]; int I32() { int v = BitConverter.ToInt32(raw, o); o += 4; return v; } int U16() { int v = BitConverter.ToUInt16(raw, o); o += 2; return v; } float F() { float v = BitConverter.ToSingle(raw, o); o += 4; return v; } Vector3 V() => new Vector3(F(), F(), F()); string S() { int n = U8(); var s = System.Text.Encoding.ASCII.GetString(raw, o, n); o += n; return s; }
            if (S() != "SDS1") throw new Exception("street file"); int parts = U16(); const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            for (int i = 0; i < parts; i++)
            {
                string n = S(); var piv = V(); var lo = V(); var hi = V(); int nv = I32(), ni = I32(); o = o + 3 & ~3; var m = Keep(new Mesh { name = n }); m.SetVertexBufferParams(nv, Shape); m.SetVertexBufferData(d, o, 0, nv * 36, 0, quiet); o += nv * 36; m.SetIndexBufferParams(ni, IndexFormat.UInt16); m.SetIndexBufferData(d.GetSubArray(o, ni * 2).Reinterpret<ushort>(1), 0, 0, ni, quiet); o += ni * 2; m.subMeshCount = 1; var b = new Bounds((lo + hi) * .5f, hi - lo); m.SetSubMesh(0, new SubMeshDescriptor(0, ni) { bounds = b, vertexCount = nv }, quiet); m.bounds = b; m.UploadMeshData(true);
                var t = Put(n, m, street, 0); t.position = piv; if (n.StartsWith("leaf")) { int k = n[4] - '0', side = n[5] == 'b' ? 1 : 0; var dr = W.doors[k - 1]; var mid = dr.p; var e = mid - piv; e.y = 0; leaves[k, side] = new Leaf { t = t, r = t.GetComponent<MeshRenderer>(), sign = Mathf.Sign(Vector3.SignedAngle(e, dr.o, Vector3.up)) }; }
            }
            // halos
            int gl = U16(); var p = new List<Vector3>(); var c = new List<Color>(); var u = new List<Vector4>(); var u2 = new List<Vector4>(); var ix = new List<int>();
            for (int i = 0; i < gl; i++) { var at = V(); var col = V(); float r = F(), k = F(), f = F(), b = F(), w = F(); Halo(p, c, u, u2, ix, at, new Color(col.x, col.y, col.z), r, k, f, b, w, i * .37f % 7); }
            Put("halos", Quads("halos", p, c, u, u2, ix), glow, 0);
            nx = U16(); ny = U16(); nz = U16(); cube = new Vector4[nx * ny * nz * 6]; for (int i = 0; i < cube.Length; i++) { float a = raw[o++] / 255f, b = raw[o++] / 255f, e = raw[o++] / 255f, s = raw[o++] / 255f; cube[i] = new Vector4(a * a * 6, b * b * 6, e * e * 6, s); }
            // pictures on the ground
            int dn = U16(); var vp = new List<Vector3>(); var vc = new List<Color>(); var vu = new List<Vector2>(); var vi = new List<int>(); var cell = new[] { new Vector4(0, 0, .5f, .5f), new Vector4(.5f, 0, .5f, .5f), new Vector4(0, .5f, .333f, .333f), new Vector4(.333f, .5f, .333f, .333f), new Vector4(.666f, .5f, .333f, .333f) };
            for (int i = 0; i < dn; i++)
            {
                int k = U8(); var at = V(); float w = F(), yaw = F() * Mathf.Deg2Rad; var x = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)); var z = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); var q = cell[k]; int b0 = vp.Count;
                for (int j = 0; j < 4; j++) for (int a = 0; a < 4; a++) { vp.Add(at + (x * (a / 3f - .5f) + z * (j / 3f - .5f)) * w); vc.Add(new Color(raw[o++] / 255f, raw[o++] / 255f, raw[o++] / 255f, k < 2 ? 1 : 0)); vu.Add(new Vector2(q.x + a / 3f * q.z, 1 - (q.y + q.w - j / 3f * q.w))); }
                for (int j = 0; j < 3; j++) for (int a = 0; a < 3; a++) { int b = b0 + j * 4 + a; vi.AddRange(new[] { b, b + 4, b + 5, b, b + 5, b + 1 }); }
            }
            var dm = Keep(new Mesh { name = "ground pictures" }); dm.SetVertices(vp); dm.SetColors(vc); dm.SetUVs(0, vu); dm.SetTriangles(vi, 0); dm.RecalculateBounds(); Put("ground pictures", dm, decal, 0); Resources.UnloadAsset(ta);
        }
        static void Halo(List<Vector3> p, List<Color> c, List<Vector4> u, List<Vector4> u2, List<int> ix, Vector3 at, Color col, float r, float k, float f, float b, float w, float no) { int q = p.Count; for (int j = 0; j < 4; j++) { p.Add(at); c.Add(col); u.Add(new Vector4(j == 0 || j == 3 ? -1 : 1, j < 2 ? -1 : 1, r, w)); u2.Add(new Vector4(k, f, b, no)); } ix.Add(q); ix.Add(q + 1); ix.Add(q + 2); ix.Add(q); ix.Add(q + 2); ix.Add(q + 3); }
        Mesh Quads(string n, List<Vector3> p, List<Color> c, List<Vector4> u, List<Vector4> u2, List<int> ix) { var m = Keep(new Mesh { name = n }); m.SetVertices(p); m.SetColors(c); m.SetUVs(0, u); m.SetUVs(1, u2); m.SetTriangles(ix, 0); m.RecalculateBounds(); var b = m.bounds; b.Expand(4); m.bounds = b; return m; }
        Transform Put(string n, Mesh m, Material mat, int layer, Transform on = null) { var go = new GameObject(n); go.transform.SetParent(on ? on : transform, false); go.layer = layer; go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return go.transform; }

        /* ---------- air, sky ---------- */
        // how bright the street is: the player's own choice on top (settings, pause)
        public static float Look => Now.look * Mathf.Lerp(.55f, 1.6f, Settings.Bright); static readonly int Lift_ = Shader.PropertyToID("_SdLift");
        public static void Bright() { Shader.SetGlobalFloat(Look_, Look); float k = .045f * Now.lift * Mathf.Lerp(.3f, 1.8f, Settings.Bright); Shader.SetGlobalVector(Lift_, new Vector4(k * .95f, k * .97f, k * 1.12f, 0)); }
        void Air()
        {
            float a = K.sun * Mathf.Deg2Rad; Shader.SetGlobalVector("_SdHazeA", K.a); Shader.SetGlobalVector("_SdHazeB", K.b); Shader.SetGlobalVector("_SdHazeK", new Vector4(Mathf.Sin(a), Mathf.Cos(a), 1 / K.far, 0)); Bright(); Shader.SetGlobalVector(Rocket_, Vector4.zero); Shader.SetGlobalVector(Flash_, new Vector4(0, -99, 0, .05f)); Shader.SetGlobalVector(FlashC_, Vector4.zero); Shader.SetGlobalVector(Kolam_, Vector4.zero);
        }
        void Dome()
        {
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); const int A = 48, B = 12; for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++) { float e = Mathf.Deg2Rad * (-10 + 100f * j / B), y = 2 * Mathf.PI * i / A; v.Add(new Vector3(Mathf.Sin(y) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(y) * Mathf.Cos(e)) * 90); u.Add(new Vector2(i / (float)A, Mathf.Max(0, (-10 + 100f * j / B) / 90))); }
            for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { int a = j * (A + 1) + i; t.AddRange(new[] { a, a + 1, a + A + 2, a, a + A + 2, a + A + 1 }); } var m = Keep(new Mesh { name = "sky" }); m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 5000); sky.SetFloat("_Bright", K.sky); sky.SetFloat("_Stars", K.night ? 1 : 0); dome = Put("sky", m, sky, 0);
        }

        // the sea north of the quay: one flat sheet, its waves are made in the picture
        void Sea()
        {
            var m = Keep(new Mesh { name = "sea" }); m.vertices = new[] { new Vector3(-200, -1.75f, 13.03f), new Vector3(-200, -1.75f, 260), new Vector3(200, -1.75f, 260), new Vector3(200, -1.75f, 13.03f) }; m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.bounds = new Bounds(new Vector3(0, -1.75f, 136), new Vector3(400, 1, 247)); var sh = Shader.Find("RoomWars/SdSea"); if (!sh) throw new Exception("no shader SdSea"); var w = Keep(new Material(sh));
            float a = K.sun * Mathf.Deg2Rad, h = 14 * Mathf.Deg2Rad; w.SetVector("_SeaLow", new Vector4(.62f, .56f, .50f, 1)); w.SetVector("_SeaHigh", new Vector4(.26f, .38f, .54f, 1)); w.SetVector("_SeaSun", new Vector4(Mathf.Sin(a) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Cos(a) * Mathf.Cos(h), 0)); w.SetVector("_SeaSunC", new Vector4(1.9f, 1.25f, .70f, 0)); w.SetVector("_Deep", new Vector4(.045f, .115f, .125f, 1)); Put("sea", m, w, 0);
        }

        /* ---------- the light at a place ---------- */
        public struct Air6 { public Vector4 ax, bx, ay, by, az, bz; public Vector3 dir; public Color key; public float sum; }
        void Mix(Vector3 p, Vector4[] to)
        {
            float fx = Mathf.Clamp(p.x - W.X0, 0, nx - 1.001f), fz = Mathf.Clamp(p.z - W.Z0, 0, nz - 1.001f); int x = (int)fx, z = (int)fz; fx -= x; fz -= z; int y = 0; while (y < ny - 2 && p.y > Levels[y + 1]) y++; float fy = Mathf.Clamp01((p.y - Levels[y]) / (Levels[y + 1] - Levels[y])); for (int k = 0; k < 6; k++) to[k] = Vector4.zero;
            for (int c = 0; c < 8; c++) { float w = ((c & 1) == 0 ? 1 - fx : fx) * ((c & 2) == 0 ? 1 - fz : fz) * ((c & 4) == 0 ? 1 - fy : fy); if (w < .001f) continue; int i = ((y + (c >> 2)) * nz + z + (c >> 1 & 1)) * nx + x + (c & 1); i *= 6; for (int k = 0; k < 6; k++) to[k] += cube[i + k] * w; }
        }
        readonly Vector4[] tmp = new Vector4[6]; static float Lum(Vector4 c) => c.x * .3f + c.y * .59f + c.z * .11f;
        public Air6 At(Vector3 p)
        {
            Mix(p, tmp); var r = new Air6(); var d = new Vector3(Lum(tmp[0]) - Lum(tmp[1]), Lum(tmp[2]) - Lum(tmp[3]), Lum(tmp[4]) - Lum(tmp[5])); float all = 0; for (int k = 0; k < 6; k++) all += Lum(tmp[k]); float l = d.magnitude; if (l < 1e-4f) { d = new Vector3(.3f, .9f, .2f); l = 0; } d = d.normalized; r.dir = d; r.sum = all / 6;
            // the strongest side becomes a lamp with a direction, the rest stays light from all around
            Vector4 col = (d.x > 0 ? tmp[0] : tmp[1]) * (d.x * d.x) + (d.y > 0 ? tmp[2] : tmp[3]) * (d.y * d.y) + (d.z > 0 ? tmp[4] : tmp[5]) * (d.z * d.z); float cl = Mathf.Max(1e-4f, Lum(col)); col *= l / cl * .85f; r.key = new Color(col.x, col.y, col.z, 1);
            for (int k = 0; k < 6; k++) { float a = Mathf.Max(0, k == 0 ? d.x : k == 1 ? -d.x : k == 2 ? d.y : k == 3 ? -d.y : k == 4 ? d.z : -d.z); var q = tmp[k]; float s = q.w; var o = q - col * a * .8f; float m = .22f; q = new Vector4(Mathf.Max(o.x, q.x * m), Mathf.Max(o.y, q.y * m), Mathf.Max(o.z, q.z * m), s); q += new Vector4(.012f, .011f, .018f, 0); if (k == 0) r.ax = q; else if (k == 1) r.bx = q; else if (k == 2) r.ay = q; else if (k == 3) r.by = q; else if (k == 4) r.az = q; else r.bz = q; } return r;
        }

        /* ---------- doors ---------- */
        void Doors(Game g)
        {
            var q = Keep(new Mesh { name = "way in" }); q.vertices = new[] { new Vector3(-.75f, 0, 0), new Vector3(.75f, 0, 0), new Vector3(.75f, 2.35f, 0), new Vector3(-.75f, 2.35f, 0) }; q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }; q.triangles = new[] { 0, 2, 1, 0, 3, 2 }; q.RecalculateBounds();
            foreach (var d in W.doors) { var m = insideM[d.n] = Keep(new Material(Shader.Find("RoomWars/SdInside"))); var t = Put("inside" + d.n, q, m, 0); t.position = d.p + d.o * .022f; t.rotation = Quaternion.LookRotation(-d.o); inside[d.n] = t.GetComponent<MeshRenderer>(); inside[d.n].enabled = false; }
            // small lamps on the posts of the shining door: one for each key of a team
            var p = new List<Vector3>(); var c = new List<Color>(); var u = new List<Vector4>(); var u2 = new List<Vector4>(); var ix = new List<int>(); for (int i = 0; i < 14; i++) Halo(p, c, u, u2, ix, Vector3.zero, Color.black, .085f, 1, 0, 0, 0, i); lampM = Quads("door lamps", p, c, u, u2, ix); lampM.MarkDynamic(); lampC = new Color[56]; var lt = Put("door lamps", lampM, glow, 0); lampR = lt.GetComponent<MeshRenderer>(); lampR.enabled = false;
            var bq = Keep(new Mesh { name = "beam" }); bq.vertices = new[] { new Vector3(-.5f, 0, 0), new Vector3(.5f, 0, 0), new Vector3(.5f, 1, 0), new Vector3(-.5f, 1, 0) }; bq.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }; bq.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }; bq.RecalculateBounds(); beamM = Keep(new Material(g.matAdd) { mainTexture = TT.Beam }); beam = Put("beam", bq, beamM, 0); beam.gameObject.SetActive(false);
        }
        public static readonly Color Blue = new Color(.20f, .55f, 1f), Red = new Color(1f, .27f, .12f), Golden = new Color(1f, .68f, .16f); public static Color Team(int t) => t == 2 ? Golden : t == SdMatch.Us ? Blue : Red;       // your own team is always the blue one
        public void Shine(SdDoor d) { lampDoor = d == null ? -1 : d.n; lampR.enabled = d != null; beam.gameObject.SetActive(d != null); if (d == null) { Shader.SetGlobalVector(Kolam_, Vector4.zero); return; } var side = Vector3.Cross(Vector3.up, d.o); var v = new Vector3[56]; for (int i = 0; i < 14; i++) { float a = i < 7 ? -1 : 1; var at = d.p + d.o * .215f + side * (a * (d.w * .5f + .085f)) + Vector3.up * (.56f + (i % 7) * .38f); for (int j = 0; j < 4; j++) v[i * 4 + j] = at; } lampM.vertices = v; lampM.RecalculateBounds(); var b = lampM.bounds; b.Expand(1); lampM.bounds = b; beam.position = d.p + d.o * .35f + Vector3.up * .1f; Shader.SetGlobalVector(KolamAt_, d.p + d.o * 1.35f); }
        // blue: your own team. One lamp on the left post for each of your keys, on the right post for theirs; one golden lamp when one key is enough
        public void Lamps(int blue, int red, int need) { if (lampDoor < 0) return; for (int i = 0; i < 14; i++) { bool left = i < 7; int k = i % 7, n = left ? blue : red; var t = left ? Blue : Red; Color c = need == 1 ? (k == 2 ? Golden * .6f : Color.black) : k >= need ? Color.black : k < n ? t * 1.7f : t * .10f; c.a = 1; for (int j = 0; j < 4; j++) lampC[i * 4 + j] = c; } lampM.colors = lampC; }
        public void Open(int n, int team, bool on = true) { want[n] = on ? 1 : 0; insideM[n].SetColor("_Color", team == 2 ? Golden : Color.Lerp(Team(team), Color.white, .08f)); if (on) inside[n].enabled = true; }
        public void ShutAll() { for (int i = 1; i < 8; i++) { want[i] = open[i] = 0; inside[i].enabled = false; Turn(i); } Shine(null); }
        MaterialPropertyBlock leafB; static readonly int Leaf_ = Shader.PropertyToID("_Leaf");
        // an open leaf shows its inner side, which no light worked out beforehand has reached: it takes the light of the place and of the way in
        void Turn(int i) { float k = open[i]; k = k < 1 ? 1 - Mathf.Pow(1 - k, 2.4f) : 1; { var dr = W.doors[i - 1]; var a = At(dr.p + dr.o * 1.1f + Vector3.up * 1.3f); var way = insideM[i].GetColor("_Color") * .16f; if (leafB == null) leafB = new MaterialPropertyBlock(); leafB.SetVector(Leaf_, ((a.ax + a.bx + a.ay + a.by + a.az + a.bz) * .15f + (Vector4)a.key * .22f + (Vector4)way) * k); for (int s = 0; s < 2; s++) { var l = leaves[i, s]; if (l != null) l.r.SetPropertyBlock(k > 0 ? leafB : null); } } for (int s = 0; s < 2; s++) { var l = leaves[i, s]; if (l != null) l.t.localRotation = Quaternion.Euler(0, l.sign * 104 * k * (s == 0 ? 1 : .97f), 0); } }

        /* ---------- keys and tea ---------- */
        void Things()
        {
            var v = new List<Vector3>(); var t = new List<int>(); void Ring(Vector3 c, float R, float r, int n, int m) { int b = v.Count; for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) { float a = i * 6.2832f / n, q = j * 6.2832f / m; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); v.Add(c + d * (R + r * Mathf.Cos(q)) + Vector3.forward * r * Mathf.Sin(q)); } for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) { int a = b + i * m + j, e = b + i * m + (j + 1) % m, f = b + (i + 1) % n * m + j, h = b + (i + 1) % n * m + (j + 1) % m; t.AddRange(new[] { a, f, h, a, h, e }); } }
            void Box(Vector3 a, Vector3 b) { int k = v.Count; for (int i = 0; i < 6; i++) { int ax = i / 2; bool hi = i % 2 == 1; int u = (ax + 1) % 3, w = (ax + 2) % 3; for (int j = 0; j < 4; j++) { var p = Vector3.zero; p[ax] = hi ? b[ax] : a[ax]; p[u] = j == 1 || j == 2 ? b[u] : a[u]; p[w] = j > 1 ? b[w] : a[w]; v.Add(p); } int q = k + i * 4; t.AddRange(hi ? new[] { q, q + 1, q + 2, q, q + 2, q + 3 } : new[] { q, q + 2, q + 1, q, q + 3, q + 2 }); } }
            // a big old house key, 34 cm
            for (int i = 0; i < 3; i++) { float a = Mathf.PI / 2 + i * 2.0944f; Ring(new Vector3(Mathf.Cos(a) * .042f, .245f + Mathf.Sin(a) * .042f, 0), .036f, .011f, 12, 6); } Ring(new Vector3(0, .165f, 0), .012f, .010f, 10, 6); Box(new Vector3(-.0105f, -.03f, -.0105f), new Vector3(.0105f, .19f, .0105f)); Box(new Vector3(.0105f, -.022f, -.006f), new Vector3(.062f, .004f, .006f)); Box(new Vector3(.0105f, .018f, -.006f), new Vector3(.050f, .040f, .006f)); Box(new Vector3(.046f, -.038f, -.006f), new Vector3(.062f, -.022f, .006f)); Box(new Vector3(-.016f, .045f, -.016f), new Vector3(.016f, .056f, .016f)); Ring(new Vector3(0, -.034f, 0), .006f, .009f, 8, 5); KeyMesh = Done("key", v, t); v.Clear(); t.Clear();
            // a glass of tea, twice as big as in life
            void Turned(float[] r, float[] y, int n) { int b = v.Count; for (int j = 0; j < r.Length; j++) for (int i = 0; i < n; i++) { float a = i * 6.2832f / n; v.Add(new Vector3(Mathf.Cos(a) * r[j], y[j], Mathf.Sin(a) * r[j])); } for (int j = 0; j < r.Length - 1; j++) for (int i = 0; i < n; i++) { int a = b + j * n + i, e = b + j * n + (i + 1) % n; t.AddRange(new[] { a, a + n, e + n, a, e + n, e }); } }
            Turned(new[] { 0, .046f, .050f, .056f, .066f, .072f, .066f, .062f, 0 }, new[] { 0, 0, .02f, .07f, .13f, .175f, .175f, .150f, .150f }, 14); GlassMesh = Done("tea", v, t);
        }
        Mesh Done(string n, List<Vector3> v, List<int> t) { var m = Keep(new Mesh { name = n }); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }

        /* ---------- every picture ---------- */
        Vector4 gun; float gunK; Color gunC; public void Flash(Vector3 p, Color c, float reach) { gun = new Vector4(p.x, p.y, p.z, 1 / (reach * reach)); gunC = c; gunK = 1; }
        public void Tick(float dt, Camera cam)
        {
            var eye = cam.transform.position; dome.position = Vector3.zero; if (fire) fire.Tick(dt); var r = fire ? fire.Glow : Color.black; Shader.SetGlobalVector(Rocket_, new Vector4(r.r * r.r, r.g * r.g, r.b * r.b, 0) * .22f);
            gunK = Mathf.Max(0, gunK - dt * 17); Shader.SetGlobalVector(Flash_, new Vector4(gun.x - eye.x, gun.y - eye.y, gun.z - eye.z, gun.w)); Shader.SetGlobalVector(FlashC_, (Vector4)(gunC * gunK));
            pulse += dt; for (int i = 1; i < 8; i++) if (open[i] != want[i]) { open[i] = Mathf.MoveTowards(open[i], want[i], dt * (want[i] > 0 ? .75f : 1.4f)); Turn(i); insideM[i].SetFloat("_Open", Mathf.Clamp01(open[i] * 3)); if (open[i] <= 0) inside[i].enabled = false; }
            if (lampDoor > 0) { float k = .75f + .25f * Mathf.Sin(pulse * 3.1f); var d = eye - beam.position; d.y = 0; float l = d.magnitude; if (l > .1f) beam.rotation = Quaternion.LookRotation(-d / l); beam.localScale = new Vector3(1.1f + l * .012f, 15, 1); beamM.SetColor("_TintColor", TT.Lamp(Golden, .34f * k * Mathf.Clamp01(l / 4 - .35f))); Shader.SetGlobalVector(Kolam_, new Vector4(1.5f, .9f, .22f, 0) * (.6f + .7f * k)); }
        }
        // a colder, darker street while a rule runs: 0 normal
        public void Mood(Color c, float k) { street.SetVector(Own_, new Vector4(c.r, c.g, c.b, 0) * k); }
        public void Quiet(bool on) { if (fire) fire.On = !on; }
    }
}
