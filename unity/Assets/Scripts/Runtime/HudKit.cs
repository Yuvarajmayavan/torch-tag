// The building blocks of the 0.7 look: cut-corner glass panels with a lit edge, sunset gradients (the poster's colours),
// icons, portraits, gun pictures, and small motions (a shine that runs over the main button, things that slide and pop in).
using System;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public enum Ico { Fire, Aim, Reload, Swap, Pause, Gear, Missions, Coin, Star, Lock, Bot, Health, Story, Waves, Duo, Shield, Target, Play, Back, Person, Gate, Core, Uplink, Boss, Home, Plus, Trash, Edit, Brush, Wrench, Trophy, Check }

    // colours an image from one side to the other
    public class Grad : BaseMeshEffect
    {
        public Color a = Color.white, b = Color.white; public bool vertical;
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return; var r = graphic.rectTransform.rect; var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++) { vh.PopulateUIVertex(ref v, i); float k = vertical ? (v.position.y - r.yMin) / Mathf.Max(1, r.height) : (v.position.x - r.xMin) / Mathf.Max(1, r.width); v.color = (Color)v.color * Color.Lerp(a, b, k); vh.SetUIVertex(v, i); }
        }
    }
    // a band of light that crosses a button now and then
    public class Shine : MonoBehaviour
    {
        public RectTransform band; public float every = 3.2f; float t;
        void Update() { if (!band) return; t += Time.unscaledDeltaTime; float w = ((RectTransform)transform).rect.width, k = (t % every) / .7f; band.anchoredPosition = new Vector2(k > 1 ? -9999 : Mathf.Lerp(-w * .7f, w * .7f, k), 0); }
    }
    // slides in from a side and fades when switched on
    public class SlideIn : MonoBehaviour
    {
        public Vector2 from; public float delay, len = .28f; Vector2 home; bool has; float t; CanvasGroup g;
        void OnEnable() { var r = (RectTransform)transform; if (!has) { home = r.anchoredPosition; has = true; g = GetComponent<CanvasGroup>(); if (!g) g = gameObject.AddComponent<CanvasGroup>(); } t = -delay; Set(0); }
        void Set(float k) { k = 1 - Mathf.Pow(1 - Mathf.Clamp01(k), 3); ((RectTransform)transform).anchoredPosition = home + from * (1 - k); g.alpha = k; }
        void Update() { if (t >= len) return; t += Time.unscaledDeltaTime; Set(t / len); }
    }

    public partial class Hud
    {
        static readonly Color Ink = new Color(.03f, .04f, .075f, .74f), Sun = new Color(1f, .69f, .2f), Rose = new Color(1f, .3f, .42f), Rim = new Color(1, 1, 1, .16f), Night = new Color(.07f, .03f, .05f);
        static readonly Vector2 Mid = new Vector2(.5f, .5f);
        static Sprite sPanel, sEdge; static readonly Sprite[] sIcon = new Sprite[32], sGun = new Sprite[12];
        static Sprite Sliced(string n) { var t = Resources.Load<Texture2D>(n); return t ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), Mid, 100, 0, SpriteMeshType.FullRect, Vector4.one * t.width * .3125f) : TT.SWhite; }
        public static Sprite SPanel => sPanel ? sPanel : sPanel = Sliced("rw_panel");
        public static Sprite SEdge => sEdge ? sEdge : sEdge = Sliced("rw_edge");
        static Sprite Cell(string n, int i, int cols, int rows) { var t = Resources.Load<Texture2D>(n); if (!t) return TT.SWhite; float w = t.width / (float)cols, h = t.height / (float)rows; return Sprite.Create(t, new Rect(i % cols * w, t.height - (i / cols + 1) * h, w, h), Mid, 100, 0, SpriteMeshType.FullRect); }
        public static Sprite Icon(Ico i) => sIcon[(int)i] ? sIcon[(int)i] : sIcon[(int)i] = Cell("rw_icons", (int)i, 8, 4);
        // the picture of whoever speaks: the real 3D crew (with your friends' faces, if you gave them any), or ORACLE's eye
        static Texture2D oracle; public static Texture FaceTex(int who) { if (who >= 0 && CastOf[who] != null) { var t = Portraits.Get(CastOf[who], FacePic.Get(SlotOf(CastOf[who]))); if (t) return t; } return oracle ? oracle : oracle = Resources.Load<Texture2D>("rw_oracle"); }
        static readonly string[] GunOrder = { "pistol", "magnum", "smg", "spectre", "rifle", "burst", "dmr", "lmg", "shotgun", "riot", "sniper", "goliath" };
        public static Sprite GunPic(string id) { int i = Mathf.Max(0, Array.IndexOf(GunOrder, id)); return sGun[i] ? sGun[i] : sGun[i] = Cell("rw_guns", i, 3, 4); }
        static void Gone(UnityEngine.Object o) { if (!o) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

        // a cut-corner glass panel with a thin lit edge
        static Text OneLine(Text t, int min = 18) { t.horizontalOverflow = HorizontalWrapMode.Overflow; float w = t.rectTransform.sizeDelta.x; while (t.fontSize > min && t.preferredWidth > w) t.fontSize--; return t; }
        Image Glass(Transform p, Vector2 anchor, Vector2 pos, Vector2 size, Color? fill = null, Color? edge = null)
        {
            var i = Img(p, "glass", SPanel, fill ?? Ink, anchor, anchor, pos, size); i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1.35f;
            var e = Img(i.transform, "edge", SEdge, edge ?? Rim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); e.type = Image.Type.Sliced; e.pixelsPerUnitMultiplier = 1.35f; return i;
        }
        Image Pic(Transform p, Sprite s, Color c, Vector2 anchor, Vector2 pos, float size) => Img(p, "ico", s, c, anchor, anchor, pos, Vector2.one * size);
        static Grad Fade(Graphic i, Color a, Color b, bool vertical = false) { var g = i.gameObject.AddComponent<Grad>(); g.a = a; g.b = b; g.vertical = vertical; return g; }
        Button Tap(Image bg, Action click, string sound = "tap")
        {
            bg.raycastTarget = true; bg.gameObject.AddComponent<Pop>(); var b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg; var cb = b.colors; cb.pressedColor = new Color(.72f, .72f, .72f); cb.fadeDuration = .05f; b.colors = cb;
            b.onClick.AddListener(() => { if (Sfx.I) Sfx.I.Play(sound, .8f); TT.Vibrate(12); click(); }); return b;
        }
        void AddShine(Image bg, float every = 3.2f)
        {
            bg.gameObject.AddComponent<RectMask2D>(); var b = Img(bg.transform, "shine", TT.SGlow, new Color(1, 1, 1, .5f), Mid, Mid, new Vector2(-9999, 0), new Vector2(150, bg.rectTransform.sizeDelta.y * 2.4f)); b.rectTransform.localRotation = Quaternion.Euler(0, 0, -18); var s = bg.gameObject.AddComponent<Shine>(); s.band = b.rectTransform; s.every = every;
        }
        // a round-cornered icon button for the top bar
        Image IconBtn(Transform p, Ico i, Vector2 anchor, Vector2 pos, float size, Action click) { var g = Glass(p, anchor, pos, Vector2.one * size, new Color(.03f, .04f, .075f, .6f)); Pic(g.transform, Icon(i), Color.white, Mid, Vector2.zero, size * .56f); Tap(g, click); return g; }
        static SlideIn Slide(Component c, Vector2 from, float delay = 0) { var s = c.gameObject.AddComponent<SlideIn>(); s.from = from; s.delay = delay; return s; }
#if UNITY_EDITOR
        public void CheckMissions(bool on) => ShowMissions(on); public void CheckModes(bool on) => ShowModes(on); public void CheckPause() { play.SetActive(true); pause.SetActive(true); pause.transform.SetAsLastSibling(); OpenPause(); }
        public void CheckTick(float dt) => TickStory(dt);
        public void CheckPlaces() { TickHome(0); if (mpLobby && mpLobby.activeSelf) TickLobby(g.Mp); }
        public Canvas CheckCanvas => canvas.GetComponent<Canvas>();
#endif
        static string Clock(float s) => Mathf.FloorToInt(s / 60) + ":" + Mathf.FloorToInt(s % 60).ToString("00");
    }
}
