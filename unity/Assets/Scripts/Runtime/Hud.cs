// All screens, built in code with uGUI: menu, floor scan, in-game HUD (few words), pause and game over.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud : MonoBehaviour
    {
        Game g; Font font, fontSemi;
        RectTransform canvas;
        static readonly Color Cyan = new Color(.3f, .9f, 1f), Gold = new Color(1f, .78f, .28f), Red = new Color(1f, .25f, .3f), Dim = new Color(1, 1, 1, .55f);

        GameObject menu, scan, play, pause, over, scope, msg;
        Text scanText, msgText, fpsText; Image scanRing;
        readonly Image[] statFill = new Image[4]; readonly float[] statTo = new float[4];
        readonly System.Collections.Generic.List<CanvasGroup> fading = new System.Collections.Generic.List<CanvasGroup>();
        float fpsAcc; int fpsN;

        public void Init(Game game, Font f, Font fs)
        {
            g = game; font = f; fontSemi = fs ? fs : f;
            if (Application.isPlaying && !FindObjectOfType<EventSystem>())
            {
                var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>();
            }
            var cgo = new GameObject("HUD"); cgo.transform.SetParent(transform, false);
            var cv = cgo.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 10; cv.pixelPerfect = false;
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(WideMin, 1080); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            cgo.AddComponent<GraphicRaycaster>();
            canvas = cgo.GetComponent<RectTransform>();

            // damage vignette and scope sit under everything
            vignette = Img(canvas, "dmg", TT.SVignette, Red, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); vignette.raycastTarget = false; vignette.color = new Color(1, .1f, .15f, 0);
            scope = new GameObject("scope", typeof(RectTransform)); scope.transform.SetParent(canvas, false); Stretch(scope.GetComponent<RectTransform>());
            var sv = Img(scope.transform, "scopeVig", TT.SVignette, new Color(0, 0, 0, .92f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); sv.raycastTarget = false;
            Img(scope.transform, "h", TT.SWhite, new Color(0, 0, 0, .8f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(900, 3)).raycastTarget = false;
            Img(scope.transform, "v", TT.SWhite, new Color(0, 0, 0, .8f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(3, 900)).raycastTarget = false;
            Img(scope.transform, "dot", TT.SGlow, Red, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(14, 14)).raycastTarget = false;
            scope.SetActive(false);

            BuildPlay(); BuildMenu(); BuildStory(); BuildUpdate(); BuildScan(); BuildPause(); BuildOver(); BuildMp(); BuildDamage(); BuildFront();
            profile.transform.SetAsLastSibling(); loading.transform.SetAsLastSibling();
            msg = Panel("msg", new Color(0, 0, 0, .75f)); msgText = Label(msg.transform, "", 40, Color.white, new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(1400, 300));
            Btn(msg.transform, "OK", new Vector2(.5f, .5f), new Vector2(0, -150), new Vector2(360, 110), () => msg.SetActive(false), true);
            msg.SetActive(false);
            fpsText = Label(canvas, "", 26, Dim, new Vector2(0, 1), new Vector2(330, -30), new Vector2(640, 40), TextAnchor.MiddleLeft); fpsText.gameObject.SetActive(Settings.ShowFps);
            Show("menu");
        }

        // the screens need this much width; on a phone that is less wide everything gets a little smaller instead of falling off
        const float WideMin = 2240;
        public static float CanvasK => Mathf.Max(WideMin / Mathf.Max(1, Screen.width), 1080f / Mathf.Max(1, Screen.height));

        /* ---------- builders ---------- */
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        Image Img(Transform p, string n, Sprite s, Color c, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(p, false);
            var r = go.GetComponent<RectTransform>(); r.anchorMin = aMin; r.anchorMax = aMax; r.anchoredPosition = pos;
            if (aMin == aMax) r.sizeDelta = size; else { r.offsetMin = pos; r.offsetMax = -pos; if (pos == Vector2.zero) r.offsetMin = r.offsetMax = Vector2.zero; }
            var i = go.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = false;
            return i;
        }
        Text Label(Transform p, string t, int size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor al = TextAnchor.MiddleCenter, bool semi = false)
        {
            var go = new GameObject("t", typeof(RectTransform)); go.transform.SetParent(p, false);
            var r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = anchor; r.anchoredPosition = pos; r.sizeDelta = box;
            var x = go.AddComponent<Text>(); x.font = semi ? fontSemi : font; x.fontSize = size; x.color = c; x.alignment = al; x.text = t; x.raycastTarget = false;
            x.horizontalOverflow = HorizontalWrapMode.Wrap; x.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .6f); sh.effectDistance = new Vector2(2, -2);
            return x;
        }
        Text Btn(Transform p, string t, Vector2 anchor, Vector2 pos, Vector2 size, Action click, bool primary = false)
        {
            var bg = Glass(p, anchor, pos, size, primary ? Color.white : new Color(.05f, .065f, .11f, .84f), primary ? new Color(1, 1, 1, .55f) : new Color(1, 1, 1, .2f));
            if (primary) { Fade(bg, Sun, Rose); if (size.x > 330) AddShine(bg); }
            Tap(bg, click, primary ? "confirm" : "tap");
            var x = Label(bg.transform, t, primary ? 44 : 34, primary ? Night : Color.white, new Vector2(.5f, .5f), Vector2.zero, size);
            if (primary) Gone(x.GetComponent<Shadow>());
            return x;
        }
        GameObject Panel(string n, Color bg)
        {
            var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(canvas, false); var r = go.GetComponent<RectTransform>(); Stretch(r);
            go.AddComponent<CanvasGroup>();
            // buttons keep clear of the camera hole; the background still fills the whole screen
            float k = CanvasK, side = Application.isPlaying ? Mathf.Clamp(Mathf.Max(Screen.safeArea.xMin, Screen.width - Screen.safeArea.xMax) * k, 0, 130) : 0; r.offsetMin = new Vector2(side, 0); r.offsetMax = new Vector2(-side, 0);
            if (bg.a > 0) { var i = Img(go.transform, "bg", TT.SWhite, bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); i.rectTransform.offsetMin = new Vector2(-side - 4, -4); i.rectTransform.offsetMax = new Vector2(side + 4, 4); }
            return go;
        }

        void BuildScan()
        {
            scan = Panel("scan", new Color(0, 0, 0, 0));
            scanRing = Img(scan.transform, "ring", TT.SRing, Sun, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(300, 300));
            scanRing.type = Image.Type.Filled; scanRing.fillMethod = Image.FillMethod.Radial360; scanRing.fillOrigin = 2; Pic(scan.transform, Icon(Ico.Uplink), Color.white, Mid, Vector2.zero, 120);
            var sp = Glass(scan.transform, Mid, new Vector2(0, -250), new Vector2(900, 100)); scanText = Label(sp.transform, "", 38, Color.white, Mid, Vector2.zero, new Vector2(880, 90));
            Btn(scan.transform, "BACK", new Vector2(0, 1), new Vector2(150, -70), new Vector2(220, 80), () => g.ToMenu()).fontSize = 28;
        }

        void BuildPause()
        {
            pause = Panel("pause", new Color(0, 0, 0, .7f));
            Label(pause.transform, "PAUSED", 90, Color.white, new Vector2(.5f, .5f), new Vector2(0, 220), new Vector2(900, 120));
            Btn(pause.transform, "RESUME", new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(420, 120), () => g.Pause(false), true);
            Btn(pause.transform, "QUIT", new Vector2(.5f, .5f), new Vector2(0, -110), new Vector2(420, 110), () => g.ToMenu());
        }

        /* ---------- api ---------- */
        void FadeIn(GameObject p, bool on)
        {
            if (!p) return;
            bool was = p.activeSelf; p.SetActive(on);
            if (on && !was) { var cg = p.GetComponent<CanvasGroup>(); if (cg) { cg.alpha = 0; p.transform.localScale = Vector3.one * 1.04f; if (!fading.Contains(cg)) fading.Add(cg); } }
        }
        public void Show(string which)
        {
            FadeIn(menu, which == "menu"); FadeIn(over, which == "over"); FadeIn(pause, which == "pause"); FadeIn(scan, which == "scan");
            storyMap.SetActive(which == "story"); storyEnd.SetActive(which == "storyend");
            menu.SetActive(which == "menu"); scan.SetActive(which == "scan"); play.SetActive(which == "play" || which == "pause");
            pause.SetActive(which == "pause"); over.SetActive(which == "over");
            if (which != "play") { scope.SetActive(false); foreach (var a in arrows) a.gameObject.SetActive(false); }
            if (which != "play" && which != "pause") ClearDamage();
            if (which == "menu") RefreshMenu(); if (which == "story") RefreshStory();
            if (which == "play") ApplyControls();
            if (settings && which != "menu") settings.SetActive(false);
            if (missionsPanel && which != "menu") missionsPanel.SetActive(false);
            ShowMp(which);
            ShowFront(which);
        }
        // screens that fill the middle, where the home gun would shine through
        public bool CoversGun => storyMap && (storyMap.activeSelf || storyEnd.activeSelf || over.activeSelf || settings && settings.activeInHierarchy || missionsPanel && missionsPanel.activeInHierarchy || profile && profile.activeSelf || mpBrowse && mpBrowse.activeSelf);
        public void Message(string t) { msgText.text = t; msg.SetActive(true); msg.transform.SetAsLastSibling(); }
        public void Scan(float k, string text) { scanRing.fillAmount = Mathf.Clamp01(k); scanRing.rectTransform.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 90); scanText.text = text; }
        void Update()
        {
            TickFront(); TickStory(Time.unscaledDeltaTime);
            float udt = Time.unscaledDeltaTime;
            TickMeta(udt);
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var cg = fading[i]; if (!cg) { fading.RemoveAt(i); continue; }
                cg.alpha = Mathf.MoveTowards(cg.alpha, 1, udt * 4.5f);
                cg.transform.localScale = Vector3.Lerp(cg.transform.localScale, Vector3.one, udt * 12);
                if (cg.alpha >= 1) { cg.transform.localScale = Vector3.one; fading.RemoveAt(i); }
            }
            if (menu && menu.activeSelf)
                for (int i = 0; i < 4; i++) if (statFill[i]) statFill[i].fillAmount = Mathf.Lerp(statFill[i].fillAmount, statTo[i], udt * (6 - i));
            if (!fpsText || !fpsText.gameObject.activeSelf) return;
            fpsAcc += Time.unscaledDeltaTime; fpsN++;
            if (fpsAcc >= .5f) { fpsText.text = Mathf.RoundToInt(fpsN / fpsAcc) + " FPS" + (g.Mp && g.Mp.Active ? "  ·  " + g.Mp.NetInfo : ""); fpsAcc = 0; fpsN = 0; }
        }
    }
}
