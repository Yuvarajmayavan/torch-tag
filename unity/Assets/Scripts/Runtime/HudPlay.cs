// What you see while fighting: health, your two guns (tap the one in your hands to reload, the other to take it), objective and score, the
// squad on the radio, hits and kills, where damage came from, and a frame around real people in front of the camera.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        Text ammoText, magText, waveText, scoreText, comboText, bannerText, bannerSub, hpText, personText, personSub, gunPop, boostText; string shownGun;
        Image crossDot, hitX, vignette, goalFill, comboBg, magGlow, killIco; readonly RectTransform[] cross = new RectTransform[4]; readonly Image[] hitL = new Image[4], hpSeg = new Image[13], round = new Image[10];
        class GunSlot { public RectTransform r; public Image bg, edge, pic, ring; public Text name, ammo, hint; public float on, pop; public string id; } readonly GunSlot[] slots = new GunSlot[2]; RectTransform magBox, magWin; CanvasGroup magFade; GameObject topPlate; float bannerT, bannerLen, hitT, dmgT, comboT, lowPulse, personT, killT, gunPopT, ammoPop, spin; int hitKind, lastAmmo = -1; Color personCol;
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
            var hp = Glass(play.transform, bl, new Vector2(300, 82), new Vector2(520, 92)); hpBox = hp.gameObject.AddComponent<CanvasGroup>(); Fade(hp, Color.white, new Color(1, 1, 1, .25f));
            Pic(hp.transform, Icon(Ico.Health), Color.white, new Vector2(0, .5f), new Vector2(46, 0), 44); hpText = Label(hp.transform, "130", 46, Color.white, new Vector2(0, .5f), new Vector2(128, 1), new Vector2(110, 60), TextAnchor.MiddleLeft);
            for (int i = 0; i < hpSeg.Length; i++) { hpSeg[i] = Img(hp.transform, "s", TT.SWhite, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(204 + i * 22.5f, 0), new Vector2(17, 30)); hpSeg[i].rectTransform.localRotation = Quaternion.Euler(0, 0, -14); }

            /* your two guns, bottom centre. The one in your hands is the big one: tap it to reload. Tap the other to take it */
            for (int i = 0; i < 2; i++)
            {
                int k = i; var q = new GunSlot(); slots[i] = q; q.bg = Glass(play.transform, new Vector2(.5f, 0), new Vector2(i == 0 ? -212 : 212, 92), new Vector2(430, 148), new Color(.05f, .06f, .10f, .62f)); q.r = q.bg.rectTransform; q.edge = q.bg.transform.GetChild(0).GetComponent<Image>(); q.pic = Img(q.bg.transform, "p", GunPic("rifle"), Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(128, 18), new Vector2(222, 88)); q.pic.preserveAspect = true;
                q.name = Label(q.bg.transform, "", 19, Color.white, new Vector2(0, 0), new Vector2(106, 21), new Vector2(178, 26), TextAnchor.MiddleLeft, true); q.ammo = Label(q.bg.transform, "", 54, Color.white, new Vector2(1, .5f), new Vector2(-140, 14), new Vector2(130, 64), TextAnchor.MiddleRight); q.hint = Label(q.bg.transform, "", 17, Dim, new Vector2(1, 0), new Vector2(-170, 22), new Vector2(190, 24), TextAnchor.MiddleRight, true); Tap(q.bg, () => TapGun(k), "none");
            }
            ammoText = slots[0].ammo; magText = slots[0].hint;
            // the magazine: a window with ten rounds in it. It really slides out and a full one slides in
            var win = new GameObject("window", typeof(RectTransform)).GetComponent<RectTransform>(); win.SetParent(slots[0].bg.transform, false); magWin = win; win.anchorMin = win.anchorMax = new Vector2(1, .5f); win.anchoredPosition = new Vector2(-32, 0); win.sizeDelta = new Vector2(56, 144); win.gameObject.AddComponent<RectMask2D>();
            magBox = new GameObject("mag", typeof(RectTransform)).GetComponent<RectTransform>(); magBox.SetParent(win, false); magBox.sizeDelta = new Vector2(44, 116); magFade = magBox.gameObject.AddComponent<CanvasGroup>();
            var shell = Img(magBox, "body", SPanel, new Color(.10f, .115f, .15f, .96f), c, c, Vector2.zero, new Vector2(44, 116)); shell.type = Image.Type.Sliced; shell.pixelsPerUnitMultiplier = 3.4f; var ed = Img(magBox, "edge", SEdge, new Color(1, 1, 1, .55f), c, c, Vector2.zero, new Vector2(44, 116)); ed.type = Image.Type.Sliced; ed.pixelsPerUnitMultiplier = 3.4f;
            for (int i = 0; i < round.Length; i++) { round[i] = Img(magBox, "r", TT.SGlassFill, Sun, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 13 + i * 9.9f), new Vector2(29, 6.6f)); round[i].type = Image.Type.Simple; Fade(round[i], new Color(1f, .62f, .25f), new Color(1f, .88f, .5f)); }
            magGlow = Img(win, "snap", TT.SGlow, Color.clear, c, c, Vector2.zero, new Vector2(130, 190));
            gunPop = Label(play.transform, "", 40, Color.white, new Vector2(.5f, 0), new Vector2(0, 246), new Vector2(900, 110)); gunPop.supportRichText = true;
            boostText = Label(play.transform, "", 28, new Color(.55f, 1f, .3f), new Vector2(.5f, 0), new Vector2(0, 168), new Vector2(700, 44), TextAnchor.MiddleCenter, true);

            /* objective and score, top */
            var tp = Glass(play.transform, tc, new Vector2(0, -62), new Vector2(640, 84)); topPlate = tp.gameObject; waveText = Label(tp.transform, "", 28, Color.white, c, new Vector2(0, 10), new Vector2(610, 40)); Img(tp.transform, "gb", TT.SWhite, new Color(1, 1, 1, .14f), c, c, new Vector2(0, -24), new Vector2(540, 7));
            goalFill = Img(tp.transform, "gf", TT.SWhite, Color.white, c, c, new Vector2(0, -24), new Vector2(540, 7)); goalFill.type = Image.Type.Filled; goalFill.fillMethod = Image.FillMethod.Horizontal; Fade(goalFill, Sun, Rose);
            scoreText = Label(play.transform, "0", 46, Color.white, tc, new Vector2(462, -62), new Vector2(230, 60), TextAnchor.MiddleLeft); comboBg = Glass(play.transform, tc, new Vector2(650, -62), new Vector2(120, 64), Rose, new Color(1, 1, 1, .5f)); comboText = Label(comboBg.transform, "", 38, Color.white, c, Vector2.zero, new Vector2(120, 60));
            bannerText = Label(play.transform, "", 100, Color.white, c, new Vector2(0, 205), new Vector2(1700, 130)); bannerSub = Label(play.transform, "", 34, Sun, c, new Vector2(0, 128), new Vector2(1200, 50), TextAnchor.MiddleCenter, true); bannerText.gameObject.AddComponent<Outline>().effectColor = new Color(1f, .45f, .3f, .35f);

            /* the phone has lost the room: what helps */
            var lp = Glass(play.transform, tc, new Vector2(0, -176), new Vector2(820, 66), new Color(.05f, .03f, .08f, .86f)); lp.raycastTarget = false; lostBox = lp.gameObject.AddComponent<CanvasGroup>(); lostText = Label(lp.transform, "", 26, Sun, c, Vector2.zero, new Vector2(800, 60), TextAnchor.MiddleCenter, true); lp.gameObject.SetActive(false);

            /* radio, top left */
            var rd = Glass(play.transform, new Vector2(0, 1), new Vector2(390, -100), new Vector2(720, 152), new Color(.012f, .016f, .04f, .90f)); radioBox = rd.rectTransform; Fade(rd, Color.white, new Color(1, 1, 1, .74f)); radioFace = Img(rd.transform, "face", TT.SGlow, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(76, 0), new Vector2(124, 124)); radioLive = Raw(rd.transform, null, new Vector2(0, .5f), new Vector2(76, 0), new Vector2(128, 128)); radioLive.enabled = false; radioBar = Img(rd.transform, "bar", TT.SWhite, Sun, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(141, 0), new Vector2(5, 124));
            radioName = Label(rd.transform, "", 24, Sun, new Vector2(0, 1), new Vector2(430, -30), new Vector2(550, 32), TextAnchor.MiddleLeft); radioName.supportRichText = true; radioText = Label(rd.transform, "", 28, Color.white, new Vector2(0, 1), new Vector2(430, -92), new Vector2(550, 88), TextAnchor.UpperLeft, true); radioText.lineSpacing = .92f; rd.gameObject.SetActive(false);

            /* buttons */
            IconBtn(play.transform, Ico.Pause, new Vector2(1, 1), new Vector2(-76, -72), 96, () => g.Pause(true));
            BuildWorld(); BuildControls(play.transform);
            for (int i = 0; i < 8; i++) { var a = Pic(play.transform, Icon(Ico.Back), Red, c, Vector2.zero, 62); a.gameObject.SetActive(false); arrows.Add(a.rectTransform); }
        }
        void TapGun(int k)
        {
            var w = g.Weapon; if (w.Slot != k) { w.Take(k); TT.Vibrate(16); slots[k].pop = 1; return; } if (w.Reloading) return; if (w.Ammo >= w.Stats.mag) { if (Sfx.I) Sfx.I.Play("mag_slap", .5f); slots[k].pop = .5f; return; } w.Reload(); TT.Vibrate(16); slots[k].pop = 1;
        }

        /* ---------- what the game tells the screen ---------- */
        public void Banner(string t, string sub, float len = 2.2f) { bannerText.text = t; bannerSub.text = sub; bannerT = 0; bannerLen = len; }
        public void HitMarker(int kind) { if (hitT > .8f && kind < hitKind && kind != 3) return; hitT = 1; hitKind = kind; hitX.enabled = true; }
        public void Hurt(Vector3? from = null) { dmgT = 1; if (from.HasValue) { hurtN = (hurtN + 1) % 4; hurtFrom[hurtN] = from.Value; hurtT[hurtN] = 1; } }
        public void SetScore(int s, int combo) { scoreText.text = TT.Commas(s); if (combo > 1) { comboText.text = "x" + combo; comboT = 1; } }
        public void SetWave(int w, bool training) { waveText.text = training ? "TRAINING" : w > 0 ? "WAVE " + w : ""; goalFill.fillAmount = 0; }
        public void Kill(bool weak) { killT = 1; killIco.sprite = DoorsOn ? SdIcon(17) : Icon(weak ? Ico.Boss : Ico.Bot); }
        public void Popup(string n, string what) { var p = pops[popN = (popN + 1) % pops.Length]; p.a.text = n; p.b.text = what; p.t = .001f; p.r.gameObject.SetActive(true); }
        public void PersonHit(string t, Zone z, bool soft) { personText.text = t; personSub.text = soft ? "" : "REAL PERSON"; personCol = soft ? new Color(.4f, .8f, 1f) : z == Zone.Weak ? Sun : Red; personT = 1; }
        // somebody talks to you: the voice, the words and their live face. Returns how long it takes
        public float Speak(Line l) { float v = Voice.I ? Voice.I.Say(l.who, l.text) : 0, len = v > 0 ? v + .35f : 1.5f + l.text.Length * .047f; Radio(l, len); return len; }
        public void Call(string kind, float gap = 12) { if (Story.Talking || Story.Scene || !Voice.I || Story.Hush(kind)) return; var l = Voice.I.Call(kind, gap); if (l != null) Radio(l, Voice.I.Source.clip.length + .3f); }
        // everyone who may speak in this fight, made ready one by one while the floor is scanned
        readonly Queue<int> warm = new Queue<int>(); public void Warm(IEnumerable<int> who) { warm.Clear(); foreach (int w in who) if (w >= 0 && CastOf[w] != null && !warm.Contains(w)) warm.Enqueue(w); if (!head && Application.isPlaying) head = new GameObject("radioHead").AddComponent<RadioHead>(); }
        // every letter a fight can show is painted before it starts. Letters live in one picture; when it is full in the middle of a
        // fight, all of them are painted anew and the game stands still for a moment
        readonly TextGenerator letters = new TextGenerator(); const string Every = "0123456789 ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,:;!?'-+/%()&\u00b7\u00d7", Loud = "0123456789 ABCDEFGHIJKLMNOPQRSTUVWXYZ.,:!?'-+/%\u00b7", Count = "0123456789-!";
        public void WarmText()
        {
            var sheet = canvas.GetComponentInParent<Canvas>(); if (!sheet) return; var seen = new HashSet<string>(); void Paint(Text t, int size, string what) { if (!t || !t.font || !seen.Add(t.font.name + size + t.fontStyle + what.Length)) return; var s = t.GetGenerationSettings(new Vector2(20000, 2000)); s.fontSize = size; s.scaleFactor = sheet.scaleFactor; s.horizontalOverflow = HorizontalWrapMode.Overflow; s.verticalOverflow = VerticalWrapMode.Overflow; s.generateOutOfBounds = true; s.resizeTextForBestFit = false; s.richText = false; letters.Populate(what, s); letters.Invalidate(); }
            foreach (var t in play.GetComponentsInChildren<Text>(true)) Paint(t, t.fontSize, t.fontSize > 44 ? Loud : Every);
            foreach (int k in new[] { 62, 38, 46 }) Paint(hpText, k, Count); Paint(radioName, 17, Loud); Paint(fmText, fmText.fontSize, Every); Paint(fmName, fmName.fontSize, Loud);
        }
        void TickWarm() { if (warm.Count > 0 && head && Time.frameCount % 4 == 0) head.Ready(warm.Dequeue()); }
        RawImage radioLive; RadioHead head;
        public void Radio(Line l, float len)
        {
            Report.Note("speaker");
            var col = ColorOf(l.who); radioBar.color = col; radioName.color = col; radioName.text = Story.Names[l.who] + "  <size=17><color=#ffffff88>" + Story.Role(l.who) + "</color></size>"; radioLine = l.text; radioText.text = ""; radioShown = 0; radioT = 0; radioLen = len;
            radioBox.gameObject.SetActive(true); if (!head && Application.isPlaying) head = new GameObject("radioHead").AddComponent<RadioHead>(); var tx = head ? head.Show(l.who) : null; radioLive.enabled = tx != null; radioLive.texture = tx; radioFace.enabled = false; if (tx == null) { radioLive.enabled = true; radioLive.texture = l.who == 4 || !Application.isPlaying ? FaceTex(l.who) : FaceTex(4); } if (Sfx.I) Sfx.I.Play("radio_on", .5f); if (Sfx.I && (!Voice.I || !Voice.I.Speaking)) Sfx.I.Play("radio" + Random.Range(1, 5), l.who == 4 ? .35f : .3f, l.who == 1 ? 1.32f : l.who == 4 ? .62f : l.who == 0 ? .88f : 1.04f);
        }

        CanvasGroup lostBox; Text lostText; string lostWas; float lostK;
        void TickLost(float dt) { string h = RoomKeep.Hint ?? (g.Mp && g.Mp.Active && g.Mp.Dark ? "TOO DARK TO SEE THE OTHERS  \u00b7  TURN ON A LIGHT" : null); if (h != null && h != lostWas) lostText.text = lostWas = h; lostK = Mathf.MoveTowards(lostK, h != null ? 1 : 0, dt * 4); bool on = lostK > .01f; if (lostBox.gameObject.activeSelf != on) lostBox.gameObject.SetActive(on); if (on) lostBox.alpha = lostK; }

        /* ---------- per frame ---------- */
        public void Tick(float dt, Game game)
        {
            TickLost(dt); var w = game.Weapon; TickControls(dt, w); TickDamage(dt, game.Cam); TickRadio(dt); TickPeople(dt, game); TickWorld(dt, game);
            // crosshair opens with spread, hides while aiming (sniper shows the scope)
            float gap = 13 + w.Spread * 1400; bool scoped = w.Stats != null && w.Stats.scope && w.Aim > .8f && !w.Reloading; scope.SetActive(scoped); float ca = crossK * (1 - w.Aim * .85f) * (scoped ? 0 : w.Reloading ? .35f : 1);
            cross[0].anchoredPosition = new Vector2(0, gap); cross[1].anchoredPosition = new Vector2(0, -gap); cross[2].anchoredPosition = new Vector2(-gap, 0); cross[3].anchoredPosition = new Vector2(gap, 0);
            bool onMan = (game.Mp && game.Mp.OnTarget) || (game.People && game.People.Aimed != null) || w.AimRobot != null || DoorsOn && game.Doors && game.Doors.OnEnemy; var xc = onMan ? new Color(1f, .22f, .2f) : Settings.CrossColor; foreach (var r in cross) r.GetComponent<Image>().color = new Color(xc.r, xc.g, xc.b, .9f * ca); crossDot.color = new Color(xc.r, xc.g, xc.b, scoped ? 0 : ca);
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
            dmgT = Mathf.Max(0, dmgT - dt * 1.6f); vignette.color = new Color(1, .06f, .1f, Mathf.Max(dmgT * .75f, k < .3f ? (.34f + .16f * Mathf.Sin(lowPulse)) : 0));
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
            var s = w.Stats; float r = w.ReloadPhase; bool re = r >= 0; int at = Mathf.Clamp(w.Slot, 0, 1); var me = slots[at];
            if (s.name != shownGun)
            {
                bool first = shownGun == null; shownGun = s.name; gunPop.text = "<b>" + s.name + "</b>\n<size=26><color=#ffb033>" + s.type + "</color></size>"; gunPopT = first ? 1.6f : 1.2f; lastAmmo = -1; ammoText = me.ammo; magText = me.hint; magWin.SetParent(me.bg.transform, false); magWin.anchoredPosition = new Vector2(-32, 0);
            }
            bool low = w.Ammo <= Mathf.Max(1, s.mag / 5);
            for (int i = 0; i < 2; i++)
            {
                var q = slots[i]; var st = w.StatsIn(i, out int am, out string id); if (st == null) { if (q.bg.gameObject.activeSelf) q.bg.gameObject.SetActive(false); continue; } if (!q.bg.gameObject.activeSelf) q.bg.gameObject.SetActive(true); if (q.id != id) { q.id = id; q.pic.sprite = GunPic(st.Base); q.name.text = st.name; }
                bool on = i == at; q.on = Mathf.MoveTowards(q.on, on ? 1 : 0, dt * 6); q.pop = Mathf.Max(0, q.pop - dt * 5); float e = q.on * q.on * (3 - 2 * q.on); q.r.localScale = Vector3.one * (Mathf.Lerp(.80f, 1, e) + q.pop * .06f); q.r.anchoredPosition = new Vector2((i == 0 ? -1 : 1) * Mathf.Lerp(236, 206, e), Mathf.Lerp(74, 94, e)); q.pic.color = new Color(1, 1, 1, Mathf.Lerp(.82f, .98f, e)); q.name.color = new Color(1, 1, 1, Mathf.Lerp(.75f, .95f, e)); q.ammo.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-90, -140, e), 14); q.hint.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-120, -170, e), 22);
                float blink = on && low && !re ? .5f + .5f * Mathf.Sin(Time.time * 9) : 0; q.bg.color = Color.Lerp(Color.Lerp(new Color(.05f, .06f, .10f, .68f), new Color(.07f, .08f, .13f, .8f), e), new Color(.9f, .2f, .2f, .75f), blink); q.edge.color = Color.Lerp(new Color(1, 1, 1, .34f), new Color(1f, .74f, .32f, .95f), e); if (!on) { q.ammo.text = am.ToString(); q.ammo.fontSize = 46; q.ammo.color = new Color(1, 1, 1, .85f); q.ammo.rectTransform.localScale = Vector3.one; q.hint.text = "TAP TO TAKE"; q.hint.color = new Color(1, 1, 1, .72f); } else q.ammo.fontSize = 56;
            }
            gunPopT = crossK <= 0 ? 0 : Mathf.Max(0, gunPopT - dt); gunPop.canvasRenderer.SetAlpha(Mathf.Clamp01(gunPopT * 2.5f)); boostText.text = w.BoostLeft > 0 ? "FAST RELOAD  " + Mathf.CeilToInt(w.BoostLeft) + "s" : "";
            // the magazine: slides out with what was left, comes back full, snaps in with a flash, and the count runs up
            float y = 0, tilt = 0, a = 1; int shown = w.Ammo; bool full = false;
            if (re)
            {
                if (r < .1f) y = 0; else if (r < .32f) { float q = (r - .1f) / .22f; y = -170 * q * q; tilt = -16 * q; a = 1 - q * .4f; }
                else if (r < .4f) { y = -170; a = 0; } else if (r < .6f) { float q = (r - .4f) / .2f; q = 1 - (1 - q) * (1 - q); y = -150 * (1 - q) - 14; full = true; } else { float q = Mathf.Clamp01((r - .6f) / .03f); y = -14 * (1 - q); full = true; }
                shown = r < .32f ? w.Ammo : r < .62f ? 0 : Mathf.RoundToInt(s.mag * Mathf.Clamp01((r - .62f) / .16f));
            }
            magBox.anchoredPosition = new Vector2(0, y); magBox.localRotation = Quaternion.Euler(0, 0, tilt); magFade.alpha = a; float fill = full ? 1 : w.Ammo / (float)Mathf.Max(1, s.mag); for (int i = 0; i < round.Length; i++) round[i].enabled = i < Mathf.CeilToInt(fill * round.Length - .001f);
            float snap = re && r > .6f ? Mathf.Clamp01(1 - (r - .6f) / .1f) : 0; magGlow.color = new Color(1, .75f, .35f, snap * .8f);
            if (shown != lastAmmo) { ammoText.text = shown.ToString(); if (lastAmmo >= 0 && shown < lastAmmo) ammoPop = 1; lastAmmo = shown; } ammoPop = Mathf.Max(0, ammoPop - dt * 9); ammoText.rectTransform.localScale = Vector3.one * (1 + ammoPop * .09f);
            ammoText.color = re ? new Color(1, 1, 1, r < .62f ? .35f : 1) : low ? new Color(1, .75f, .7f) : Color.white; magText.text = re && r < .62f ? "LOADING" : low ? "TAP TO RELOAD" : "/ " + s.mag; magText.color = low && !re ? Color.white : Dim;
        }

        // the radio without a person: taps, noise; and the moment it goes dead
        public void RadioNoise(float len) { radioBar.color = Dim; radioName.color = Dim; radioName.text = "RADIO"; radioLine = "\u00b7   \u00b7   \u00b7"; radioText.text = ""; radioShown = 0; radioT = 0; radioLen = len; if (head) head.Hide(); radioLive.enabled = false; radioFace.enabled = false; radioBox.gameObject.SetActive(true); } public void RadioOff() { radioLen = Mathf.Min(radioLen, radioT + .25f); }
        // every light of the display turns red for some seconds (0: back to normal)
        float redT; public void AllRed(float s) { bool was = redT > 0; redT = s; if (!was && s <= 0) return; var c = s > 0 ? new Color(1f, .13f, .09f) : Color.white; foreach (var q in play.GetComponentsInChildren<Graphic>(true)) if (q.canvasRenderer != null) q.CrossFadeColor(c, s > 0 ? .10f : 1.4f, true, false); }
        void TickRadio(float dt)
        {
            if (redT > 0) { redT -= dt; if (redT <= 0) { redT = .001f; AllRed(0); } }
            bool on = radioLine != null && radioT < radioLen; radioK = Mathf.MoveTowards(radioK, on ? 1 : 0, dt * 4.5f); if (radioK <= 0) { if (radioBox.gameObject.activeSelf) { radioBox.gameObject.SetActive(false); if (head) head.Hide(); } radioLine = null; return; } if (head) head.Tick(dt);
            float e = 1 - Mathf.Pow(1 - radioK, 3); radioBox.anchoredPosition = new Vector2(Mathf.Lerp(-420, 390, e), -100); if (!on) return; if (radioT + dt >= radioLen && Sfx.I) Sfx.I.Play("radio_off", .5f);
            radioT += dt; int n = Mathf.Min(radioLine.Length, (int)(radioT * Mathf.Max(20, radioLine.Length / Mathf.Max(.5f, radioLen - .6f)))); if (n != radioShown) { radioShown = n; radioText.text = radioLine.Substring(0, n) + "<color=#00000000>" + radioLine.Substring(n) + "</color>"; }
        }

        // corner frames around real people, so you can see what the phone sees
        void TickPeople(float dt, Game game)
        {
            int n = 0; var P = game.People; var size = canvas.rect.size; float sx = size.x / Mathf.Max(1, Screen.width), sy = size.y / Mathf.Max(1, Screen.height);
            if (P && P.Working && P.Playing) foreach (var t in P.All)
            {
                if (n >= frames.Length || !t.Person || t.seen < 3 || !t.Known) continue; var cam = game.Cam; var at = t.At(P.Clock.T); var a = cam.WorldToScreenPoint(at + cam.transform.right * t.half + cam.transform.up * t.tall * .5f); var b = cam.WorldToScreenPoint(at - cam.transform.right * t.half - cam.transform.up * t.tall * .5f); if (a.z < .2f || b.z < .2f) continue;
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
            arrowN = 0; var cam = game.Cam; if (Story.LookAt is Vector3 look) Arrow(cam, look, Sun, 1.5f); foreach (var p in Story.Marks()) Arrow(cam, p, new Color(.35f, .85f, 1f, .95f), 1.25f);
            foreach (var e in game.Enemies) if (e.alive && !e.InWarp) Arrow(cam, e.Pos + Vector3.up * e.Top * .5f, e.T.boss ? Sun : e.T.kamikaze ? new Color(1, .55f, .1f, .95f) : new Color(1, .25f, .3f, .85f), e.T.boss ? 1.4f : 1);
            for (int i = arrowN; i < arrows.Count; i++) if (arrows[i].gameObject.activeSelf) arrows[i].gameObject.SetActive(false);
        }
    }
}
