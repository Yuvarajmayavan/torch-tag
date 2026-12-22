// What you see while fighting: health, the weapon plate with a magazine you can watch being swapped, objective and score, the
// squad on the radio, hits and kills, where damage came from, and a frame around real people in front of the camera.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        Text ammoText, magText, gunText, waveText, scoreText, comboText, bannerText, bannerSub, hpText, personText, personSub, gunPop, boostText, swapLbl; string shownGun;
        Image crossDot, hitX, vignette, goalFill, comboBg, gunPic, magGlow, killIco, reloadHint; readonly RectTransform[] cross = new RectTransform[4]; readonly Image[] hitL = new Image[4], hpSeg = new Image[13], round = new Image[10];
        RectTransform magBox, plate; CanvasGroup magFade; GameObject topPlate; float bannerT, bannerLen, hitT, dmgT, comboT, lowPulse, personT, killT, gunPopT, ammoPop, spin; int hitKind, lastAmmo = -1; Color personCol;
        readonly List<RectTransform> arrows = new List<RectTransform>(); readonly Image[] hurtArc = new Image[4]; readonly Vector3[] hurtFrom = new Vector3[4]; readonly float[] hurtT = new float[4]; int hurtN;
        class Pops { public Text a, b; public RectTransform r; public float t; } readonly Pops[] pops = new Pops[4]; int popN;
        class Frame { public RectTransform r; public Image[] c = new Image[8]; public Text t; public float a; } readonly Frame[] frames = new Frame[4];
        // radio
        RectTransform radioBox; Image radioFace, radioBar; Text radioName, radioText; float radioT, radioLen; string radioLine; float radioK; int radioShown;

        void BuildPlay()
        {
            play = Panel("play", new Color(0, 0, 0, 0)); var c = Mid; var bl = Vector2.zero; var br = new Vector2(1, 0); var tc = new Vector2(.5f, 1);
            // people frames sit under everything
            for (int i = 0; i < frames.Length; i++)
            {
                var f = new Frame { r = new GameObject("person", typeof(RectTransform)).GetComponent<RectTransform>() }; f.r.SetParent(play.transform, false); f.r.anchorMin = f.r.anchorMax = Vector2.zero;
                for (int k = 0; k < 8; k++) { var a = new Vector2((k & 1), (k >> 1) & 1); bool h = k < 4; f.c[k] = Img(f.r, "c", TT.SWhite, Color.white, a, a, Vector2.zero, h ? new Vector2(30, 4) : new Vector2(4, 30)); f.c[k].rectTransform.pivot = a; }
                f.t = Label(f.r, "", 22, Color.white, new Vector2(.5f, 1), new Vector2(0, 22), new Vector2(300, 30), TextAnchor.MiddleCenter, true); f.r.gameObject.SetActive(false); frames[i] = f;
            }
            for (int i = 0; i < 4; i++)
            {
                var im = Img(play.transform, "x", TT.SWhite, new Color(1, 1, 1, .9f), c, c, Vector2.zero, i < 2 ? new Vector2(4, 20) : new Vector2(20, 4)); im.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .5f); cross[i] = im.rectTransform;
                hurtArc[i] = Img(play.transform, "hurt", TT.SGlow, new Color(1, .15f, .15f, 0), c, c, Vector2.zero, new Vector2(330, 70));
            }
            crossDot = Img(play.transform, "dot", TT.SGlow, Cyan, c, c, Vector2.zero, new Vector2(10, 10));
            hitX = Img(play.transform, "hit", TT.SWhite, Color.clear, c, c, Vector2.zero, new Vector2(64, 64)); hitX.enabled = false;
            for (int i = 0; i < 4; i++) { hitL[i] = Img(hitX.transform, "l", TT.SWhite, Color.clear, c, c, Vector2.zero, new Vector2(4.5f, 20)); float a = 45 + 90 * i; hitL[i].rectTransform.anchoredPosition = Quaternion.Euler(0, 0, a) * Vector3.up * 23; hitL[i].rectTransform.localRotation = Quaternion.Euler(0, 0, a); }
            killIco = Pic(play.transform, Icon(Ico.Bot), Color.clear, c, new Vector2(0, -150), 78);
            personText = Label(play.transform, "", 34, Red, c, new Vector2(0, -92), new Vector2(700, 44)); personSub = Label(play.transform, "", 20, Dim, c, new Vector2(0, -124), new Vector2(700, 28), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < pops.Length; i++) { var r = new GameObject("pop", typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(play.transform, false); r.anchorMin = r.anchorMax = c; r.sizeDelta = new Vector2(600, 40); pops[i] = new Pops { r = r, a = Label(r, "", 38, Sun, new Vector2(0, .5f), new Vector2(90, 0), new Vector2(180, 44), TextAnchor.MiddleRight), b = Label(r, "", 24, Color.white, new Vector2(0, .5f), new Vector2(400, -2), new Vector2(420, 40), TextAnchor.MiddleLeft, true) }; r.gameObject.SetActive(false); }

            /* health, bottom left */
            var hp = Glass(play.transform, bl, new Vector2(300, 82), new Vector2(520, 92)); Fade(hp, Color.white, new Color(1, 1, 1, .25f));
            Pic(hp.transform, Icon(Ico.Health), Color.white, new Vector2(0, .5f), new Vector2(46, 0), 44); hpText = Label(hp.transform, "130", 46, Color.white, new Vector2(0, .5f), new Vector2(128, 1), new Vector2(110, 60), TextAnchor.MiddleLeft);
            for (int i = 0; i < hpSeg.Length; i++) { hpSeg[i] = Img(hp.transform, "s", TT.SWhite, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(204 + i * 22.5f, 0), new Vector2(17, 30)); hpSeg[i].rectTransform.localRotation = Quaternion.Euler(0, 0, -14); }

            /* weapon plate, bottom right: picture, name, rounds, and the magazine */
            var w = Glass(play.transform, br, new Vector2(-330, 118), new Vector2(580, 164)); plate = w.rectTransform; Fade(w, new Color(1, 1, 1, .25f), Color.white); Img(w.transform, "bar", TT.SWhite, Sun, new Vector2(1, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(5, -46);
            gunPic = Img(w.transform, "gun", GunPic("rifle"), new Color(1, 1, 1, .92f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(150, 16), new Vector2(262, 98)); gunPic.preserveAspect = true;
            gunText = Label(w.transform, "", 24, Color.white, new Vector2(0, 0), new Vector2(160, 25), new Vector2(280, 34), TextAnchor.MiddleLeft, true); gunText.supportRichText = true;
            ammoText = Label(w.transform, "30", 92, Color.white, new Vector2(1, .5f), new Vector2(-208, 10), new Vector2(180, 100), TextAnchor.MiddleRight); magText = Label(w.transform, "/ 30", 28, Dim, new Vector2(1, .5f), new Vector2(-186, -52), new Vector2(140, 36), TextAnchor.MiddleRight, true);
            // the magazine: a window with ten rounds in it. It really slides out and a full one slides in
            var win = new GameObject("window", typeof(RectTransform)).GetComponent<RectTransform>(); win.SetParent(w.transform, false); win.anchorMin = win.anchorMax = new Vector2(1, .5f); win.anchoredPosition = new Vector2(-66, 0); win.sizeDelta = new Vector2(104, 160); win.gameObject.AddComponent<RectMask2D>();
            magBox = new GameObject("mag", typeof(RectTransform)).GetComponent<RectTransform>(); magBox.SetParent(win, false); magBox.sizeDelta = new Vector2(66, 128); magFade = magBox.gameObject.AddComponent<CanvasGroup>();
            var shell = Img(magBox, "body", SPanel, new Color(.10f, .115f, .15f, .96f), c, c, Vector2.zero, new Vector2(66, 128)); shell.type = Image.Type.Sliced; shell.pixelsPerUnitMultiplier = 3.4f; var ed = Img(magBox, "edge", SEdge, new Color(1, 1, 1, .55f), c, c, Vector2.zero, new Vector2(66, 128)); ed.type = Image.Type.Sliced; ed.pixelsPerUnitMultiplier = 3.4f;
            for (int i = 0; i < round.Length; i++) { round[i] = Img(magBox, "r", TT.SGlassFill, Sun, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 14 + i * 10.7f), new Vector2(44, 7.4f)); round[i].type = Image.Type.Simple; Fade(round[i], new Color(1f, .62f, .25f), new Color(1f, .88f, .5f)); }
            magGlow = Img(win, "snap", TT.SGlow, Color.clear, c, c, Vector2.zero, new Vector2(190, 210));
            gunPop = Label(play.transform, "", 40, Color.white, new Vector2(.5f, 0), new Vector2(0, 246), new Vector2(900, 110)); gunPop.supportRichText = true;
            boostText = Label(play.transform, "", 28, new Color(.55f, 1f, .3f), new Vector2(.5f, 0), new Vector2(0, 168), new Vector2(700, 44), TextAnchor.MiddleCenter, true);

            /* objective and score, top */
            var tp = Glass(play.transform, tc, new Vector2(0, -62), new Vector2(640, 84)); topPlate = tp.gameObject; waveText = Label(tp.transform, "", 28, Color.white, c, new Vector2(0, 10), new Vector2(610, 40)); Img(tp.transform, "gb", TT.SWhite, new Color(1, 1, 1, .14f), c, c, new Vector2(0, -24), new Vector2(540, 7));
            goalFill = Img(tp.transform, "gf", TT.SWhite, Color.white, c, c, new Vector2(0, -24), new Vector2(540, 7)); goalFill.type = Image.Type.Filled; goalFill.fillMethod = Image.FillMethod.Horizontal; Fade(goalFill, Sun, Rose);
            scoreText = Label(play.transform, "0", 46, Color.white, tc, new Vector2(-440, -62), new Vector2(220, 60), TextAnchor.MiddleRight); comboBg = Glass(play.transform, tc, new Vector2(402, -62), new Vector2(120, 64), Rose, new Color(1, 1, 1, .5f)); comboText = Label(comboBg.transform, "", 38, Color.white, c, Vector2.zero, new Vector2(120, 60));
            bannerText = Label(play.transform, "", 100, Color.white, c, new Vector2(0, 205), new Vector2(1700, 130)); bannerSub = Label(play.transform, "", 34, Sun, c, new Vector2(0, 128), new Vector2(1200, 50), TextAnchor.MiddleCenter, true); bannerText.gameObject.AddComponent<Outline>().effectColor = new Color(1f, .45f, .3f, .35f);

            /* radio, top left */
            var rd = Glass(play.transform, new Vector2(0, 1), new Vector2(390, -100), new Vector2(720, 152)); radioBox = rd.rectTransform; Fade(rd, Color.white, new Color(1, 1, 1, .45f)); radioFace = Img(rd.transform, "face", Face(0), Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(76, 0), new Vector2(124, 124)); radioBar = Img(rd.transform, "bar", TT.SWhite, Sun, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(141, 0), new Vector2(5, 124));
            radioName = Label(rd.transform, "", 24, Sun, new Vector2(0, 1), new Vector2(430, -30), new Vector2(550, 32), TextAnchor.MiddleLeft); radioName.supportRichText = true; radioText = Label(rd.transform, "", 28, Color.white, new Vector2(0, 1), new Vector2(430, -92), new Vector2(550, 88), TextAnchor.UpperLeft, true); radioText.lineSpacing = .92f; rd.gameObject.SetActive(false);

            /* buttons */
            IconBtn(play.transform, Ico.Pause, new Vector2(1, 1), new Vector2(-76, -72), 96, () => g.Pause(true));
            GlassBtn(Ico.Swap, "SWAP", new Vector2(-142, 78), () => g.Weapon.Next()); reloadHint = GlassBtn(Ico.Reload, "RELOAD", new Vector2(142, 78), () => g.Weapon.Reload());
            BuildControls(play.transform);
            for (int i = 0; i < 8; i++) { var a = Pic(play.transform, Icon(Ico.Back), Red, c, Vector2.zero, 62); a.gameObject.SetActive(false); arrows.Add(a.rectTransform); }
        }
        Image GlassBtn(Ico ico, string t, Vector2 pos, System.Action click)
        {
            var b = Glass(play.transform, new Vector2(.5f, 0), pos, new Vector2(256, 96), new Color(.75f, .85f, 1f, .17f), new Color(1, 1, 1, .5f)); Pic(b.transform, Icon(ico), Color.white, new Vector2(0, .5f), new Vector2(58, 0), 54); var l = Label(b.transform, t, 27, Color.white, new Vector2(0, .5f), new Vector2(164, 0), new Vector2(150, 60), TextAnchor.MiddleCenter, true);
            if (t == "SWAP") swapLbl = l; Tap(b, click, "none"); return b;
        }

        /* ---------- what the game tells the screen ---------- */
        public void Banner(string t, string sub, float len = 2.2f) { bannerText.text = t; bannerSub.text = sub; bannerT = 0; bannerLen = len; }
        public void HitMarker(int kind) { if (hitT > .8f && kind < hitKind && kind != 3) return; hitT = 1; hitKind = kind; hitX.enabled = true; }
        public void Hurt(Vector3? from = null) { dmgT = 1; if (from.HasValue) { hurtN = (hurtN + 1) % 4; hurtFrom[hurtN] = from.Value; hurtT[hurtN] = 1; } }
        public void SetScore(int s, int combo) { scoreText.text = TT.Commas(s); if (combo > 1) { comboText.text = "x" + combo; comboT = 1; } }
        public void SetWave(int w, bool training) { waveText.text = training ? "TRAINING" : w > 0 ? "WAVE " + w : ""; goalFill.fillAmount = 0; }
        public void Kill(bool weak) { killT = 1; killIco.sprite = Icon(weak ? Ico.Boss : Ico.Bot); }
        public void Popup(string n, string what) { var p = pops[popN = (popN + 1) % pops.Length]; p.a.text = n; p.b.text = what; p.t = .001f; p.r.gameObject.SetActive(true); }
        public void PersonHit(string t, Zone z, bool soft) { personText.text = t; personSub.text = soft ? "" : "REAL PERSON"; personCol = soft ? new Color(.4f, .8f, 1f) : z == Zone.Weak ? Sun : Red; personT = 1; }
        public void Radio(Line l, float len)
        {
            radioFace.sprite = Face(l.who); var col = l.who == 4 ? Red : Sun; radioBar.color = col; radioName.color = col; radioName.text = Story.Names[l.who] + "  <size=17><color=#ffffff88>" + Story.Roles[l.who] + "</color></size>"; radioLine = l.text; radioText.text = ""; radioShown = 0; radioT = 0; radioLen = len;
            radioBox.gameObject.SetActive(true); if (Sfx.I) { Sfx.I.Play("radio_on", .6f); Sfx.I.Play("radio" + Random.Range(1, 5), l.who == 4 ? .35f : .3f, l.who == 1 ? 1.32f : l.who == 4 ? .62f : l.who == 0 ? .88f : 1.04f); }
        }

        /* ---------- per frame ---------- */
        public void Tick(float dt, Game game)
        {
            var w = game.Weapon; TickControls(dt, w); TickDamage(dt, game.Cam); TickRadio(dt); TickPeople(dt, game);
            // crosshair opens with spread, hides while aiming (sniper shows the scope)
            float gap = 13 + w.Spread * 1400; bool scoped = w.Stats != null && w.Stats.scope && w.Aim > .8f && !w.Reloading; scope.SetActive(scoped); float ca = (1 - w.Aim * .85f) * (scoped ? 0 : w.Reloading ? .35f : 1);
            cross[0].anchoredPosition = new Vector2(0, gap); cross[1].anchoredPosition = new Vector2(0, -gap); cross[2].anchoredPosition = new Vector2(-gap, 0); cross[3].anchoredPosition = new Vector2(gap, 0);
            bool onMan = (game.Mp && game.Mp.OnTarget) || (game.People && game.People.Aimed != null); var xc = onMan ? new Color(1f, .22f, .2f) : Settings.CrossColor; foreach (var r in cross) r.GetComponent<Image>().color = new Color(xc.r, xc.g, xc.b, .9f * ca); crossDot.color = new Color(xc.r, xc.g, xc.b, scoped ? 0 : ca);
            // hit marker: white hit, gold weak spot, red kill, double red for a person
            if (hitT > 0)
            {
                hitT = Mathf.Max(0, hitT - dt * 4.2f); var col = hitKind >= 2 ? Red : hitKind == 1 ? Sun : Color.white; col.a = Mathf.Clamp01(hitT * 1.6f); foreach (var im in hitL) { im.color = col; im.rectTransform.sizeDelta = hitKind == 3 ? new Vector2(9, 22) : new Vector2(4.5f, 20); }
                hitX.rectTransform.localScale = Vector3.one * (1 + hitT * hitT * .55f + (hitKind == 2 ? .3f : 0)); if (hitT <= 0) hitX.enabled = false;
            }
            killT = Mathf.Max(0, killT - dt * 1.5f); { float q = 1 - killT; killIco.color = new Color(1, .82f, .6f, killT > 0 ? Mathf.Clamp01(killT * 2.4f) : 0); killIco.rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, .16f - q) * 5); }
            personT = Mathf.Max(0, personT - dt * 1.3f); { var pc = personCol; pc.a = Mathf.Clamp01(personT * 2.2f); personText.color = pc; personText.rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, personT - .85f) * 2.4f); personSub.color = new Color(1, 1, 1, pc.a * .6f); }
            for (int i = 0; i < pops.Length; i++)
            {
                var p = pops[i]; if (p.t <= 0) continue; p.t += dt; const float Len = 1.7f; if (p.t > Len) { p.t = 0; p.r.gameObject.SetActive(false); continue; }
                int row = (popN - i + pops.Length) % pops.Length; float a = Mathf.Clamp01((Len - p.t) / .4f), x = 460 + 60 * Mathf.Pow(1 - Mathf.Clamp01(p.t / .16f), 2); p.r.anchoredPosition = Vector2.Lerp(p.r.anchoredPosition, new Vector2(x, -70 - row * 46), Mathf.Min(1, dt * 16)); if (p.t < .05f) p.r.anchoredPosition = new Vector2(x, -70 - row * 46); p.a.color = new Color(Sun.r, Sun.g, Sun.b, a); p.b.color = new Color(1, 1, 1, a * .9f);
            }

            float k = game.Hp / game.HpMax; lowPulse += dt * (k < .3f ? 6 : 0); hpText.text = Mathf.CeilToInt(Mathf.Max(0, game.Hp)).ToString();
            for (int i = 0; i < hpSeg.Length; i++) { float f = Mathf.Clamp01(k * hpSeg.Length - i); var on = k < .3f ? Color.Lerp(Red, Color.white, (Mathf.Sin(lowPulse) + 1) * .2f) : Color.Lerp(new Color(.35f, 1f, .75f), new Color(.45f, .9f, 1f), i / 12f); hpSeg[i].color = Color.Lerp(hpSeg[i].color, Color.Lerp(new Color(1, 1, 1, .12f), on, f), Mathf.Min(1, dt * 12)); }
            dmgT = Mathf.Max(0, dmgT - dt * 1.6f); vignette.color = new Color(1, .06f, .1f, Mathf.Max(dmgT * .7f, k < .3f ? (.25f + .1f * Mathf.Sin(lowPulse)) : 0));
            var ct = game.Cam.transform;
            for (int i = 0; i < 4; i++)
            {
                hurtT[i] = Mathf.Max(0, hurtT[i] - dt * .9f); hurtArc[i].color = new Color(1, .12f, .12f, hurtT[i]); if (hurtT[i] <= 0) continue;
                var l = Quaternion.Inverse(Quaternion.Euler(0, ct.eulerAngles.y, 0)) * (hurtFrom[i] - ct.position); float ang = Mathf.Atan2(l.x, l.z); hurtArc[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * 330; hurtArc[i].rectTransform.localRotation = Quaternion.Euler(0, 0, -ang * Mathf.Rad2Deg);
            }
            if (w.Stats != null) TickWeapon(dt, w);
            if (Story.On) { waveText.text = Story.Status; goalFill.fillAmount = Mathf.Lerp(goalFill.fillAmount, Story.Progress01, Mathf.Min(1, dt * 6)); }
            else goalFill.fillAmount = Mathf.Lerp(goalFill.fillAmount, game.WaveK, Mathf.Min(1, dt * 6));
            if (topPlate.activeSelf != (waveText.gameObject.activeSelf && waveText.text.Length > 0)) topPlate.SetActive(!mpMode && waveText.text.Length > 0);
            comboT = Mathf.Max(0, comboT - dt * .5f); { float a = game.Combo > 1 && !mpMode ? Mathf.Clamp01(comboT * 3) : 0; comboBg.gameObject.SetActive(a > 0); comboBg.color = new Color(Rose.r, Rose.g, Rose.b, a * .9f); comboText.color = new Color(1, 1, 1, a); comboBg.rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, comboT - .9f) * 3); }

            if (bannerLen > 0)
            {
                bannerT += dt; float a = bannerT < .2f ? bannerT / .2f : bannerT > bannerLen - .4f ? Mathf.Clamp01((bannerLen - bannerT) / .4f) : 1; bannerText.color = new Color(1, 1, 1, a); bannerSub.color = new Color(Sun.r, Sun.g, Sun.b, a);
                bannerText.rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, .2f - bannerT) * 1.5f); if (bannerT >= bannerLen) { bannerLen = 0; bannerText.text = bannerSub.text = ""; }
            }
            TickArrows(game);
        }

        void TickWeapon(float dt, Weapon w)
        {
            var s = w.Stats; float r = w.ReloadPhase; bool re = r >= 0;
            if (s.name != shownGun)
            {
                bool first = shownGun == null; shownGun = s.name; gunPic.sprite = GunPic(s.Base); gunText.text = s.name + "  <size=17><color=#ffffff88>" + s.type + "</color></size>"; gunPop.text = "<b>" + s.name + "</b>\n<size=26><color=#ffb033>" + s.type + "</color></size>"; gunPopT = first ? 1.6f : 1.2f; lastAmmo = -1;
            }
            gunPopT = Mathf.Max(0, gunPopT - dt); gunPop.color = new Color(1, 1, 1, Mathf.Clamp01(gunPopT * 2.5f)); boostText.text = w.BoostLeft > 0 ? "FAST RELOAD  " + Mathf.CeilToInt(w.BoostLeft) + "s" : "";
            // the magazine: slides out with what was left, comes back full, snaps in with a flash, and the count runs up
            float y = 0, tilt = 0, a = 1; int shown = w.Ammo; bool full = false;
            if (re)
            {
                if (r < .1f) y = 0; else if (r < .32f) { float q = (r - .1f) / .22f; y = -190 * q * q; tilt = -16 * q; a = 1 - q * .4f; }
                else if (r < .4f) { y = -190; a = 0; } else if (r < .6f) { float q = (r - .4f) / .2f; q = 1 - (1 - q) * (1 - q); y = -170 * (1 - q) - 14; full = true; } else { float q = Mathf.Clamp01((r - .6f) / .03f); y = -14 * (1 - q); full = true; }
                shown = r < .32f ? w.Ammo : r < .62f ? 0 : Mathf.RoundToInt(s.mag * Mathf.Clamp01((r - .62f) / .16f));
            }
            magBox.anchoredPosition = new Vector2(0, y); magBox.localRotation = Quaternion.Euler(0, 0, tilt); magFade.alpha = a; float fill = full ? 1 : w.Ammo / (float)Mathf.Max(1, s.mag); for (int i = 0; i < round.Length; i++) round[i].enabled = i < Mathf.CeilToInt(fill * round.Length - .001f);
            float snap = re && r > .6f ? Mathf.Clamp01(1 - (r - .6f) / .1f) : 0; magGlow.color = new Color(1, .75f, .35f, snap * .8f);
            ammoText.text = shown.ToString(); if (shown != lastAmmo) { if (lastAmmo >= 0 && shown < lastAmmo) ammoPop = 1; lastAmmo = shown; } ammoPop = Mathf.Max(0, ammoPop - dt * 9); ammoText.rectTransform.localScale = Vector3.one * (1 + ammoPop * .09f); bool low = w.Ammo <= Mathf.Max(1, s.mag / 5);
            ammoText.color = re ? new Color(1, 1, 1, r < .62f ? .35f : 1) : low ? Red : Color.white; magText.text = re && r < .62f ? "LOADING" : "/ " + s.mag; plate.localRotation = Quaternion.Euler(0, 0, ammoPop * -.25f);
            reloadHint.color = low && !re ? Color.Lerp(new Color(.75f, .85f, 1f, .17f), new Color(1, .35f, .3f, .6f), .5f + .5f * Mathf.Sin(Time.time * 9)) : new Color(.75f, .85f, 1f, .17f);
        }

        void TickRadio(float dt)
        {
            bool on = radioLine != null && radioT < radioLen; radioK = Mathf.MoveTowards(radioK, on ? 1 : 0, dt * 4.5f); if (radioK <= 0) { if (radioBox.gameObject.activeSelf) radioBox.gameObject.SetActive(false); radioLine = null; return; }
            float e = 1 - Mathf.Pow(1 - radioK, 3); radioBox.anchoredPosition = new Vector2(Mathf.Lerp(-420, 390, e), -100); if (!on) return; if (radioT + dt >= radioLen && Sfx.I) Sfx.I.Play("radio_off", .5f);
            radioT += dt; int n = Mathf.Min(radioLine.Length, (int)(radioT * 34)); if (n != radioShown) { radioShown = n; radioText.text = radioLine.Substring(0, n) + "<color=#00000000>" + radioLine.Substring(n) + "</color>"; }
        }

        // corner frames around real people, so you can see what the phone sees
        void TickPeople(float dt, Game game)
        {
            int n = 0; var P = game.People; var size = canvas.rect.size; float sx = size.x / Mathf.Max(1, Screen.width), sy = size.y / Mathf.Max(1, Screen.height);
            if (P && P.Working && P.Playing) foreach (var t in P.All)
            {
                if (n >= frames.Length || !t.Person || t.seen < 3) continue; var cam = game.Cam; var at = t.At(P.Clock.T); var a = cam.WorldToScreenPoint(at + cam.transform.right * t.half + cam.transform.up * t.tall * .5f); var b = cam.WorldToScreenPoint(at - cam.transform.right * t.half - cam.transform.up * t.tall * .5f); if (a.z < .2f || b.z < .2f) continue;
                var f = frames[n++]; t.aimT = Mathf.Max(0, t.aimT - dt); bool aimed = P.Aimed == t || t.aimT > 0; f.a = Mathf.MoveTowards(f.a, aimed ? 1 : .32f, dt * 5); if (!f.r.gameObject.activeSelf) f.r.gameObject.SetActive(true);
                var c = new Vector2((a.x + b.x) * .5f * sx, (a.y + b.y) * .5f * sy) - new Vector2(play.GetComponent<RectTransform>().offsetMin.x, 0); f.r.anchoredPosition = Vector2.Lerp(f.r.anchoredPosition, c, f.a < .33f && (f.r.anchoredPosition - c).sqrMagnitude > 90000 ? 1 : Mathf.Min(1, dt * 22)); f.r.sizeDelta = new Vector2(Mathf.Clamp(Mathf.Abs(a.x - b.x) * sx, 40, 1500), Mathf.Clamp(Mathf.Abs(a.y - b.y) * sy, 60, 1400));
                var col = t.downT > 0 ? new Color(.6f, .6f, .6f, f.a) : aimed ? new Color(1, .25f, .25f, f.a) : new Color(1, 1, 1, f.a); foreach (var im in f.c) im.color = col; f.t.text = t.downT > 0 ? "DOWN" : "PERSON  " + t.dist.ToString("0.0") + " M"; f.t.color = col;
            }
            for (; n < frames.Length; n++) if (frames[n].r.gameObject.activeSelf) { frames[n].r.gameObject.SetActive(false); frames[n].a = 0; }
        }

        // chevrons at the screen edge point to robots, gates and cores you can't see
        int arrowN;
        void Arrow(Camera cam, Vector3 p, Color c, float s)
        {
            if (arrowN >= arrows.Count) return; var vp = cam.WorldToViewportPoint(p); if (vp.z > 0 && vp.x > .03f && vp.x < .97f && vp.y > .05f && vp.y < .95f) return; var size = canvas.rect.size;
            var d = new Vector2((vp.x - .5f) * size.x, (vp.y - .5f) * size.y); if (vp.z < 0) d = -d; if (d.sqrMagnitude < 1e-4f) d = Vector2.down; d.Normalize(); var a = arrows[arrowN++]; a.gameObject.SetActive(true); float rx = size.x * .5f - 130, ry = size.y * .5f - 150, t = Mathf.Min(rx / Mathf.Max(.001f, Mathf.Abs(d.x)), ry / Mathf.Max(.001f, Mathf.Abs(d.y)));
            a.anchoredPosition = d * t; a.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 180); a.localScale = Vector3.one * s * (1 + .08f * Mathf.Sin(Time.time * 7)); a.GetComponent<Image>().color = c;
        }
        void TickArrows(Game game)
        {
            arrowN = 0; var cam = game.Cam; foreach (var p in Story.Marks()) Arrow(cam, p, new Color(.35f, .85f, 1f, .95f), 1.25f);
            foreach (var e in game.Enemies) if (e.alive && !e.InWarp) Arrow(cam, e.Pos + Vector3.up * e.Top * .5f, e.T.boss ? Sun : e.T.kamikaze ? new Color(1, .55f, .1f, .95f) : new Color(1, .25f, .3f, .85f), e.T.boss ? 1.4f : 1);
            for (int i = arrowN; i < arrows.Count; i++) if (arrows[i].gameObject.activeSelf) arrows[i].gameObject.SetActive(false);
        }
    }
}
