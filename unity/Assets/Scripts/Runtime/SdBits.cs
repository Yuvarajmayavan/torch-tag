// Small things that fly off the guns of the people in the street: empty shells, and the empty magazine somebody lets fall when he reloads.
// All of them together are one small mesh with one material, and it is only worked on while something is in the air or still lies there.
using UnityEngine;

namespace TorchTag
{
    public class SdBits
    {
        struct Bit { public bool on, rest; public Vector3 p, v, half, axis; public Quaternion q; public float spin, t, floor, life; public Color c; }
        const int Max = 20; readonly Bit[] b = new Bit[Max]; readonly Vector3[] v = new Vector3[Max * 24], n = new Vector3[Max * 24]; readonly Color[] c = new Color[Max * 24]; readonly Mesh mesh; readonly GameObject go; public readonly Material mat; int next; bool any, shown; readonly SdStreet S; float lit;
        static readonly Vector3[] Side = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        static readonly int AX = Shader.PropertyToID("_AX"), BX = Shader.PropertyToID("_BX"), AY = Shader.PropertyToID("_AY"), BY = Shader.PropertyToID("_BY"), AZ = Shader.PropertyToID("_AZ"), BZ = Shader.PropertyToID("_BZ"), Lamp = Shader.PropertyToID("_Lamp"), LampC = Shader.PropertyToID("_LampC");
        public static SdBits I;

        public SdBits(SdStreet s, Transform on)
        {
            S = s; go = new GameObject("bits"); go.transform.SetParent(on, false); mesh = new Mesh { name = "bits" }; mesh.MarkDynamic(); var t = new int[Max * 36]; for (int i = 0; i < Max; i++) for (int f = 0; f < 6; f++) { int k = i * 24 + f * 4, o = i * 36 + f * 6; t[o] = k; t[o + 1] = k + 1; t[o + 2] = k + 2; t[o + 3] = k; t[o + 4] = k + 2; t[o + 5] = k + 3; }
            mesh.vertices = v; mesh.normals = n; mesh.colors = c; mesh.triangles = t; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); mat = new Material(Shader.Find("RoomWars/SdGun")); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; go.SetActive(false); I = this;
        }
        public void Kill() { if (I == this) I = null; Object.Destroy(mesh); Object.Destroy(mat); if (go) Object.Destroy(go); }

        public void Shell(Vector3 p, Quaternion gun, Vector3 move, float wait, bool big) { var r = gun * Vector3.right; Put(new Bit { p = p, v = move + r * Random.Range(1.3f, 2.1f) + Vector3.up * Random.Range(1.0f, 1.9f) - gun * Vector3.forward * Random.Range(.1f, .5f), q = gun, half = big ? new Vector3(.009f, .009f, .030f) : new Vector3(.0055f, .0055f, .021f), c = big ? new Color(.62f, .16f, .10f, .5f) : new Color(.92f, .66f, .26f, .85f), axis = Random.onUnitSphere, spin = Random.Range(500, 1100), t = -wait, life = 2.2f }); }
        public void Magazine(Vector3 p, Quaternion q, Vector3 move, Vector3 half) => Put(new Bit { p = p, v = move * .6f, q = q, half = half, c = new Color(.13f, .135f, .145f, .5f), axis = q * Vector3.right, spin = Random.Range(40, 130), life = 5 });
        void Put(Bit x) { x.on = true; x.floor = S.W.Floor(x.p, .2f, .02f, out _); b[next] = x; next = (next + 1) % Max; any = true; }

        public void Tick(float dt)
        {
            if (!any) { if (shown) { shown = false; go.SetActive(false); } return; } any = false; int last = -1; for (int i = 0; i < Max; i++)
            {
                ref var x = ref b[i]; if (!x.on) continue; x.t += dt; if (x.t > x.life) { x.on = false; for (int k = i * 24; k < i * 24 + 24; k++) v[k] = Vector3.zero; continue; } any = true; if (x.t < 0) continue; last = i;
                if (!x.rest)
                {
                    x.v.y -= 9.8f * dt; x.p += x.v * dt; x.q = Quaternion.AngleAxis(x.spin * dt, x.axis) * x.q; float low = x.floor + Mathf.Min(x.half.x, x.half.y); if (x.p.y < low) { x.p.y = low; if (x.v.y < -1.1f) { x.v = new Vector3(x.v.x * .45f, -x.v.y * .32f, x.v.z * .45f); x.spin *= .6f; } else { x.rest = true; var f = x.q * Vector3.forward; f.y = 0; x.q = Quaternion.LookRotation(f.sqrMagnitude > .01f ? f : Vector3.forward, x.half.y > x.half.z ? Vector3.right : Vector3.up); if (x.half.y > x.half.z) x.q = Quaternion.LookRotation(Vector3.up, f.sqrMagnitude > .01f ? f : Vector3.forward); } }
                }
                float small = Mathf.Clamp01((x.life - x.t) * 4); for (int f = 0; f < 6; f++) { var a = Side[f]; var u = Side[(f + 2) % 6]; var w = Vector3.Cross(a, u); var nn = x.q * a; for (int k = 0; k < 4; k++) { var s = a + u * (k == 0 || k == 3 ? -1 : 1) + w * (k < 2 ? -1 : 1); int o = i * 24 + f * 4 + k; v[o] = x.p + x.q * (Vector3.Scale(s, x.half) * small); n[o] = nn; c[o] = x.c; } }
            }
            if (any && !shown) { shown = true; go.SetActive(true); lit = 0; } lit -= dt; if (lit <= 0 && last >= 0) { lit = .2f; var a = S.At(b[last].p + Vector3.up * .5f); var d = a.dir; if (d.y < .3f) { d.y = .3f; d = d.normalized; } mat.SetVector(AX, a.ax); mat.SetVector(BX, a.bx); mat.SetVector(AY, a.ay); mat.SetVector(BY, a.by); mat.SetVector(AZ, a.az); mat.SetVector(BZ, a.bz); mat.SetVector(Lamp, d); mat.SetColor(LampC, a.key); }
            mesh.vertices = v; mesh.normals = n; mesh.colors = c;
        }
    }
}
