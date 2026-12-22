// The armory: every gun on the turntable, its numbers and paint, and the two places you carry into the fight.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject armory; Text menuGun, menuType, menuCount, armHint; readonly Image[] slotBg = new Image[2], slotEdge = new Image[2], slotPic = new Image[2]; readonly Text[] slotName = new Text[2], slotKind = new Text[2];
        RectTransform gunRow; ScrollRect gunScroll; readonly List<Image> gunTile = new List<Image>(); int tilesFor = -1; float slotFlash; int slotFlashAt;

        void BuildArmory()
        {
            armory = Panel("armory", new Color(0, 0, 0, 0)); var t = armory.transform; Side(t, true, 700, .6f); Side(t, false, 700, .6f); Band(t, true, 190, .6f); Band(t, false, 330, .7f);
            Btn(t, "BACK", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => Show("menu")).fontSize = 28; Label(t, "ARMORY", 58, Color.white, new Vector2(0, 1), new Vector2(520, -66), new Vector2(460, 72), TextAnchor.MiddleLeft); Label(t, "PICK A GUN, THEN TAP A PLACE ON THE RIGHT", 21, Sun, new Vector2(0, 1), new Vector2(620, -110), new Vector2(660, 30), TextAnchor.MiddleLeft, true);
            /* the gun's card */
            var card = Glass(t, new Vector2(0, .5f), new Vector2(300, 40), new Vector2(480, 440), new Color(.05f, .035f, .09f, .8f)); Slide(card, new Vector2(-120, 0), .05f); var bar = Img(card.transform, "accent", TT.SWhite, Color.white, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero); bar.rectTransform.sizeDelta = new Vector2(-60, 4); bar.rectTransform.anchoredPosition = new Vector2(0, -2); Fade(bar, Sun, Rose);
            menuType = Label(card.transform, "", 22, Sun, new Vector2(.5f, 1), new Vector2(0, -44), new Vector2(400, 32), TextAnchor.MiddleLeft, true); menuGun = Label(card.transform, "", 56, Color.white, new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(400, 68), TextAnchor.MiddleLeft); menuGun.resizeTextForBestFit = true; menuGun.resizeTextMaxSize = 56; menuGun.resizeTextMinSize = 28; menuCount = Label(card.transform, "", 21, Dim, new Vector2(1, 1), new Vector2(-90, -44), new Vector2(120, 32), TextAnchor.MiddleRight, true);
            string[] names = { "DAMAGE", "FIRE RATE", "MAGAZINE", "RANGE" };
            for (int i = 0; i < 4; i++)
            {
                float y = -170 - i * 62; Label(card.transform, names[i], 20, Dim, new Vector2(.5f, 1), new Vector2(0, y), new Vector2(400, 28), TextAnchor.MiddleLeft, true); Img(card.transform, "bar", TT.SWhite, new Color(1, 1, 1, .12f), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 26), new Vector2(400, 9));
                var fill = Img(card.transform, "fill", TT.SWhite, Color.white, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, y - 26), new Vector2(400, 9)); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0; Fade(fill, Sun, Rose); statFill[i] = fill;
            }
            BuildStudio(t);
            /* the two places */
            Label(t, "YOU CARRY", 24, Color.white, new Vector2(1, .5f), new Vector2(-300, 268), new Vector2(480, 34), TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 2; i++)
            {
                int k = i; var b = Glass(t, new Vector2(1, .5f), new Vector2(-300, 150 - i * 214), new Vector2(480, 196), new Color(.05f, .035f, .09f, .84f)); Slide(b, new Vector2(140, 0), .06f + i * .04f); slotBg[i] = b; slotEdge[i] = b.transform.GetChild(0).GetComponent<Image>(); Label(b.transform, (i + 1).ToString(), 66, new Color(1, 1, 1, .22f), new Vector2(0, 1), new Vector2(44, -48), new Vector2(60, 70));
                slotPic[i] = Img(b.transform, "p", GunPic("rifle"), Color.white, Mid, Mid, new Vector2(20, 24), new Vector2(330, 118)); slotPic[i].preserveAspect = true; slotName[i] = Label(b.transform, "", 28, Color.white, new Vector2(0, 0), new Vector2(214, 34), new Vector2(380, 36), TextAnchor.MiddleLeft); slotKind[i] = Label(b.transform, "", 19, Sun, new Vector2(1, 0), new Vector2(-120, 34), new Vector2(210, 30), TextAnchor.MiddleRight, true);
                Tap(b, () => PutIn(k), "none");
            }
            armHint = Label(t, "", 21, Sun, new Vector2(1, .5f), new Vector2(-300, -190), new Vector2(480, 60), TextAnchor.UpperLeft, true);
            /* all guns in a row you can push along */
            var sv = new GameObject("guns", typeof(RectTransform)); sv.transform.SetParent(t, false); var r = sv.GetComponent<RectTransform>(); r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(.5f, 0); r.sizeDelta = new Vector2(-60, 184); r.anchoredPosition = new Vector2(0, 14); var bg = sv.AddComponent<Image>(); bg.color = new Color(0, 0, 0, .01f); sv.AddComponent<RectMask2D>(); gunScroll = sv.AddComponent<ScrollRect>(); gunScroll.vertical = false; gunScroll.horizontal = true; gunScroll.movementType = ScrollRect.MovementType.Elastic; gunScroll.inertia = true;
            var co = new GameObject("row", typeof(RectTransform)); co.transform.SetParent(sv.transform, false); gunRow = co.GetComponent<RectTransform>(); gunRow.anchorMin = new Vector2(0, 0); gunRow.anchorMax = new Vector2(0, 1); gunRow.pivot = new Vector2(0, .5f); gunRow.anchoredPosition = Vector2.zero; gunScroll.content = gunRow; gunScroll.viewport = r; BuildSkins(t); armory.SetActive(false);
        }
        void FillRow()
        {
            int n = g.Weapon.Count; int sum = n; for (int i = 0; i < n; i++) sum = sum * 31 + g.Weapon.IdOf(i).GetHashCode(); if (sum == tilesFor) return; tilesFor = sum; foreach (var x in gunTile) if (x) Gone(x.gameObject); gunTile.Clear(); const float W = 236;
            for (int i = 0; i < n; i++)
            {
                int k = i; var b = Glass(gunRow, new Vector2(0, .5f), new Vector2(W * .5f + 6 + i * W, 0), new Vector2(W - 12, 172)); bool mine = g.Weapon.Mine(i); var p = Img(b.transform, "p", GunPic(g.Weapon.BaseOf(i)), Color.white, Mid, Mid, new Vector2(0, 16), new Vector2(196, 78)); p.preserveAspect = true; var l = Label(b.transform, g.Weapon.NameOf(i), 21, Color.white, new Vector2(.5f, 0), new Vector2(0, 28), new Vector2(208, 28), TextAnchor.MiddleCenter, true); l.resizeTextForBestFit = true; l.resizeTextMaxSize = 21; l.resizeTextMinSize = 12; if (mine) Pic(b.transform, Icon(Ico.Wrench), Sun, new Vector2(1, 1), new Vector2(-24, -24), 28);
                Tap(b, () => { g.Weapon.PreviewTo(k); RefreshArmory(); }, "none"); gunTile.Add(b);
            }
            gunRow.sizeDelta = new Vector2(n * W + 6, 0);
        }
        // puts the gun on the table into place k (if it is in the other place, the two change over)
        void PutIn(int k)
        {
            string id = g.Weapon.IdOf(g.Weapon.Cur); if (Loadout.Gun(k) == id) { armHint.text = g.Weapon.NameOf(g.Weapon.Cur) + " IS ALREADY HERE"; if (Sfx.I) Sfx.I.Play("dryfire", .5f); return; } Loadout.SetGun(k, id); if (Sfx.I) { Sfx.I.Play("mag_in", .9f); Sfx.I.Play("draw", .6f); } TT.Vibrate(30); slotFlash = 1; slotFlashAt = k; armHint.text = g.Weapon.NameOf(g.Weapon.Cur) + " GOES WITH YOU"; RefreshArmory();
        }
        void RefreshArmory()
        {
            if (!armory || g.Weapon.Count == 0) return; Loadout.Check(g.Weapon); FillRow(); int cur = g.Weapon.Cur; g.Weapon.StatsOf(cur, out statTo[0], out statTo[1], out statTo[2], out statTo[3]); if (!Application.isPlaying) for (int i = 0; i < 4; i++) statFill[i].fillAmount = statTo[i];
            menuGun.text = g.Weapon.NameOf(cur); menuType.text = g.Weapon.TypeOf(cur); menuCount.text = (cur + 1) + " / " + g.Weapon.Count; string id = g.Weapon.IdOf(cur);
            for (int i = 0; i < gunTile.Count; i++) { bool on = i == cur; string x = g.Weapon.IdOf(i); bool have = x == Loadout.Gun(0) || x == Loadout.Gun(1); gunTile[i].color = on ? new Color(.86f, .25f, .22f, .88f) : new Color(.05f, .04f, .09f, .84f); gunTile[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(1f, .8f, .5f, .95f) : have ? new Color(1f, .69f, .2f, .6f) : Rim; }
            for (int i = 0; i < 2; i++) { int a = g.Weapon.At(Loadout.Gun(i)); if (a < 0) continue; slotPic[i].sprite = GunPic(g.Weapon.BaseOf(a)); slotName[i].text = g.Weapon.NameOf(a); slotKind[i].text = g.Weapon.TypeOf(a); slotEdge[i].color = Loadout.Gun(i) == id ? new Color(1f, .8f, .5f, .95f) : Rim; }
            RefreshSkins(); RefreshStudio();
        }
        void ShowTile() { if (!gunScroll || gunTile.Count == 0) return; float w = gunRow.rect.width - gunScroll.viewport.rect.width; if (w > 0) gunRow.anchoredPosition = new Vector2(-Mathf.Clamp(g.Weapon.Cur * 236 - gunScroll.viewport.rect.width * .5f + 118, 0, w), 0); }
        void TickArmory(float dt)
        {
            if (!armory || !armory.activeSelf) return; for (int i = 0; i < 4; i++) statFill[i].fillAmount = Mathf.Lerp(statFill[i].fillAmount, statTo[i], dt * (7 - i)); slotFlash = Mathf.Max(0, slotFlash - dt * 1.6f); for (int i = 0; i < 2; i++) slotBg[i].color = Color.Lerp(new Color(.05f, .035f, .09f, .84f), new Color(1f, .6f, .2f, .9f), i == slotFlashAt ? slotFlash * slotFlash : 0);
        }
        public bool ArmoryOpen => armory && armory.activeSelf;
    }
}
