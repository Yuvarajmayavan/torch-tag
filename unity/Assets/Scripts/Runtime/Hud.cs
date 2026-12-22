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
        Text menuGun, menuBest, scanText, overTitle, overScore, overInfo, msgText;
        Image scanRing;
        Text ammoText, magText, gunText, waveText, scoreText, comboText, bannerText, bannerSub, fpsText;
        Image hpFill, hpBack, reloadRing, vignette, hitX; RectTransform[] cross = new RectTransform[4]; Image crossDot;
        readonly Image[] statFill = new Image[4]; readonly float[] statTo = new float[4];
        readonly System.Collections.Generic.List<CanvasGroup> fading = new System.Collections.Generic.List<CanvasGroup>();
        readonly List<RectTransform> arrows = new List<RectTransform>();
        float bannerT, bannerLen, hitT, dmgT, comboT, lowPulse; int hitKind;
        float fpsAcc; int fpsN;

        public void Init(Game game, Font f, Font fs)
        {
            g = game; font = f; fontSemi = fs ? fs : f;
            if (!FindObjectOfType<EventSystem>())
            {
                var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>();
            }
            var cgo = new GameObject("HUD"); cgo.transform.SetParent(transform, false);
            var cv = cgo.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 10; cv.pixelPerfect = false;
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1;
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

            BuildPlay(); BuildMenu(); BuildUpdate(); BuildScan(); BuildPause(); BuildOver(); BuildMp(); BuildDamage(); BuildFront();
            profile.transform.SetAsLastSibling(); loading.transform.SetAsLastSibling();
            msg = Panel("msg", new Color(0, 0, 0, .75f)); msgText = Label(msg.transform, "", 40, Color.white, new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(1400, 300));
            Btn(msg.transform, "OK", new Vector2(.5f, .5f), new Vector2(0, -150), new Vector2(360, 110), () => msg.SetActive(false), true);
            msg.SetActive(false);
            fpsText = Label(canvas, "", 26, Dim, new Vector2(0, 1), new Vector2(330, -30), new Vector2(640, 40), TextAnchor.MiddleLeft); fpsText.gameObject.SetActive(Settings.ShowFps);
            Show("menu");
        }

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
            var bg = Img(p, "btn", TT.SWhite, primary ? new Color(1f, .55f, .18f, .96f) : new Color(.04f, .07f, .11f, .8f), anchor, anchor, pos, size);
            bg.raycastTarget = true;
            if (!primary) { var ol = bg.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(.3f, .9f, 1f, .45f); ol.effectDistance = new Vector2(2, 2); }
            // accent stripe on the left edge and a light sheen on top
            Img(bg.transform, "stripe", TT.SWhite, primary ? new Color(1, .9f, .6f, .95f) : new Color(.3f, .9f, 1f, .95f), new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(8, 0);
            var sheen = Img(bg.transform, "sheen", TT.SWhite, new Color(1, 1, 1, primary ? .16f : .05f), new Vector2(0, .5f), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            bg.gameObject.AddComponent<Pop>();
            var b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg;
            var cb = b.colors; cb.pressedColor = new Color(.7f, .7f, .7f); cb.fadeDuration = .05f; b.colors = cb;
            b.onClick.AddListener(() => { Sfx.I.Play(primary ? "confirm" : "tap", .8f); TT.Vibrate(12); click(); });
            var x = Label(bg.transform, t, primary ? 44 : 36, primary ? new Color(.08f, .04f, .02f) : Color.white, new Vector2(.5f, .5f), Vector2.zero, size);
            if (primary) Destroy(x.GetComponent<Shadow>());
            return x;
        }
        GameObject Panel(string n, Color bg)
        {
            var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(canvas, false); Stretch(go.GetComponent<RectTransform>());
            go.AddComponent<CanvasGroup>();
            if (bg.a > 0) { var i = go.AddComponent<Image>(); i.sprite = TT.SWhite; i.color = bg; i.raycastTarget = false; }
            return go;
        }

        // 0.5 home screen, laid out like a top shooter's lobby: a top bar (profile, logo, settings), the gun turning
        // slowly in the middle of a dark showroom, the weapon card on the left and the mode picker with one big
        // PLAY button on the right.
        Text menuType, menuCount, playSub; readonly Image[] modeTab = new Image[4]; readonly Text[] modeTxt = new Text[4];
        int mode;
        static readonly string[] ModeNames = { "SOLO", "MULTIPLAYER", "TRAINING", "SQUAD VS ROBOTS" };
        static readonly string[] ModeSubs = { "ROBOT WAVES IN YOUR ROOM", "FRIENDS ON THE SAME WI-FI", "PRACTISE WITH NO RISK", "FRIENDS TEAM UP · DEFEND THE CORE" };
        void BuildMenu()
        {
            menu = Panel("menu", new Color(0, 0, 0, 0));
            var c = new Vector2(.5f, .5f);
            // soft dark edges so the white text always reads on the showroom
            Img(menu.transform, "shade", TT.SVignette, new Color(0, 0, 0, .35f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var top = Img(menu.transform, "topbar", TT.SWhite, new Color(0, 0, 0, .38f), new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = new Vector2(1, 1); top.rectTransform.pivot = new Vector2(.5f, 1);
            top.rectTransform.sizeDelta = new Vector2(0, 150); top.rectTransform.anchoredPosition = Vector2.zero;
            Img(top.transform, "line", TT.SWhite, new Color(1, 1, 1, .08f), new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(0, 2);
            BuildProfileChip(menu.transform);
            var set = Btn(menu.transform, "SETTINGS", new Vector2(1, 1), new Vector2(-170, -75), new Vector2(260, 84), () => ShowSettings(true));
            set.fontSize = 28;

            // weapon card, left
            var card = Img(menu.transform, "card", TT.SWhite, new Color(.02f, .04f, .06f, .6f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(290, -40), new Vector2(460, 520));
            Img(card.transform, "accent", TT.SWhite, new Color(1f, .55f, .18f, .95f), new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(0, 5);
            Label(card.transform, "ARMORY", 22, new Color(1, 1, 1, .45f), new Vector2(.5f, 1), new Vector2(-150, -40), new Vector2(120, 30), TextAnchor.MiddleLeft, true);
            menuCount = Label(card.transform, "", 22, new Color(1, 1, 1, .6f), new Vector2(.5f, 0), new Vector2(0, 55), new Vector2(90, 30), TextAnchor.MiddleCenter, true);
            menuType = Label(card.transform, "", 24, Cyan, new Vector2(.5f, 1), new Vector2(0, -88), new Vector2(400, 34), TextAnchor.MiddleLeft, true);
            menuGun = Label(card.transform, "", 58, Color.white, new Vector2(.5f, 1), new Vector2(0, -140), new Vector2(400, 70), TextAnchor.MiddleLeft);
            string[] names = { "DAMAGE", "FIRE RATE", "MAGAZINE", "RANGE" };
            for (int i = 0; i < 4; i++)
            {
                float y = -215 - i * 62;
                Label(card.transform, names[i], 22, Dim, new Vector2(.5f, 1), new Vector2(0, y), new Vector2(400, 28), TextAnchor.MiddleLeft, true);
                Img(card.transform, "bar", TT.SWhite, new Color(1, 1, 1, .1f), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 26), new Vector2(400, 8));
                var fill = Img(card.transform, "fill", TT.SWhite, new Color(1f, .62f, .25f), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 26), new Vector2(400, 8));
                fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0;
                statFill[i] = fill;
            }
            Btn(card.transform, "<", new Vector2(.5f, 0), new Vector2(-125, 55), new Vector2(150, 74), () => { g.Weapon.PreviewStep(-1); RefreshMenu(); }).fontSize = 40;
            Btn(card.transform, ">", new Vector2(.5f, 0), new Vector2(125, 55), new Vector2(150, 74), () => { g.Weapon.PreviewStep(1); RefreshMenu(); }).fontSize = 40;

            // mode picker and PLAY, right
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var tab = Img(menu.transform, "mode", TT.SWhite, new Color(.02f, .04f, .06f, .6f), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-470 + i * 0, 0), new Vector2(560, 74));
                tab.rectTransform.anchoredPosition = new Vector2(-330, 500 - i * 84);
                tab.raycastTarget = true; tab.gameObject.AddComponent<Pop>();
                var b = tab.gameObject.AddComponent<Button>(); b.targetGraphic = tab;
                b.onClick.AddListener(() => { mode = k; Sfx.I.Play("tap", .8f); TT.Vibrate(10); RefreshMenu(); });
                modeTab[i] = tab;
                modeTxt[i] = Label(tab.transform, ModeNames[i], 30, Color.white, c, Vector2.zero, new Vector2(520, 70));
            }
            var playT = Btn(menu.transform, "PLAY", new Vector2(1, 0), new Vector2(-330, 120), new Vector2(560, 150), () =>
            {
                // squad vs robots is a multiplayer match: the host's room starts in that mode (joiners get the host's mode)
                if (mode == 3) { PlayerPrefs.SetInt("tt-mpmode", 2); g.OpenMultiplayer(); }
                else if (mode == 1) { if (PlayerPrefs.GetInt("tt-mpmode", 0) == 2) PlayerPrefs.SetInt("tt-mpmode", 0); g.OpenMultiplayer(); }
                else g.StartRun(mode == 2);
            }, true);
            playT.fontSize = 72; playT.rectTransform.anchoredPosition = new Vector2(0, 14);
            playSub = Label(playT.transform.parent, "", 20, new Color(.08f, .04f, .02f, .75f), c, new Vector2(0, -42), new Vector2(520, 28), TextAnchor.MiddleCenter, true);
            Destroy(playSub.GetComponent<Shadow>());
            menuBest = Label(menu.transform, "", 24, Dim, new Vector2(0, 0), new Vector2(290, 70), new Vector2(460, 34), TextAnchor.MiddleCenter, true);
            BuildMeta(menu.transform, card.rectTransform);
            BuildSettings();
        }
        public void RefreshMenu()
        {
            if (g.Weapon.Count > 0)
            {
                int cur = g.Weapon.Cur;
                g.Weapon.StatsOf(cur, out statTo[0], out statTo[1], out statTo[2], out statTo[3]);
                foreach (var f in statFill) if (f) f.fillAmount = 0;
                menuGun.text = g.Weapon.NameOf(cur);
                menuType.text = g.Weapon.TypeOf(cur);
                menuCount.text = (cur + 1) + " / " + g.Weapon.Count;
            }
            int best = PlayerPrefs.GetInt("tt-best", 0);
            menuBest.text = best > 0 ? "BEST SCORE  " + TT.Commas(best) : "";
            for (int i = 0; i < 4; i++)
            {
                bool on = i == mode;
                modeTab[i].color = on ? new Color(1, 1, 1, .92f) : new Color(.02f, .04f, .06f, .6f);
                modeTxt[i].color = on ? new Color(.06f, .06f, .08f) : new Color(1, 1, 1, .8f);
                var sh = modeTxt[i].GetComponent<Shadow>(); if (sh) sh.enabled = !on;
            }
            playSub.text = ModeSubs[mode];
            RefreshChip();
            RefreshMeta(); if (skinStrip && skinStrip.activeSelf) RefreshSkins();
        }

        void BuildScan()
        {
            scan = Panel("scan", new Color(0, 0, 0, 0));
            scanRing = Img(scan.transform, "ring", TT.SRing, Cyan, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(260, 260));
            scanRing.type = Image.Type.Filled; scanRing.fillMethod = Image.FillMethod.Radial360; scanRing.fillOrigin = 2;
            scanText = Label(scan.transform, "", 40, Color.white, new Vector2(.5f, .5f), new Vector2(0, -220), new Vector2(1400, 120));
            Btn(scan.transform, "BACK", new Vector2(0, 1), new Vector2(150, -70), new Vector2(220, 80), () => g.ToMenu()).fontSize = 28;
        }

        void BuildPlay()
        {
            play = Panel("play", new Color(0, 0, 0, 0));
            var c = new Vector2(.5f, .5f);
            for (int i = 0; i < 4; i++)
            {
                var im = Img(play.transform, "x", TT.SWhite, new Color(1, 1, 1, .9f), c, c, Vector2.zero, i < 2 ? new Vector2(4, 22) : new Vector2(22, 4));
                im.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .5f);
                cross[i] = im.rectTransform;
            }
            crossDot = Img(play.transform, "dot", TT.SGlow, Cyan, c, c, Vector2.zero, new Vector2(10, 10));
            hitX = Img(play.transform, "hit", TT.SWhite, Color.white, c, c, Vector2.zero, new Vector2(64, 64)); hitX.color = new Color(1, 1, 1, 0);
            hitX.sprite = null; hitX.enabled = false;
            var hx = new GameObject("hitlines", typeof(RectTransform)); hx.transform.SetParent(hitX.transform, false);
            for (int i = 0; i < 4; i++)
            {
                var l = Img(hx.transform, "l", TT.SWhite, new Color(1, 1, 1, 0), c, c, Vector2.zero, new Vector2(4, 18));
                float a = 45 + 90 * i; var d = Quaternion.Euler(0, 0, a) * Vector3.up * 20;
                l.rectTransform.anchoredPosition = d; l.rectTransform.localRotation = Quaternion.Euler(0, 0, a);
            }

            // health, bottom left
            hpBack = Img(play.transform, "hpb", TT.SWhite, new Color(0, 0, 0, .45f), new Vector2(0, 0), new Vector2(0, 0), new Vector2(260, 70), new Vector2(420, 18));
            hpFill = Img(hpBack.transform, "hp", TT.SWhite, Cyan, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(210, 0), new Vector2(420, 18));
            hpFill.type = Image.Type.Filled; hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.rectTransform.pivot = new Vector2(.5f, .5f);

            // ammo, bottom right
            ammoText = Label(play.transform, "30", 84, Color.white, new Vector2(1, 0), new Vector2(-250, 80), new Vector2(200, 100), TextAnchor.LowerRight);
            magText = Label(play.transform, "/30", 34, Dim, new Vector2(1, 0), new Vector2(-95, 70), new Vector2(110, 60), TextAnchor.LowerLeft, true);
            gunText = Label(play.transform, "", 30, Color.white, new Vector2(1, 0), new Vector2(-180, 165), new Vector2(420, 80), TextAnchor.LowerRight, true);
            gunText.supportRichText = true;
            gunPop = Label(play.transform, "", 40, Color.white, new Vector2(.5f, 0), new Vector2(0, 230), new Vector2(900, 110), TextAnchor.MiddleCenter);
            gunPop.supportRichText = true;
            boostText = Label(play.transform, "", 28, new Color(.55f, 1f, .3f), new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(700, 44), TextAnchor.MiddleCenter, true);
            reloadRing = Img(play.transform, "rl", TT.SRing, Gold, c, c, Vector2.zero, new Vector2(90, 90));
            reloadRing.type = Image.Type.Filled; reloadRing.fillMethod = Image.FillMethod.Radial360; reloadRing.fillOrigin = 2; reloadRing.enabled = false;

            // wave and score, top
            waveText = Label(play.transform, "", 30, Cyan, new Vector2(.5f, 1), new Vector2(0, -40), new Vector2(500, 44), TextAnchor.MiddleCenter, true);
            scoreText = Label(play.transform, "0", 52, Color.white, new Vector2(.5f, 1), new Vector2(0, -90), new Vector2(500, 64));
            comboText = Label(play.transform, "", 44, Gold, new Vector2(.5f, 1), new Vector2(260, -90), new Vector2(160, 60));
            bannerText = Label(play.transform, "", 96, Color.white, c, new Vector2(0, 170), new Vector2(1500, 130));
            bannerSub = Label(play.transform, "", 34, Cyan, c, new Vector2(0, 90), new Vector2(1200, 50), TextAnchor.MiddleCenter, true);
            bannerText.gameObject.AddComponent<Outline>().effectColor = new Color(.3f, .9f, 1f, .35f);

            // small buttons; the rest of the screen is the left (aim) and right (fire) halves
            Btn(play.transform, "II", new Vector2(1, 1), new Vector2(-80, -70), new Vector2(110, 90), () => g.Pause(true)).fontSize = 34;
            // 0.8: SWAP and RELOAD as frosted-glass buttons at the bottom centre, easy for either thumb
            swapLbl = GlassBtn(play.transform, "SWAP", new Vector2(-135, 72), () => g.Weapon.Next());
            GlassBtn(play.transform, "RELOAD", new Vector2(135, 72), () => g.Weapon.Reload());

            BuildControls(play.transform);
            for (int i = 0; i < 8; i++)
            {
                var a = Img(play.transform, "arrow", TT.SGlow, Red, c, c, Vector2.zero, new Vector2(54, 54));
                var tri = Img(a.transform, "tip", TT.SWhite, Red, c, c, new Vector2(0, 22), new Vector2(18, 18)); tri.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                a.gameObject.SetActive(false); arrows.Add(a.rectTransform);
            }
        }

        void BuildPause()
        {
            pause = Panel("pause", new Color(0, 0, 0, .7f));
            Label(pause.transform, "PAUSED", 90, Color.white, new Vector2(.5f, .5f), new Vector2(0, 220), new Vector2(900, 120));
            Btn(pause.transform, "RESUME", new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(420, 120), () => g.Pause(false), true);
            Btn(pause.transform, "QUIT", new Vector2(.5f, .5f), new Vector2(0, -110), new Vector2(420, 110), () => g.ToMenu());
        }

        void BuildOver()
        {
            over = Panel("over", new Color(0, 0, 0, .72f));
            overTitle = Label(over.transform, "", 100, Color.white, new Vector2(.5f, .5f), new Vector2(0, 260), new Vector2(1400, 130));
            overScore = Label(over.transform, "", 110, Gold, new Vector2(.5f, .5f), new Vector2(0, 110), new Vector2(1000, 130));
            overInfo = Label(over.transform, "", 34, Dim, new Vector2(.5f, .5f), new Vector2(0, 20), new Vector2(1200, 50), TextAnchor.MiddleCenter, true);
            Btn(over.transform, "PLAY AGAIN", new Vector2(.5f, .5f), new Vector2(210, -150), new Vector2(400, 120), () => g.StartRun(g.Training), true);
            Btn(over.transform, "MENU", new Vector2(.5f, .5f), new Vector2(-210, -150), new Vector2(400, 120), () => g.ToMenu());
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
            menu.SetActive(which == "menu"); scan.SetActive(which == "scan"); play.SetActive(which == "play" || which == "pause");
            pause.SetActive(which == "pause"); over.SetActive(which == "over");
            if (which != "play") { scope.SetActive(false); foreach (var a in arrows) a.gameObject.SetActive(false); }
            if (which == "menu") RefreshMenu();
            if (which == "play") ApplyControls();
            if (settings && which != "menu") settings.SetActive(false);
            if (missionsPanel && which != "menu") missionsPanel.SetActive(false);
            ShowMp(which);
            ShowFront(which);
        }
        public void Message(string t) { msgText.text = t; msg.SetActive(true); msg.transform.SetAsLastSibling(); }
        public void Scan(float k, string text) { scanRing.fillAmount = Mathf.Clamp01(k); scanRing.rectTransform.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 90); scanText.text = text; }
        public void Over(string title, int score, int wave, bool best, bool training)
        {
            overTitle.text = title; overScore.text = TT.Commas(score);
            overInfo.text = training ? "TRAINING COMPLETE" : (best ? "NEW BEST  ·  WAVE " + wave : "WAVE " + wave + "  ·  BEST " + TT.Commas(PlayerPrefs.GetInt("tt-best", 0)));
            Show("over");
        }
        public void Banner(string t, string sub, float len = 2.2f) { bannerText.text = t; bannerSub.text = sub; bannerT = 0; bannerLen = len; }
        public void HitMarker(int kind) { hitT = 1; hitKind = kind; hitX.enabled = true; }
        public void Hurt() { dmgT = 1; }
        public void SetScore(int s, int combo) { scoreText.text = TT.Commas(s); if (combo > 1) { comboText.text = "x" + combo; comboT = 1; } }
        public void SetWave(int w, bool training) { waveText.text = training ? "TRAINING" : "WAVE " + w; }

        Text swapLbl, gunPop, boostText; string shownGun; float gunPopT;
        Text GlassBtn(Transform p, string t, Vector2 pos, Action click)
        {
            var b = new Vector2(.5f, 0);
            var fill = Img(p, "glass", TT.SGlassFill, new Color(.75f, .85f, 1f, .16f), b, b, pos, new Vector2(230, 92));
            fill.type = Image.Type.Sliced; fill.raycastTarget = true;
            var edge = Img(fill.transform, "edge", TT.SGlassEdge, new Color(1, 1, 1, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(230, 92));
            edge.type = Image.Type.Sliced; edge.raycastTarget = false;
            var lbl = Label(fill.transform, t, 28, Color.white, new Vector2(.5f, .5f), new Vector2(0, 2), new Vector2(220, 80), TextAnchor.MiddleCenter, true);
            var btn = fill.gameObject.AddComponent<Button>(); btn.targetGraphic = fill; btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { click(); TT.Vibrate(12); });
            fill.gameObject.AddComponent<Pop>();
            return lbl;
        }

        // per frame while playing
        public void Tick(float dt, Game game)
        {
            var w = game.Weapon;
            TickControls(dt, w);
            TickDamage(dt, game.Cam);
            // crosshair opens with spread, hides while aiming (sniper shows the scope)
            float gap = 14 + w.Spread * 1400;
            bool scoped = w.Stats != null && w.Stats.scope && w.Aim > .8f;
            scope.SetActive(scoped);
            float ca = (1 - w.Aim * .85f) * (scoped ? 0 : 1);
            cross[0].anchoredPosition = new Vector2(0, gap); cross[1].anchoredPosition = new Vector2(0, -gap);
            cross[2].anchoredPosition = new Vector2(-gap, 0); cross[3].anchoredPosition = new Vector2(gap, 0);
            var xc = game.Mp && game.Mp.OnTarget ? new Color(1f, .22f, .2f) : Settings.CrossColor;     // red: on a player you can hit
            foreach (var r in cross) r.GetComponent<Image>().color = new Color(xc.r, xc.g, xc.b, .9f * ca);
            crossDot.color = new Color(Cyan.r, Cyan.g, Cyan.b, scoped ? 0 : 1);

            // hit marker: white hit, gold weak spot, red kill
            if (hitT > 0)
            {
                hitT = Mathf.Max(0, hitT - dt * 4.5f);
                var col = hitKind == 2 ? Red : hitKind == 1 ? Gold : Color.white; col.a = hitT;
                foreach (var im in hitX.GetComponentsInChildren<Image>()) if (im != hitX) im.color = col;
                hitX.rectTransform.localScale = Vector3.one * (1 + (1 - hitT) * .35f + (hitKind == 2 ? .3f : 0));
                if (hitT <= 0) hitX.enabled = false;
            }

            float k = game.Hp / game.HpMax;
            hpFill.fillAmount = Mathf.Lerp(hpFill.fillAmount, k, dt * 10);
            lowPulse += dt * (k < .3f ? 6 : 0);
            hpFill.color = k < .3f ? Color.Lerp(Red, Color.white, (Mathf.Sin(lowPulse) + 1) * .15f) : Cyan;
            dmgT = Mathf.Max(0, dmgT - dt * 1.6f);
            float va = Mathf.Max(dmgT * .75f, k < .3f ? (.25f + .1f * Mathf.Sin(lowPulse)) : 0);
            vignette.color = new Color(1, .08f, .12f, va);

            if (w.Stats != null)
            {
                ammoText.text = w.Reloading ? "" : w.Ammo.ToString();
                ammoText.color = w.Ammo <= Mathf.Max(1, w.Stats.mag / 5) ? Red : Color.white;
                magText.text = "/" + w.Stats.mag;
                if (w.Stats.name != shownGun)
                {
                    bool first = shownGun == null; shownGun = w.Stats.name;
                    gunText.text = "<b>" + w.Stats.name + "</b>\n<size=20><color=#4de6ff>" + w.Stats.type + "</color></size>";
                    gunPop.text = "<b>" + w.Stats.name + "</b>\n<size=26><color=#4de6ff>" + w.Stats.type + "</color></size>"; gunPopT = first ? 1.6f : 1.2f;
                }
                gunPopT = Mathf.Max(0, gunPopT - dt);
                gunPop.color = new Color(1, 1, 1, Mathf.Clamp01(gunPopT * 2.5f));
                boostText.text = w.BoostLeft > 0 ? "FAST RELOAD  " + Mathf.CeilToInt(w.BoostLeft) + "s" : "";
                reloadRing.enabled = w.Reloading; reloadRing.fillAmount = w.ReloadK;
            }
            comboT = Mathf.Max(0, comboT - dt * .5f); comboText.color = new Color(Gold.r, Gold.g, Gold.b, game.Combo > 1 ? Mathf.Clamp01(comboT * 3) : 0);

            if (bannerLen > 0)
            {
                bannerT += dt; float a = bannerT < .2f ? bannerT / .2f : bannerT > bannerLen - .4f ? Mathf.Clamp01((bannerLen - bannerT) / .4f) : 1;
                bannerText.color = new Color(1, 1, 1, a); bannerSub.color = new Color(Cyan.r, Cyan.g, Cyan.b, a);
                bannerText.rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, .2f - bannerT) * 1.5f);
                if (bannerT >= bannerLen) { bannerLen = 0; bannerText.text = bannerSub.text = ""; }
            }

            // red arrows at the screen edge point to robots you can't see
            int ai = 0; var cam = game.Cam; var size = canvas.rect.size;
            foreach (var e in game.Enemies)
            {
                if (ai >= arrows.Count) break;
                if (!e.alive || e.InWarp) continue;
                var vp = cam.WorldToViewportPoint(e.Pos + Vector3.up * e.Top * .5f);
                bool on = vp.z > 0 && vp.x > .03f && vp.x < .97f && vp.y > .05f && vp.y < .95f;
                if (on) continue;
                var d = new Vector2(vp.x - .5f, vp.y - .5f); if (vp.z < 0) d = -d; if (d.sqrMagnitude < 1e-6f) d = Vector2.down;
                d.Normalize();
                var a = arrows[ai++]; a.gameObject.SetActive(true);
                float rx = size.x * .5f - 90, ry = size.y * .5f - 90; float t = Mathf.Min(rx / Mathf.Max(.001f, Mathf.Abs(d.x)), ry / Mathf.Max(.001f, Mathf.Abs(d.y)));
                a.anchoredPosition = d * t; a.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90);
                var im = a.GetComponent<Image>(); im.color = e.T.kamikaze ? new Color(1, .55f, .1f, .9f) : new Color(1, .25f, .3f, .8f);
            }
            for (int i = ai; i < arrows.Count; i++) arrows[i].gameObject.SetActive(false);
        }

        void Update()
        {
            TickFront();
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
