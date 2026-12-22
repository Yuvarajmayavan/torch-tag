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
        Text skinName; int buyAt = -1; float buyT;
        readonly Text[] msText = new Text[3], msProg = new Text[3], msBtn = new Text[3]; readonly Image[] msFill = new Image[3], msBtnBg = new Image[3];
        static readonly Color Coin = new Color(1f, .78f, .25f), Orange = new Color(1f, .58f, .2f);

        void BuildMeta(Transform menuT)
        {
            // coins, and missions with a dot when something can be claimed
            var pill = Glass(menuT, new Vector2(1, 1), new Vector2(-404, -78), new Vector2(256, 78), new Color(.03f, .04f, .075f, .6f)); Pic(pill.transform, Icon(Ico.Coin), Coin, new Vector2(0, .5f), new Vector2(46, 0), 46); coinText = Label(pill.transform, "0", 32, Color.white, new Vector2(0, .5f), new Vector2(160, 0), new Vector2(160, 50), TextAnchor.MiddleLeft);
            var mb = IconBtn(menuT, Ico.Missions, new Vector2(1, 1), new Vector2(-206, -78), 96, () => ShowMissions(true));
            badgeDot = Img(mb.transform, "dot", TT.SGlow, new Color(1f, .25f, .3f), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(54, 54)).gameObject; missionsBadge = Label(badgeDot.transform, "", 22, Color.white, Mid, Vector2.zero, new Vector2(40, 40));
            BuildMissions();
        }
        // the paint for the gun on the table: a row of swatches
        void BuildSkins(Transform t)
        {
            var c = Mid; skinStrip = new GameObject("skins", typeof(RectTransform)); skinStrip.transform.SetParent(t, false); var sr = skinStrip.GetComponent<RectTransform>(); sr.anchorMin = sr.anchorMax = new Vector2(.5f, 0); sr.anchoredPosition = new Vector2(0, 268); sr.sizeDelta = new Vector2(Skins.All.Length * 78 + 20, 110); skinName = Label(skinStrip.transform, "", 21, Color.white, new Vector2(.5f, 1), new Vector2(0, -8), new Vector2(860, 30), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < Skins.All.Length; i++)
            {
                int k = i; var s = Skins.All[i]; var sw = Img(skinStrip.transform, "sw", TT.SWhite, Color.white, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2((i - (Skins.All.Length - 1) * .5f) * 78, 38), new Vector2(66, 66)); sw.raycastTarget = true; sw.gameObject.AddComponent<Pop>(); var b = sw.gameObject.AddComponent<Button>(); b.targetGraphic = sw; b.onClick.AddListener(() => PickSkin(k));
                Color a = s.mode == 0 ? (i == 1 ? s.paint : new Color(.35f, .36f, .37f)) : s.c1, b2 = s.mode == 0 ? a * .7f : s.c2; Img(sw.transform, "c2", TT.SWhite, b2, new Vector2(0, 0), new Vector2(1, .5f), Vector2.zero, Vector2.zero); sw.color = a; if (s.mode == 1) Img(sw.transform, "c3", TT.SGlow, s.c3, c, c, new Vector2(10, 6), new Vector2(38, 30)); if (s.mode == 3 || s.mode == 6) Img(sw.transform, "glow", TT.SRing, s.c1, c, c, Vector2.zero, new Vector2(60, 60));
                var lk = new GameObject("lock", typeof(RectTransform)); lk.transform.SetParent(sw.transform, false); Stretch(lk.GetComponent<RectTransform>()); lk.AddComponent<Image>().color = new Color(0, 0, 0, .65f); Label(lk.transform, "LV " + s.level, 18, Color.white, c, Vector2.zero, new Vector2(70, 40), TextAnchor.MiddleCenter, true); skinSw.Add(sw); skinLock.Add(lk);
            }
        }

        void PickSkin(int i)
        {
            if (g.Weapon.Mine(g.Weapon.Cur)) { skinName.text = "THIS GUN IS PAINTED IN GUN STUDIO: TAP EDIT"; return; }
            if (!Skins.Unlocked(i))
            {
                // the first tap says what it costs, the second pays
                int cost = Skins.Price(i); if (buyAt != i || Time.unscaledTime > buyT) { buyAt = i; buyT = Time.unscaledTime + 4; Sfx.I.Play("tap", .7f); skinName.text = Skins.All[i].name + "  ·  LEVEL " + Skins.All[i].level + (Progress.Coins >= cost ? ", OR TAP AGAIN TO OPEN IT FOR " + cost + " COINS" : ", OR " + cost + " COINS (YOU HAVE " + Progress.Coins + ")"); return; }
                buyAt = -1; if (!Skins.Buy(i)) { Sfx.I.Play("dryfire", .6f); return; } Sfx.I.Play("victory", .7f);
            }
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
                ol.effectColor = i == cur ? Orange : new Color(1, 1, 1, .15f); ol.effectDistance = i == cur ? new Vector2(4, 4) : new Vector2(1.5f, 1.5f);
            }
            skinName.text = mine ? "THIS GUN IS PAINTED IN GUN STUDIO: TAP EDIT" : Skins.All[cur].name;
        }

        void BuildMissions()
        {
            var c = new Vector2(.5f, .5f);
            missionsPanel = Panel("missions", new Color(.025f, .015f, .05f, .97f));
            Label(missionsPanel.transform, "DAILY MISSIONS", 60, Color.white, new Vector2(.5f, 1), new Vector2(0, -110), new Vector2(1200, 90));
            Label(missionsPanel.transform, "NEW MISSIONS EVERY DAY", 24, Sun, new Vector2(.5f, 1), new Vector2(0, -170), new Vector2(1200, 36), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 3; i++)
            {
                int k = i; float y = 150 - i * 170;
                var row = Glass(missionsPanel.transform, c, new Vector2(0, y), new Vector2(1300, 146));
                msText[i] = Label(row.transform, "", 34, Color.white, new Vector2(0, .5f), new Vector2(420, 24), new Vector2(780, 50), TextAnchor.MiddleLeft);
                Img(row.transform, "pbg", TT.SWhite, new Color(1, 1, 1, .1f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(340, -30), new Vector2(620, 10));
                msFill[i] = Img(row.transform, "pf", TT.SWhite, Orange, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(340, -30), new Vector2(620, 10));
                Fade(msFill[i], Sun, Rose); msFill[i].type = Image.Type.Filled; msFill[i].fillMethod = Image.FillMethod.Horizontal;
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
                msBtnBg[i].color = done && !claimed ? Color.white : new Color(1, 1, 1, .14f);
                msBtn[i].color = done && !claimed ? new Color(.08f, .04f, .02f) : new Color(1, 1, 1, .7f);
            }
        }

        void RefreshMeta()
        {
            if (!coinText) return;
            coinText.text = TT.Commas(Progress.Coins);
            xpFill.fillAmount = Progress.LevelK;
            int r = Missions.Ready; badgeDot.SetActive(r > 0); missionsBadge.text = r.ToString();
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
            if (rewardText && rewardText.gameObject.activeSelf) { bool mp = mpOver && mpOver.activeSelf; var rr = rewardText.rectTransform; rr.anchorMin = rr.anchorMax = new Vector2(mp ? 0 : .5f, .5f); rr.anchoredPosition = mp ? new Vector2(820, 226) : new Vector2(-322, -86); rewardText.alignment = mp ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter; rewardHideT -= udt; if (rewardHideT <= 0 || (menu && menu.activeSelf)) rewardText.gameObject.SetActive(false); }
        }
    }
}
