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
        int setTab;
        class Choice { public Image[] bg; public Text[] tx; public Func<int> get; }
        readonly List<Choice> choices = new List<Choice>();
        static readonly string[] Steps = { "OFF", "25", "50", "75", "100" };
        static int Step(float v) => Mathf.Clamp(Mathf.RoundToInt(v * 4), 0, 4);

        void BuildSettings()
        {
            settings = Panel("settings", new Color(.01f, .015f, .025f, .94f));
            var c = new Vector2(.5f, .5f);
            Label(settings.transform, "SETTINGS", 64, Color.white, new Vector2(0, 1), new Vector2(330, -85), new Vector2(560, 90), TextAnchor.MiddleLeft);
            Btn(settings.transform, "DONE", new Vector2(1, 1), new Vector2(-170, -80), new Vector2(260, 90), () => ShowSettings(false), true).fontSize = 36;
            string[] tabs = { "GRAPHICS", "AUDIO", "CONTROLS" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var t = Img(settings.transform, "tab", TT.SWhite, Color.clear, new Vector2(0, 1), new Vector2(0, 1), new Vector2(230, -260 - i * 100), new Vector2(360, 84));
                t.raycastTarget = true; t.gameObject.AddComponent<Pop>();
                var b = t.gameObject.AddComponent<Button>(); b.targetGraphic = t;
                b.onClick.AddListener(() => { setTab = k; Sfx.I.Play("tap", .8f); RefreshSettings(); });
                setTabs[i] = t; setTabTxt[i] = Label(t.transform, tabs[i], 30, Color.white, c, Vector2.zero, new Vector2(340, 80));
                var page = new GameObject("page", typeof(RectTransform)); page.transform.SetParent(settings.transform, false);
                var pr = page.GetComponent<RectTransform>(); pr.anchorMin = new Vector2(0, 0); pr.anchorMax = new Vector2(1, 1); pr.offsetMin = new Vector2(480, 80); pr.offsetMax = new Vector2(-80, -200);
                setPages[i] = page;
            }
            Img(settings.transform, "div", TT.SWhite, new Color(1, 1, 1, .08f), new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero).rectTransform.offsetMin = new Vector2(440, 80);

            var gp = setPages[0].transform;
            Row(gp, 0, "QUALITY", "SMOOTH keeps 60 fps on most phones. ULTRA looks best.", new[] { "SMOOTH", "BALANCED", "ULTRA" }, () => Settings.Quality, v => Settings.Quality = v);
            Row(gp, 1, "FRAME RATE", "60 is smoother, 30 saves battery.", new[] { "30 FPS", "60 FPS" }, () => Settings.Fps >= 60 ? 1 : 0, v => Settings.Fps = v == 1 ? 60 : 30);
            Row(gp, 2, "REAL WORLD", "Sofas, doors and walls hide robots and stop shots.", new[] { "OFF", "ON" }, () => g.floor.RealWorld ? 1 : 0, v => g.floor.SetRealWorld(v == 1));
            Row(gp, 3, "SHADOWS", "Robots cast shadows on your floor.", new[] { "OFF", "ON" }, () => g.floor.Shadows ? 1 : 0, v => g.floor.SetShadows(v == 1));
            Row(gp, 4, "SHOW FPS", "A frame counter in the top corner.", new[] { "OFF", "ON" }, () => Settings.ShowFps ? 1 : 0, v => { Settings.ShowFps = v == 1; fpsText.gameObject.SetActive(v == 1); });

            var ap = setPages[1].transform;
            Row(ap, 0, "SOUND EFFECTS", "Guns, hits and robots.", Steps, () => Step(Settings.SoundVol), v => Settings.SoundVol = v / 4f);
            Row(ap, 1, "MUSIC", "Menu and battle music.", Steps, () => Step(Settings.MusicVol), v => Settings.MusicVol = v / 4f);
            Row(ap, 2, "VIBRATION", "The phone kicks with every shot and hit.", new[] { "OFF", "ON" }, () => Settings.Vibration ? 1 : 0, v => Settings.Vibration = v == 1);

            var cp = setPages[2].transform;
            Row(cp, 0, "FIRE CONTROLS", "Split screen: hold right half to fire, left half to aim. Buttons: glass FIRE and AIM buttons that jump under your thumb and follow it.", new[] { "SPLIT SCREEN", "BUTTONS" }, () => Settings.Controls, v => Settings.Controls = v);
            Row(cp, 1, "HANDED", "Which side fires.", new[] { "RIGHT", "LEFT" }, () => Settings.LeftHanded ? 1 : 0, v => Settings.LeftHanded = v == 1);
            Row(cp, 2, "AIM ASSIST", "Near misses on robots still count.", new[] { "OFF", "ON" }, () => Settings.AimAssist ? 1 : 0, v => Settings.AimAssist = v == 1);
            Row(cp, 3, "CROSSHAIR", "Colour of the aim mark.", Settings.CrossNames, () => Settings.Crosshair, v => Settings.Crosshair = v);
            Row(cp, 4, "PLAYER LOCK", "Multiplayer: the camera finds people so hits land on the real body. Turn off only if the game lags.", new[] { "OFF", "ON" }, () => Settings.CameraLock ? 1 : 0, v => Settings.CameraLock = v == 1);
            settings.SetActive(false);
        }

        void Row(Transform page, int i, string name, string help, string[] opts, Func<int> get, Action<int> set)
        {
            float y = -60 - i * 150;
            Label(page, name, 32, Color.white, new Vector2(0, 1), new Vector2(260, y + 18), new Vector2(520, 44), TextAnchor.MiddleLeft);
            Label(page, help, 22, Dim, new Vector2(0, 1), new Vector2(260, y - 22), new Vector2(520, 60), TextAnchor.UpperLeft, true);
            var ch = new Choice { bg = new Image[opts.Length], tx = new Text[opts.Length], get = get };
            float w = Mathf.Min(220, 820f / opts.Length - 10);
            for (int k = 0; k < opts.Length; k++)
            {
                int v = k;
                var bg = Img(page, "opt", TT.SWhite, Color.clear, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-(opts.Length - k - .5f) * (w + 10), y), new Vector2(w, 70));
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
                setTabs[i].color = on ? new Color(1, 1, 1, .1f) : Color.clear;
                setTabTxt[i].color = on ? new Color(1f, .62f, .25f) : new Color(1, 1, 1, .6f);
            }
            foreach (var ch in choices)
            {
                int cur = ch.get();
                for (int k = 0; k < ch.bg.Length; k++)
                {
                    bool on = k == cur;
                    ch.bg[k].color = on ? new Color(1f, .58f, .2f, .95f) : new Color(1, 1, 1, .07f);
                    ch.tx[k].color = on ? new Color(.08f, .04f, .02f) : new Color(1, 1, 1, .75f);
                    var sh = ch.tx[k].GetComponent<Shadow>(); if (sh) sh.enabled = !on;
                }
            }
        }

        public void ShowSettings(bool on)
        {
            if (!settings) return;
            FadeIn(settings, on);
            if (on) { settings.transform.SetAsLastSibling(); RefreshSettings(); }
            menu.SetActive(!on);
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
        static Vector2 ToCanvas(Vector2 px) => px * (1080f / Mathf.Max(1, Screen.height));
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
                float wCanvas = Screen.width * 1080f / Mathf.Max(1, Screen.height);
                // resting spots: lower corners, clear of the bottom-centre glass buttons
                fireRest = new Vector2(left ? 250 : wCanvas - 250, 330);
                aimRest = new Vector2(left ? wCanvas - 230 : 230, 330);
                fireRt.anchoredPosition = fireRest; aimRt.anchoredPosition = aimRest;
            }
        }
    }
}
