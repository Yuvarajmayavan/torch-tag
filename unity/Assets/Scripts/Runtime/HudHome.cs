// Home, the campaign map with its briefing, and the results screens.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        Text menuGun, menuBest, menuType, menuCount, playTxt, playSub, overTitle, overScore, overInfo; readonly Image[] modeTab = new Image[5], modeEdge = new Image[5]; readonly Text[] modeTxt = new Text[5], modeSub = new Text[5]; int mode; Image storyBar;
        static readonly string[] ModeNames = { "STORY", "SURVIVAL", "MULTIPLAYER", "SQUAD VS ROBOTS", "TRAINING" };
        static readonly string[] ModeSubs = { "", "ENDLESS WAVES IN YOUR ROOM", "FRIENDS ON THE SAME WI-FI", "TEAM UP, DEFEND THE CORE", "PRACTISE WITH NO RISK" };
        static readonly Ico[] ModeIco = { Ico.Story, Ico.Waves, Ico.Duo, Ico.Shield, Ico.Target };

        void BuildMenu()
        {
            menu = Panel("menu", new Color(0, 0, 0, 0)); var c = Mid; mode = Mathf.Clamp(PlayerPrefs.GetInt("rw-mode", 0), 0, 4);
            var shade = Img(menu.transform, "shade", TT.SVignette, new Color(.02f, 0, .05f, .5f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); shade.rectTransform.offsetMin = new Vector2(-140, -4); shade.rectTransform.offsetMax = new Vector2(140, 4);
            var top = Img(menu.transform, "topbar", TT.SWhite, Color.white, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero); top.rectTransform.pivot = new Vector2(.5f, 1); top.rectTransform.sizeDelta = new Vector2(280, 220); top.rectTransform.anchoredPosition = Vector2.zero; Fade(top, new Color(.02f, .01f, .05f, 0), new Color(.02f, .01f, .05f, .78f), true);
            var foot = Img(menu.transform, "foot", TT.SWhite, Color.white, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero); foot.rectTransform.pivot = new Vector2(.5f, 0); foot.rectTransform.sizeDelta = new Vector2(280, 300); foot.rectTransform.anchoredPosition = Vector2.zero; Fade(foot, new Color(.02f, .01f, .05f, .72f), new Color(.02f, .01f, .05f, 0), true);
            var lt = Resources.Load<Texture2D>("rw_logo"); if (lt) { var lg = Img(menu.transform, "logo", TT.Spr(lt), Color.white, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(430, 109)); lg.preserveAspect = true; Slide(lg, new Vector2(0, 60)); }
            BuildProfileChip(menu.transform);
            IconBtn(menu.transform, Ico.Gear, new Vector2(1, 1), new Vector2(-92, -78), 96, () => ShowSettings(true));

            /* weapon card, left */
            var card = Glass(menu.transform, new Vector2(0, .5f), new Vector2(300, -40), new Vector2(480, 520), new Color(.05f, .035f, .09f, .8f)); Slide(card, new Vector2(-120, 0), .05f); var bar = Img(card.transform, "accent", TT.SWhite, Color.white, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero); bar.rectTransform.sizeDelta = new Vector2(-60, 4); bar.rectTransform.anchoredPosition = new Vector2(0, -2); Fade(bar, Sun, Rose);
            Label(card.transform, "ARMORY", 22, new Color(1, 1, 1, .5f), new Vector2(0, 1), new Vector2(110, -44), new Vector2(140, 30), TextAnchor.MiddleLeft, true); menuCount = Label(card.transform, "", 22, new Color(1, 1, 1, .6f), new Vector2(.5f, 0), new Vector2(0, 58), new Vector2(110, 30), TextAnchor.MiddleCenter, true);
            menuType = Label(card.transform, "", 23, Sun, new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(400, 34), TextAnchor.MiddleLeft, true); menuGun = Label(card.transform, "", 58, Color.white, new Vector2(.5f, 1), new Vector2(0, -140), new Vector2(400, 70), TextAnchor.MiddleLeft); menuGun.resizeTextForBestFit = true; menuGun.resizeTextMaxSize = 58; menuGun.resizeTextMinSize = 28;
            string[] names = { "DAMAGE", "FIRE RATE", "MAGAZINE", "RANGE" };
            for (int i = 0; i < 4; i++)
            {
                float y = -212 - i * 62; Label(card.transform, names[i], 21, Dim, new Vector2(.5f, 1), new Vector2(0, y), new Vector2(400, 28), TextAnchor.MiddleLeft, true); Img(card.transform, "bar", TT.SWhite, new Color(1, 1, 1, .12f), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 26), new Vector2(400, 9));
                var fill = Img(card.transform, "fill", TT.SWhite, Color.white, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 26), new Vector2(400, 9)); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0; Fade(fill, Sun, Rose); statFill[i] = fill;
            }
            StepBtn(card.transform, -1, new Vector2(-130, 58)); StepBtn(card.transform, 1, new Vector2(130, 58));

            /* modes, right */
            for (int i = 0; i < 5; i++)
            {
                int k = i; float h = i == 0 ? 124 : 84, y = i == 0 ? 716 : 686 - i * 94; var tab = Glass(menu.transform, new Vector2(1, 0), new Vector2(-350, y), new Vector2(600, h)); Slide(tab, new Vector2(140, 0), .05f + i * .035f); modeTab[i] = tab; modeEdge[i] = tab.transform.GetChild(0).GetComponent<Image>();
                Pic(tab.transform, Icon(ModeIco[i]), Color.white, new Vector2(0, .5f), new Vector2(i == 0 ? 66 : 58, 0), i == 0 ? 70 : 50); modeTxt[i] = Label(tab.transform, ModeNames[i], i == 0 ? 42 : 30, Color.white, new Vector2(0, .5f), new Vector2(350, i == 0 ? 20 : 12), new Vector2(460, 48), TextAnchor.MiddleLeft); modeSub[i] = Label(tab.transform, ModeSubs[i], i == 0 ? 22 : 18, Dim, new Vector2(0, .5f), new Vector2(350, i == 0 ? -18 : -17), new Vector2(460, 30), TextAnchor.MiddleLeft, true);
                Tap(tab, () => { mode = k; PlayerPrefs.SetInt("rw-mode", k); RefreshMenu(); });
            }
            { var t0 = modeTab[0].transform; Img(t0, "bb", TT.SWhite, new Color(1, 1, 1, .14f), new Vector2(0, 0), new Vector2(0, 0), new Vector2(345, 17), new Vector2(450, 6)); storyBar = Img(t0, "bf", TT.SWhite, Color.white, new Vector2(0, 0), new Vector2(0, 0), new Vector2(345, 17), new Vector2(450, 6)); storyBar.type = Image.Type.Filled; storyBar.fillMethod = Image.FillMethod.Horizontal; Fade(storyBar, Sun, Rose); }
            playTxt = Btn(menu.transform, "PLAY", new Vector2(1, 0), new Vector2(-350, 128), new Vector2(600, 158), () =>
            {
                if (mode == 0) Show("story"); else if (mode == 3) { PlayerPrefs.SetInt("tt-mpmode", 2); g.OpenMultiplayer(); }
                else if (mode == 2) { if (PlayerPrefs.GetInt("tt-mpmode", 0) == 2) PlayerPrefs.SetInt("tt-mpmode", 0); g.OpenMultiplayer(); }
                else g.StartRun(mode == 4);
            }, true);
            playTxt.fontSize = 76; playTxt.rectTransform.anchoredPosition = new Vector2(0, 14); playSub = Label(playTxt.transform.parent, "", 21, new Color(Night.r, Night.g, Night.b, .8f), c, new Vector2(0, -46), new Vector2(560, 28), TextAnchor.MiddleCenter, true); Gone(playSub.GetComponent<Shadow>());
            menuBest = Label(menu.transform, "", 24, Dim, new Vector2(.5f, 0), new Vector2(-40, 60), new Vector2(700, 34), TextAnchor.MiddleCenter, true);
            BuildMeta(menu.transform, card.rectTransform); BuildSettings();
        }
        void StepBtn(Transform card, int d, Vector2 pos) { var b = Glass(card, new Vector2(.5f, 0), pos, new Vector2(150, 76), new Color(1, 1, 1, .08f)); var i = Pic(b.transform, Icon(Ico.Back), Color.white, Mid, Vector2.zero, 48); if (d > 0) i.rectTransform.localRotation = Quaternion.Euler(0, 0, 180); Tap(b, () => { g.Weapon.PreviewStep(d); RefreshMenu(); }, "none"); }

        public void RefreshMenu()
        {
            if (g.Weapon.Count > 0)
            {
                int cur = g.Weapon.Cur; g.Weapon.StatsOf(cur, out statTo[0], out statTo[1], out statTo[2], out statTo[3]); if (Application.isPlaying) foreach (var f in statFill) if (f) f.fillAmount = 0; if (!Application.isPlaying) for (int i = 0; i < 4; i++) statFill[i].fillAmount = statTo[i];
                menuGun.text = g.Weapon.NameOf(cur); menuType.text = g.Weapon.TypeOf(cur); menuCount.text = (cur + 1) + " / " + g.Weapon.Count;
            }
            int best = PlayerPrefs.GetInt("tt-best", 0), nx = Story.NextUp; var m = Story.All[nx]; menuBest.text = best > 0 ? "SURVIVAL BEST  " + TT.Commas(best) : "";
            modeSub[0].text = Story.Finished ? "COMPLETE  ·  " + Story.Total + " / " + Story.All.Length * 3 + " STARS" : "CHAPTER " + (m.chapter + 1) + "  ·  " + m.title; storyBar.fillAmount = Story.Finished ? 1 : nx / (float)Story.All.Length;
            for (int i = 0; i < 5; i++) { bool on = i == mode; modeTab[i].color = on ? new Color(.86f, .25f, .22f, .88f) : new Color(.05f, .035f, .09f, .84f); modeSub[i].color = on ? new Color(1, 1, 1, .92f) : new Color(1, 1, 1, .66f); modeEdge[i].color = on ? new Color(1f, .8f, .5f, .95f) : Rim; modeTxt[i].color = on ? Color.white : new Color(1, 1, 1, .82f); }
            playTxt.text = mode == 0 ? (nx == 0 && Story.Total == 0 ? "START" : "CONTINUE") : "PLAY"; playSub.text = mode == 0 ? (Story.Finished ? "REPLAY ANY MISSION" : "MISSION " + (nx + 1) + "  ·  " + m.title) : ModeSubs[mode];
            RefreshChip(); RefreshMeta(); if (skinStrip && skinStrip.activeSelf) RefreshSkins();
        }

        /* ---------- the campaign ---------- */
        GameObject storyMap, storyEnd; readonly Image[] tile = new Image[12], tileEdge = new Image[12], tileIco = new Image[12]; readonly Text[] tileTxt = new Text[12]; readonly Image[,] tileStar = new Image[12, 3]; int pick; Text brTitle, brPlace, brText, brGoal, brXp, brCoin, brGo; Image brFace, brGoalIco; Text stStars;
        Text enTitle, enSub, enTime, enScore, enKills, enXp, enCoins, enNext; readonly Image[] enStar = new Image[3]; int enStars; float enT; GameObject enNextGo; Image enFace; Text enQuote;
        static readonly Ico[] GoalIco = { Ico.Bot, Ico.Gate, Ico.Core, Ico.Uplink, Ico.Boss };
        static string GoalText(Mission m) => m.goal == Goal.Clear ? "Destroy " + m.count + " robots" : m.goal == Goal.Gates ? "Close " + m.count + " rift gates around you" : m.goal == Goal.Cores ? "Walk to " + m.count + " data cores" : m.goal == Goal.Uplink ? "Stand in the circle for " + (int)m.time + " s" : m.count > 1 ? "Defeat " + m.count + " Wardens" : m.robots[0] == Story.Warden ? "Defeat the Warden" : "Defeat the Gatekeeper";
        void BuildStory()
        {
            storyMap = Panel("story", new Color(.025f, .015f, .05f, .84f)); var c = Mid; var t = storyMap.transform;
            Btn(t, "BACK", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => g.ToMenu()).fontSize = 28; Label(t, "OPERATION HOMEFRONT", 58, Color.white, new Vector2(0, 1), new Vector2(700, -62), new Vector2(800, 72), TextAnchor.MiddleLeft); Label(t, "ORACLE IS OPENING DOORS IN ORDINARY ROOMS. YOURS IS DOOR SEVEN.", 22, Sun, new Vector2(0, 1), new Vector2(750, -108), new Vector2(900, 32), TextAnchor.MiddleLeft, true);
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
            var b = Glass(t, c, new Vector2(760, -46), new Vector2(620, 800), new Color(.05f, .04f, .09f, .92f)); Slide(b, new Vector2(160, 0), .12f); brFace = Img(b.transform, "face", Face(0), Color.white, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-178, -140), new Vector2(200, 200)); Img(b.transform, "fl", TT.SWhite, Sun, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-178, -243), new Vector2(200, 5));
            brPlace = Label(b.transform, "", 20, Sun, new Vector2(.5f, 1), new Vector2(110, -72), new Vector2(350, 30), TextAnchor.MiddleLeft, true); brTitle = Label(b.transform, "", 46, Color.white, new Vector2(.5f, 1), new Vector2(110, -152), new Vector2(350, 120), TextAnchor.MiddleLeft); brTitle.lineSpacing = .85f; brTitle.resizeTextForBestFit = true; brTitle.resizeTextMaxSize = 46; brTitle.resizeTextMinSize = 26;
            brText = Label(b.transform, "", 29, new Color(1, 1, 1, .92f), new Vector2(.5f, 1), new Vector2(0, -346), new Vector2(540, 150), TextAnchor.UpperLeft, true);
            var gl = Glass(b.transform, new Vector2(.5f, 1), new Vector2(0, -478), new Vector2(556, 92), new Color(1, 1, 1, .07f)); brGoalIco = Pic(gl.transform, Icon(Ico.Bot), Sun, new Vector2(0, .5f), new Vector2(54, 0), 54); brGoal = Label(gl.transform, "", 27, Color.white, new Vector2(0, .5f), new Vector2(324, 0), new Vector2(440, 80), TextAnchor.MiddleLeft, true);
            Pic(b.transform, Icon(Ico.Trophy), Sun, new Vector2(.5f, 1), new Vector2(-232, -566), 42); brXp = Label(b.transform, "", 27, Color.white, new Vector2(.5f, 1), new Vector2(-105, -566), new Vector2(200, 40), TextAnchor.MiddleLeft, true); Pic(b.transform, Icon(Ico.Coin), Coin, new Vector2(.5f, 1), new Vector2(36, -566), 42); brCoin = Label(b.transform, "", 27, Color.white, new Vector2(.5f, 1), new Vector2(166, -566), new Vector2(200, 40), TextAnchor.MiddleLeft, true);
            brGo = Btn(b.transform, "DEPLOY", new Vector2(.5f, 0), new Vector2(0, 104), new Vector2(556, 134), () => g.StartStory(pick), true); brGo.fontSize = 60; storyMap.SetActive(false);

            /* mission result */
            storyEnd = Panel("storyend", new Color(.02f, .01f, .045f, .84f)); var e = storyEnd.transform; enTitle = Label(e, "", 96, Color.white, c, new Vector2(0, 372), new Vector2(1700, 120)); enSub = Label(e, "", 30, Sun, c, new Vector2(0, 300), new Vector2(1500, 44), TextAnchor.MiddleCenter, true); for (int s = 0; s < 3; s++) enStar[s] = Pic(e, Icon(Ico.Star), Color.white, c, new Vector2((s - 1) * 170, 182 - Mathf.Abs(s - 1) * 18), s == 1 ? 168 : 138);
            var sp = Glass(e, c, new Vector2(0, -28), new Vector2(1240, 170)); string[] hd = { "TIME", "SCORE", "ROBOTS", "XP", "COINS" }; var v = new Text[5]; for (int i = 0; i < 5; i++) { float x = -480 + i * 240; Label(sp.transform, hd[i], 21, Dim, c, new Vector2(x, 42), new Vector2(220, 30), TextAnchor.MiddleCenter, true); v[i] = Label(sp.transform, "", 48, i > 2 ? Sun : Color.white, c, new Vector2(x, -14), new Vector2(230, 64)); } enTime = v[0]; enScore = v[1]; enKills = v[2]; enXp = v[3]; enCoins = v[4];
            var qb = Glass(e, c, new Vector2(0, -206), new Vector2(1240, 150), new Color(.05f, .05f, .09f, .7f)); enFace = Img(qb.transform, "f", Face(0), Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(82, 0), new Vector2(122, 122)); enQuote = Label(qb.transform, "", 31, Color.white, new Vector2(0, .5f), new Vector2(680, 0), new Vector2(1020, 110), TextAnchor.MiddleLeft, true); enQuote.supportRichText = true;
            Btn(e, "HOME", c, new Vector2(-440, -372), new Vector2(360, 120), () => g.ToMenu()); Btn(e, "RETRY", c, new Vector2(-40, -372), new Vector2(360, 120), () => g.StartStory(Story.Index)); enNext = Btn(e, "NEXT MISSION", c, new Vector2(410, -372), new Vector2(460, 128), () => { pick = Mathf.Min(Story.Index + 1, Story.All.Length - 1); storyPicked = true; g.HomeQuiet(); Show("story"); }, true); enNext.fontSize = 40; enNextGo = enNext.transform.parent.gameObject; storyEnd.SetActive(false);
        }
        bool storyPicked;
        void RefreshStory(bool fresh = true)
        {
            if (fresh && !storyPicked) pick = Story.NextUp; storyPicked = false; stStars.text = Story.Total + " / " + Story.All.Length * 3;
            for (int i = 0; i < 12; i++)
            {
                bool open = Story.Open(i), on = i == pick; int st = Story.Stars(i); var m = Story.All[i]; tile[i].color = on ? new Color(.86f, .25f, .22f, .88f) : open ? new Color(.07f, .07f, .12f, .86f) : new Color(.03f, .03f, .05f, .7f); tileEdge[i].color = on ? new Color(1f, .8f, .5f, .95f) : open ? Rim : new Color(1, 1, 1, .06f);
                tileIco[i].sprite = Icon(open ? GoalIco[(int)m.goal] : Ico.Lock); tileIco[i].color = new Color(1, 1, 1, open ? 1 : .3f); tileTxt[i].text = (open ? "<color=#ffb033>" : "<color=#ffffff44>") + (i + 1).ToString("00") + "</color>  " + (open ? m.title : "<color=#ffffff55>LOCKED</color>"); for (int s = 0; s < 3; s++) { tileStar[i, s].enabled = open; tileStar[i, s].color = s < st ? Sun : new Color(1, 1, 1, on ? .34f : .16f); }
            }
            var x = Story.All[pick]; brTitle.text = x.title; brPlace.text = x.place; brText.text = x.brief; brGoal.text = GoalText(x); brGoalIco.sprite = Icon(GoalIco[(int)x.goal]); brFace.sprite = Face(x.talk[0].who); bool first = Story.Stars(pick) == 0; brXp.text = (first ? x.xp : x.xp / 4) + " XP"; brCoin.text = (first ? x.coins : x.coins / 5) + " COINS"; brGo.text = first ? "DEPLOY" : "PLAY AGAIN";
        }
        public void StoryOver(bool won, int stars, float time, int score, int kills, int xp, int coins, bool levelUp, bool finale)
        {
            var m = Story.Now; enTitle.text = finale ? "DOOR SEVEN IS CLOSED" : won ? "MISSION COMPLETE" : "YOU WENT DOWN"; enTitle.color = won ? Color.white : Red; enSub.text = finale ? "CAMPAIGN COMPLETE  ·  THANK YOU FOR PLAYING" : m.title + "  ·  " + (won ? (stars == 3 ? "PERFECT RUN" : stars == 2 ? "ONE STAR MISSING" : "FINISH FASTER AND TAKE LESS DAMAGE FOR MORE STARS") : "TRY AGAIN. MOVE THE PHONE TO DODGE");
            enStars = stars; enT = 0; foreach (var s in enStar) { s.color = new Color(1, 1, 1, .14f); s.transform.localScale = Vector3.one; } enTime.text = won ? Clock(time) : "--"; enScore.text = TT.Commas(score); enKills.text = kills.ToString(); enXp.text = "+" + xp; enCoins.text = "+" + coins; if (levelUp) { enSub.text += "  ·  LEVEL UP " + Progress.Level; if (Sfx.I) Sfx.I.Play("waveclear", .9f); }
            var q = won ? m.end[m.end.Length - 1] : new Line(0, "Get up, seven. The door is still open."); enFace.sprite = Face(q.who); enQuote.text = "<color=#ffb033><size=22>" + Story.Names[q.who] + "</size></color>\n" + q.text; enNextGo.SetActive(won && !finale); Show("storyend");
        }
        void TickStory(float dt)
        {
            if (!storyEnd || !storyEnd.activeSelf) return; enT += dt; for (int s = 0; s < 3; s++) { float at = .5f + s * .4f; if (s >= enStars || enT < at) continue; float q = Mathf.Clamp01((enT - at) / .22f); if (enT - dt < at) { if (Sfx.I) Sfx.I.Play("confirm", .8f, 1 + s * .12f); TT.Vibrate(25); } enStar[s].color = Color.Lerp(new Color(1, 1, 1, 1), Sun, q); enStar[s].transform.localScale = Vector3.one * (1 + (1 - q) * 1.1f); }
        }

        /* ---------- survival result ---------- */
        void BuildOver()
        {
            over = Panel("over", new Color(.02f, .01f, .045f, .84f)); overTitle = Label(over.transform, "", 104, Color.white, Mid, new Vector2(0, 290), new Vector2(1600, 130)); var b = Glass(over.transform, Mid, new Vector2(0, 90), new Vector2(980, 230)); overScore = Label(b.transform, "", 118, Color.white, Mid, new Vector2(0, 26), new Vector2(940, 130)); Fade(overScore, Sun, Rose); overInfo = Label(b.transform, "", 30, Dim, Mid, new Vector2(0, -66), new Vector2(940, 50), TextAnchor.MiddleCenter, true);
            Btn(over.transform, "PLAY AGAIN", Mid, new Vector2(230, -220), new Vector2(430, 130), () => g.StartRun(g.Training), true); Btn(over.transform, "HOME", Mid, new Vector2(-230, -220), new Vector2(430, 120), () => g.ToMenu());
        }
        public void Over(string title, int score, int wave, bool best, bool training)
        {
            overTitle.text = title; overScore.text = TT.Commas(score); overInfo.text = training ? "TRAINING COMPLETE" : (best ? "NEW BEST  ·  WAVE " + wave : "WAVE " + wave + "  ·  BEST " + TT.Commas(PlayerPrefs.GetInt("tt-best", 0))); Show("over");
        }
    }
}
