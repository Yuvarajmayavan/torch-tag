// For somebody who plays SEVEN DOORS for the first time: one line that always says what to do now, and golden arrows on the ground along
// the way there. And the lesson before the first match: walk, shoot, take the key, run to the door. Both can be switched off or skipped.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public enum SdDo { None, Walk, Shoot, Key, Door, Gold, Guard, Stop, Won }

    public class SdGuide
    {
        readonly SevenDoors D; public SdDo What { get; private set; } public string Text { get; private set; } = ""; public int Metres { get; private set; } = -1; public int Step { get; private set; } = -1; public bool Lesson => Step >= 0; public SdKeyId? Point { get; private set; }
        Vector3 goal; readonly List<Vector3> way = new List<Vector3>(); float wayT, wayLen; Vector3 wayGoal; bool hasWay; int key = -1; float seen; SdMan who;
        const int N = 13; readonly Vector3[] v = new Vector3[N * 4]; readonly Color[] c = new Color[N * 4]; Mesh mesh; GameObject go; Material mat; float show; Color col; static Texture2D arrow;
        public SdGuide(SevenDoors d, Transform on, Material alpha)
        {
            D = d; mesh = new Mesh { name = "the way" }; mesh.MarkDynamic(); var u = new Vector2[N * 4]; var t = new int[N * 6]; for (int i = 0; i < N; i++) { int a = i * 4; u[a] = new Vector2(0, 0); u[a + 1] = new Vector2(1, 0); u[a + 2] = new Vector2(1, 1); u[a + 3] = new Vector2(0, 1); int b = i * 6; t[b] = a; t[b + 1] = a + 3; t[b + 2] = a + 2; t[b + 3] = a; t[b + 4] = a + 2; t[b + 5] = a + 1; }
            mesh.vertices = v; mesh.uv = u; mesh.colors = c; mesh.triangles = t; mesh.bounds = new Bounds(new Vector3(0, 2, 0), new Vector3(60, 12, 40)); go = new GameObject("the way"); go.transform.SetParent(on, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); mat = new Material(alpha) { mainTexture = Arrow }; r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; go.SetActive(false);
        }
        public bool Shown => show > .5f && way.Count > 0; public Vector3 Ahead(float m) { At2(m, D.Me.p, out var p); return p; }       // for the check: where the arrows lead
        public void End() { if (mesh) Object.Destroy(mesh); if (mat) Object.Destroy(mat); if (go) Object.Destroy(go); }
        // an arrow head with a soft light around it
        static Texture2D Arrow { get { if (arrow) return arrow; const int S = 96; var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "arrow" }; var p = new Color32[S * S]; for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float a = Mathf.Abs((x + .5f) / S * 2 - 1), b = (y + .5f) / S; float line = b - (.70f - a * .50f), d = Mathf.Max(Mathf.Abs(line) * .894f - .115f, a - .78f); float core = Mathf.Clamp01(.5f - d * S * .5f), edge = Mathf.Clamp01(1 - Mathf.Max(0, d) / .10f); edge *= edge * .62f; float k = core; p[y * S + x] = new Color(k, k, k, Mathf.Max(core, edge)); } t.SetPixels32(p); t.Apply(true, true); return arrow = t; } }

        /* ---------- the lesson ---------- */
        public static readonly Vector3 At = new Vector3(24.4f, 0, 3.3f), Foe = new Vector3(22.0f, 0, -1.5f); public const float Yaw = -136; public const int Door = 2;
        float stepT, turned, yaw0, walk0; bool told;
        public void Begin() { Step = -1; Next(); yaw0 = D.Yaw; walk0 = D.Walked; }
        public void Stop() { Step = -1; Point = null; What = SdDo.None; Text = ""; hasWay = false; wayT = 0; show = 0; }
        void Next()
        {
            Step++; stepT = 0; told = false; string s = Step == 0 ? "Left thumb walks. Right thumb looks." : Step == 1 ? "There is an enemy. Shoot him." : Step == 2 ? "He has dropped a key. Take it." : Step == 3 ? "Now follow the golden arrows. Run to the door." : "The door is open. The first team with four doors wins."; if (Voice.I) Voice.I.Say(4, s); if (Step > 0 && Step < 4) Sfx.I.Play("confirm", .7f, 1 + Step * .08f);
        }
        void Learn(float dt)
        {
            stepT += dt; var M = D.M; var me = D.Me; var foe = M.men[4]; Point = Step == 0 ? SdKeyId.Stick : Step == 1 ? SdKeyId.Fire : (SdKeyId?)null; turned += Mathf.Abs(Mathf.DeltaAngle(yaw0, D.Yaw)); yaw0 = D.Yaw;
            if (Step == 0) { Set(SdDo.Walk, "LEFT THUMB WALKS  \u00b7  RIGHT THUMB LOOKS", M.Door.Front, false); if (!foe.alive) Step = 1; else if (D.Walked - walk0 > 2 && turned > 20 && stepT > 2.5f || stepT > 13) Next(); }
            else if (Step == 1) { Set(SdDo.Shoot, stepT > 9 && !told ? "THE BUTTON WITH THE BULLET FIRES" : "SHOOT HIM", foe.p, false); if (!foe.alive) Next(); }
            else if (Step == 2) { SdKey k = M.keys.Count > 0 ? M.keys[0] : null; Set(SdDo.Key, "TAKE HIS KEY", k != null ? k.p : me.p, true); if (me.keys > 0) Next(); }
            else if (Step == 3) { Set(SdDo.Door, "RUN TO THE SHINING DOOR", M.Door.Front, true); if (M.score[me.team] > 0) { Next(); D.Opened4(); } }
            else { Set(SdDo.Won, stepT < 4.5f ? "THE FIRST TEAM WITH 4 DOORS WINS" : "IN A MATCH A DOOR NEEDS 5 KEYS", me.p, false); if (stepT > 4.5f && !told) { told = true; if (Voice.I) Voice.I.Say(4, "Each door needs five keys. Now the real match."); } if (stepT > 8.5f) D.Match(); }
        }

        /* ---------- what to do now ---------- */
        void Set(SdDo w, string s, Vector3 at, bool arrows) { if (w != What || (at - goal).sqrMagnitude > 1) wayT = Mathf.Min(wayT, 0); What = w; Text = s; goal = at; hasWay = arrows; }
        static readonly string[] stop = new string[8], guard = new string[8];
        void Choose()
        {
            var M = D.M; var me = D.Me; Point = null; if (M.phase != SdPhase.Play || !me.alive || me.lying || M.Door == null) { What = SdDo.None; Text = ""; hasWay = false; return; } var dr = M.Door;
            if (M.Last)
            {
                if (me.gold) { Set(SdDo.Door, "RUN TO THE SEVENTH DOOR", dr.Front, true); return; }
                foreach (var m in M.men) if (m.gold && m.alive) { who = m; if (m.team == me.team) Set(SdDo.Guard, guard[m.id] ?? (guard[m.id] = "GUARD " + D.NameOf(m)), m.p, (m.p - me.p).magnitude > 7); else Set(SdDo.Stop, stop[m.id] ?? (stop[m.id] = "STOP " + D.NameOf(m)), m.p, (m.p - me.p).magnitude > 7); return; }
                foreach (var k in M.keys) if (k.gold) { Set(SdDo.Gold, "TAKE THE GOLDEN KEY", k.p, true); return; } What = SdDo.None; Text = ""; hasWay = false; return;
            }
            if (me.keys > 0) { Set(SdDo.Door, "RUN TO THE DOOR", dr.Front, true); return; }
            // the nearest key that no friend is about to take (a false key looks like any other)
            SdKey b = null; float bd = 24; foreach (var k in M.keys) { if (k.fake && M.men[k.by].team == me.team) continue; float d = (k.p - me.p).magnitude + Mathf.Abs(k.p.y - me.p.y) * 3; if (d > 7) { bool friend = false; if (!k.Mine(me.id)) foreach (var m in M.men) if (m != me && m.team == me.team && m.Up && (m.p - k.p).magnitude + 2 < d) friend = true; if (friend) continue; } if (k.id == key) d -= 4; if (k.Mine(me.id)) d -= 14; if (d < bd) { bd = d; b = k; } }
            if (b != null) { key = b.id; Set(SdDo.Key, b.Mine(me.id) ? "TAKE YOUR KEY" : "TAKE THE KEY", b.p, true); return; } key = -1; seen = D.OnEnemy ? 2.5f : seen; Set(SdDo.Shoot, "SHOOT AN ENEMY  \u00b7  HE DROPS A KEY", dr.Front, seen <= 0 && (dr.Front - me.p).magnitude > 9);
        }

        public void Tick(float dt, bool on)
        {
            seen -= dt; if (Lesson) Learn(dt); else Choose(); if (!Lesson && !SdKeys.Way) hasWay = false; var me = D.Me; bool draw = on && hasWay && me.Up; wayT -= dt;
            if (draw && wayT <= 0) { wayT = .3f; if (D.S.W.Path(me.p, goal, way) < 0) way.Clear(); wayGoal = goal; }
            float l = 0; if (way.Count > 0) { var p = me.p; for (int i = 1; i < way.Count; i++) { l += (way[i] - p).magnitude; p = way[i]; } l += (wayGoal - p).magnitude; } wayLen = l; Metres = What == SdDo.None || What == SdDo.Won || What == SdDo.Walk || What == SdDo.Shoot ? -1 : Mathf.RoundToInt(hasWay && way.Count > 0 && l > .5f ? l : (goal - me.p).magnitude);
            draw &= way.Count > 0; show = Mathf.MoveTowards(show, draw ? 1 : 0, dt * 4); if (go.activeSelf != show > .01f) go.SetActive(show > .01f); if (show <= .01f) return; if (!draw) { mat.color = new Color(1, 1, 1, show); return; } mat.color = new Color(1, 1, 1, show); Lay();
        }
        // the arrows stand still in the street and glide slowly towards the goal; they begin a little before your feet
        void Lay()
        {
            var want = What == SdDo.Shoot ? new Color(.95f, .97f, 1, .60f) : What == SdDo.Stop ? new Color(1, .38f, .22f, .9f) : What == SdDo.Guard ? new Color(.35f, .70f, 1, .9f) : new Color(1, .70f, .12f, 1); col = Color.Lerp(col, want, .2f); var W = D.S.W; var me = D.Me; const float gap = 1.15f; float flow = Mathf.Repeat(Time.time * 1.5f, gap); int n = 0; float far = Mathf.Min(wayLen, 15);
            for (float dg = Mathf.Floor((wayLen - 1.2f) / gap) * gap + gap - flow; dg > .55f && n < N; dg -= gap)
            {
                float s = wayLen - dg; if (s < 1.1f) continue; if (s > far) break; At2(s - .40f, me.p, out var a); At2(s + .40f, me.p, out var b); var d = b - a; d.y = 0; if (d.sqrMagnitude < .01f) continue; d = d.normalized; a.y = W.Floor(a + Vector3.up * .25f, .3f, .05f, out _); b.y = W.Floor(b + Vector3.up * .25f, .3f, .05f, out _); float up = Mathf.Abs(a.y - b.y) > .06f ? .10f : .035f; a.y += up; b.y += up; var r = new Vector3(d.z, 0, -d.x) * .50f;
                float k = Mathf.SmoothStep(0, 1, (s - 1.1f) / 1.3f) * (1 - Mathf.SmoothStep(0, 1, (s - 9) / 6)) * Mathf.Clamp01((dg - .5f) * 2); var q = col; q.a *= k; int i = n++ * 4; v[i] = a - r; v[i + 1] = a + r; v[i + 2] = b + r; v[i + 3] = b - r; c[i] = c[i + 1] = c[i + 2] = c[i + 3] = q;
            }
            for (int i = n * 4; i < v.Length; i++) { v[i] = Vector3.zero; c[i] = Color.clear; } mesh.vertices = v; mesh.colors = c;
        }
        // the place on the way so many metres ahead
        void At2(float s, Vector3 from, out Vector3 p) { p = from; var a = from; for (int i = 1; i <= way.Count; i++) { var b = i < way.Count ? way[i] : wayGoal; float l = (b - a).magnitude; if (s <= l || i == way.Count) { p = l < .001f ? b : a + (b - a) * Mathf.Clamp01(s / l); return; } s -= l; a = b; } }
    }
}
