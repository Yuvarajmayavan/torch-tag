// The scan screens. The host's phone shows the crest of the Seventh Door in a frame of light. A friend's phone looks for it: the
// finder snaps onto the crest, light rises out of the host's phone, a ring fills up, and both phones share one room.
// Everything around the crest is lines of light drawn here; nothing ever covers the crest itself, the camera has to read it.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    // lines, arcs and sheets of light, drawn fresh every frame in the units of the canvas
    public class LightLines : MaskableGraphic
    {
        readonly List<UIVertex> vs = new List<UIVertex>(6000); readonly List<int> ix = new List<int>(9000); UIVertex u = UIVertex.simpleVert; static Texture2D soft; readonly Vector2[] pts = new Vector2[200]; readonly Color[] cols = new Color[200]; int n;
        // across a line: a bright core and a glow that fades to nothing
        static Texture2D Soft { get { if (soft) return soft; const int N = 64; var px = new Color32[N * 2]; for (int x = 0; x < N; x++) { float d = Mathf.Abs((x + .5f) / N * 2 - 1), core = Mathf.Exp(-Mathf.Pow(d / .17f, 4)), glow = .40f * Mathf.Exp(-d * d / .11f), a = Mathf.Clamp01((core + glow * (1 - core)) * (1 - d * d)); px[x] = px[x + N] = new Color32(255, 255, 255, (byte)(a * 255)); } soft = new Texture2D(N, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "light line" }; soft.SetPixels32(px); soft.Apply(false, true); return soft; } }
        public override Texture mainTexture => Soft;
        public static LightLines Make(Transform parent, string name) { var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)); go.transform.SetParent(parent, false); var r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = Vector2.one * 100; var l = go.AddComponent<LightLines>(); l.raycastTarget = false; return l; }
        public void Begin() { vs.Clear(); ix.Clear(); }
        public void End() { SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh) { vh.Clear(); if (vs.Count > 0) vh.AddUIVertexStream(vs, ix); }
        void V(Vector2 p, float x, Color c) { u.position = p; u.uv0 = new Vector4(x, .5f, 0, 0); u.color = c; vs.Add(u); }
        void Two(int i) { ix.Add(i); ix.Add(i + 1); ix.Add(i + 2); ix.Add(i); ix.Add(i + 2); ix.Add(i + 3); }
        // w: how wide the bright core is
        public void Line(Vector2 a, Vector2 b, float w, Color ca, Color cb) { var d = b - a; float m = d.magnitude; if (m < .01f || vs.Count > 60000) return; var q = new Vector2(-d.y, d.x) * (w * 2.94f / m); int i = vs.Count; V(a - q, 0, ca); V(a + q, 1, ca); V(b + q, 1, cb); V(b - q, 0, cb); Two(i); }
        public void Line(Vector2 a, Vector2 b, float w, Color c) => Line(a, b, w, c, c);
        public void Sheet(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd) { int i = vs.Count; V(a, .5f, ca); V(b, .5f, cb); V(c, .5f, cc); V(d, .5f, cd); Two(i); }
        // a line through many points
        public void Start() { n = 0; } public void Add(Vector2 p, Color c) { if (n < pts.Length) { pts[n] = p; cols[n++] = c; } }
        public void Stroke(float w)
        {
            if (n < 2 || vs.Count > 60000) return; int i0 = vs.Count; for (int i = 0; i < n; i++) { var d = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)]; float m = Mathf.Max(.001f, d.magnitude); var q = new Vector2(-d.y, d.x) * (w * 2.94f / m); V(pts[i] - q, 0, cols[i]); V(pts[i] + q, 1, cols[i]); }
            for (int i = 0; i < n - 1; i++) { int k = i0 + i * 2; ix.Add(k); ix.Add(k + 1); ix.Add(k + 3); ix.Add(k); ix.Add(k + 3); ix.Add(k + 2); }
        }
        // degrees, 0 = right, against the clock. soft: its ends fade away
        public void Arc(Vector2 at, float r, float a0, float a1, float w, Color c, bool soften = false) { int k = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 5), 2, 90); Start(); for (int i = 0; i <= k; i++) { float q = i / (float)k, a = Mathf.Lerp(a0, a1, q) * Mathf.Deg2Rad; var cc = c; if (soften) cc.a *= Mathf.Sin(q * Mathf.PI); Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, cc); } Stroke(w); }
        // a round spark: bright in the middle, nothing at its edge
        public void Dot(Vector2 at, float r, Color c) { const int N = 14; int k = vs.Count; V(at, .5f, c); var e = c; var m = c; e.a = 0; m.a *= .82f; for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; V(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * .42f, .5f, m); } for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; V(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, .5f, e); } for (int i = 0; i < N; i++) { int j = (i + 1) % N, a = k + 1 + i, b = k + 1 + j; ix.Add(k); ix.Add(a); ix.Add(b); ix.Add(a); ix.Add(a + N); ix.Add(b + N); ix.Add(a); ix.Add(b + N); ix.Add(b); } }
    }

    public partial class Hud
    {
        static readonly Color ScanGold = new Color(1, .76f, .32f), ScanFire = new Color(1, .46f, .15f), ScanCream = new Color(1, .955f, .84f), ScanIce = new Color(.36f, .86f, 1), ScanNight = new Color(.022f, .030f, .085f);
        LightLines hostLight, findLight; int scanStep; Image hostHalo, findPic; Text findTag; RectTransform findPicBox; float seenK, lockK, lockV, hostSeen; bool wasSeen, wasDone; int turned; readonly Vector2[] onMark = new Vector2[4], window = new Vector2[4], home = new Vector2[4]; static Sprite crest; static Sprite Crest { get { if (!crest) { var t = Resources.Load<Texture2D>("rw_square"); crest = t ? TT.Spr(t) : TT.SWhite; } return crest; } }
        static Color A(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        /* ---------- the host's phone ---------- */
        void BuildCrest(Transform lt)
        {
            var c = new Vector2(.5f, .5f); markerGo = new GameObject("marker", typeof(RectTransform)); markerGo.transform.SetParent(lt, false); var r = markerGo.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(.75f, .5f); r.sizeDelta = Vector2.one * 520;
            hostHalo = Img(markerGo.transform, "halo", TT.SGlow, new Color(.25f, .35f, 1f, .5f), c, c, Vector2.zero, Vector2.one * 1500); hostLight = LightLines.Make(markerGo.transform, "light"); Img(markerGo.transform, "plate", TT.SWhite, ScanNight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); markerImg = Img(markerGo.transform, "m", Crest, Color.white, c, c, Vector2.zero, Vector2.one * 480);
        }
        // around the crest: 0 = the middle of the top, then with the clock
        static Vector2 Round(float u, float x, float y) { u = Mathf.Repeat(u, 1) * 8; if (u < 1) return new Vector2(u * x, y); if (u < 3) return new Vector2(x, y - (u - 1) * y); if (u < 5) return new Vector2(x - (u - 3) * x, -y); if (u < 7) return new Vector2(-x, -y + (u - 5) * y); return new Vector2(-x + (u - 7) * x, y); }
        // half: half the width of the crest on the screen. scan: how far a friend's phone is, 0 = nobody sees it
        void TickCrest(float half, float scan)
        {
            var l = hostLight; float t = Time.unscaledTime, dt = Time.unscaledDeltaTime, top = canvas.rect.height * .5f - 7; hostSeen = Mathf.MoveTowards(hostSeen, scan > 0 ? 1 : 0, dt * 3); seenK = scan > seenK ? Mathf.MoveTowards(seenK, scan, dt * 1.6f) : scan <= 0 ? Mathf.MoveTowards(seenK, 0, dt * 2) : seenK; var call = Color.Lerp(ScanIce, ScanGold, hostSeen);
            hostHalo.rectTransform.sizeDelta = Vector2.one * half * (5.2f + .25f * Mathf.Sin(t * 1.7f)); hostHalo.color = Color.Lerp(new Color(.24f, .34f, 1f, .46f), new Color(1f, .58f, .16f, .52f), hostSeen); l.Begin();
            // it calls the other phones: waves to both sides
            for (int k = 0; k < 5; k++) { float q = Mathf.Repeat(t * (.16f + .14f * hostSeen) + k * .2f, 1), r = half * (1.24f + q * 1.5f), a = Mathf.Sin(q * Mathf.PI) * (.34f + .3f * hostSeen), w = 5.5f - 3.5f * q, open = 30 - 9 * q; l.Arc(Vector2.zero, r, -open, open, w, A(call, a), true); l.Arc(Vector2.zero, r, 180 - open, 180 + open, w, A(call, a), true); }
            // the line around it, and two lights that run on it
            float x = half * 1.052f, y = Mathf.Min(x, top - 4); l.Start(); for (int i = 0; i <= 64; i++) l.Add(Round(i / 64f, x, y), A(ScanCream, .42f)); l.Stroke(1.8f);
            for (int c = 0; c < 2; c++) { float h = t * (.11f + .10f * hostSeen) + c * .5f; l.Start(); for (int i = 0; i <= 40; i++) { float q = i / 40f; l.Add(Round(h - .17f * (1 - q), x, y), A(Color.Lerp(c == 0 ? ScanFire : ScanIce, Color.white, q * q * .8f), q * q)); } l.Stroke(4.2f); }
            // a friend's phone has found it: the line fills with gold as their ring does
            if (seenK > .004f) for (int s = -1; s <= 1; s += 2) { l.Start(); for (int i = 0; i <= 48; i++) l.Add(Round(s * seenK * .5f * i / 48f, x, y), A(ScanGold, .95f)); l.Stroke(7); }
            // corners that breathe
            float b = half * (1.105f + .012f * Mathf.Sin(t * 2.3f)), by = Mathf.Min(b, top), len = half * .25f; for (int i = 0; i < 4; i++) { float sx = i == 0 || i == 3 ? -1 : 1, sy = i < 2 ? 1 : -1; var p = new Vector2(sx * b, sy * by); var cc = A(Color.Lerp(ScanCream, ScanGold, hostSeen), .95f); l.Line(p, p - new Vector2(sx * len, 0), 5, cc, A(cc, .25f)); l.Line(p, p - new Vector2(0, sy * len), 5, cc, A(cc, .25f)); }
            // small steps on both sides, like a ruler that measures the room
            for (int i = 0; i < 25; i++) { float q = Mathf.Repeat(i / 25f + t * .02f, 1), yy = (q * 2 - 1) * y * .78f, a = Mathf.Sin(q * Mathf.PI) * .5f, w = i % 5 == 0 ? 20 : 9; for (int s = -1; s <= 1; s += 2) l.Line(new Vector2(s * (b + 16), yy), new Vector2(s * (b + 16 + w), yy), 2, A(call, a)); }
            l.End();
        }
        // where the crest is on this phone, seen from its back camera, in metres: right, up, back. The phones share the place of
        // the camera, so without this every friend would be a hand's width off
        public Vector3 CrestOnPhone()
        {
            float dpi = RealDpi(), m = dpi > 0 ? .0254f / dpi : 0, w = m > 0 ? Screen.width * m : .15f, h = m > 0 ? Screen.height * m : .068f; if (w < .08f || w > .40f) { w = .15f; h = .068f; m = 0; } Vector2 at = new Vector2(w * .25f, 0); if (m > 0 && markerGo && canvas) at = (Vector2)canvas.InverseTransformPoint(markerGo.transform.position) / CanvasK * m;
            // the camera sits near the top corner of the back. Held with the top to the left, that is up on the left
            var cam = new Vector2(-(w * .5f + .003f - .023f), h * .5f + .002f - .019f); if (Screen.orientation == ScreenOrientation.LandscapeRight) cam = -cam; return new Vector3(at.x - cam.x, at.y - cam.y, -.008f);
        }

        /* ---------- a friend's phone ---------- */
        void BuildFinder(Transform lt)
        {
            alignGo = new GameObject("align", typeof(RectTransform)); alignGo.transform.SetParent(lt, false); var r = alignGo.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = Vector2.zero; findLight = LightLines.Make(alignGo.transform, "light"); findTag = Label(alignGo.transform, "", 54, ScanGold, new Vector2(.5f, .5f), Vector2.zero, new Vector2(620, 110)); findTag.supportRichText = true;
        }
        bool To(Vector3 p, out Vector2 q) { var v = g.cam.WorldToViewportPoint(p); var s = canvas.rect.size; q = new Vector2((v.x - .5f) * s.x, (v.y - .5f) * s.y); return v.z > .03f; }
        static float Ease(float k) { k = Mathf.Clamp01(k); return 1 - (1 - k) * (1 - k) * (1 - k); }
        void TickFinder(Mp mp)
        {
            var l = findLight; float t = Time.unscaledTime, dt = Mathf.Min(.05f, Time.unscaledDeltaTime), done = mp.Aligned ? Time.unscaledTime - mp.AlignedAt : -1; bool seen = done >= 0 || mp.MarkSeen; if (seen && !wasSeen && done < 0 && Sfx.I) { Sfx.I.Play("lockon", .35f); TT.Vibrate(15); } if (!seen) turned = -1; int step = seen && done < 0 ? Mathf.FloorToInt(mp.AlignProgress * 8) : 0; if (step > scanStep && Sfx.I) Sfx.I.Play("tick", .4f, .9f + .09f * step); scanStep = step;
            lockK = Mathf.Clamp01(Mathf.SmoothDamp(lockK, seen ? 1 : 0, ref lockV, seen ? .10f : .20f, 99, dt)); wasSeen = seen; var size = canvas.rect.size; float half = Mathf.Min(size.y * .285f, 320) * (1 + .016f * Mathf.Sin(t * 2.4f)), up = 52; home[0] = new Vector2(-half, half + up); home[1] = new Vector2(half, half + up); home[2] = new Vector2(half, -half + up); home[3] = new Vector2(-half, -half + up);
            // the four corners of the real crest, as this phone's camera sees them
            var P = mp.MarkPose; Vector3 X = P.rotation * Vector3.right, U = P.rotation * Vector3.up, Z = P.rotation * Vector3.forward, O = P.position; float s = Mp.SquareSize * .5f; bool ok = mp.MarkAt > 0; for (int i = 0; i < 4 && ok; i++) ok = To(O + (X * (i == 0 || i == 3 ? -1 : 1) + Z * (i < 2 ? 1 : -1)) * s * 1.13f, out onMark[i]);
            if (ok && seen && turned < 0) { float best = 1e9f; for (int k = 0; k < 4; k++) { float e = 0; for (int i = 0; i < 4; i++) e += (home[i] - onMark[(i + k) % 4]).sqrMagnitude; if (e < best) { best = e; turned = k; } } } float lk = ok ? lockK : 0; for (int i = 0; i < 4; i++) window[i] = Vector2.Lerp(home[i], ok ? onMark[(i + Mathf.Max(0, turned)) % 4] : home[i], lk);
            l.Begin(); float fade = done < 0 ? 1 : Mathf.Clamp01(1.7f - done), sx = size.x * .5f + 200, sy = size.y * .5f + 60;
            // the room gets a little darker around the window
            { var a = A(ScanNight, Mathf.Lerp(.50f, .34f, lk) * fade); var b = A(ScanNight, Mathf.Lerp(.30f, .20f, lk) * fade); Vector2 a0 = new Vector2(-sx, sy), a1 = new Vector2(sx, sy), a2 = new Vector2(sx, -sy), a3 = new Vector2(-sx, -sy); l.Sheet(a0, a1, window[1], window[0], a, a, b, b); l.Sheet(a1, a2, window[2], window[1], a, a, b, b); l.Sheet(a2, a3, window[3], window[2], a, a, b, b); l.Sheet(a3, a0, window[0], window[3], a, a, b, b); }
            var main = Color.Lerp(ScanCream, ScanGold, lk); if (done < .5f) for (int i = 0; i < 4; i++) { Vector2 p = window[i], n1 = window[(i + 1) % 4] - p, n0 = window[(i + 3) % 4] - p; float w = Mathf.Clamp(n1.magnitude * .011f, 2.2f, 6.5f); l.Line(p, p + n1, w * .3f, A(main, .38f * fade)); l.Line(p, p + n1 * .22f, w, A(main, fade), A(main, .2f * fade)); l.Line(p, p + n0 * .22f, w, A(main, fade), A(main, .2f * fade)); }
            // it searches: a line of light goes up and down
            float search = 1 - lk; if (search > .02f && done < 0)
            {
                float ph = t * 1.7f, q = .5f - .5f * Mathf.Cos(ph), dir = Mathf.Sin(ph); Vector2 lo = Vector2.Lerp(window[3], window[0], q), ro = Vector2.Lerp(window[2], window[1], q); var tail = Mathf.Clamp(q - Mathf.Sign(dir) * .20f * Mathf.Abs(dir), 0, 1); Vector2 lt = Vector2.Lerp(window[3], window[0], tail), rt = Vector2.Lerp(window[2], window[1], tail); l.Sheet(lo, ro, rt, lt, A(ScanIce, .26f * search), A(ScanIce, .26f * search), A(ScanIce, 0), A(ScanIce, 0)); l.Line(lo, ro, 3.2f, A(Color.Lerp(ScanIce, Color.white, .45f), .95f * search));
                // small crosses where it looks
                for (int i = 0; i < 9; i++) { float hx = Mathf.Repeat(Mathf.Sin(i * 12.9f + Mathf.Floor(t * .8f + i * .11f) * 7.7f) * 437.5f, 1), hy = Mathf.Repeat(Mathf.Sin(i * 78.2f + Mathf.Floor(t * .8f + i * .11f) * 3.1f) * 911.3f, 1), life = Mathf.Repeat(t * .8f + i * .11f, 1), a = Mathf.Sin(life * Mathf.PI) * .7f * search; var p = new Vector2(Mathf.Lerp(-half, half, .08f + .84f * hx), up + Mathf.Lerp(-half, half, .08f + .84f * hy)); float z = 9; l.Line(p - new Vector2(z, 0), p + new Vector2(z, 0), 1.6f, A(ScanCream, a)); l.Line(p - new Vector2(0, z), p + new Vector2(0, z), 1.6f, A(ScanCream, a)); }
            }
            findTag.gameObject.SetActive(lk > .5f && ok); if (ok && lk > .25f) Rise(l, mp, O, X, U, Z, s, Mathf.InverseLerp(.25f, 1, lk), mp.AlignProgress, done, t, fade); l.End();
            if (done >= 0 && !wasDone) TT.Vibrate(60); wasDone = done >= 0;
        }
        // light that stands on the crest: walls, rings that turn, sparks that climb. All of it has its real place in the room
        void Rise(LightLines l, Mp mp, Vector3 O, Vector3 X, Vector3 U, Vector3 Z, float s, float k, float prog, float done, float t, float fade)
        {
            To(O - X * s, out var e0); To(O + X * s, out var e1); To(O - Z * s, out var e2); To(O + Z * s, out var e3); float perM = Mathf.Max((e1 - e0).magnitude, (e3 - e2).magnitude) / (2 * s), unit = Mathf.Clamp(perM * .0011f, 1.4f, 8), left = done < 0 ? 1 : Mathf.Clamp01(1.25f - done * 1.25f), H = .034f * k * (1 + .06f * Mathf.Sin(t * 3)) * (done < 0 ? 1 : 1 + Ease(done * 1.5f) * 2.2f);
            // walls of light on its four edges
            for (int i = 0; i < 4; i++) { Vector3 a = O + (X * (i == 0 || i == 3 ? -1 : 1) + Z * (i < 2 ? 1 : -1)) * s * 1.13f, b = O + (X * (i == 0 || i == 1 ? 1 : i == 2 ? -1 : -1) + Z * (i == 0 ? 1 : i == 3 ? 1 : -1)) * s * 1.13f; if (!To(a, out var pa) || !To(b, out var pb) || !To(a + U * H, out var pc) || !To(b + U * H, out var pd)) continue; float g0 = (.20f + .16f * prog) * k * fade * (done < 0 ? 1 : left); l.Sheet(pa, pb, pd, pc, A(ScanGold, g0), A(ScanGold, g0), A(ScanFire, 0), A(ScanFire, 0)); l.Line(pa, pc, unit * .7f, A(ScanCream, .75f * k * left), A(ScanGold, 0)); }
            void Ring(float r, float h, float a0, float a1, float w, Color c, float a, bool soft = false) { int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 6), 2, 64); l.Start(); for (int i = 0; i <= n; i++) { float q = i / (float)n, an = Mathf.Lerp(a0, a1, q) * Mathf.Deg2Rad; if (!To(O + U * h + (X * Mathf.Sin(an) + Z * Mathf.Cos(an)) * r, out var p)) return; l.Add(p, A(c, a * (soft ? Mathf.Sin(q * Mathf.PI) : 1))); } l.Stroke(w); }
            if (left > 0)
            {
                // the ring that fills
                float r0 = .052f, h0 = .012f * k; Ring(r0, h0, 0, 360, unit * .9f, ScanCream, .22f * k * left); float full = 360 * Mathf.Clamp01(prog); if (full > 1) { Ring(r0, h0, 0, full, unit * 2.6f, ScanGold, k * left); float an = full * Mathf.Deg2Rad; if (To(O + U * h0 + (X * Mathf.Sin(an) + Z * Mathf.Cos(an)) * r0, out var hd)) { l.Dot(hd, unit * 15, A(ScanGold, .75f * k * left)); l.Dot(hd, unit * 6.5f, A(Color.white, k * left)); } }
                // rings that turn above and below it
                for (int i = 0; i < 12; i++) Ring(.061f, h0 + .010f * k, i * 30 + t * 38, i * 30 + 13 + t * 38, unit, ScanIce, .8f * k * left); for (int i = 0; i < 3; i++) Ring(.069f, .003f, i * 120 - t * 55, i * 120 + 70 - t * 55, unit * 1.3f, ScanFire, .75f * k * left, true); Ring(.044f, h0 + .024f * k, t * 90, t * 90 + 250, unit * .8f, ScanCream, .55f * k * left, true);
                for (int i = 0; i < 18; i++) { float a = i * 2.39996f + t * .25f, q = Mathf.Repeat(t * (.42f + .02f * (i % 5)) + i * .173f, 1), r = .034f + .022f * Mathf.Repeat(i * .618f, 1), h = q * .085f * k; var at = O + (X * Mathf.Sin(a) + Z * Mathf.Cos(a)) * r; if (To(at + U * h, out var p0) && To(at + U * (h + .007f + .006f * (1 - q)), out var p1)) l.Line(p0, p1, unit * .8f, A(i % 3 == 0 ? ScanIce : ScanGold, 0), A(i % 3 == 0 ? ScanIce : ScanCream, Mathf.Sin(q * Mathf.PI) * .9f * k * left)); }
            }
            // done: waves run out of the crest, one after the other, and a last flash of light
            if (done >= 0) { for (int i = 0; i < 6; i++) { float q = (done - i * .13f) / .95f; if (q <= 0 || q >= 1) continue; Ring(.05f + Ease(q) * .17f, .012f + .02f * q, 0, 360, unit * (3.6f - 2.2f * q), i % 3 == 0 ? ScanCream : i % 3 == 1 ? ScanGold : ScanIce, (1 - q) * (1 - q)); } float fl = Mathf.Clamp01(1 - done * 3.2f); if (fl > 0 && To(O, out var mid)) l.Dot(mid, perM * .16f, A(ScanCream, fl * .55f)); }
            // the number stands above it all
            if (To(O, out var tag)) { float hi = tag.y; for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8; if (To(O + (X * Mathf.Sin(a) + Z * Mathf.Cos(a)) * .070f, out var p)) hi = Mathf.Max(hi, p.y); } var lim = canvas.rect.size * .5f; tag = new Vector2(Mathf.Clamp(tag.x, -lim.x + 330, lim.x - 330), Mathf.Clamp(hi + 52, -lim.y + 300, lim.y - 90)); findTag.rectTransform.anchoredPosition = tag; findTag.text = done < 0 ? Mathf.RoundToInt(prog * 100) + "%" : "LOCKED"; findTag.color = A(done < 0 ? ScanGold : Color.white, k * fade); }
        }
    }
}
