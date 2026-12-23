// What lies over a film: black bars, the words that are spoken, big cards (title, interval, chapters), a small ring of light
// for the voice without a body, fingertips on the inside of the glass. Also used over the camera when a scene plays in the room.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject filmBox, cardBox, fmSkip; RectTransform fmLook; Image fmLookI; float fmLookK; Image fmBlack, fmTop, fmBottom, fmRing, fmGlow, cardBack, cardLine; Text fmName, fmText, fmCap, cardBig, cardSmall; RawImage cardPic; CanvasGroup cardG; float fmSkipT, fmBars, fmWord, fmCapT, cardT = -1, cardLen, fmRingK; string fmCapS = ""; bool fmOn, cardLogo;
        class Smudge { public Image tip, ring; public float t = -1; } readonly List<Smudge> tips = new List<Smudge>(); int tipN;
        static readonly Color[] SayColor = { Sun, new Color(1f, .66f, .90f), new Color(1f, .60f, .34f), new Color(.62f, 1f, .72f), new Color(1f, .27f, .22f), new Color(.80f, .80f, 1f), new Color(1f, .84f, .58f), new Color(1f, .5f, .4f), new Color(1f, .86f, .7f), new Color(1f, .86f, .6f) };
        // Vedha's light is a friendly blue as long as nobody knows its full name
        public static readonly Color Ice = new Color(.55f, .86f, 1f); public static Color ColorOf(int who) => who == 4 && !Story.VedhaRed ? Ice : who == 0 ? Sun : who > 0 && who < SayColor.Length ? SayColor[who] : Color.white;

        void BuildFilm()
        {
            filmBox = Panel("film", new Color(0, 0, 0, 0)); var t = filmBox.transform; var hit = filmBox.GetComponent<Image>(); if (!hit) hit = filmBox.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true; var b = filmBox.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(() => { if (Film.On) fmSkipT = 3.2f; else Story.NextLine(); });
            fmBlack = Img(t, "black", TT.SWhite, Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); fmGlow = Img(t, "glow", TT.SGlow, Color.clear, Mid, Mid, new Vector2(0, 40), new Vector2(900, 900)); fmRing = Img(t, "ring", TT.SRing, Color.clear, Mid, Mid, new Vector2(0, 40), new Vector2(330, 330)); for (int i = 0; i < 4; i++) { var s = new Smudge { ring = Img(t, "rp", TT.SRing, Color.clear, Mid, Mid, Vector2.zero, new Vector2(200, 200)), tip = Img(t, "tip", TipPic, Color.clear, Mid, Mid, Vector2.zero, new Vector2(196, 255)) }; tips.Add(s); }
            fmTop = Img(t, "top", TT.SWhite, Color.black, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero); fmBottom = Img(t, "bottom", TT.SWhite, Color.black, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero);
            fmName = Label(t, "", 27, Sun, new Vector2(.5f, 0), new Vector2(0, 143), new Vector2(1600, 36)); fmText = Label(t, "", 43, Color.white, new Vector2(.5f, 0), new Vector2(0, 68), new Vector2(2060, 112), TextAnchor.MiddleCenter, true); fmText.lineSpacing = .92f; fmCap = Label(t, "", 27, new Color(1, 1, 1, .9f), new Vector2(0, 0), new Vector2(560, 218), new Vector2(900, 40), TextAnchor.MiddleLeft);
            fmLookI = Pic(t, Icon(Ico.Back), Sun, Mid, Vector2.zero, 92); fmLook = fmLookI.rectTransform; fmLookI.enabled = false;
            var sk = Btn(t, "SKIP  >>", new Vector2(1, 1), new Vector2(-190, -78), new Vector2(230, 74), () => { if (Film.I) Film.I.Skip(); }); sk.fontSize = 26; fmSkip = sk.transform.parent.gameObject; fmSkip.SetActive(false); filmBox.SetActive(false);
            // cards lie over everything
            cardBox = new GameObject("card", typeof(RectTransform)); cardBox.transform.SetParent(canvas, false); Stretch(cardBox.GetComponent<RectTransform>()); cardG = cardBox.AddComponent<CanvasGroup>(); cardG.blocksRaycasts = false; cardG.interactable = false; var c = cardBox.transform; cardBack = Img(c, "back", TT.SWhite, Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); cardLine = Img(c, "line", TT.SGlow, Color.clear, Mid, Mid, Vector2.zero, new Vector2(1500, 14)); cardPic = Raw(c, null, Mid, Vector2.zero, new Vector2(1200, 200)); cardBig = Label(c, "", 132, Color.white, Mid, Vector2.zero, new Vector2(2300, 170)); cardSmall = Label(c, "", 40, Sun, Mid, Vector2.zero, new Vector2(2000, 60)); foreach (var x in new[] { cardBig, cardSmall }) x.horizontalOverflow = HorizontalWrapMode.Overflow; cardBox.SetActive(false);
        }
        // as large as a real fingertip on a phone
        static Sprite tipPic; static Sprite TipPic { get { if (tipPic) return tipPic; var x = Resources.Load<Texture2D>("Cards/tip"); return tipPic = x ? TT.Spr(x) : TT.SPlainDisc; } }
        static string Wide(string s) { if (string.IsNullOrEmpty(s)) return ""; var b = new System.Text.StringBuilder(); foreach (char ch in s) { b.Append(ch); b.Append('\u2009'); } return b.ToString(); }

        /* ---------- words ---------- */
        public void FilmStart() { fmBars = 0; fmSkipT = 0; fmWord = 9; fmCapT = 0; fmCapS = ""; fmCap.text = ""; fmName.text = fmText.text = ""; foreach (var s in tips) s.t = -1; fmRingK = 0; fmOn = true; FilmFrame(0, Film.On ? 1 : 0, 0); }
        public void FilmEnd() { fmOn = false; fmSkip.SetActive(false); if (cardLogo) FilmCardOff(); foreach (var s in tips) s.t = -1; }
        public void FilmWords(string who, string text, int id = -1) { if (text == null) { fmWord = Mathf.Max(fmWord, 100); return; } fmName.text = who; fmText.text = TwoLines(fmText, text); fmName.color = ColorOf(id); fmWord = 0; }
        // long words are cut near the middle, at the end of a sentence if there is one, never with one lonely word below
        static string TwoLines(Text t, string s)
        {
            t.text = s; float w = t.preferredWidth, room = t.rectTransform.sizeDelta.x * .97f; if (t.horizontalOverflow == HorizontalWrapMode.Wrap) { var q = t.GetGenerationSettings(Vector2.zero); q.horizontalOverflow = HorizontalWrapMode.Overflow; q.generationExtents = new Vector2(20000, 200); w = t.cachedTextGeneratorForLayout.GetPreferredWidth(s, q) / t.pixelsPerUnit; } if (w <= room || w > room * 1.96f) return s; int best = -1; float bd = 1e9f; for (int i = 1; i < s.Length - 1; i++) { if (s[i] != ' ') continue; float d = Mathf.Abs(i / (float)s.Length - .5f) * s.Length; char p = s[i - 1]; if (p == '.' || p == '?' || p == '!') d -= s.Length * .16f; else if (p == ',' || p == ':') d -= s.Length * .07f; if (d < bd) { bd = d; best = i; } } return best < 0 ? s : s.Substring(0, best) + "\n" + s.Substring(best + 1);
        }
        public void FilmCaption(string s) { fmCapS = s; fmCapT = .001f; fmCap.text = ""; }
        public void GlassTap(float x, float y)
        {
            var s = tips[tipN = (tipN + 1) % tips.Count]; s.t = 0; var r = canvas.rect.size; var p = new Vector2(x * r.x, y * r.y); s.tip.rectTransform.anchoredPosition = p; s.tip.rectTransform.localRotation = Quaternion.Euler(0, 0, Random.Range(-16f, 16f)); s.ring.rectTransform.anchoredPosition = p;
        }
        // black: 0..1 over the picture, ring: how loud the voice without a body is
        public void FilmFrame(float dt, float black, float ring)
        {
            fmBars = Mathf.MoveTowards(fmBars, fmOn ? 1 : 0, dt * 2.6f); float h = 172 * Mathf.SmoothStep(0, 1, Mathf.Max(fmBars, black)); fmTop.rectTransform.sizeDelta = new Vector2(400, h * .56f * 2); fmBottom.rectTransform.sizeDelta = new Vector2(400, h * 2); fmBlack.color = new Color(0, 0, 0, black); fmBlack.enabled = black > .001f;
            fmWord += dt; float a = fmWord > 90 ? Mathf.Clamp01(1 - (fmWord - 100) * 5) : Mathf.Clamp01(fmWord * 6); fmText.color = new Color(1, 1, 1, a); var nc = fmName.color; nc.a = a; fmName.color = nc;
            // the caption is typed, stays, and goes
            if (fmCapT > 0) { fmCapT += dt; int n = Mathf.Clamp((int)((fmCapT - .5f) * 24), 0, fmCapS.Length); if (fmCap.text.Length != n) fmCap.text = fmCapS.Substring(0, n); fmCap.color = new Color(1, 1, 1, .9f * Mathf.Clamp01((4.6f - fmCapT) * 2)); if (fmCapT > 5) fmCapT = 0; }
            fmRingK = Mathf.MoveTowards(fmRingK, ring > 0 ? 1 : 0, dt * 2.4f); fmRing.enabled = fmGlow.enabled = fmRingK > .001f; if (fmRingK > 0) { float o = fmRingK * fmRingK * (3 - 2 * fmRingK), k = .55f + ring * .6f; var c = ColorOf(4); fmRing.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(k) * o); fmGlow.color = new Color(c.r, c.g, c.b, .10f * k * o); fmRing.rectTransform.localScale = new Vector3(1, Mathf.Lerp(.04f, 1, o), 1) * (1 + ring * .07f); }
            foreach (var s in tips) { if (s.t < 0) { s.tip.enabled = s.ring.enabled = false; continue; } s.t += dt; s.tip.enabled = s.ring.enabled = true; float press = Mathf.Clamp01(s.t / .05f), fog = Mathf.Clamp01((2.6f - s.t) / 2.2f); s.tip.color = new Color(.86f, .90f, .96f, .78f * press * fog * fog); s.tip.rectTransform.localScale = Vector3.one * (1.12f - .12f * press); float q = Mathf.Clamp01(s.t / .7f); s.ring.color = new Color(.9f, .95f, 1, .38f * (1 - q)); s.ring.rectTransform.localScale = Vector3.one * (.5f + q * 2.6f); if (s.t > 2.7f) s.t = -1; }
            // the scene is somewhere else: a golden arrow at the edge says where to turn
            { Vector3 at = default; bool away = fmOn && !Film.On && Story.LookAt is Vector3 q && Outside(g.Cam, at = q, out _); fmLookK = Mathf.MoveTowards(fmLookK, away ? 1 : 0, dt * (away ? 1.6f : 5)); fmLookI.enabled = fmLookK > .01f; if (away) { Outside(g.Cam, at, out var d); var size = canvas.rect.size; float rx = size.x * .5f - 170, ry = size.y * .5f - 230, k = Mathf.Min(rx / Mathf.Max(.001f, Mathf.Abs(d.x)), ry / Mathf.Max(.001f, Mathf.Abs(d.y))); fmLook.anchoredPosition = d * (k + 14 * Mathf.Sin(Time.unscaledTime * 5)); fmLook.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 180); } if (fmLookK > 0) fmLookI.color = new Color(Sun.r, Sun.g, Sun.b, fmLookK * (.75f + .25f * Mathf.Sin(Time.unscaledTime * 5))); }
            fmSkipT = Mathf.Max(0, fmSkipT - dt); bool sk = fmSkipT > 0 && Film.On; if (fmSkip.activeSelf != sk) fmSkip.SetActive(sk);
        }

        // is this place outside the picture, and on which side
        bool Outside(Camera cam, Vector3 p, out Vector2 d) { var vp = cam.WorldToViewportPoint(p); var size = canvas.rect.size; d = new Vector2((vp.x - .5f) * size.x, (vp.y - .5f) * size.y); if (vp.z < 0) d = -d; if (d.sqrMagnitude < 1e-4f) d = Vector2.right; d.Normalize(); if (Mathf.Abs(d.y) > .8f && vp.z < 0) { d = new Vector2(d.x < 0 ? -.8f : .8f, d.y * .2f).normalized; } return vp.z < 0 || vp.x < .12f || vp.x > .88f || vp.y < -.1f || vp.y > 1.1f; }

        /* ---------- cards ---------- */
        // big letters, small letters, and a picture (the logo, or Tamil words). back: the card has its own black
        public void FilmCard(string big, string small, string picture, float seconds, bool back = false)
        {
            var tx = picture != null ? Resources.Load<Texture2D>(picture == "rw_logo" ? picture : "Cards/" + picture) : null; cardLogo = picture == "rw_logo"; bool last = picture == "card_last"; cardPic.enabled = tx; cardPic.texture = tx; cardBig.fontSize = last ? 64 : big != null && big.Length > 14 ? 96 : 132; cardBig.text = Wide(big); cardSmall.text = Wide(small); cardBack.color = back ? Color.black : Color.clear; cardBack.enabled = back;
            if (tx) { float w = cardLogo ? 1360 : last ? 1500 : 760; cardPic.rectTransform.sizeDelta = new Vector2(w, w * tx.height / tx.width); } cardPic.rectTransform.anchoredPosition = new Vector2(0, cardLogo ? 190 : last ? 60 : -96); cardBig.rectTransform.anchoredPosition = new Vector2(0, last ? -70 : tx ? 46 : 30); cardSmall.rectTransform.anchoredPosition = new Vector2(0, cardLogo ? -150 : -84); cardLine.rectTransform.anchoredPosition = new Vector2(0, tx && !cardLogo && !last ? -28 : -36); cardLine.enabled = !cardLogo && !last; cardT = 0; cardLen = seconds; cardBox.SetActive(true); cardBox.transform.SetAsLastSibling(); TickCard(0);
        }
        public void FilmCardOff() { cardT = -1; cardBox.SetActive(false); } public bool CardOn => cardT >= 0;
#if UNITY_EDITOR
        public void CheckCard(float dt) => TickCard(dt);
#endif
        void TickCard(float dt)
        {
            if (cardT < 0) return; cardT += dt; float o = Mathf.Clamp01((cardLen - cardT) / .55f), i = Mathf.Clamp01(cardT / .16f), z = 1 + .16f * Mathf.Pow(1 - Mathf.Clamp01(cardT / .28f), 3) + cardT * .009f; cardG.alpha = o; float s = Mathf.Clamp01((cardT - .55f) / .5f); cardBig.color = new Color(1, 1, 1, i); cardSmall.color = new Color(Sun.r, Sun.g, Sun.b, s); cardPic.color = new Color(1, 1, 1, cardLogo ? i : Mathf.Clamp01((cardT - .35f) / .6f)); cardBig.rectTransform.localScale = Vector3.one * z; cardPic.rectTransform.localScale = Vector3.one * (cardLogo ? z : 1 + cardT * .006f); cardLine.color = new Color(1f, .42f, .16f, .85f * i); cardLine.rectTransform.localScale = new Vector3(Mathf.SmoothStep(0, 1, Mathf.Clamp01(cardT / .7f)), 1, 1); if (cardT >= cardLen) FilmCardOff();
        }
    }
}
