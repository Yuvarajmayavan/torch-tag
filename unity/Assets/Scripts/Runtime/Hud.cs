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

            BuildPlay(); BuildMenu(); BuildStory(); BuildUpdate(); BuildScan(); BuildPause(); BuildOver(); BuildMp(); BuildDamage(); BuildFront(); BuildChoice(); BuildFilm();
            profile.transform.SetAsLastSibling(); loading.transform.SetAsLastSibling();
            msg = Panel("msg", new Color(0, 0, 0, .75f)); msgText = Label(msg.transform, "", 40, Color.white, new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(1400, 300));
            Btn(msg.transform, "OK", new Vector2(.5f, .5f), new Vector2(0, -150), new Vector2(360, 110), () => msg.SetActive(false), true);
            msg.SetActive(false);
            BuildFps();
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

        /* ---------- frames per second: a clear plate beside the pause button, away from the phone's round corners ---------- */
        Image fpsBg, fpsDot; Text fpsNet;
        void BuildFps()
        {
            var holder = Panel("fps", new Color(0, 0, 0, 0)); holder.GetComponent<CanvasGroup>().blocksRaycasts = false; fpsBg = Glass(holder.transform, new Vector2(1, 1), new Vector2(-226, -72), new Vector2(176, 64), new Color(.02f, .025f, .05f, .82f), new Color(1, 1, 1, .3f)); fpsDot = Img(fpsBg.transform, "dot", TT.SPlainDisc, Color.green, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(26, 0), new Vector2(16, 16)); fpsText = Label(fpsBg.transform, "", 32, Color.white, new Vector2(0, .5f), new Vector2(104, 0), new Vector2(130, 50), TextAnchor.MiddleLeft); fpsNet = Label(fpsBg.transform, "", 18, Color.white, new Vector2(.5f, 0), new Vector2(0, -16), new Vector2(420, 26), TextAnchor.MiddleCenter, true); fpsBg.gameObject.SetActive(false);
        }
        void TickFps(float udt)
        {
            bool on = Settings.ShowFps && play.activeSelf && !pause.activeSelf; if (fpsBg.gameObject.activeSelf != on) fpsBg.gameObject.SetActive(on); if (!on) { fpsAcc = 0; fpsN = 0; return; } fpsAcc += udt; fpsN++; if (fpsAcc < .5f) return;
            float f = fpsN / fpsAcc; fpsAcc = 0; fpsN = 0; fpsText.text = Mathf.RoundToInt(f) + " FPS"; fpsDot.color = f > Pace.Want * .88f ? new Color(.35f, 1, .5f) : f > Pace.Want * .6f ? Sun : Red; fpsNet.text = g.Mp && g.Mp.Active ? g.Mp.NetInfo : "";
        }

        /* ---------- pause: go on, start over, leave, and the settings you want in the middle of a fight ---------- */
        GameObject restartGo, keysGo, fireRow, autoRow; Text pauseTitle, pauseSub; readonly List<Action> pauseLive = new List<Action>();
        void BuildPause()
        {
            pause = Panel("pause", new Color(.02f, .012f, .045f, .84f)); var t = pause.transform; Side(t, true, 900, .6f); pauseTitle = Label(t, "PAUSED", 92, Color.white, new Vector2(0, .5f), new Vector2(400, 330), new Vector2(640, 120), TextAnchor.MiddleLeft); pauseSub = Label(t, "", 24, Sun, new Vector2(0, .5f), new Vector2(400, 258), new Vector2(640, 36), TextAnchor.MiddleLeft, true);
            Btn(t, "RESUME", new Vector2(0, .5f), new Vector2(330, 140), new Vector2(500, 136), () => g.Pause(false), true).fontSize = 54; restartGo = Btn(t, "START OVER", new Vector2(0, .5f), new Vector2(330, -112), new Vector2(500, 100), () => g.Again()).transform.parent.gameObject; Btn(t, "ALL SETTINGS", new Vector2(0, .5f), new Vector2(330, -228), new Vector2(500, 100), () => ShowSettings(true)); Btn(t, "QUIT TO HOME", new Vector2(0, .5f), new Vector2(330, -344), new Vector2(500, 100), () => g.ToMenu()); { var kb = Btn(t, "CONTROLS", new Vector2(0, .5f), new Vector2(330, 4), new Vector2(500, 100), () => { if (g.InDoors) EditControls(); else { ShowSettings(true); setTab = 2; RefreshSettings(); } }); kb.color = Sun; keysGo = kb.transform.parent.gameObject; }
            var b = Glass(t, new Vector2(1, .5f), new Vector2(-690, 0), new Vector2(1240, 900), new Color(.05f, .04f, .09f, .88f)); Slide(b, new Vector2(160, 0)); Label(b.transform, "QUICK SETTINGS", 34, Color.white, new Vector2(0, 1), new Vector2(330, -52), new Vector2(560, 46), TextAnchor.MiddleLeft);
            Vol(b.transform, 0, "MUSIC", () => Settings.MusicVol, v => Settings.MusicVol = v); Vol(b.transform, 1, "SOUND", () => Settings.SoundVol, v => Settings.SoundVol = v); Vol(b.transform, 2, "VOICES", () => Settings.VoiceVol, v => Settings.VoiceVol = v); Vol(b.transform, 3, "BRIGHTNESS", () => Settings.Bright, v => Settings.Bright = v);
            string[] off = { "OFF", "ON" }; Quick(b.transform, 0, "GRAPHICS", new[] { "SMOOTH", "BALANCED", "ULTRA" }, () => Settings.Quality, v => Settings.Quality = v); fireRow = Quick(b.transform, 1, "FIRE WITH", new[] { "SPLIT SCREEN", "BUTTONS" }, () => Settings.Controls, v => { Settings.Controls = v; ApplyControls(); }); autoRow = Quick(b.transform, 1, "FIRE BY ITSELF", off, () => SdKeys.Auto ? 1 : 0, v => SdKeys.Auto = v == 1); Quick(b.transform, 2, "AIM ASSIST", off, () => Settings.AimAssist ? 1 : 0, v => Settings.AimAssist = v == 1); Quick(b.transform, 3, "VIBRATION", off, () => Settings.Vibration ? 1 : 0, v => Settings.Vibration = v == 1); Quick(b.transform, 4, "SHOW FPS", off, () => Settings.ShowFps ? 1 : 0, v => Settings.ShowFps = v == 1); Quick(b.transform, 5, "CROSSHAIR", Settings.CrossNames, () => Settings.Crosshair, v => Settings.Crosshair = v);
        }
        // a volume bar you can drag
        void Vol(Transform p, int i, string name, Func<float> get, Action<float> set)
        {
            float y = -112 - i * 62; Label(p, name, 25, Color.white, new Vector2(0, 1), new Vector2(170, y), new Vector2(240, 40), TextAnchor.MiddleLeft, true); var go = new GameObject("vol", typeof(RectTransform)); go.transform.SetParent(p, false); var r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.anchoredPosition = new Vector2(690, y); r.sizeDelta = new Vector2(760, 64); var hit = go.AddComponent<Image>(); hit.color = new Color(0, 0, 0, .004f);
            Img(go.transform, "bg", TT.SWhite, new Color(1, 1, 1, .15f), new Vector2(0, .5f), new Vector2(1, .5f), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(0, 12); var fa = new GameObject("fa", typeof(RectTransform)).GetComponent<RectTransform>(); fa.SetParent(go.transform, false); fa.anchorMin = new Vector2(0, .5f); fa.anchorMax = new Vector2(1, .5f); fa.sizeDelta = new Vector2(0, 12); var fill = Img(fa, "fill", TT.SWhite, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); Fade(fill, Sun, Rose);
            var ha = new GameObject("ha", typeof(RectTransform)).GetComponent<RectTransform>(); ha.SetParent(go.transform, false); ha.anchorMin = new Vector2(0, .5f); ha.anchorMax = new Vector2(1, .5f); ha.sizeDelta = Vector2.zero; var h = Img(ha, "h", TT.SPlainDisc, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(38, 38)); var val = Label(p, "", 24, Dim, new Vector2(1, 1), new Vector2(-82, y), new Vector2(120, 40), TextAnchor.MiddleCenter, true);
            var s = go.AddComponent<Slider>(); s.targetGraphic = h; s.fillRect = fill.rectTransform; s.handleRect = h.rectTransform; s.minValue = 0; s.maxValue = 1; s.value = get(); val.text = Mathf.RoundToInt(get() * 100).ToString(); s.onValueChanged.AddListener(v => { set(v); val.text = Mathf.RoundToInt(v * 100).ToString(); }); pauseLive.Add(() => { s.SetValueWithoutNotify(get()); val.text = Mathf.RoundToInt(get() * 100).ToString(); });
        }
        GameObject Quick(Transform into, int i, string name, string[] o, Func<int> get, Action<int> set)
        {
            var row = new GameObject(name, typeof(RectTransform)); row.transform.SetParent(into, false); Stretch(row.GetComponent<RectTransform>()); var p = row.transform; float y = -372 - i * 86; Label(p, name, 25, Color.white, new Vector2(0, 1), new Vector2(170, y), new Vector2(240, 40), TextAnchor.MiddleLeft, true); var ch = new Choice { bg = new Image[o.Length], tx = new Text[o.Length], get = get }; float w = 890f / o.Length; for (int k = 0; k < o.Length; k++) { int v = k; var bg = Glass(p, new Vector2(0, 1), new Vector2(312 + w * (k + .5f), y), new Vector2(w - 10, 70)); Tap(bg, () => { set(v); RefreshSettings(); }); ch.bg[k] = bg; ch.tx[k] = Label(bg.transform, o[k], o.Length > 3 ? 21 : 24, Color.white, Mid, Vector2.zero, new Vector2(w - 14, 60)); } choices.Add(ch); return row;
        }
        void OpenPause() { bool mp = g.Mp && g.Mp.Active; restartGo.SetActive(!mp && !(g.Doors && g.Doors.Net != null)); if (g.Doors && g.Doors.Net != null) mp = true; keysGo.SetActive(true); fireRow.SetActive(!g.InDoors); autoRow.SetActive(g.InDoors); pauseTitle.text = mp ? "MENU" : "PAUSED"; pauseSub.text = mp ? "THE MATCH GOES ON WHILE THIS IS OPEN" : g.InDoors ? "SEVEN DOORS" : Story.On ? "MISSION " + (Story.Index + 1) + "  ·  " + Story.Now.title : g.Training ? "TRAINING" : "SURVIVAL"; foreach (var a in pauseLive) a(); RefreshSettings(); }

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
            storyMap.SetActive(which == "story"); storyEnd.SetActive(which == "storyend"); if (which != "ask") CloseAsk();
            menu.SetActive(which == "menu"); scan.SetActive(which == "scan"); play.SetActive(which == "play" || which == "pause");
            pause.SetActive(which == "pause"); over.SetActive(which == "over");
            if (which != "play") { scope.SetActive(false); foreach (var a in arrows) a.gameObject.SetActive(false); }
            if (which != "play" && which != "pause") ClearDamage();
            armory.SetActive(which == "armory"); FadeIn(hero, which == "hero"); if (which != "hero") { if (faceBox.activeSelf) CloseFace(); keepBox.SetActive(false); fresh = null; castMode = false; noteT = 0; } if (modePanel) modePanel.SetActive(false); if (which == "pause") OpenPause();
            if (g.Stage) g.Stage.Look(which == "menu" || which == "profile" || which == "loading" ? StageView.Home : which == "hero" ? StageView.Hero : which == "armory" ? StageView.Guns : which == "mplobby" ? StageView.Squad : which == "mpover" ? StageView.SquadRight : which == "storyend" || which == "over" ? StageView.Win : StageView.Plain); if (g.Stage && which == "menu") g.Stage.Solo();
            if (which == "menu") RefreshMenu(); if (which == "story") RefreshStory(); if (which == "hero") RefreshHero(); if (which == "armory") { g.Weapon.SelectId(Loadout.Gun(0), true); g.Weapon.SetPreview(true); RefreshArmory(); ShowTile(); }
            if (which == "play") ApplyControls();
            if (settings) settings.SetActive(false);
            if (missionsPanel && which != "menu") missionsPanel.SetActive(false);
            filmBox.SetActive(which == "film"); if (which == "film") filmBox.transform.SetAsLastSibling(); if (cardBox.activeSelf) cardBox.transform.SetAsLastSibling(); ShowMp(which);
            ShowFront(which); ShowRooms(which);
        }
        // the gun on the turntable shows only in the armory
        public bool CoversGun => !ArmoryOpen;
        // somebody on the stage was touched
        public bool StageTap(string key) { if (menu.activeSelf || hero.activeSelf || mpLobby.activeSelf) { foreach (var q in g.Stage.Everyone) if (q.key == key) { g.Stage.Emote(key, g.Stage.NextEmote(q.fighter)); return true; } } return false; }
        public void Message(string t) { msgText.text = t; msg.SetActive(true); msg.transform.SetAsLastSibling(); }
        public void Scan(float k, string text) { scanRing.fillAmount = Mathf.Clamp01(k); scanRing.rectTransform.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 90); scanText.text = text; }
        void Update()
        {
            TT.Step("before Hud"); TickFront(); TT.Step("hud front"); TickStory(Time.unscaledDeltaTime);
            float udt = Time.unscaledDeltaTime;
            TickMeta(udt);
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var cg = fading[i]; if (!cg) { fading.RemoveAt(i); continue; }
                cg.alpha = Mathf.MoveTowards(cg.alpha, 1, udt * 4.5f);
                cg.transform.localScale = Vector3.Lerp(cg.transform.localScale, Vector3.one, udt * 12);
                if (cg.alpha >= 1) { cg.transform.localScale = Vector3.one; fading.RemoveAt(i); }
            }
            TickCard(udt); TickAsk(udt); TickWarm(); TickHome(udt); TickArmory(udt); TickHero(udt); TickFps(udt);
        }
    }
}
