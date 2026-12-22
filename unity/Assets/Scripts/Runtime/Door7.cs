// The seventh door: an old Chennai house door that stands in the player's own room during the story. Somebody knocks, it opens,
// and behind it is another place with its own depth: dust, light and a murungai tree. The same door is used in the films.
// The model is made by tools/stage/door.py, the tree by tools/stage/sprite.py.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace TorchTag
{
    public class Door7 : MonoBehaviour
    {
        public const float W = 1.10f, H = 2.12f; public static readonly Color Ember = new Color(1f, .43f, .14f), RedLight = new Color(1f, .07f, .03f), Gold = new Color(1f, .74f, .30f);
        public static Door7 I;                                  // the one in the player's room
        class Piece { public Mesh mesh; public Vector3 hinge; } static Piece[] pieces; static Texture2D wood, dust, tree, noise, patch;
        Transform body, leafL, leafR, hole, spill; Material m, holeM, spillM, seamM; MeshRenderer spillR; readonly List<Transform> seams = new List<Transform>(); AudioSource hum; Light lamp; bool real;
        float open, wantOpen, openV, show, wantShow, showT = 2.2f, shake, light, wantLight = 1, white, wantWhite, leaf, wantLeaf, souls = 1, wantSouls = 1, now, goldK, flick; Color tint = Ember, wantTint = Ember; float tintSpeed = 1.4f, hush, wantHush; bool quick;
        public bool Open => wantOpen > .5f; public float OpenK => open; public bool Here => show > .02f && wantShow > .5f || show > .5f; public Color Tint => Color.Lerp(tint, new Color(.95f, .11f, .035f), hush * .9f);
        // how much light comes out of it: through the open door, through the cracks, from the embers while it grows
        public float Pour { get { float o = Mathf.Clamp01(open); return show < .93f ? .5f * show * (1.02f - show) * 3 : light * (1 - .70f * hush) * (o * o + (1 - o) * (.09f + .3f * flick)) + white * .5f * o; } }
        public Vector3 Mid => transform.TransformPoint(0, 1.05f, 0); public Vector3 Foot => transform.position; public Vector3 In => transform.forward;

        static bool Load()
        {
            if (pieces != null) return true; var ta = Resources.Load<TextAsset>("Door/door7"); if (!ta) { Debug.LogError("Room Wars: no door"); return false; } wood = Resources.Load<Texture2D>("Door/wood"); dust = Resources.Load<Texture2D>("Door/dust"); tree = Resources.Load<Texture2D>("Door/tree"); if (wood) wood.wrapMode = TextureWrapMode.Repeat; if (dust) dust.wrapMode = TextureWrapMode.Repeat; if (tree) tree.wrapMode = TextureWrapMode.Clamp;
            using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
            {
                r.ReadBytes(4); var list = new Piece[3]; for (int k = 0; k < 3; k++)
                {
                    var p = list[k] = new Piece { hinge = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) }; int n = r.ReadInt32(), t = r.ReadInt32(); var v = new Vector3[n]; var no = new Vector3[n]; var c = new Color32[n];
                    for (int i = 0; i < n; i++) { v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * .0001f; no[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized; byte mt = r.ReadByte(), ao = r.ReadByte(); r.ReadByte(); c[i] = new Color32((byte)(mt * 85), ao, 0, 255); }
                    var ix = new int[t]; for (int i = 0; i < t; i++) ix[i] = r.ReadUInt16(); p.mesh = new Mesh { name = "door7-" + k, vertices = v, normals = no, colors32 = c, triangles = ix }; p.mesh.RecalculateBounds(); p.mesh.UploadMeshData(true);
                }
                pieces = list;
            }
            // soft mist that repeats, and the patch of light on the floor in front of an open door
            const int N = 128; var px = new Color32[N * N]; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float a = 0, w = .5f; for (int o = 0; o < 4; o++) { int f = 4 << o; a += w * Tile(x / (float)N * f, y / (float)N * f, f, o); w *= .5f; } byte b = (byte)(Mathf.Clamp01(a / .94f) * 255); px[y * N + x] = new Color32(b, b, b, 255); }
            noise = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "mist" }; noise.SetPixels32(px); noise.Apply(true, true);
            var pp = new Color32[64 * 128]; for (int y = 0; y < 128; y++) for (int x = 0; x < 64; x++) { float d = y / 127f, e = Mathf.Abs((x + .5f) / 32f - 1), soft = Mathf.Lerp(.10f, .75f, d), a = Mathf.Clamp01((1 - e) / soft); a = a * a * (3 - 2 * a) * Mathf.Pow(1 - d, 1.7f) * Mathf.Clamp01(d * 60 + .5f); pp[y * 64 + x] = new Color32(255, 255, 255, (byte)(a * 255)); }
            patch = new Texture2D(64, 128, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "door light" }; patch.SetPixels32(pp); patch.Apply(true, true); return true;
        }
        static float Rnd(int x, int y, int f, int o) { uint h = (uint)(((x % f + f) % f) * 374761393 + ((y % f + f) % f) * 668265263 + o * 974711); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
        static float Tile(float x, float y, int f, int o) { int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); return Mathf.Lerp(Mathf.Lerp(Rnd(i, j, f, o), Rnd(i + 1, j, f, o), u), Mathf.Lerp(Rnd(i, j + 1, f, o), Rnd(i + 1, j + 1, f, o), u), v); }

        public static Material HoleMat() { if (!Load()) return null; var s = Shader.Find("RoomWars/Within"); if (!s) return null; var h = new Material(s); h.SetTexture("_Tree", tree); h.SetTexture("_Dust", dust); h.SetTexture("_Noise", noise); return h; }
        // real: stands in the room (light on the real floor, sounds from its place). Otherwise it is part of a film
        public static Door7 Make(Transform parent, int layer, Material add, bool real)
        {
            if (!Load()) return null; var sh = Shader.Find("RoomWars/Door"); if (!sh) return null; var go = new GameObject("door7"); go.transform.SetParent(parent, false); var d = go.AddComponent<Door7>(); d.real = real; d.m = new Material(sh) { mainTexture = wood }; d.body = new GameObject("body").transform; d.body.SetParent(go.transform, false);
            Transform Part(int k) { var g = new GameObject("p" + k); g.transform.SetParent(d.body, false); g.transform.localPosition = pieces[k].hinge; g.AddComponent<MeshFilter>().sharedMesh = pieces[k].mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = d.m; r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return g.transform; }
            Part(0); d.leafL = Part(1); d.leafR = Part(2);
            // the opening: a sheet a little behind the leaves' hinge line, as large as the hole in the frame
            d.holeM = HoleMat(); d.hole = Sheet("hole", go.transform, d.holeM, new Vector3(-W / 2 - .03f, .02f, .075f), new Vector3(W / 2 + .03f, H + .03f, .075f)).transform;
            d.spillM = new Material(add) { mainTexture = patch }; var sm = new Mesh { name = "spill", vertices = new[] { new Vector3(-W / 2, .012f, -.12f), new Vector3(W / 2, .012f, -.12f), new Vector3(-1.25f, .012f, -2.7f), new Vector3(1.25f, .012f, -2.7f) }, uv = new[] { new Vector2(.12f, 0), new Vector2(.88f, 0), new Vector2(0, 1), new Vector2(1, 1) }, triangles = new[] { 0, 1, 2, 1, 3, 2 } }; var sp = new GameObject("spill"); sp.transform.SetParent(go.transform, false); sp.AddComponent<MeshFilter>().sharedMesh = sm; d.spillR = sp.AddComponent<MeshRenderer>(); d.spillR.sharedMaterial = d.spillM; d.spillR.shadowCastingMode = ShadowCastingMode.Off; d.spill = sp.transform;
            // light that comes through the cracks while it is shut
            d.seamM = new Material(add) { mainTexture = TT.Glow }; void Seam(Vector3 at, Vector2 size) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Kill(q.GetComponent<Collider>()); q.name = "seam"; q.transform.SetParent(go.transform, false); q.transform.localPosition = at; q.transform.localScale = new Vector3(size.x, size.y, 1); var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = d.seamM; r.shadowCastingMode = ShadowCastingMode.Off; d.seams.Add(q.transform); }
            Seam(new Vector3(0, 1.08f, -.052f), new Vector2(.035f, 2.6f)); Seam(new Vector3(0, .085f, -.10f), new Vector2(1.55f, .06f)); Seam(new Vector3(0, .02f, -.20f), new Vector2(1.7f, .34f)); d.seams[2].localRotation = Quaternion.Euler(90, 0, 0);
            if (real) { d.hum = go.AddComponent<AudioSource>(); d.hum.clip = Resources.Load<AudioClip>("Audio/hum"); d.hum.loop = true; d.hum.spatialBlend = 1; d.hum.rolloffMode = AudioRolloffMode.Linear; d.hum.minDistance = 1; d.hum.maxDistance = 12; d.hum.volume = 0; d.hum.playOnAwake = false; }
            TT.SetLayer(go, layer); d.Paint(); return d;
        }
        static GameObject Sheet(string n, Transform p, Material m, Vector3 a, Vector3 b)
        {
            // points in metres of the door itself: the shader needs to know where on the opening it paints
            var go = new GameObject(n); go.transform.SetParent(p, false); go.transform.localPosition = new Vector3(0, 0, a.z); var me = new Mesh { name = n, vertices = new[] { new Vector3(a.x, a.y, 0), new Vector3(b.x, a.y, 0), new Vector3(a.x, b.y, 0), new Vector3(b.x, b.y, 0) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; me.RecalculateBounds(); go.AddComponent<MeshFilter>().sharedMesh = me; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return go;
        }
        public static GameObject Sheet2(string n, Transform p, Material m, Vector3 a, Vector3 b) => Sheet(n, p, m, a, b);
        static void Kill(UnityEngine.Object o) { if (!o) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        void OnDestroy() { if (I == this) I = null; foreach (var x in new[] { m, holeM, spillM, seamM }) Kill(x); if (hole) Kill(hole.GetComponent<MeshFilter>().sharedMesh); if (spill) Kill(spill.GetComponent<MeshFilter>().sharedMesh); }

        /* ---------- in the player's room ---------- */
        // against the wall the player looks at, if the phone knows it, otherwise a few steps away. ready: it is simply there
        public static Door7 Stand(Game g, bool ready, float aside = 0)
        {
            End(); I = Make(null, 0, g.matAdd, true); if (!I) return null; var eye = g.Cam.transform.position; var f = g.Cam.transform.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; f.Normalize(); var d = Quaternion.Euler(0, aside, 0) * f; float room = g.floor.RoomDistance(eye, d), r = room < 1e6f ? Mathf.Clamp(room - .14f, 2.3f, 4.4f) : 3.6f; var turn = d;
            // the wall's own direction, from two more looks to the left and right
            if (room < 5) { var dl = Quaternion.Euler(0, -8, 0) * d; var dr = Quaternion.Euler(0, 8, 0) * d; float a = g.floor.RoomDistance(eye, dl), b = g.floor.RoomDistance(eye, dr); if (a < 7 && b < 7) { var wall = dr * b - dl * a; var n = Vector3.Cross(wall, Vector3.up).normalized; if (Vector3.Dot(n, d) < 0) n = -n; if (Vector3.Angle(n, d) < 32) turn = n; } }
            var p = eye + d * r; p.y = g.floor.Y; I.transform.SetPositionAndRotation(p, Quaternion.LookRotation(turn)); I.show = I.wantShow = ready ? 1 : 0; I.Paint(); return I;
        }
        public static void End() { if (I) { Kill(I.gameObject); I = null; } }
        // a direction the robots should not come from: they would stand behind the door
        public static bool Hides(Vector3 eye, Vector3 dir, float dist) { if (!I || !I.Here) return false; var d = I.transform.position - eye; d.y = 0; dir.y = 0; return dist > d.magnitude - .3f && Vector3.Angle(d, dir) < 17; }
        Vector3 At => transform.TransformPoint(0, 1.2f, -.1f);

        /* ---------- what it can do ---------- */
        public void Arrive(float seconds = 2.2f) { show = 0; wantShow = 1; showT = seconds; if (real && Sfx.I) Sfx.I.PlayAt("door_rise", At, 1); }
        public void Leave(float seconds = 1.6f) { wantShow = 0; showT = seconds; }
        // the same door at another place: it burns down here and grows there
        public static void Move(Vector3 foot, Vector3 into) { if (!I) return; I.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(into)); I.Snap(0, Gold); I.leaf = I.wantLeaf = 0; I.white = I.wantWhite = 0; }
        public void There() { show = wantShow = 1; Paint(); }
        // three knocks with the pauses of a person who has time
        public void Knock(int n = 3, float gap = .78f, float vol = 1) { knocks = n; knockT = 0; knockGap = gap; knockVol = vol; } int knocks; float knockT, knockGap, knockVol;
        void KnockNow() { shake = 1; flick = 1; if (real && Sfx.I) Sfx.I.PlayAt("knock", At, knockVol, UnityEngine.Random.Range(.97f, 1.03f)); else if (Sfx.I) Sfx.I.Play("knock", knockVol, UnityEngine.Random.Range(.97f, 1.03f)); TT.Vibrate(45); if (real && Fx.I) for (int i = 0; i < 3; i++) Fx.I.Smoke(transform.TransformPoint(UnityEngine.Random.Range(-.7f, .7f), 2.25f, -.16f), 1, .16f, new Color(.75f, .66f, .55f, .28f)); }
        public void Swing(bool on, bool fast = false) { if (on == wantOpen > .5f) return; wantOpen = on ? 1 : 0; quick = fast; if (Sfx.I) { string s = on ? "door_open" : fast ? "door_slam" : "door_shut"; if (real) Sfx.I.PlayAt(s, At, 1); else Sfx.I.Play(s, .9f); } }
        // while Vedha asks: the light behind the door sinks to a red glow, whatever it was before
        public void Hush(float k) { wantHush = k; }
        public void Paints(Color c, float speed = 1.4f) { wantTint = c; tintSpeed = speed; }
        public void Bright(float level, float blinding = 0) { wantLight = level; wantWhite = blinding; }
        // somebody walks into it: what is behind the opening is seen in it, instead of being covered by it
        public void Deep(bool on) { if (!holeM) return; holeM.SetFloat("_ZW", on ? 0 : 1); holeM.renderQueue = on ? 1990 : -1; }
        public void Sleepers(float k) { wantSouls = k; } public void Leaves(float k) { wantLeaf = k; }
        public void Snap(float o, Color c, float level = 1) { open = wantOpen = o; tint = wantTint = c; light = wantLight = level; Paint(); }

        void Update() { if (real) Tick(Time.deltaTime); }
        public void Tick(float dt)
        {
            now += dt; if (knocks > 0) { knockT -= dt; if (knockT <= 0) { knocks--; knockT = knockGap; KnockNow(); } }
            show = Mathf.MoveTowards(show, wantShow, dt / Mathf.Max(.1f, showT)); shake = Mathf.Max(0, shake - dt * 3.4f); flick = Mathf.Max(0, flick - dt * 2.4f);
            // the leaves are heavy: they start slowly, and stop softly (or fall shut)
            if (quick && wantOpen < .5f) { openV = Mathf.Min(openV, 0) - dt * 11; open += openV * dt; if (open <= 0) { if (openV < -.5f) { shake = 1; TT.Vibrate(60); if (real && Fx.I) Fx.I.Smoke(transform.TransformPoint(0, .1f, -.2f), 5, .3f, new Color(.7f, .62f, .52f, .3f)); } open = 0; openV = 0; quick = false; } } else open = Mathf.SmoothDamp(open, wantOpen, ref openV, wantOpen > .5f ? .75f : .5f, 9, dt);
            tint = Color.Lerp(tint, wantTint, 1 - Mathf.Exp(-dt * tintSpeed * 1.6f)); light = Mathf.MoveTowards(light, wantLight, dt * 1.1f); white = Mathf.MoveTowards(white, wantWhite, dt * .8f); leaf = Mathf.MoveTowards(leaf, wantLeaf, dt * .35f); souls = Mathf.MoveTowards(souls, wantSouls, dt * .6f); hush = Mathf.MoveTowards(hush, wantHush, dt * .75f); Paint();
            if (real) { float p = RoomShade.Night > .05f ? Pour * Mathf.Clamp01(RoomShade.Night * 2) : 0; bool lit = p > .04f; if (lit && !lamp) { lamp = new GameObject("lamp").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.transform.localPosition = new Vector3(0, 1.5f, -.35f); lamp.type = LightType.Point; lamp.range = 5.5f; lamp.shadows = LightShadows.None; lamp.renderMode = LightRenderMode.ForcePixel; lamp.cullingMask = 1; } if (lamp) { if (lamp.enabled != lit) lamp.enabled = lit; if (lit) { lamp.color = Tint; lamp.intensity = 2.6f * p; } } }
            if (hum) { float v = Here ? (.10f + .28f * open) * (Sfx.I ? Sfx.I.sfxVol : 1) : 0; if (Sfx.I && !Sfx.I.soundOn) v = 0; hum.volume = Mathf.MoveTowards(hum.volume, v, dt * .5f); hum.pitch = .82f + .12f * open; if (hum.volume > .003f && !hum.isPlaying) hum.Play(); else if (hum.volume <= .003f && hum.isPlaying) hum.Stop(); }
        }
        static readonly int ShowId = Shader.PropertyToID("_Show"), InnerId = Shader.PropertyToID("_Inner"), InnerKId = Shader.PropertyToID("_InnerK"), GapId = Shader.PropertyToID("_Gap"), InId = Shader.PropertyToID("_In"), BaseId = Shader.PropertyToID("_Base"), GlowId = Shader.PropertyToID("_Glow"), DeepId = Shader.PropertyToID("_Deep"), LevelId = Shader.PropertyToID("_Level"), SoulsId = Shader.PropertyToID("_Souls"), LeafId = Shader.PropertyToID("_Leaf"), WhiteId = Shader.PropertyToID("_White"), TintId = Shader.PropertyToID("_TintColor"), DimId = Shader.PropertyToID("_Dim");
        public void Dark(float k) { m.SetFloat(DimId, k); }
        void Paint()
        {
            float hu = hush * hush * (3 - 2 * hush); var tint = Color.Lerp(this.tint, new Color(.95f, .11f, .035f), hu * .92f); float light = this.light * (1 - .74f * hu); float o = Mathf.Clamp01(open), k = light * (1 + .05f * Mathf.Sin(now * 3.1f) + .03f * Mathf.Sin(now * 7.7f)) * (1 + flick * .8f), s = shake * Mathf.Sin(now * 62) * .55f; leafL.localRotation = Quaternion.Euler(0, -86 * o - s * .8f, 0); leafR.localRotation = Quaternion.Euler(0, 82 * o + s, 0); body.localPosition = new Vector3(0, 0, shake * Mathf.Sin(now * 71) * .003f);
            bool seen = show > .02f; if (body.gameObject.activeSelf != seen) body.gameObject.SetActive(seen); bool h = show > .93f; if (hole.gameObject.activeSelf != h) hole.gameObject.SetActive(h);
            m.SetFloat(ShowId, show); m.SetFloat(BaseId, transform.position.y); m.SetColor(InnerId, tint); m.SetFloat(InnerKId, k * (.05f + .95f * o) * (h ? 1 : 0)); var up = transform.up; m.SetVector(GapId, transform.TransformPoint(0, 1.05f, 0)); m.SetVector(InId, transform.forward);
            if (holeM) { holeM.SetColor(GlowId, tint); holeM.SetColor(DeepId, new Color(tint.r * .075f, tint.g * .045f, tint.b * .05f)); holeM.SetFloat(LevelId, k * 1.15f); holeM.SetFloat(SoulsId, souls); holeM.SetFloat(LeafId, leaf); holeM.SetFloat(WhiteId, white); }
            float sp = h ? o * o * k * .62f + white * .5f * o : 0; bool on = sp > .004f; if (spill.gameObject.activeSelf != on) spill.gameObject.SetActive(on); if (on) spillM.SetColor(TintId, TT.Lamp(tint, Mathf.Clamp01(sp) * (.70f - .40f * RoomShade.Night))); float se = h ? (1 - o) * (.55f + .1f * Mathf.Sin(now * 2.3f) + flick) * light : 0; bool sn = se > .01f && o < .06f; foreach (var q in seams) if (q.gameObject.activeSelf != sn) q.gameObject.SetActive(sn); if (sn) seamM.SetColor(TintId, TT.Lamp(tint, se * 1.2f, 1.35f));
        }
#if UNITY_EDITOR
        public void Check(float dt, int n) { for (int i = 0; i < n; i++) Tick(dt); }
#endif
    }
}
