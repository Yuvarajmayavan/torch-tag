// 0.6 lobby meta, like top shooters: player level with an XP bar on the profile chip, coins, daily missions,
// weapon skins under the gun, and the rewards line after every game.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        Text coinText, missionsBadge, rewardText; Image xpFill; GameObject missionsPanel, skinStrip, badgeDot;
        readonly List<Image> skinSw = new List<Image>(); readonly List<Text> skinLbl = new List<Text>(); readonly List<GameObject> skinLock = new List<GameObject>();
        Text skinName;
        readonly Text[] msText = new Text[3], msProg = new Text[3], msBtn = new Text[3]; readonly Image[] msFill = new Image[3], msBtnBg = new Image[3];
        static readonly Color Coin = new Color(1f, .78f, .25f), Orange = new Color(1f, .58f, .2f);

        void BuildMeta(Transform menuT, RectTransform card)
        {
            var c = new Vector2(.5f, .5f);
            // XP bar under the profile chip
            Img(menuT, "xpbg", TT.SWhite, new Color(1, 1, 1, .1f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(330, -128), new Vector2(540, 6));
            xpFill = Img(menuT, "xp", TT.SWhite, Orange, new Vector2(0, 1), new Vector2(0, 1), new Vector2(330, -128), new Vector2(540, 6));
            xpFill.type = Image.Type.Filled; xpFill.fillMethod = Image.FillMethod.Horizontal;
            // coins
            var pill = Img(menuT, "coins", TT.SWhite, new Color(1, 1, 1, .06f), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-760, -75), new Vector2(250, 70));
            Img(pill.transform, "coin", TT.SGlow, Coin, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(42, 0), new Vector2(46, 46));
            Img(pill.transform, "coinIn", TT.SRing, new Color(.55f, .35f, .05f, .9f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(42, 0), new Vector2(34, 34));
            coinText = Label(pill.transform, "0", 32, Color.white, new Vector2(0, .5f), new Vector2(155, 0), new Vector2(170, 60), TextAnchor.MiddleLeft);
            // missions button with a dot when something can be claimed
            var mb = Btn(menuT, "MISSIONS", new Vector2(1, 1), new Vector2(-470, -75), new Vector2(270, 84), () => ShowMissions(true));
            mb.fontSize = 28;
            badgeDot = Img(mb.transform.parent, "dot", TT.SGlow, new Color(1f, .3f, .3f), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(40, 40)).gameObject;
            missionsBadge = Label(badgeDot.transform, "", 20, Color.white, c, Vector2.zero, new Vector2(40, 40));

            // skins: a button on the weapon card opens a strip of swatches under the gun
            Btn(card, "SKINS", new Vector2(.5f, 1), new Vector2(150, -40), new Vector2(130, 46), () => { skinStrip.SetActive(!skinStrip.activeSelf); RefreshSkins(); RefreshStudio(); }).fontSize = 22;
            skinStrip = new GameObject("skins", typeof(RectTransform)); skinStrip.transform.SetParent(menuT, false);
            var sr = skinStrip.GetComponent<RectTransform>(); sr.anchorMin = sr.anchorMax = new Vector2(.5f, 0); sr.anchoredPosition = new Vector2(-40, 135); sr.sizeDelta = new Vector2(Mathf.Max(900, Skins.All.Length * 104 + 40), 170);
            Img(skinStrip.transform, "bg", TT.SWhite, new Color(0, 0, 0, .55f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            skinName = Label(skinStrip.transform, "", 24, Color.white, new Vector2(.5f, 1), new Vector2(0, -22), new Vector2(860, 34), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < Skins.All.Length; i++)
            {
                int k = i; var s = Skins.All[i];
                var sw = Img(skinStrip.transform, "sw", TT.SWhite, Color.white, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2((i - (Skins.All.Length - 1) * .5f) * 104, 62), new Vector2(88, 88));
                sw.raycastTarget = true; sw.gameObject.AddComponent<Pop>();
                var b = sw.gameObject.AddComponent<Button>(); b.targetGraphic = sw;
                b.onClick.AddListener(() => PickSkin(k));
                // the swatch shows the skin's colours
                Color a = s.mode == 0 ? (i == 1 ? s.paint : new Color(.35f, .36f, .37f)) : s.c1, b2 = s.mode == 0 ? a * .7f : s.c2;
                var half = Img(sw.transform, "c2", TT.SWhite, b2, new Vector2(0, 0), new Vector2(1, .5f), Vector2.zero, Vector2.zero);
                sw.color = a;
                if (s.mode == 1) Img(sw.transform, "c3", TT.SGlow, s.c3, c, c, new Vector2(14, 8), new Vector2(50, 40));
                if (s.mode == 3 || s.mode == 6) Img(sw.transform, "glow", TT.SRing, s.c1, c, c, Vector2.zero, new Vector2(80, 80));
                var lk = new GameObject("lock", typeof(RectTransform)); lk.transform.SetParent(sw.transform, false); Stretch(lk.GetComponent<RectTransform>());
                lk.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
                Label(lk.transform, "LV " + s.level, 22, Color.white, c, Vector2.zero, new Vector2(92, 40), TextAnchor.MiddleCenter, true);
                skinSw.Add(sw); skinLock.Add(lk);
            }
            skinStrip.SetActive(false);

            BuildStudio(menuT);
            BuildMissions();
        }

        void PickSkin(int i)
        {
            if (g.Weapon.Mine(g.Weapon.Cur)) { skinName.text = "THIS GUN IS PAINTED IN GUN STUDIO: TAP EDIT"; return; }
            if (!Skins.Unlocked(i)) { Sfx.I.Play("dryfire", .6f); skinName.text = Skins.All[i].name + " UNLOCKS AT LEVEL " + Skins.All[i].level; return; }
            string id = g.Weapon.IdOf(g.Weapon.Cur);
            Skins.Set(id, i); g.Weapon.ApplySkin(id);
            Sfx.I.Play("pickup", .7f); TT.Vibrate(12);
            RefreshSkins();
        }
        void RefreshSkins()
        {
            if (!skinStrip || g.Weapon.Count == 0) return;
            bool mine = g.Weapon.Mine(g.Weapon.Cur); int cur = mine ? -1 : Skins.Of(g.Weapon.IdOf(g.Weapon.Cur));
            for (int i = 0; i < skinSw.Count; i++)
            {
                skinLock[i].SetActive(!Skins.Unlocked(i));
                var ol = skinSw[i].GetComponent<Outline>() ?? skinSw[i].gameObject.AddComponent<Outline>();
                ol.effectColor = i == cur ? Orange : new Color(1, 1, 1, .15f); ol.effectDistance = i == cur ? new Vector2(5, 5) : new Vector2(2, 2);
            }
            skinName.text = mine ? "THIS GUN IS PAINTED IN GUN STUDIO: TAP EDIT" : Skins.All[cur].name;
        }

        void BuildMissions()
        {
            var c = new Vector2(.5f, .5f);
            missionsPanel = Panel("missions", new Color(0, .01f, .02f, .9f));
            Label(missionsPanel.transform, "DAILY MISSIONS", 60, Color.white, new Vector2(.5f, 1), new Vector2(0, -110), new Vector2(1200, 90));
            Label(missionsPanel.transform, "NEW MISSIONS EVERY DAY", 24, Cyan, new Vector2(.5f, 1), new Vector2(0, -170), new Vector2(1200, 36), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 3; i++)
            {
                int k = i; float y = 150 - i * 170;
                var row = Img(missionsPanel.transform, "row", TT.SWhite, new Color(1, 1, 1, .06f), c, c, new Vector2(0, y), new Vector2(1300, 140));
                Img(row.transform, "accent", TT.SWhite, Orange, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(8, 0);
                msText[i] = Label(row.transform, "", 34, Color.white, new Vector2(0, .5f), new Vector2(420, 24), new Vector2(780, 50), TextAnchor.MiddleLeft);
                Img(row.transform, "pbg", TT.SWhite, new Color(1, 1, 1, .1f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(340, -30), new Vector2(620, 10));
                msFill[i] = Img(row.transform, "pf", TT.SWhite, Orange, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(340, -30), new Vector2(620, 10));
                msFill[i].type = Image.Type.Filled; msFill[i].fillMethod = Image.FillMethod.Horizontal;
                msProg[i] = Label(row.transform, "", 24, Dim, new Vector2(0, .5f), new Vector2(760, -30), new Vector2(200, 34), TextAnchor.MiddleLeft, true);
                msBtn[i] = Btn(row.transform, "", new Vector2(1, .5f), new Vector2(-170, 0), new Vector2(280, 96), () => { if (Missions.Claim(Missions.Today[k])) { Sfx.I.Play("victory", .7f); TT.Vibrate(30); } RefreshMissions(); RefreshMenu(); }, true);
                msBtn[i].fontSize = 26; msBtnBg[i] = msBtn[i].transform.parent.GetComponent<Image>();
            }
            Btn(missionsPanel.transform, "BACK", new Vector2(.5f, 0), new Vector2(0, 110), new Vector2(360, 100), () => ShowMissions(false));
            missionsPanel.SetActive(false);
        }
        void ShowMissions(bool on)
        {
            FadeIn(missionsPanel, on);
            if (on) { missionsPanel.transform.SetAsLastSibling(); RefreshMissions(); }
        }
        void RefreshMissions()
        {
            var t = Missions.Today;
            for (int i = 0; i < 3; i++)
            {
                var m = t[i]; int got = Missions.Got(m);
                msText[i].text = Missions.Text(m);
                msFill[i].fillAmount = got / (float)m.goal;
                msProg[i].text = got.ToString("N0") + " / " + m.goal.ToString("N0");
                bool done = Missions.Done(m), claimed = Missions.Claimed(m);
                msBtn[i].text = claimed ? "CLAIMED" : done ? "CLAIM  " + m.coins : m.coins + " COINS";
                msBtnBg[i].color = done && !claimed ? new Color(1f, .55f, .18f, .96f) : new Color(1, 1, 1, .12f);
                msBtn[i].color = done && !claimed ? new Color(.08f, .04f, .02f) : new Color(1, 1, 1, .7f);
            }
        }

        void RefreshMeta()
        {
            if (!coinText) return;
            RefreshStudio();
            coinText.text = TT.Commas(Progress.Coins);
            xpFill.fillAmount = Progress.LevelK;
            int r = Missions.Ready; badgeDot.SetActive(r > 0); missionsBadge.text = r.ToString();
            if (skinStrip && skinStrip.activeSelf) RefreshSkins();
        }

        // the line under the score on the game-over and match-over screens
        public void Rewards(int xp, int coins, bool levelUp)
        {
            string t = "+" + xp + " XP    +" + coins + " COINS";
            if (levelUp) { t += "    LEVEL UP: " + Progress.Level; Sfx.I.Play("waveclear", .9f); }
            if (!rewardText)
            {
                rewardText = Label(canvas, "", 34, Coin, new Vector2(.5f, .5f), new Vector2(0, -60), new Vector2(1400, 50), TextAnchor.MiddleCenter, true);
            }
            rewardText.text = t; rewardText.gameObject.SetActive(true); rewardText.transform.SetAsLastSibling();
            rewardHideT = 6;
        }
        float rewardHideT;
        void TickMeta(float udt)
        {
            if (rewardText && rewardText.gameObject.activeSelf) { rewardHideT -= udt; if (rewardHideT <= 0 || (menu && menu.activeSelf)) rewardText.gameObject.SetActive(false); }
        }
    }
}
