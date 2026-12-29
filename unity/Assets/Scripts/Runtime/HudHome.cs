// Home, the campaign map with its briefing, and the results screens.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        Text playTxt, playSub, modeName, modeInfo, menuName, menuLevel, overTitle, overScore, overInfo; Image modePic, storyBar; int mode; GameObject modePanel; readonly Image[] modeTab = new Image[6], modeEdge = new Image[6]; readonly Text[] modeSub = new Text[6]; static readonly int[] ModeOrder = { 5, 0, 1, 2, 3, 4 }; readonly RectTransform[] plus = new RectTransform[2]; readonly CanvasGroup[] plusG = new CanvasGroup[2]; RawImage chipFace; Text emoteHint;
        static readonly string[] ModeNames = { "STORY", "SURVIVAL", "MULTIPLAYER", "SQUAD VS ROBOTS", "TRAINING", "SEVEN DOORS" };
        static readonly string[] ModeSubs = { "", "ENDLESS WAVES IN YOUR ROOM", "FRIENDS ON THE SAME WI-FI", "TEAM UP, DEFEND THE CORE", "PRACTISE WITH NO RISK", "NEW MAP: THE HARBOUR  ·  4 AGAINST 4" };
        static readonly string[] ModeText = { "One Deepavali night, seven doors, twelve missions in your own room. And a voice that never lies.", "Wave after wave comes through the portals. How long can you hold your room?", "Shoot your friends for real. Free for all or two teams, up to 8 phones.", "You and your friends stand around one core and fight the same robots.", "Targets and slow drones. Learn the guns and the reload.", "Shoot an enemy, take his key, run to the shining door. The first team with 4 doors wins." };
        static readonly Ico[] ModeIco = { Ico.Story, Ico.Waves, Ico.Duo, Ico.Shield, Ico.Target, Ico.Gate };
        public static Sprite ModeArt(int i) => sMode[i] ? sMode[i] : sMode[i] = i == 5 ? Cell("Street/card", 0, 1, 1) : Cell("rw_modes", i, 5, 1); static readonly Sprite[] sMode = new Sprite[6];

        void Side(Transform p, bool left, float w, float a) { var i = Img(p, "side", TT.SWhite, Color.white, new Vector2(left ? 0 : 1, 0), new Vector2(left ? 0 : 1, 1), Vector2.zero, Vector2.zero); var r = i.rectTransform; r.pivot = new Vector2(left ? 0 : 1, .5f); r.sizeDelta = new Vector2(w, 8); r.anchoredPosition = new Vector2(left ? -140 : 140, 0); var c = new Color(.02f, .01f, .05f, a); var z = new Color(.02f, .01f, .05f, 0); Fade(i, left ? c : z, left ? z : c); }
        Image Band(Transform p, bool top, float h, float a) { var i = Img(p, "band", TT.SWhite, Color.white, new Vector2(0, top ? 1 : 0), new Vector2(1, top ? 1 : 0), Vector2.zero, Vector2.zero); var r = i.rectTransform; r.pivot = new Vector2(.5f, top ? 1 : 0); r.sizeDelta = new Vector2(280, h); r.anchoredPosition = Vector2.zero; var c = new Color(.02f, .01f, .05f, a); var z = new Color(.02f, .01f, .05f, 0); Fade(i, top ? z : c, top ? c : z, true); return i; }
        RawImage Raw(Transform p, Texture t, Vector2 anchor, Vector2 pos, Vector2 size) { var go = new GameObject("raw", typeof(RectTransform)); go.transform.SetParent(p, false); var r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = anchor; r.anchoredPosition = pos; r.sizeDelta = size; var i = go.AddComponent<RawImage>(); i.texture = t; i.raycastTarget = false; return i; }
        // a wide menu button with an icon, a lit edge on its left, and an optional line under the name
        Text NavBtn(Transform p, Ico ico, string t, string sub, Vector2 anchor, Vector2 pos, Vector2 size, Action click, float delay)
        {
            var b = Glass(p, anchor, pos, size, new Color(.04f, .03f, .075f, .84f)); Slide(b, new Vector2(-150, 0), delay); Fade(b, Color.white, new Color(1, 1, 1, .62f)); var bar = Img(b.transform, "bar", TT.SWhite, Sun, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero); bar.rectTransform.sizeDelta = new Vector2(5, -34); bar.rectTransform.anchoredPosition = new Vector2(3, 0);
            Pic(b.transform, Icon(ico), Color.white, new Vector2(0, .5f), new Vector2(58, 0), 50); var l = Label(b.transform, t, 31, Color.white, new Vector2(0, .5f), new Vector2(100 + (size.x - 110) * .5f, sub == null ? 0 : 12), new Vector2(size.x - 118, 44), TextAnchor.MiddleLeft); OneLine(l); if (sub != null) Label(b.transform, sub, 17, Dim, new Vector2(0, .5f), new Vector2(100 + (size.x - 110) * .5f, -20), new Vector2(size.x - 110, 26), TextAnchor.MiddleLeft, true); Tap(b, click); return l;
        }

        void BuildMenu()
        {
            menu = Panel("menu", new Color(0, 0, 0, 0)); var c = Mid; if (PlayerPrefs.GetInt("sd-shown", 0) == 0) { PlayerPrefs.SetInt("sd-shown", 1); PlayerPrefs.SetInt("rw-mode", 5); } mode = Mathf.Clamp(PlayerPrefs.GetInt("rw-mode", 5), 0, 5); var t = menu.transform;
            Side(t, true, 640, .62f); Side(t, false, 860, .5f); Band(t, true, 210, .66f); Band(t, false, 260, .6f);
            var lt = Resources.Load<Texture2D>("rw_logo"); if (lt) { var lg = Img(t, "logo", TT.Spr(lt), Color.white, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -80), new Vector2(620, 166)); lg.preserveAspect = true; Slide(lg, new Vector2(0, 60)); }
            BuildProfileChip(t); IconBtn(t, Ico.Gear, new Vector2(1, 1), new Vector2(-92, -78), 96, () => ShowSettings(true));

            /* left: where to go */
            float y0 = 640; NavBtn(t, Ico.Person, "CHARACTER", "YOUR FIGHTER AND YOUR FACE", new Vector2(0, 0), new Vector2(238, y0), new Vector2(400, 98), () => Show("hero"), .02f); NavBtn(t, Ico.Fire, "ARMORY", "TWO GUNS, SKINS, GUN STUDIO", new Vector2(0, 0), new Vector2(238, y0 - 112), new Vector2(400, 98), () => Show("armory"), .05f); NavBtn(t, Ico.Story, "STORY MAP", "THE SEVENTH DOOR", new Vector2(0, 0), new Vector2(238, y0 - 224), new Vector2(400, 98), () => Show("story"), .08f); NavBtn(t, Ico.Duo, "PLAY WITH FRIENDS", "HOST OR JOIN ON WI-FI", new Vector2(0, 0), new Vector2(238, y0 - 336), new Vector2(400, 98), Friends, .11f); NavBtn(t, Ico.Gear, "CONTROLS", "MOVE AND RESIZE EVERY BUTTON", new Vector2(0, 0), new Vector2(238, y0 - 448), new Vector2(400, 98), () => { menu.SetActive(false); if (g.Stage) g.Stage.Look(StageView.Plain); EditControls(() => { menu.SetActive(true); if (g.Stage) g.Stage.Look(StageView.Home); }); }, .14f);

            /* right: what to play */
            var mc = Glass(t, new Vector2(1, 0), new Vector2(-330, 340), new Vector2(560, 236), new Color(.04f, .03f, .075f, .8f)); Slide(mc, new Vector2(170, 0), .06f); modePic = Img(mc.transform, "art", ModeArt(mode), Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); modePic.rectTransform.offsetMin = new Vector2(4, 4); modePic.rectTransform.offsetMax = new Vector2(-4, -4); modePic.preserveAspect = false;
            { var sh = Img(mc.transform, "sh", TT.SWhite, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); sh.rectTransform.offsetMin = new Vector2(4, 4); sh.rectTransform.offsetMax = new Vector2(-4, -4); Fade(sh, new Color(.03f, .02f, .06f, .92f), new Color(.03f, .02f, .06f, .05f)); }
            modeName = Label(mc.transform, "", 46, Color.white, new Vector2(0, 1), new Vector2(270, -62), new Vector2(480, 60), TextAnchor.MiddleLeft); modeInfo = Label(mc.transform, "", 21, Sun, new Vector2(0, 1), new Vector2(270, -104), new Vector2(480, 30), TextAnchor.MiddleLeft, true); var ch = Glass(mc.transform, new Vector2(0, 0), new Vector2(136, 48), new Vector2(214, 58), new Color(1, 1, 1, .13f)); Label(ch.transform, "CHANGE MODE", 21, Color.white, c, Vector2.zero, new Vector2(210, 50), TextAnchor.MiddleCenter, true); Tap(mc, () => ShowModes(true));
            Img(mc.transform, "bb", TT.SWhite, new Color(1, 1, 1, .16f), new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(-8, 6); storyBar = Img(mc.transform, "bf", TT.SWhite, Color.white, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero); storyBar.rectTransform.sizeDelta = new Vector2(-8, 6); storyBar.type = Image.Type.Filled; storyBar.fillMethod = Image.FillMethod.Horizontal; Fade(storyBar, Sun, Rose);
            playTxt = Btn(t, "START", new Vector2(1, 0), new Vector2(-330, 126), new Vector2(560, 164), Go, true); playTxt.fontSize = 82; playTxt.rectTransform.anchoredPosition = new Vector2(0, 15); playSub = Label(playTxt.transform.parent, "", 21, new Color(Night.r, Night.g, Night.b, .8f), c, new Vector2(0, -50), new Vector2(540, 28), TextAnchor.MiddleCenter, true); Gone(playSub.GetComponent<Shadow>());

            /* under the fighter: name, and a few moves */
            menuName = Label(t, "", 40, Color.white, new Vector2(.5f, 0), new Vector2(-60, 140), new Vector2(700, 50)); menuLevel = Label(t, "", 21, Sun, new Vector2(.5f, 0), new Vector2(-60, 106), new Vector2(700, 30), TextAnchor.MiddleCenter, true);
            string[] em = { "WAVE", "DANCE", "CHEER", "CLAP" }; for (int i = 0; i < 4; i++) { int k = i; var b = Glass(t, new Vector2(.5f, 0), new Vector2(-60 + (i - 1.5f) * 152, 48), new Vector2(142, 56), new Color(.04f, .03f, .075f, .55f)); Label(b.transform, em[i], 21, new Color(1, 1, 1, .85f), c, Vector2.zero, new Vector2(140, 50), TextAnchor.MiddleCenter, true); Tap(b, () => EmoteMe(k), "none"); }
            // empty places left and right of you: friends stand there
            for (int i = 0; i < 2; i++) { var b = Img(t, "plus", TT.SRing, new Color(1, 1, 1, .55f), c, c, Vector2.zero, new Vector2(104, 104)); Pic(b.transform, Icon(Ico.Plus), Color.white, c, Vector2.zero, 46); Label(b.transform, "FRIEND", 18, new Color(1, 1, 1, .7f), new Vector2(.5f, 0), new Vector2(0, -20), new Vector2(160, 26), TextAnchor.MiddleCenter, true); Tap(b, Friends); plus[i] = b.rectTransform; plusG[i] = b.gameObject.AddComponent<CanvasGroup>(); plusG[i].alpha = Application.isPlaying ? 0 : 1; }
            BuildMeta(t); BuildGift(t); BuildModes(); BuildArmory(); BuildHero(); BuildSettings();
        }
        // friends: in the street when that is the chosen mode, otherwise in your own room
        void Friends() { if (mode == 5) g.OpenStreet(); else g.OpenMultiplayer(); }
        void Go()
        {
            if (mode == 5) g.OpenStreet(); else if (mode == 0) g.StartStory(Story.Finished ? Story.All.Length - 1 : Story.NextUp); else if (mode == 3) { PlayerPrefs.SetInt("tt-mpmode", 2); g.OpenMultiplayer(); }
            else if (mode == 2) { if (PlayerPrefs.GetInt("tt-mpmode", 0) == 2) PlayerPrefs.SetInt("tt-mpmode", 0); g.OpenMultiplayer(); } else g.StartRun(mode == 4);
        }
        void EmoteMe(int k)
        {
            if (!g.Stage) return; bool f = FighterData.Female(Loadout.Fighter); string m = k == 0 ? (f ? "fWave" : UnityEngine.Random.value < .5f ? "wave" : "wave2") : k == 1 ? (f ? "fDance" : "dance" + UnityEngine.Random.Range(1, 4)) : k == 2 ? (f ? "fCheer" : UnityEngine.Random.value < .5f ? "cheer4" : "cheer3") : f ? "fCheer" : "clap"; g.Stage.Emote("me", m); if (Sfx.I) Sfx.I.Play("tap", .5f, 1.2f);
        }
        // the choice of modes: six tall cards
        void BuildModes()
        {
            modePanel = Panel("modes", new Color(.025f, .015f, .05f, .86f)); var t = modePanel.transform; Label(t, "CHOOSE A MODE", 58, Color.white, new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(1200, 80)); Btn(t, "BACK", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => ShowModes(false)).fontSize = 28;
            for (int c = 0; c < 6; c++)
            {
                int i = ModeOrder[c], k = i; var b = Glass(t, Mid, new Vector2((c - 2.5f) * 362, -50), new Vector2(346, 780), new Color(.05f, .04f, .09f, .95f)); Slide(b, new Vector2(0, -90), .03f * c); modeTab[i] = b; modeEdge[i] = b.transform.GetChild(0).GetComponent<Image>(); var a = Img(b.transform, "art", ModeArt(i), Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); a.rectTransform.offsetMin = new Vector2(6, 6); a.rectTransform.offsetMax = new Vector2(-6, -6);
                var sh = Img(b.transform, "sh", TT.SWhite, Color.white, new Vector2(0, 0), new Vector2(1, .72f), Vector2.zero, Vector2.zero); sh.rectTransform.offsetMin = new Vector2(6, 6); sh.rectTransform.offsetMax = new Vector2(-6, 0); Fade(sh, new Color(.03f, .02f, .06f, .97f), new Color(.03f, .02f, .06f, 0), true);
                Pic(b.transform, Icon(ModeIco[i]), Sun, new Vector2(0, 0), new Vector2(54, 300), 54); var n = Label(b.transform, ModeNames[i], 36, Color.white, new Vector2(.5f, 0), new Vector2(0, 244), new Vector2(298, 50), TextAnchor.MiddleLeft); OneLine(n, 22); modeSub[i] = Label(b.transform, ModeSubs[i], 17, Sun, new Vector2(.5f, 0), new Vector2(0, 206), new Vector2(298, 28), TextAnchor.MiddleLeft, true); OneLine(modeSub[i], 12); Label(b.transform, ModeText[i], 21, new Color(1, 1, 1, .8f), new Vector2(.5f, 0), new Vector2(0, 108), new Vector2(298, 160), TextAnchor.UpperLeft, true);
                Tap(b, () => { mode = k; PlayerPrefs.SetInt("rw-mode", k); ShowModes(false); RefreshMenu(); });
            }
            modePanel.SetActive(false);
        }
#if UNITY_EDITOR
        public void CheckModes() => ShowModes(true);
#endif
        void ShowModes(bool on) { FadeIn(modePanel, on); if (on) { modePanel.transform.SetAsLastSibling(); RefreshMenu(); } if (g.Stage) g.Stage.Look(on ? StageView.Plain : StageView.Home); }

        public void RefreshMenu()
        {
            int best = PlayerPrefs.GetInt("tt-best", 0), nx = Story.NextUp; var m = Story.All[nx]; string st = Story.Finished ? "COMPLETE  ·  " + Story.Total + " / " + Story.All.Length * 3 + " STARS" : "CHAPTER " + (m.chapter + 1) + "  ·  " + m.title;
            modeName.text = ModeNames[mode]; modeInfo.text = mode == 0 ? st : mode == 1 && best > 0 ? "YOUR BEST  " + TT.Commas(best) : ModeSubs[mode]; modePic.sprite = ModeArt(mode); Crop(modePic, 560f / 236f, .30f); storyBar.fillAmount = mode != 0 ? 0 : Story.Finished ? 1 : nx / (float)Story.All.Length; modeSub[0].text = st;
            playTxt.text = mode == 0 ? (nx == 0 && Story.Total == 0 ? "START" : "CONTINUE") : mode == 2 || mode == 3 ? "SQUAD UP" : "START"; playSub.text = mode == 0 ? (Story.Finished ? "PLAY THE LAST MISSION AGAIN" : "MISSION " + (nx + 1) + "  ·  " + m.title) : mode == 5 ? "SHOOT  \u00b7  TAKE THE KEY  \u00b7  RUN TO THE DOOR" : ModeSubs[mode];
            for (int i = 0; i < 6; i++) modeEdge[i].color = i == mode ? new Color(1f, .8f, .5f, 1) : Rim; menuName.text = Mp.MyName; menuLevel.text = "LEVEL " + Progress.Level + "  ·  " + FighterData.Names[FighterData.IndexOf(Loadout.Fighter)]; RefreshChip(); RefreshMeta(); RefreshGift();
        }
        // shows only a band of a tall picture (k = middle of the band, from the top)
        static void Crop(Image i, float aspect, float k) { var s = i.sprite; if (!s || !s.texture) return; var r = s.rect; float h = r.width / aspect; if (h > r.height) return; var q = new Rect(r.x, Mathf.Clamp(r.yMax - r.height * k - h * .5f, r.y, r.yMax - h), r.width, h); i.sprite = Sprite.Create(s.texture, q, Mid, 100, 0, SpriteMeshType.FullRect); }
        void TickHome(float dt)
        {
            if (!menu || !menu.activeSelf || !g.Stage || !g.viewCam) return; var size = canvas.rect.size; for (int i = 0; i < 2; i++) { var v = g.Stage.ScreenOf(new Vector3(i == 0 ? -1.18f : 1.18f, .98f, .35f)); plus[i].anchoredPosition = new Vector2((v.x - .5f) * size.x, (v.y - .5f) * size.y); float p = 1 + .04f * Mathf.Sin(Time.unscaledTime * 2.2f + i); plus[i].localScale = Vector3.one * p; plusG[i].alpha = Mathf.MoveTowards(plusG[i].alpha, g.Stage.Settled ? 1 : 0, dt * (g.Stage.Settled ? 2.2f : 9)); plusG[i].blocksRaycasts = plusG[i].alpha > .5f; }
        }

        /* ---------- the campaign ---------- */
        GameObject storyMap, storyEnd; readonly Image[] tile = new Image[12], tileEdge = new Image[12], tileIco = new Image[12]; readonly Text[] tileTxt = new Text[12]; readonly Image[,] tileStar = new Image[12, 3]; int pick; Text brTitle, brPlace, brText, brGoal, brXp, brCoin, brGo; RawImage brFace; Image brGoalIco; Text stStars;
        readonly Text[] filmBtn = new Text[4]; Text enTitle, enSub, enTime, enScore, enKills, enXp, enCoins, enNext; readonly Image[] enStar = new Image[3]; int enStars; float enT; GameObject enNextGo; RawImage enFace; Text enQuote;
        static readonly Ico[] GoalIco = { Ico.Bot, Ico.Gate, Ico.Core, Ico.Uplink, Ico.Boss };
        static string GoalText(Mission m) => m.goal == Goal.Clear ? "Destroy " + m.count + " robots" : m.goal == Goal.Gates ? "Close " + m.count + " rift gates around you" : m.goal == Goal.Cores ? "Walk to " + m.count + " data cores" : m.goal == Goal.Uplink ? "Stand in the circle for " + (int)m.time + " s" : m.count > 1 ? "Defeat " + m.count + " Wardens" : m.robots[0] == Story.Warden ? "Defeat the Warden" : "Defeat Vedhalam";
        // results stand left of the middle, so the fighter has room on the right
        static Transform Lefter(Transform p) { var r = new GameObject("left", typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(p, false); r.anchorMin = r.anchorMax = Mid; r.sizeDelta = Vector2.zero; r.anchoredPosition = new Vector2(-322, 0); return r; }
        void BuildStory()
        {
            storyMap = Panel("story", new Color(.02f, .012f, .03f, 1)); var c = Mid; var t = storyMap.transform; { var bg = Raw(t, Resources.Load<Texture2D>("Cards/map"), Mid, new Vector2(-250, 0), new Vector2(2592 * 1.16f, 1080 * 1.16f)); bg.color = new Color(1, 1, 1, .62f); Side(t, false, 1500, .92f); Side(t, true, 900, .55f); Band(t, false, 300, .8f); Band(t, true, 260, .75f); }
            Btn(t, "BACK", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => Show("menu")).fontSize = 28; Label(t, "THE SEVENTH DOOR", 58, Color.white, new Vector2(0, 1), new Vector2(700, -62), new Vector2(800, 72), TextAnchor.MiddleLeft); Label(t, "ONE DEEPAVALI NIGHT IN CHENNAI. SEVEN DOORS. YOURS IS THE LAST.", 22, Sun, new Vector2(0, 1), new Vector2(750, -108), new Vector2(900, 32), TextAnchor.MiddleLeft, true);
            Pic(t, Icon(Ico.Star), Sun, new Vector2(1, 1), new Vector2(-250, -78), 52); stStars = Label(t, "", 40, Color.white, new Vector2(1, 1), new Vector2(-130, -78), new Vector2(170, 60), TextAnchor.MiddleLeft);
            // three chapters, four missions each
            for (int ch = 0; ch < 3; ch++)
            {
                float x = -900 + ch * 480 + 20; var h = Label(t, "CHAPTER " + (ch + 1) + "\n<size=34>" + Story.Chapters[ch] + "</size>", 20, new Color(1, 1, 1, .6f), c, new Vector2(x, 312), new Vector2(440, 80), TextAnchor.MiddleLeft, true); h.supportRichText = true;
                for (int k = 0; k < 4; k++)
                {
                    int i = ch * 4 + k; var q = Glass(t, c, new Vector2(x, 200 - k * 164), new Vector2(450, 148)); Slide(q, new Vector2(0, -40), .03f * i); tile[i] = q; tileEdge[i] = q.transform.GetChild(0).GetComponent<Image>();
                    tileIco[i] = Pic(q.transform, Icon(GoalIco[(int)Story.All[i].goal]), Color.white, new Vector2(0, .5f), new Vector2(66, 0), 68); tileTxt[i] = Label(q.transform, "", 29, Color.white, new Vector2(0, .5f), new Vector2(276, 18), new Vector2(310, 70), TextAnchor.MiddleLeft); tileTxt[i].supportRichText = true;
                    for (int s = 0; s < 3; s++) tileStar[i, s] = Pic(q.transform, Icon(Ico.Star), Color.white, new Vector2(0, .5f), new Vector2(138 + s * 40, -42), 34);
                    Tap(q, () => { if (!Story.Open(i)) { if (Sfx.I) Sfx.I.Play("dryfire", .6f); return; } pick = i; RefreshStory(false); });
                }
            }
            /* briefing */
            var b = Glass(t, c, new Vector2(760, -46), new Vector2(620, 800), new Color(.05f, .04f, .09f, .92f)); Slide(b, new Vector2(160, 0), .12f); brFace = Raw(b.transform, null, new Vector2(.5f, 1), new Vector2(-178, -140), new Vector2(200, 200)); Img(b.transform, "fl", TT.SWhite, Sun, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-178, -243), new Vector2(200, 5));
            brPlace = Label(b.transform, "", 20, Sun, new Vector2(.5f, 1), new Vector2(110, -72), new Vector2(350, 30), TextAnchor.MiddleLeft, true); brTitle = Label(b.transform, "", 46, Color.white, new Vector2(.5f, 1), new Vector2(110, -152), new Vector2(350, 120), TextAnchor.MiddleLeft); brTitle.lineSpacing = .85f; brTitle.resizeTextForBestFit = true; brTitle.resizeTextMaxSize = 46; brTitle.resizeTextMinSize = 26;
            brText = Label(b.transform, "", 29, new Color(1, 1, 1, .92f), new Vector2(.5f, 1), new Vector2(0, -346), new Vector2(540, 150), TextAnchor.UpperLeft, true);
            var gl = Glass(b.transform, new Vector2(.5f, 1), new Vector2(0, -478), new Vector2(556, 92), new Color(1, 1, 1, .07f)); brGoalIco = Pic(gl.transform, Icon(Ico.Bot), Sun, new Vector2(0, .5f), new Vector2(54, 0), 54); brGoal = Label(gl.transform, "", 27, Color.white, new Vector2(0, .5f), new Vector2(324, 0), new Vector2(440, 80), TextAnchor.MiddleLeft, true);
            Pic(b.transform, Icon(Ico.Trophy), Sun, new Vector2(.5f, 1), new Vector2(-232, -566), 42); brXp = Label(b.transform, "", 27, Color.white, new Vector2(.5f, 1), new Vector2(-105, -566), new Vector2(200, 40), TextAnchor.MiddleLeft, true); Pic(b.transform, Icon(Ico.Coin), Coin, new Vector2(.5f, 1), new Vector2(36, -566), 42); brCoin = Label(b.transform, "", 27, Color.white, new Vector2(.5f, 1), new Vector2(166, -566), new Vector2(200, 40), TextAnchor.MiddleLeft, true);
            Label(t, "FILMS", 20, new Color(1, 1, 1, .55f), new Vector2(0, 0), new Vector2(120, 74), new Vector2(110, 40), TextAnchor.MiddleLeft, true); for (int k = 0; k < 4; k++) { int i = k; filmBtn[k] = Btn(t, Story.FilmNames[k], new Vector2(0, 0), new Vector2(318 + k * 290, 74), new Vector2(276, 74), () => { if (!Story.FilmOpen(i)) { if (Sfx.I) Sfx.I.Play("dryfire", .6f); return; } Film.Play(g, Story.Films[i], () => { g.HomeQuiet(); storyPicked = true; Show("story"); }); }); filmBtn[k].fontSize = 22; }
            brGo = Btn(b.transform, "DEPLOY", new Vector2(.5f, 0), new Vector2(0, 104), new Vector2(556, 134), () => g.StartStory(pick), true); brGo.fontSize = 60; storyMap.SetActive(false);

            /* mission result */
            storyEnd = Panel("storyend", new Color(0, 0, 0, 0)); Side(storyEnd.transform, true, 1900, .96f); Band(storyEnd.transform, true, 200, .5f); Band(storyEnd.transform, false, 200, .5f); var e = Lefter(storyEnd.transform); enTitle = Label(e, "", 96, Color.white, c, new Vector2(0, 372), new Vector2(1700, 120)); enSub = Label(e, "", 30, Sun, c, new Vector2(0, 300), new Vector2(1500, 44), TextAnchor.MiddleCenter, true); for (int s = 0; s < 3; s++) enStar[s] = Pic(e, Icon(Ico.Star), Color.white, c, new Vector2((s - 1) * 170, 182 - Mathf.Abs(s - 1) * 18), s == 1 ? 168 : 138);
            var sp = Glass(e, c, new Vector2(0, -28), new Vector2(1240, 170)); string[] hd = { "TIME", "SCORE", "ROBOTS", "XP", "COINS" }; var v = new Text[5]; for (int i = 0; i < 5; i++) { float x = -480 + i * 240; Label(sp.transform, hd[i], 21, Dim, c, new Vector2(x, 42), new Vector2(220, 30), TextAnchor.MiddleCenter, true); v[i] = Label(sp.transform, "", 48, i > 2 ? Sun : Color.white, c, new Vector2(x, -14), new Vector2(230, 64)); } enTime = v[0]; enScore = v[1]; enKills = v[2]; enXp = v[3]; enCoins = v[4];
            var qb = Glass(e, c, new Vector2(0, -206), new Vector2(1240, 150), new Color(.05f, .05f, .09f, .7f)); enFace = Raw(qb.transform, null, new Vector2(0, .5f), new Vector2(82, 0), new Vector2(122, 122)); enQuote = Label(qb.transform, "", 31, Color.white, new Vector2(0, .5f), new Vector2(680, 0), new Vector2(1020, 110), TextAnchor.MiddleLeft, true); enQuote.supportRichText = true;
            Btn(e, "HOME", c, new Vector2(-440, -372), new Vector2(360, 120), () => g.ToMenu()); Btn(e, "RETRY", c, new Vector2(-40, -372), new Vector2(360, 120), () => g.StartStory(Story.Index)); enNext = Btn(e, "NEXT MISSION", c, new Vector2(410, -372), new Vector2(460, 128), () => { pick = Mathf.Min(Story.Index + 1, Story.All.Length - 1); storyPicked = true; g.HomeQuiet(); Show("story"); }, true); enNext.fontSize = 40; enNextGo = enNext.transform.parent.gameObject; storyEnd.SetActive(false);
        }
        bool storyPicked, endSaid; Line endLine;
        void RefreshStory(bool fresh = true)
        {
            if (fresh && !storyPicked) pick = Story.NextUp; storyPicked = false; stStars.text = Story.Total + " / " + Story.All.Length * 3;
            for (int i = 0; i < 12; i++)
            {
                bool open = Story.Open(i), on = i == pick; int st = Story.Stars(i); var m = Story.All[i]; tile[i].color = on ? new Color(.86f, .25f, .22f, .88f) : open ? new Color(.07f, .07f, .12f, .86f) : new Color(.03f, .03f, .05f, .7f); tileEdge[i].color = on ? new Color(1f, .8f, .5f, .95f) : open ? Rim : new Color(1, 1, 1, .06f);
                tileIco[i].sprite = Icon(open ? GoalIco[(int)m.goal] : Ico.Lock); tileIco[i].color = new Color(1, 1, 1, open ? 1 : .3f); tileTxt[i].text = (open ? "<color=#ffb033>" : "<color=#ffffff44>") + (i + 1).ToString("00") + "</color>  " + (open ? m.title : "<color=#ffffff55>LOCKED</color>"); for (int s = 0; s < 3; s++) { tileStar[i, s].enabled = open; tileStar[i, s].color = s < st ? Sun : new Color(1, 1, 1, on ? .34f : .16f); }
            }
            for (int k = 0; k < 4; k++) { bool op = Story.FilmOpen(k); filmBtn[k].text = op ? Story.FilmNames[k] : "LOCKED"; filmBtn[k].color = new Color(1, 1, 1, op ? 1 : .3f); } var x = Story.All[pick]; brTitle.text = x.title; brPlace.text = x.place; brText.text = x.brief; brGoal.text = GoalText(x); brGoalIco.sprite = Icon(GoalIco[(int)x.goal]); brFace.texture = FaceTex(Story.FaceOf(pick)); bool first = Story.Stars(pick) == 0; brXp.text = (first ? x.xp : x.xp / 4) + " XP"; brCoin.text = (first ? x.coins : x.coins / 5) + " COINS"; brGo.text = first ? "DEPLOY" : "PLAY AGAIN";
        }
        public void StoryOver(bool won, int stars, float time, int score, int kills, int xp, int coins, bool levelUp, bool finale)
        {
            var m = Story.Now; enTitle.text = finale ? "GOOD MORNING, SEVEN" : won ? "MISSION COMPLETE" : "YOU WENT DOWN"; enTitle.color = won ? Color.white : Red; enSub.text = finale ? "THE SEVENTH DOOR  ·  THANK YOU FOR PLAYING" : m.title + "  ·  " + (won ? (stars == 3 ? "PERFECT RUN" : stars == 2 ? "ONE STAR MISSING" : "FINISH FASTER AND TAKE LESS DAMAGE FOR MORE STARS") : "TRY AGAIN. MOVE THE PHONE TO DODGE");
            enStars = stars; enT = 0; foreach (var s in enStar) { s.color = new Color(1, 1, 1, .14f); s.transform.localScale = Vector3.one; } enTime.text = won ? Clock(time) : "--"; enScore.text = TT.Commas(score); enKills.text = kills.ToString(); enXp.text = "+" + xp; enCoins.text = "+" + coins; if (levelUp) { enSub.text += "  ·  LEVEL UP " + Progress.Level; if (Sfx.I) Sfx.I.Play("waveclear", .9f); }
            var q = won ? Story.Quote() : new Line(0, "Get up, Seven. The door is still open."); endLine = won ? null : q; endSaid = false; CloseAsk(); enFace.texture = FaceTex(q.who); enQuote.text = "<color=#ffb033><size=22>" + Story.Names[q.who] + "</size></color>\n" + q.text; enNextGo.SetActive(won && !finale); Show("storyend"); Celebrate(won, won && stars == 3 || finale);
        }
        void TickStory(float dt)
        {
            if (!storyEnd || !storyEnd.activeSelf) return; enT += dt; if (!endSaid && enT > 1.2f && endLine != null) { endSaid = true; if (Voice.I) Voice.I.Say(endLine.who, endLine.text); } for (int s = 0; s < 3; s++) { float at = .5f + s * .4f; if (s >= enStars || enT < at) continue; float q = Mathf.Clamp01((enT - at) / .22f); if (enT - dt < at) { if (Sfx.I) Sfx.I.Play("confirm", .8f, 1 + s * .12f); TT.Vibrate(25); } enStar[s].color = Color.Lerp(new Color(1, 1, 1, 1), Sun, q); enStar[s].transform.localScale = Vector3.one * (1 + (1 - q) * 1.1f); }
        }

        /* ---------- survival result ---------- */
        void BuildOver()
        {
            over = Panel("over", new Color(0, 0, 0, 0)); Side(over.transform, true, 1900, .94f); Band(over.transform, true, 200, .5f); Band(over.transform, false, 200, .5f); var ov = Lefter(over.transform); overTitle = Label(ov, "", 104, Color.white, Mid, new Vector2(0, 290), new Vector2(1600, 130)); var b = Glass(ov, Mid, new Vector2(0, 90), new Vector2(980, 230)); overScore = Label(b.transform, "", 118, Color.white, Mid, new Vector2(0, 26), new Vector2(940, 130)); Fade(overScore, Sun, Rose); overInfo = Label(b.transform, "", 30, Dim, Mid, new Vector2(0, -66), new Vector2(940, 50), TextAnchor.MiddleCenter, true);
            Btn(ov, "PLAY AGAIN", Mid, new Vector2(230, -220), new Vector2(430, 130), () => g.StartRun(g.Training), true); Btn(ov, "HOME", Mid, new Vector2(-230, -220), new Vector2(430, 120), () => g.ToMenu());
        }
        // your fighter on the result screen: dances after a perfect run, cheers after a win, shakes it off after a loss
        void Celebrate(bool won, bool great)
        {
            if (!g.Stage) return; g.Stage.Solo(); g.Stage.Look(StageView.Win, true); bool f = FighterData.Female(Loadout.Fighter); string m = !won ? (f ? "fTalk" : UnityEngine.Random.value < .5f ? "shrug" : "arms") : great ? (f ? "fDance" : "dance" + UnityEngine.Random.Range(1, 4)) : f ? "fCheer" : UnityEngine.Random.value < .5f ? "cheer4" : "cheer3"; g.Stage.Emote("me", m); if (!won && g.Stage.Me) g.Stage.Me.Mood = -.5f;
        }
        public void Over(string title, int score, int wave, bool best, bool training)
        {
            overTitle.text = title; overScore.text = TT.Commas(score); overInfo.text = training ? "TRAINING COMPLETE" : (best ? "NEW BEST  ·  WAVE " + wave : "WAVE " + wave + "  ·  BEST " + TT.Commas(PlayerPrefs.GetInt("tt-best", 0))); Show("over"); Celebrate(best || training, best);
        }
    }
}
