// 0.5 settings screen, laid out like a top shooter's: tabs on the left (GRAPHICS, AUDIO, CONTROLS), one row per
// setting on the right, each with a set of choices that light up when picked. Every change applies at once.
// Also the on-screen FIRE and AIM buttons used when the player picks button controls.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject settings; readonly GameObject[] setPages = new GameObject[3]; readonly Image[] setTabs = new Image[3]; readonly Text[] setTabTxt = new Text[3];
        int setTab; public Canvas Sheet => canvas.GetComponent<Canvas>();
        class Choice { public Image[] bg; public Text[] tx; public Func<int> get; }
        readonly List<Choice> choices = new List<Choice>();
        static readonly string[] Steps = { "OFF", "25", "50", "75", "100" };
        static int Step(float v) => Mathf.Clamp(Mathf.RoundToInt(v * 4), 0, 4);

        void BuildSettings()
        {
            settings = Panel("settings", new Color(.025f, .015f, .05f, .9f));
            var c = new Vector2(.5f, .5f);
            Label(settings.transform, "SETTINGS", 64, Color.white, new Vector2(0, 1), new Vector2(330, -85), new Vector2(560, 90), TextAnchor.MiddleLeft);
            Btn(settings.transform, "DONE", new Vector2(1, 1), new Vector2(-170, -80), new Vector2(260, 90), () => ShowSettings(false), true).fontSize = 36;
            string[] tabs = { "GRAPHICS", "AUDIO", "CONTROLS" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var t = Glass(settings.transform, new Vector2(0, 1), new Vector2(230, -260 - i * 108), new Vector2(360, 92));
                t.raycastTarget = true; t.gameObject.AddComponent<Pop>();
                var b = t.gameObject.AddComponent<Button>(); b.targetGraphic = t;
                b.onClick.AddListener(() => { setTab = k; Sfx.I.Play("tap", .8f); RefreshSettings(); });
                setTabs[i] = t; setTabTxt[i] = Label(t.transform, tabs[i], 30, Color.white, c, Vector2.zero, new Vector2(340, 80));
                var page = new GameObject("page", typeof(RectTransform)); page.transform.SetParent(settings.transform, false);
                var pr = page.GetComponent<RectTransform>(); pr.anchorMin = new Vector2(0, 0); pr.anchorMax = new Vector2(1, 1); pr.offsetMin = new Vector2(480, 80); pr.offsetMax = new Vector2(-80, -200);
                setPages[i] = page;
            }
            Img(settings.transform, "div", TT.SWhite, new Color(1, 1, 1, .08f), new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero).rectTransform.offsetMin = new Vector2(440, 80);

            Label(settings.transform, "Something not right? Play one fight, then send its numbers (no pictures, no names).", 20, Dim, new Vector2(0, 0), new Vector2(230, 216), new Vector2(360, 100), TextAnchor.LowerCenter, true); Btn(settings.transform, "SEND TEST REPORT", new Vector2(0, 0), new Vector2(230, 116), new Vector2(360, 84), () => Report.Send(g)).fontSize = 24; Btn(settings.transform, "SPEED TEST  40 s", new Vector2(0, 0), new Vector2(230, 316), new Vector2(360, 72), () => { if (play.activeSelf) return; ShowSettings(false); SpeedTest.Run(g); }).fontSize = 22;
            var gp = setPages[0].transform;
            rowGap = 112; Row(gp, 0, "QUALITY", "SMOOTH keeps 60 fps on most phones. ULTRA looks best.", new[] { "SMOOTH", "BALANCED", "ULTRA" }, () => Settings.Quality, v => Settings.Quality = v);
            Row(gp, 1, "FRAME RATE", "60 is smoother, 30 saves battery.", new[] { "30 FPS", "60 FPS" }, () => Settings.Fps >= 60 ? 1 : 0, v => Settings.Fps = v == 1 ? 60 : 30);
            Row(gp, 2, "SMOOTH VIEW", "The room keeps moving between two camera pictures. OFF if the picture looks strange.", new[] { "OFF", "ON" }, () => Settings.Steady ? 1 : 0, v => { Settings.Steady = v == 1; SteadyView.Switched(); });
            Row(gp, 3, "REAL WORLD", "Sofas, doors and walls hide robots and stop shots.", new[] { "OFF", "ON" }, () => g.floor.RealWorld ? 1 : 0, v => g.floor.SetRealWorld(v == 1));
            Row(gp, 4, "SHADOWS", "Robots cast shadows on your floor.", new[] { "OFF", "ON" }, () => g.floor.Shadows ? 1 : 0, v => g.floor.SetShadows(v == 1));
            Row(gp, 6, "BRIGHTNESS", "SEVEN DOORS: how light the street is.", new[] { "DARK", "LOW", "NORMAL", "HIGH", "BRIGHT" }, () => Mathf.Clamp(Mathf.RoundToInt((Settings.Bright - .43f) / .22f) + 2, 0, 4), v => Settings.Bright = Mathf.Clamp01(.43f + (v - 2) * .22f));
            Row(gp, 5, "SHOW FPS", "A frame counter beside the pause button.", new[] { "OFF", "ON" }, () => Settings.ShowFps ? 1 : 0, v => { Settings.ShowFps = v == 1; });

            rowGap = 150; var ap = setPages[1].transform;
            Row(ap, 0, "SOUND EFFECTS", "Guns, hits and robots.", Steps, () => Step(Settings.SoundVol), v => Settings.SoundVol = v / 4f);
            Row(ap, 1, "MUSIC", "Menu and battle music.", Steps, () => Step(Settings.MusicVol), v => Settings.MusicVol = v / 4f);
            Row(ap, 2, "VOICES", "Your crew on the radio.", Steps, () => Step(Settings.VoiceVol), v => Settings.VoiceVol = v / 4f);
            Row(ap, 3, "VIBRATION", "The phone kicks with every shot and hit.", new[] { "OFF", "ON" }, () => Settings.Vibration ? 1 : 0, v => Settings.Vibration = v == 1);
            Label(ap, "Movements in SEVEN DOORS, changed by us: 100STYLE dataset by I. Mason, S. Starke and T. Komura (CC BY 4.0), CMU Graphics Lab Motion Capture Database, Quaternius.", 20, Dim, new Vector2(0, 0), new Vector2(860, 24), new Vector2(1680, 60), TextAnchor.LowerLeft, true);

            var cp = setPages[2].transform;
            rowGap = 126; Row(cp, 0, "FIRE CONTROLS", "Split screen: hold right half to fire, left half to aim. Buttons: glass FIRE and AIM buttons that jump under your thumb and follow it.", new[] { "SPLIT SCREEN", "BUTTONS" }, () => Settings.Controls, v => Settings.Controls = v);
            Row(cp, 1, "HANDED", "Which side fires.", new[] { "RIGHT", "LEFT" }, () => Settings.LeftHanded ? 1 : 0, v => Settings.LeftHanded = v == 1);
            Row(cp, 2, "AIM ASSIST", "Near misses on robots still count.", new[] { "OFF", "ON" }, () => Settings.AimAssist ? 1 : 0, v => Settings.AimAssist = v == 1);
            Row(cp, 3, "CROSSHAIR", "Colour of the aim mark.", Settings.CrossNames, () => Settings.Crosshair, v => Settings.Crosshair = v);
            Row(cp, 4, "PEOPLE DETECTION", "Every mode: the camera sees people's exact shape, so hits land on the real body. Turn off only if the game lags.", new[] { "OFF", "ON" }, () => Settings.CameraLock ? 1 : 0, v => Settings.CameraLock = v == 1);
            rowGap = 150;
            { var b = Glass(cp, new Vector2(0, 0), new Vector2(880, 10), new Vector2(1720, 92), new Color(.86f, .42f, .12f, .92f)); Label(b.transform, "SEVEN DOORS:  MOVE, RESIZE AND FADE EVERY BUTTON", 32, Color.white, c, Vector2.zero, new Vector2(1680, 60)); Tap(b, () => { bool doors = g.InDoors; ShowSettings(false); if (doors) EditControls(); else EditControls(() => ShowSettings(true)); }); }
            settings.SetActive(false);
        }

        float rowGap = 150; void Row(Transform page, int i, string name, string help, string[] opts, Func<int> get, Action<int> set)
        {
            float y = -60 - i * rowGap;
            Label(page, name, 32, Color.white, new Vector2(0, 1), new Vector2(440, y + 24), new Vector2(880, 44), TextAnchor.MiddleLeft);
            Label(page, help, 22, Dim, new Vector2(0, 1), new Vector2(440, y - 34), new Vector2(880, 64), TextAnchor.UpperLeft, true);
            var ch = new Choice { bg = new Image[opts.Length], tx = new Text[opts.Length], get = get };
            float w = Mathf.Min(220, 820f / opts.Length - 10);
            for (int k = 0; k < opts.Length; k++)
            {
                int v = k;
                var bg = Glass(page, new Vector2(1, 1), new Vector2(-(opts.Length - k - .5f) * (w + 10), y), new Vector2(w, 78));
                bg.raycastTarget = true; bg.gameObject.AddComponent<Pop>();
                var b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg;
                b.onClick.AddListener(() => { set(v); Sfx.I.Play("tap", .8f); TT.Vibrate(10); RefreshSettings(); });
                ch.bg[k] = bg; ch.tx[k] = Label(bg.transform, opts[k], opts.Length > 3 ? 22 : 26, Color.white, new Vector2(.5f, .5f), Vector2.zero, new Vector2(w, 66));
            }
            choices.Add(ch);
        }

        void RefreshSettings()
        {
            for (int i = 0; i < 3; i++)
            {
                bool on = i == setTab;
                setPages[i].SetActive(on);
                setTabs[i].color = on ? new Color(.86f, .25f, .22f, .88f) : Ink;
                setTabTxt[i].color = on ? Color.white : new Color(1, 1, 1, .7f);
            }
            foreach (var ch in choices)
            {
                int cur = ch.get();
                for (int k = 0; k < ch.bg.Length; k++)
                {
                    bool on = k == cur;
                    ch.bg[k].color = on ? new Color(1f, .62f, .2f, 1) : Ink;
                    ch.tx[k].color = on ? new Color(.08f, .04f, .02f) : new Color(1, 1, 1, .75f);
                    var sh = ch.tx[k].GetComponent<Shadow>(); if (sh) sh.enabled = !on;
                }
            }
        }

        public void ShowSettings(bool on)
        {
            if (!settings) return;
            FadeIn(settings, on);
            bool fight = play.activeSelf; if (on) { settings.transform.SetAsLastSibling(); RefreshSettings(); if (g.Stage) g.Stage.Look(StageView.Plain); } else { if (fight) OpenPause(); else if (g.Stage) g.Stage.Look(StageView.Home); }
            if (!fight) menu.SetActive(!on);
        }

        /* ---------- button controls (BUTTONS mode): floating glass FIRE and AIM ----------
           Touch anywhere on the fire side and the FIRE button jumps under your thumb and follows it while held;
           let go and it drifts back to its resting spot. The aim side works the same way. */
        RectTransform fireRt, aimRt; Image fireIn, aimIn; Vector2 fireRest, aimRest;
        GameObject fireBtn, aimBtn;
        void BuildControls(Transform play)
        {
            fireBtn = FloatBtn(play, "FIRE", 220, new Color(1f, .45f, .2f), out fireRt, out fireIn);
            aimBtn = FloatBtn(play, "AIM", 180, new Color(.3f, .9f, 1f), out aimRt, out aimIn);
        }
        GameObject FloatBtn(Transform p, string t, float size, Color tint, out RectTransform rt, out Image inner)
        {
            var bg = Img(p, "float", TT.SGlassDisc, Color.white, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one * size);
            bg.raycastTarget = false;                  // visual only: the fire / aim side of the screen takes the touch
            inner = Img(bg.transform, "in", TT.SGlow, new Color(tint.r, tint.g, tint.b, .28f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.one * size * .78f);
            inner.raycastTarget = false;
            Label(bg.transform, t, 30, Color.white, new Vector2(.5f, .5f), Vector2.zero, Vector2.one * size);
            rt = bg.rectTransform;
            return bg.gameObject;
        }
        // screen pixels -> canvas units (canvas scales with height, 1080 tall)
        static Vector2 ToCanvas(Vector2 px) => px * CanvasK;
        void TickControls(float dt, Weapon w)
        {
            if (!fireBtn || !fireBtn.activeSelf) return;
            float k = 1 - Mathf.Exp(-dt * 30), back = 1 - Mathf.Exp(-dt * 8);
            Move(fireRt, fireIn, w.FireDown, w.FirePos, fireRest, w.Firing);
            Move(aimRt, aimIn, w.AimDown, w.AimPos, aimRest, w.Aim > .5f);
            void Move(RectTransform rt, Image inner, bool down, Vector2 px, Vector2 rest, bool active)
            {
                var target = down ? ToCanvas(px) : rest;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, target, down ? k : back);
                float s = down ? .94f : 1f; rt.localScale = Vector3.Lerp(rt.localScale, Vector3.one * s, k);
                var c = inner.color; c.a = Mathf.Lerp(c.a, active ? .55f : down ? .4f : .22f, k); inner.color = c;
            }
        }
        // called when a game starts: which controls show, and which side fires
        public void ApplyControls()
        {
            bool buttons = Settings.Controls == 1;
            g.Weapon.HalfScreen = !buttons; g.Weapon.FloatButtons = buttons;
            if (fireBtn)
            {
                fireBtn.SetActive(buttons); aimBtn.SetActive(buttons);
                bool left = Settings.LeftHanded;
                float wCanvas = Screen.width * CanvasK;
                // resting spots: lower corners, clear of the bottom-centre glass buttons
                fireRest = new Vector2(left ? 250 : wCanvas - 250, 330);
                aimRest = new Vector2(left ? wCanvas - 230 : 230, 330);
                fireRt.anchoredPosition = fireRest; aimRt.anchoredPosition = aimRest;
            }
        }
    }
}
