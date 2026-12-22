// A player's own face: a small straight photo of it with 468 points, kept on this phone and shown only to friends in the same
// room. It is laid on a fighter's head: every point of the face goes to its place on the head's picture, the light of the photo
// is matched to the game, neck and hands take the player's skin tone, and the head itself bends to the player's proportions.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TorchTag
{
    public class FacePic
    {
        public const int N = 468;
        public string name = ""; public byte[] jpg; public Vector3[] pts = new Vector3[N];      // points in the photo: 0..1 from the left and from the top, z in the same unit (towards the back)
        public Color skin = Color.white; Texture2D tex; Color[] soft, fine; int softN; public int hash;

        /* ---------- keeping it ---------- */
        static string PathOf(int slot) => Path.Combine(Application.persistentDataPath, "face" + slot + ".rwf");
        static readonly Dictionary<int, FacePic> kept = new Dictionary<int, FacePic>();
        // slot -1: the player; 0..6: a friend's face given to that fighter in the story
        public static FacePic Get(int slot)
        {
            if (kept.TryGetValue(slot, out var f)) return f; f = null;
            try { string p = PathOf(slot); if (File.Exists(p)) f = From(File.ReadAllBytes(p)); } catch (Exception e) { Debug.Log("Room Wars: face " + slot + ": " + e.Message); }
            kept[slot] = f; return f;
        }
        public static FacePic Mine => Get(-1);
        public static void Keep(int slot, FacePic f)
        {
            kept[slot] = f; try { string p = PathOf(slot); if (f == null) { if (File.Exists(p)) File.Delete(p); } else File.WriteAllBytes(p, f.Bytes()); } catch (Exception e) { Debug.Log("Room Wars: face not saved: " + e.Message); }
        }
        // the same few bytes go into the file and to friends in the room (about 35 KB)
        public byte[] Bytes()
        {
            var ms = new MemoryStream(); var w = new BinaryWriter(ms); w.Write((byte)'R'); w.Write((byte)'W'); w.Write((byte)'F'); w.Write((byte)1); w.Write(name ?? ""); w.Write((byte)(skin.r * 255)); w.Write((byte)(skin.g * 255)); w.Write((byte)(skin.b * 255));
            foreach (var p in pts) { w.Write((short)Mathf.Clamp(p.x * 20000, -32000, 32000)); w.Write((short)Mathf.Clamp(p.y * 20000, -32000, 32000)); w.Write((short)Mathf.Clamp(p.z * 20000, -32000, 32000)); } w.Write(jpg.Length); w.Write(jpg); return ms.ToArray();
        }
        public static FacePic From(byte[] b)
        {
            using (var r = new BinaryReader(new MemoryStream(b)))
            {
                if (r.ReadByte() != 'R' || r.ReadByte() != 'W' || r.ReadByte() != 'F' || r.ReadByte() != 1) throw new Exception("not a face"); var f = new FacePic { name = r.ReadString() }; f.skin = new Color(r.ReadByte() / 255f, r.ReadByte() / 255f, r.ReadByte() / 255f);
                for (int i = 0; i < N; i++) f.pts[i] = new Vector3(r.ReadInt16() / 20000f, r.ReadInt16() / 20000f, r.ReadInt16() / 20000f); int n = r.ReadInt32(); if (n < 100 || n > 400000) throw new Exception("size"); f.jpg = r.ReadBytes(n); if (f.jpg.Length != n) throw new Exception("cut off"); f.hash = Hash(b); return f;
            }
        }
        static int Hash(byte[] b) { unchecked { int h = 17; for (int i = 0; i < b.Length; i += 7) h = h * 31 + b[i]; return h == 0 ? 1 : h; } }
        public int Id { get { if (hash == 0) hash = Hash(Bytes()); return hash; } }

        public Texture2D Photo { get { if (!tex) { tex = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; tex.LoadImage(jpg, false); } return tex; } }

        /* ---------- shared tables ---------- */
        static int[] tris, mir; static byte[] ring; static readonly float[] RingA = { 0, .45f, .85f, 1 };
        class Fit { public Vector2[] uv = new Vector2[N]; public Vector3[] at = new Vector3[N], front = new Vector3[N]; public Color[] col = new Color[N]; }
        static readonly Dictionary<string, Fit> fits = new Dictionary<string, Fit>();
        static bool Tables()
        {
            if (tris != null) return true; var ta = Resources.Load<TextAsset>("Fighters/faces"); if (!ta) return false;
            using (var r = new BinaryReader(new MemoryStream(ta.bytes))) { int L = r.ReadByte(); r.ReadBytes(L); int c = r.ReadInt32(); tris = new int[c]; for (int i = 0; i < c; i++) tris[i] = r.ReadUInt16(); ring = r.ReadBytes(N); mir = new int[N]; for (int i = 0; i < N; i++) mir[i] = r.ReadUInt16(); } return true;
        }
        static Fit FitOf(string id)
        {
            if (fits.TryGetValue(id, out var f)) return f; f = null; var ta = Resources.Load<TextAsset>("Fighters/fc_" + id);
            if (ta) using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
                {
                    f = new Fit(); int L = r.ReadByte(); r.ReadBytes(L); for (int i = 0; i < N; i++) f.uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); for (int i = 0; i < N; i++) f.at[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < N; i++) f.front[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); for (int i = 0; i < N; i++) f.col[i] = new Color(r.ReadByte() / 255f, r.ReadByte() / 255f, r.ReadByte() / 255f);
                }
            fits[id] = f; return f;
        }
        static readonly int[] Cheek = { 50, 101, 118, 205, 280, 330, 347, 425, 4, 5, 195, 151, 9, 108, 337 };

        // the photo's own soft colours (a small blurred copy that knows only the face)
        void Soften()
        {
            if (soft != null) return; var t = Photo; const int S = 48; softN = S; var px = t.GetPixels32(); int w = t.width, h = t.height; var c = new Color[S * S]; var m = new float[S * S];
            var inside = Mask(S); for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { if (inside[y * S + x] == 0) continue; int x0 = x * w / S, x1 = Mathf.Max(x0 + 1, (x + 1) * w / S), y0 = (S - 1 - y) * h / S, y1 = Mathf.Max(y0 + 1, (S - y) * h / S); float r = 0, g = 0, b = 0; int n = 0; for (int j = y0; j < y1; j += 2) for (int i = x0; i < x1; i += 2) { var q = px[j * w + i]; r += q.r; g += q.g; b += q.b; n++; } c[y * S + x] = new Color(r / n / 255, g / n / 255, b / n / 255); m[y * S + x] = 1; }
            // the face covers most of the photo. soft: blurred by about a tenth of it (the tone); fine: half as much (the light from one side)
            soft = Blur(c, m, S, S * .085f); fine = Blur(c, m, S, S * .042f);
        }
        static Color[] Blur(Color[] c, float[] m, int S, float sg)
        {
            var o = new Color[S * S]; int R = Mathf.Max(1, (int)(sg * 2.6f)); var kx = new float[R + 1]; for (int i = 0; i <= R; i++) kx[i] = Mathf.Exp(-i * i / (2 * sg * sg)); var t1 = new Color[S * S]; var m1 = new float[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { Color a = Color.clear; float s = 0; for (int i = -R; i <= R; i++) { int q = x + i; if (q < 0 || q >= S) continue; float k = kx[Mathf.Abs(i)] * m[y * S + q]; a += c[y * S + q] * k; s += k; } t1[y * S + x] = a; m1[y * S + x] = s; }
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { Color a = Color.clear; float s = 0; for (int i = -R; i <= R; i++) { int q = y + i; if (q < 0 || q >= S) continue; float k = kx[Mathf.Abs(i)]; a += t1[q * S + x] * k; s += m1[q * S + x] * k; } o[y * S + x] = s > 1e-4f ? a / s : new Color(.5f, .4f, .33f); } return o;
        }
        // which cells of an S x S grid over the photo are face
        byte[] Mask(int S)
        {
            var o = new byte[S * S]; for (int t = 0; t < tris.Length; t += 3)
            {
                Vector2 a = (Vector2)pts[tris[t]] * S, b = (Vector2)pts[tris[t + 1]] * S, c = (Vector2)pts[tris[t + 2]] * S; int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(S - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x))), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(S - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                float d = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (Mathf.Abs(d) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float px = x + .5f, py = y + .5f, u = ((px - a.x) * (c.y - a.y) - (py - a.y) * (c.x - a.x)) / d, v = ((b.x - a.x) * (py - a.y) - (b.y - a.y) * (px - a.x)) / d; if (u >= -.3f && v >= -.3f && u + v <= 1.3f) o[y * S + x] = 1; }
            }
            return o;
        }
        Color At(Color[] a, Vector2 p) { int x = Mathf.Clamp((int)(p.x * softN), 0, softN - 1), y = Mathf.Clamp((int)(p.y * softN), 0, softN - 1); return a[y * softN + x]; }
        static Color Mid(Color a, Color b) => new Color(Mathf.Sqrt(Mathf.Max(.02f, a.r) * Mathf.Max(.02f, b.r)), Mathf.Sqrt(Mathf.Max(.02f, a.g) * Mathf.Max(.02f, b.g)), Mathf.Sqrt(Mathf.Max(.02f, a.b) * Mathf.Max(.02f, b.b)));
        static float Lum(Color c) => c.r * .299f + c.g * .587f + c.b * .114f;
        static Color Median(List<Color> l) { var r = new List<float>(); var g = new List<float>(); var b = new List<float>(); foreach (var c in l) { r.Add(c.r); g.Add(c.g); b.Add(c.b); } r.Sort(); g.Sort(); b.Sort(); int k = l.Count / 2; return new Color(r[k], g[k], b[k]); }

        // measures the skin tone from cheeks, nose and forehead
        public void Measure() { Tables(); var l = new List<Color>(); var t = Photo; foreach (int i in Cheek) l.Add(t.GetPixelBilinear(pts[i].x, 1 - pts[i].y, 3)); skin = Median(l); soft = null; hash = 0; }

        // how the fighter's own skin has to be coloured to match this person
        public Color Tint(string id)
        {
            Tables(); var f = FitOf(id); if (f == null) return Color.white; var l = new List<Color>(); foreach (int i in Cheek) l.Add(f.col[i]); var c = Median(l);
            return new Color(Mathf.Clamp(skin.r / Mathf.Max(.02f, c.r), .35f, 1.9f), Mathf.Clamp(skin.g / Mathf.Max(.02f, c.g), .35f, 1.9f), Mathf.Clamp(skin.b / Mathf.Max(.02f, c.b), .35f, 1.9f));
        }

        // paints the head's picture for this fighter: own skin tone everywhere, the photo in the middle. size: 1024 or 2048
        public RenderTexture Bake(string id, Texture head, Texture mask, RenderTexture old, int size)
        {
            if (!Tables()) return null; var f = FitOf(id); var sh = Shader.Find("RoomWars/FaceBake"); if (f == null || !sh) return null; Soften();
            var rt = old; if (!rt || rt.width != size) { if (rt) rt.Release(); rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32) { useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Repeat, name = "face-" + id }; }
            rt.Create(); var tint = Tint(id); var mat = new Material(sh); mat.SetTexture("_MainTex", head); mat.SetTexture("_Mask", mask); mat.SetColor("_Tint", new Color(tint.r / 2, tint.g / 2, tint.b / 2, 1)); mat.SetTexture("_Photo", Photo);
            var was = RenderTexture.active; Graphics.Blit(head, rt, mat, 0);
            var v = new Vector3[N]; var uv = new Vector2[N]; var col = new Color[N]; var tone = new Color[N]; var skinB = new Color[N];
            // the two halves of a face are alike: where one is darker, that is the lamp, not the person, so they meet in the middle.
            // Then the whole face is brought to the fighter's light; beards and shadows under the brow stay
            for (int i = 0; i < N; i++) { tone[i] = Mid(At(soft, pts[i]), At(soft, pts[mir[i]])); skinB[i] = new Color(f.col[i].r * tint.r, f.col[i].g * tint.g, f.col[i].b * tint.b); }
            var ks = new List<float>(); foreach (int i in Cheek) ks.Add(Lum(skinB[i]) / Mathf.Max(.03f, Lum(tone[i]))); ks.Sort(); float G = ks[ks.Count / 2];
            for (int i = 0; i < N; i++)
            {
                v[i] = new Vector3(f.uv[i].x * 2 - 1, f.uv[i].y * 2 - 1, 0); uv[i] = new Vector2(pts[i].x, 1 - pts[i].y); Color p = At(fine, pts[i]), m = Mid(p, At(fine, pts[mir[i]])), b = skinB[i], t = tone[i];
                var side = new Color(Mathf.Clamp(m.r / Mathf.Max(.02f, p.r), .35f, 2.8f), Mathf.Clamp(m.g / Mathf.Max(.02f, p.g), .35f, 2.8f), Mathf.Clamp(m.b / Mathf.Max(.02f, p.b), .35f, 2.8f)); float r = Lum(b) / Mathf.Max(.03f, Lum(t)), q = G * Mathf.Pow(Mathf.Clamp(r / G, .4f, 2.5f), .35f);
                float H(float bc, float tc) => Mathf.Pow(Mathf.Clamp(bc / Mathf.Max(.03f, tc) / r, .6f, 1.65f), .8f); float keep = 1 - .6f * Mathf.Clamp01(Lum(side) - 1.55f);       // a very dark half is mostly noise: the clean skin below shows through
                col[i] = new Color(Mathf.Min(1, side.r * q * H(b.r, t.r) / 3), Mathf.Min(1, side.g * q * H(b.g, t.g) / 3), Mathf.Min(1, side.b * q * H(b.b, t.b) / 3), RingA[ring[i]] * keep);
            }
            var me = new Mesh { vertices = v, uv = uv, colors = col, triangles = tris }; RenderTexture.active = rt; if (mat.SetPass(1)) Graphics.DrawMeshNow(me, Matrix4x4.identity); RenderTexture.active = was; rt.GenerateMips();
            if (Application.isPlaying) { UnityEngine.Object.Destroy(me); UnityEngine.Object.Destroy(mat); } else { UnityEngine.Object.DestroyImmediate(me); UnityEngine.Object.DestroyImmediate(mat); } return rt;
        }

        static readonly int[] Stable = { 33, 133, 362, 263, 168, 6, 1, 61, 291, 152, 234, 454, 10, 199, 205, 425 };
        // the head bent to this person's proportions: returns moved vertices, or null
        public Vector3[] Shape(FighterData d)
        {
            var f = FitOf(d.id); if (f == null) return null;
            // line the two faces up (move, turn, size), then see how far each point still is from the fighter's
            Vector2 ma = Vector2.zero, mb = ma; float za = 0, zb = 0; foreach (int i in Stable) { ma += (Vector2)f.front[i]; mb += new Vector2(-pts[i].x, -pts[i].y); za += f.front[i].z; zb += -pts[i].z; } int n = Stable.Length; ma /= n; mb /= n; za /= n; zb /= n;
            float den = 0, c = 0, s = 0; foreach (int i in Stable) { var u = new Vector2(-pts[i].x, -pts[i].y) - mb; var v = (Vector2)f.front[i] - ma; den += u.sqrMagnitude; c += Vector2.Dot(u, v); s += u.x * v.y - u.y * v.x; } if (den < 1e-9f) return null; c /= den; s /= den; float size = Mathf.Sqrt(c * c + s * s);
            var D = new Vector3[N]; for (int i = 0; i < N; i++) { var u = new Vector2(-pts[i].x, -pts[i].y) - mb; var w = new Vector2(c * u.x - s * u.y, s * u.x + c * u.y) + ma; float z = (-pts[i].z - zb) * size + za; D[i] = new Vector3(Mathf.Clamp((w.x - f.front[i].x) * .9f, -.022f, .022f), Mathf.Clamp((w.y - f.front[i].y) * .9f, -.022f, .022f), Mathf.Clamp((z - f.front[i].z) * .6f, -.022f, .022f)); }
            var o = (Vector3[])d.verts.Clone(); int re = d.B("REye"), le = d.B("LEye"), mj = d.B("MJaw"), mt = d.B("MTongue"); float inMouth = f.at[13].z - .004f; Vector3 er = Avg(D, 33, 133, 159, 145), el = Avg(D, 362, 263, 386, 374), mo = Avg(D, 13, 14, 13, 14);
            foreach (int k in d.VertsOf("head"))
            {
                int b = d.mainBone[k]; var p = d.verts[k]; Vector3 dv; float best = 9; Vector3 near = Vector3.zero, sum = Vector3.zero; float sw = 0;
                for (int i = 0; i < N; i++) { float q = (p - f.at[i]).sqrMagnitude; if (q < best) { best = q; near = D[i]; } if (q < .0018f) { float w = Mathf.Exp(-q / (2 * .010f * .010f)); sum += D[i] * w; sw += w; } }
                dv = sw > 1e-6f ? sum / sw : near; float far = Mathf.Max(0, Mathf.Sqrt(best) - .006f); dv *= Mathf.Exp(-far * far / (2 * .018f * .018f));
                if (b == re) dv = er; else if (b == le) dv = el; else if ((b == mj || b == mt) && p.z < inMouth) dv = mo; o[k] = p + dv;
            }
            return o;
        }
        static Vector3 Avg(Vector3[] d, int a, int b, int c, int e) => (d[a] + d[b] + d[c] + d[e]) / 4;
        public static int[] Tris { get { Tables(); return tris; } }
    }
}
