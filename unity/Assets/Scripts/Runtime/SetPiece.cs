// A rendered place as real depth: one picture (or one per light) laid on a surface that has the place's own shape, so it
// moves like a room when the camera moves. The home garage and every film set are made of this (pictures by tools/stage).
using System.IO;
using UnityEngine;

namespace TorchTag
{
    public class SetPiece
    {
        public GameObject go; public Material m; public bool old; public Vector3 eye, look; public Quaternion turn;
        static readonly int KaId = Shader.PropertyToID("_Ka"), KbId = Shader.PropertyToID("_Kb"), BlurId = Shader.PropertyToID("_Blur"), DimId = Shader.PropertyToID("_Dim"), FlatId = Shader.PropertyToID("_Flat"), ExpId = Shader.PropertyToID("_Exp");

        public static SetPiece Make(string n, Transform rig)
        {
            var ta = Resources.Load<TextAsset>("Stage/" + n + "_d"); if (!ta) { Debug.LogError("Room Wars: no set " + n); return null; }
            using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
            {
                var s = new SetPiece { eye = new Vector3(0, 1.22f, -4.2f), look = new Vector3(0, 1.02f, 0) }; int w = r.ReadUInt16(); s.old = w != 0xFFFF; if (!s.old) w = r.ReadUInt16(); int h = r.ReadUInt16(); float tan = r.ReadSingle(), asp = r.ReadSingle();
                if (!s.old) { s.eye = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); s.look = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
                var sh = Shader.Find(s.old ? "RoomWars/Backdrop" : "RoomWars/Set"); if (!sh) { Debug.LogError("Room Wars: no shader for set " + n); return null; }
                var z = new float[w * h]; for (int i = 0; i < z.Length; i++) z[i] = r.ReadUInt16() / 1000f * 1.012f; byte[] mv = s.old ? r.ReadBytes(w * h) : null, ne = s.old ? r.ReadBytes(w * h) : null;
                // two more rings of points outside the picture: the floor and walls go on when the camera steps back. The first is a mirror
                // of the edge, the second only stretches it, far enough for the widest view (result of a match)
                int W = w + 4, H = h + 4; var v = new Vector3[W * H]; var uv = new Vector2[W * H]; var co = new Color32[W * H]; var eye = s.eye; var q = s.turn = Quaternion.LookRotation(s.look - s.eye);
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                    {
                        int i = Mathf.Clamp(y - 2, 0, h - 1) * w + Mathf.Clamp(x - 2, 0, w - 1); float u = x == 0 ? -1.4f : x == 1 ? -.35f : x == W - 2 ? 1.35f : x == W - 1 ? 2.4f : (x - 2) / (float)(w - 1), t0 = y == 0 ? -.8f : y == 1 ? -.35f : y == H - 2 ? 1.12f : y == H - 1 ? 1.95f : (y - 2) / (float)(h - 1), d0 = z[i];
                        float uu = x == 0 ? -.45f : x == W - 1 ? 1.45f : u, tt = y == 0 ? -.40f : y == H - 1 ? 1.20f : t0; var dir = q * new Vector3((u * 2 - 1) * tan * asp, (1 - t0 * 2) * tan, 1);
                        if (y >= H - 2 && dir.y < -.01f) d0 = Mathf.Min(d0, eye.y / -dir.y); v[y * W + x] = eye + dir * d0; uv[y * W + x] = new Vector2(uu, 1 - tt); if (s.old) co[y * W + x] = x < 2 || y < 2 || x > W - 3 || y > H - 3 ? new Color32(0, 0, 0, 255) : new Color32(mv[i], ne[i], 0, 255);
                    }
                w = W; h = H; var t = new int[(w - 1) * (h - 1) * 6]; int o = 0; for (int y = 0; y < h - 1; y++) for (int x = 0; x < w - 1; x++) { int i = y * w + x; t[o++] = i; t[o++] = i + 1; t[o++] = i + w; t[o++] = i + 1; t[o++] = i + w + 1; t[o++] = i + w; }
                var me = new Mesh { name = "stage-" + n, vertices = v, uv = uv, triangles = t }; if (s.old) me.colors32 = co; me.bounds = new Bounds(new Vector3(0, 0, 20), Vector3.one * 200); s.go = new GameObject("room-" + n); s.go.transform.SetParent(rig, false); s.go.AddComponent<MeshFilter>().sharedMesh = me; s.m = new Material(sh);
                Texture2D Tex(string k) { var x = Resources.Load<Texture2D>("Stage/" + n + k); if (x) x.wrapMode = TextureWrapMode.Mirror; else Debug.LogError("Room Wars: no picture " + n + k); return x; }
                if (s.old) { s.m.mainTexture = Tex("_c"); s.m.SetTexture("_Mid", Tex("_m")); s.m.SetTexture("_Far", Tex("_b")); } else foreach (var k in new[] { "A", "B" }) { string c = k.ToLowerInvariant(); s.m.SetTexture("_" + k, Tex("_" + c)); s.m.SetTexture("_" + k + "1", Tex("_" + c + "1")); s.m.SetTexture("_" + k + "2", Tex("_" + c + "2")); }
                s.m.SetVector("_Eye", eye); s.m.SetVector("_Fwd", q * Vector3.forward); var mr = s.go.AddComponent<MeshRenderer>(); mr.sharedMaterial = s.m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; return s;
            }
        }
        // ka, kb: how bright each of the two lights is (and its colour). flat: the surface goes flat while the camera is close to somebody
        public void Look(Color ka, Color kb, float exposure, float blur, float dim, float flat)
        {
            m.SetFloat(BlurId, blur); m.SetFloat(FlatId, flat); if (old) { m.SetFloat(DimId, 1 - (1 - dim) * Mathf.Clamp01(ka.maxColorComponent)); return; } float k = (1 - dim) * exposure; m.SetColor(KaId, ka); m.SetColor(KbId, kb); m.SetFloat(ExpId, k);
        }
        public void Destroy() { if (go) { var f = go.GetComponent<MeshFilter>(); if (f) Object.Destroy(f.sharedMesh); Object.Destroy(go); } if (m) Object.Destroy(m); }
    }
}
