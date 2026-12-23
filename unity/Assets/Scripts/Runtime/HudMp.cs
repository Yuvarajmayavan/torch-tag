// Multiplayer screens: find or host a game, the lobby (host shows the line-up marker, friends scan it),
// the in-fight overlay (score, kill feed, name tags with health over other players, death screen) and the results.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject mpBrowse, mpLobby, mpOver, mpFight, mpDeath, codeGo, squareGo, alignBox, lobbyDark; readonly RectTransform[] lobTag = new RectTransform[8]; readonly Text[] lobName = new Text[8], lobState = new Text[8]; readonly Image[] lobEdge = new Image[8], lobMode = new Image[3]; Text squareTxt; bool squareOn; int peopleWas;
        Text hostHint, noRooms;
        Text mpStatus, nameBtn, lobbyTitle, lobbyList, lobbyCode, alignText, startBtn, realignBtn, overMpTitle, overMpList, overMpWait;
        Text mpTop, mpTime, mpFeed, deathText;
        GameObject startGo, modeGo, realignGo, againGo, lobbyGo, markerGo, alignGo;
        Image markerImg;
        readonly List<Text> roomBtns = new List<Text>();
        readonly List<Net.Discovery.Room> shownRooms = new List<Net.Discovery.Room>();
        readonly List<RectTransform> tags = new List<RectTransform>(); readonly List<Text> tagName = new List<Text>(); readonly List<Image> tagHp = new List<Image>();
        TouchScreenKeyboard kb; string kbFor = "";
        bool mpMode; float brightBefore = -1;

        void BuildMp()
        {
            var c = new Vector2(.5f, .5f);
            /* browse */
            mpBrowse = Panel("mpbrowse", new Color(.025f, .015f, .05f, .84f)); var bt = mpBrowse.transform;
            Btn(bt, "BACK", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => g.ToMenu()).fontSize = 28;
            Label(bt, "MULTIPLAYER", 58, Color.white, new Vector2(0, 1), new Vector2(700, -62), new Vector2(800, 72), TextAnchor.MiddleLeft);
            Label(bt, "EVERYONE ON THE SAME WI-FI, OR ON ONE PHONE'S HOTSPOT", 22, Sun, new Vector2(0, 1), new Vector2(750, -108), new Vector2(900, 32), TextAnchor.MiddleLeft, true);
            var hc = Glass(bt, c, new Vector2(-690, 80), new Vector2(640, 520)); Slide(hc, new Vector2(-120, 0), .04f);
            Btn(hc.transform, "HOST GAME", new Vector2(.5f, 1), new Vector2(0, -108), new Vector2(560, 144), () => g.Mp.Host(), true).fontSize = 54;
            nameBtn = Btn(hc.transform, "", new Vector2(.5f, 1), new Vector2(0, -270), new Vector2(560, 104), () => OpenKb("name", Mp.MyName));
            nameBtn.fontSize = 30;
            Btn(hc.transform, "JOIN BY CODE", new Vector2(.5f, 1), new Vector2(0, -400), new Vector2(560, 104), () => OpenKb("code", "")).fontSize = 30;
            var nc = Glass(bt, c, new Vector2(350, 80), new Vector2(1380, 520)); Slide(nc, new Vector2(120, 0), .08f);
            Pic(nc.transform, Icon(Ico.Duo), Sun, new Vector2(0, 1), new Vector2(62, -50), 46); Label(nc.transform, "GAMES NEARBY", 30, Color.white, new Vector2(0, 1), new Vector2(400, -50), new Vector2(600, 44), TextAnchor.MiddleLeft);
            noRooms = Label(nc.transform, "NO GAME FOUND YET\n<size=24><color=#ffffff99>Tap HOST GAME, or ask a friend to host one.</color></size>", 36, new Color(1, 1, 1, .8f), c, new Vector2(0, -20), new Vector2(1200, 130)); noRooms.supportRichText = true;
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var t = Btn(nc.transform, "", new Vector2(.5f, 1), new Vector2(0, -140 - i * 104), new Vector2(1300, 92), () => { if (k < shownRooms.Count) g.Mp.Join(shownRooms[k].ip, shownRooms[k].port); });
                t.fontSize = 30; t.transform.parent.gameObject.SetActive(false); roomBtns.Add(t);
            }
            // how to play, in 4 short steps along the bottom
            string[] steps = {
                "All phones on the same Wi-Fi, or on one phone's hotspot",
                "One player taps\nHOST GAME",
                "The others tap the game above, or JOIN BY CODE and type its number",
                "Scan the square on the host's phone. Then the host taps START" };
            for (int i = 0; i < 4; i++)
            {
                var sc = Glass(bt, new Vector2(.5f, 0), new Vector2(-765 + i * 510, 214), new Vector2(490, 138), new Color(1, 1, 1, .07f)); Slide(sc, new Vector2(0, -60), .1f + i * .04f);
                Label(sc.transform, (i + 1).ToString(), 64, Sun, new Vector2(0, .5f), new Vector2(48, 0), new Vector2(70, 90)); Label(sc.transform, steps[i], 24, Color.white, new Vector2(0, .5f), new Vector2(i == 3 ? 236 : 284, 0), new Vector2(i == 3 ? 288 : 384, 116), TextAnchor.MiddleLeft, true); if (i == 3) Img(sc.transform, "square", Crest, Color.white, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-64, 0), Vector2.one * 106);
            }
            mpStatus = Label(bt, "", 28, Sun, new Vector2(.5f, 0), new Vector2(0, 92), new Vector2(1900, 60), TextAnchor.MiddleCenter, true);

            /* lobby */
            /* lobby: everybody stands on the stage; the square is there while somebody still has to line up */
            mpLobby = Panel("mplobby", new Color(0, 0, 0, 0)); var lt = mpLobby.transform; lobbyDark = new GameObject("dark", typeof(RectTransform)); lobbyDark.transform.SetParent(lt, false); Stretch(lobbyDark.GetComponent<RectTransform>()); Side(lobbyDark.transform, true, 760, .6f); Side(lobbyDark.transform, false, 760, .5f); Band(lt, true, 210, .7f); Band(lt, false, 280, .7f);
            for (int i = 0; i < 8; i++) { var tg = new GameObject("tag", typeof(RectTransform)).GetComponent<RectTransform>(); tg.SetParent(lt, false); tg.anchorMin = tg.anchorMax = c; tg.sizeDelta = new Vector2(300, 80); lobTag[i] = tg; var pl = Glass(tg, c, Vector2.zero, new Vector2(270, 78), new Color(.03f, .025f, .06f, .78f)); lobEdge[i] = Img(pl.transform, "b", TT.SWhite, Sun, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero); lobEdge[i].rectTransform.sizeDelta = new Vector2(-30, 4); lobName[i] = Label(pl.transform, "", 28, Color.white, c, new Vector2(0, 12), new Vector2(256, 36)); lobName[i].resizeTextForBestFit = true; lobName[i].resizeTextMaxSize = 28; lobName[i].resizeTextMinSize = 16; lobState[i] = Label(pl.transform, "", 17, Dim, c, new Vector2(0, -19), new Vector2(256, 24), TextAnchor.MiddleCenter, true); tg.gameObject.SetActive(false); }
            Btn(lt, "LEAVE", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => g.ToMenu()).fontSize = 28; lobbyTitle = Label(lt, "", 52, Color.white, new Vector2(0, 1), new Vector2(720, -66), new Vector2(860, 72), TextAnchor.MiddleLeft); lobbyList = Label(lt, "", 22, Sun, new Vector2(0, 1), new Vector2(720, -110), new Vector2(860, 32), TextAnchor.MiddleLeft, true); lobbyList.supportRichText = true;
            // the number friends type if the game doesn't show up in their list
            var cp = Glass(lt, new Vector2(1, 1), new Vector2(-250, -84), new Vector2(420, 116), new Color(.03f, .025f, .06f, .8f)); codeGo = cp.gameObject; lobbyCode = Label(cp.transform, "", 21, Dim, c, Vector2.zero, new Vector2(400, 110), TextAnchor.MiddleCenter, true); lobbyCode.supportRichText = true;
            string[] mn = { "FREE FOR ALL", "TWO TEAMS", "VS ROBOTS" }; modeGo = new GameObject("mode", typeof(RectTransform)); modeGo.transform.SetParent(lt, false); { var r = modeGo.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = Vector2.zero; r.anchoredPosition = Vector2.zero; } for (int i = 0; i < 3; i++) { int k = i; var b = Glass(modeGo.transform, c, new Vector2(196 + i * 300, 96), new Vector2(286, 104), new Color(.05f, .04f, .09f, .84f)); lobMode[i] = b; Pic(b.transform, Icon(i == 0 ? Ico.Target : i == 1 ? Ico.Duo : Ico.Bot), Color.white, new Vector2(0, .5f), new Vector2(46, 0), 44); Label(b.transform, mn[i], 24, Color.white, new Vector2(0, .5f), new Vector2(178, 0), new Vector2(200, 60), TextAnchor.MiddleLeft, true); Tap(b, () => g.Mp.SetMode((byte)k)); }
            startBtn = Btn(lt, "START", new Vector2(1, 0), new Vector2(-330, 116), new Vector2(560, 156), () => g.Mp.StartMatch(), true); startBtn.fontSize = 62; startGo = startBtn.transform.parent.gameObject;
            hostHint = Label(lt, "", 24, Dim, new Vector2(1, 0), new Vector2(-330, 216), new Vector2(700, 40), TextAnchor.MiddleCenter, true); hostHint.supportRichText = true;
            var sq = Btn(lt, "SHOW THE SQUARE", new Vector2(1, 0), new Vector2(-330, 270), new Vector2(380, 70), () => { squareOn = !squareOn; }); sq.fontSize = 23; squareTxt = sq; squareGo = sq.transform.parent.gameObject;
            // host: the crest friends scan to line up (shown at a real size of 6 cm). Friends: the finder over the camera picture
            BuildCrest(lt); BuildFinder(lt);
            var ab = Glass(lt, new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(1240, 150), new Color(.03f, .025f, .06f, .86f)); alignBox = ab.gameObject; alignText = Label(ab.transform, "", 34, Color.white, c, Vector2.zero, new Vector2(1200, 140)); alignText.supportRichText = true; findPic = Img(ab.transform, "crest", Crest, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(86, 0), Vector2.one * 122);
            realignBtn = Btn(lt, "SCAN AGAIN", new Vector2(0, 0), new Vector2(230, 80), new Vector2(360, 84), () => g.Mp.Realign()); realignBtn.fontSize = 25; realignGo = realignBtn.transform.parent.gameObject;

            /* fight overlay */
            mpFight = Panel("mpfight", new Color(0, 0, 0, 0));
            { var tpl = Glass(mpFight.transform, new Vector2(.5f, 1), new Vector2(0, -76), new Vector2(880, 116)); tpl.raycastTarget = false; }
            mpTop = Label(mpFight.transform, "", 40, Color.white, new Vector2(.5f, 1), new Vector2(0, -58), new Vector2(1200, 64));
            mpTop.supportRichText = true;
            mpTime = Label(mpFight.transform, "", 26, Dim, new Vector2(.5f, 1), new Vector2(0, -108), new Vector2(760, 36), TextAnchor.MiddleCenter, true);
            mpFeed = Label(mpFight.transform, "", 26, Color.white, new Vector2(1, 1), new Vector2(-360, -230), new Vector2(620, 200), TextAnchor.UpperRight, true);
            for (int i = 0; i < 7; i++)
            {
                var tg = new GameObject("tag", typeof(RectTransform)); tg.transform.SetParent(mpFight.transform, false);
                var rt = tg.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = c; rt.sizeDelta = new Vector2(240, 60);
                var nm = Label(tg.transform, "", 26, Color.white, c, new Vector2(0, 14), new Vector2(300, 34), TextAnchor.MiddleCenter, true);
                Img(tg.transform, "hpb", TT.SWhite, new Color(0, 0, 0, .5f), c, c, new Vector2(0, -12), new Vector2(120, 9));
                var hp = Img(tg.transform, "hp", TT.SWhite, Color.white, c, c, new Vector2(0, -12), new Vector2(120, 9));
                hp.type = Image.Type.Filled; hp.fillMethod = Image.FillMethod.Horizontal;
                tg.SetActive(false); tags.Add(rt); tagName.Add(nm); tagHp.Add(hp);
            }
            mpDeath = Panel("mpdeath", new Color(.25f, 0, 0, .55f));
            deathText = Label(mpDeath.transform, "", 64, Color.white, c, new Vector2(0, 40), new Vector2(1500, 260));
            mpDeath.SetActive(false);
            mpFight.SetActive(false);

            /* results: the list on the left, everyone on the stage on the right (winners dance) */
            mpOver = Panel("mpover", new Color(0, 0, 0, 0)); var ot = mpOver.transform; Side(ot, true, 1500, .88f); Band(ot, true, 200, .6f); Band(ot, false, 240, .7f); var mid = new Vector2(0, .5f);
            overMpTitle = Label(ot, "", 84, Color.white, new Vector2(0, 1), new Vector2(620, -190), new Vector2(1000, 110), TextAnchor.MiddleLeft); overMpList = Label(ot, "", 28, Sun, new Vector2(0, 1), new Vector2(620, -266), new Vector2(1000, 44), TextAnchor.MiddleLeft, true); overMpList.supportRichText = true;
            for (int i = 0; i < 8; i++)
            {
                var row = Glass(ot, mid, new Vector2(580, 160 - i * 74), new Vector2(920, 68), new Color(.04f, .03f, .07f, .78f)); Slide(row, new Vector2(-90, 0), .1f + i * .05f); overRow[i] = row; overBar[i] = Img(row.transform, "b", TT.SWhite, Sun, new Vector2(0, 0), new Vector2(0, 1), new Vector2(3, 0), new Vector2(6, 0));
                overPos[i] = Label(row.transform, "", 34, Color.white, mid, new Vector2(48, 0), new Vector2(60, 60)); overFace[i] = Raw(row.transform, null, mid, new Vector2(118, 0), new Vector2(60, 60)); overName[i] = Label(row.transform, "", 30, Color.white, mid, new Vector2(350, 0), new Vector2(380, 56), TextAnchor.MiddleLeft, true);
                overKills[i] = Label(row.transform, "", 34, Color.white, new Vector2(1, .5f), new Vector2(-280, 0), new Vector2(200, 56), TextAnchor.MiddleRight); overKills[i].supportRichText = true; overDeaths[i] = Label(row.transform, "", 24, Dim, new Vector2(1, .5f), new Vector2(-110, 0), new Vector2(190, 56), TextAnchor.MiddleRight, true); overDeaths[i].supportRichText = true;
            }
            var ag = Btn(ot, "PLAY AGAIN", new Vector2(1, 0), new Vector2(-330, 116), new Vector2(520, 140), () => g.Mp.StartMatch(), true); ag.fontSize = 52; againGo = ag.transform.parent.gameObject;
            var lg = Btn(ot, "LOBBY", new Vector2(1, 0), new Vector2(-760, 104), new Vector2(300, 116), () => g.Mp.BackToLobby()); lobbyGo = lg.transform.parent.gameObject;
            overMpWait = Label(ot, "WAITING FOR THE HOST", 30, Dim, new Vector2(1, 0), new Vector2(-420, 116), new Vector2(760, 50), TextAnchor.MiddleRight, true);
            Btn(ot, "LEAVE", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => g.ToMenu()).fontSize = 28;

            mpBrowse.SetActive(false); mpLobby.SetActive(false); mpOver.SetActive(false);
        }

        void ShowMp(string which)
        {
            FadeIn(mpBrowse, which == "mpbrowse"); FadeIn(mpLobby, which == "mplobby"); FadeIn(mpOver, which == "mpover");
            mpFight.SetActive(mpMode && (which == "play" || which == "pause"));
            if (which == "mplobby") { peopleWas = 0; squareOn = false; }
            // the host's screen is brightest while friends scan the marker
            bool bright = which == "mplobby" && g.Mp.role == Mp.Role.Host;
            if (bright && brightBefore < 0) { brightBefore = Screen.brightness; Screen.brightness = 1; }
            else if (!bright && brightBefore >= 0) { Screen.brightness = brightBefore; brightBefore = -1; }
        }

        public void SetMpMode(bool on)
        {
            mpMode = on;
            waveText.gameObject.SetActive(!on); scoreText.gameObject.SetActive(!on); comboText.gameObject.SetActive(!on);
            if (!on) { mpFight.SetActive(false); mpDeath.SetActive(false); }
        }

        // physical pixels per inch from Android's display metrics; Screen.dpi can be a rounded density bucket, which drew
        // the line-up square at the wrong size and put every other player in the wrong place
        static float realDpi = -1;
        static float RealDpi()
        {
            if (realDpi >= 0) return realDpi;
            realDpi = Screen.dpi > 50 ? Screen.dpi : 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var res = act.Call<AndroidJavaObject>("getResources"))
                using (var dm = res.Call<AndroidJavaObject>("getDisplayMetrics"))
                {
                    float x = dm.Get<float>("xdpi"), y = dm.Get<float>("ydpi");
                    if (x > 100 && y > 100 && Mathf.Abs(x - y) < x * .15f) realDpi = (x + y) * .5f;
                }
            }
            catch { }
#endif
            return realDpi;
        }
        void OpenKb(string what, string text)
        {
            kbFor = what;
            try { kb = TouchScreenKeyboard.Open(text, what == "code" ? TouchScreenKeyboardType.NumberPad : TouchScreenKeyboardType.Default, false, false, false, false, what == "code" ? "NUMBER ON THE HOST'S SCREEN" : "YOUR NAME"); }
            catch { kb = null; }
        }

        // every frame on the multiplayer menus
        public void TickMpMenu(Mp mp)
        {
            if (kb != null && kb.status != TouchScreenKeyboard.Status.Visible)
            {
                if (kb.status == TouchScreenKeyboard.Status.Done)
                {
                    if (kbFor == "name") Mp.MyName = kb.text;
                    else if (kbFor == "code") mp.Join(Net.Wire.IpFromCode(kb.text));
                }
                kb = null;
            }
            if (mpBrowse.activeSelf)
            {
                nameBtn.text = "NAME: " + Mp.MyName;
                shownRooms.Clear(); shownRooms.AddRange(mp.Rooms());
                noRooms.enabled = shownRooms.Count == 0;
                for (int i = 0; i < roomBtns.Count; i++)
                {
                    bool on = i < shownRooms.Count;
                    roomBtns[i].transform.parent.gameObject.SetActive(on);
                    if (on) { var r = shownRooms[i]; roomBtns[i].text = r.name + "  ·  " + r.players + (r.players == 1 ? " PLAYER" : " PLAYERS") + "  ·  " + (r.old ? "NEEDS THE SAME APP VERSION" : ModeName(r.mode)); }
                }
                { var myIp = Net.Wire.LocalIPv4();
                  mpStatus.text = !string.IsNullOrEmpty(mp.Status) ? mp.Status
                    : string.IsNullOrEmpty(myIp) ? "THIS PHONE IS NOT ON WI-FI. JOIN THE SAME WI-FI OR HOTSPOT AS YOUR FRIENDS."
                    : shownRooms.Count == 0 ? "LOOKING FOR GAMES...   <size=22>(this phone: " + myIp + ")</size>" : ""; mpStatus.supportRichText = true; }
            }
            if (mpLobby.activeSelf) TickLobby(mp);
            if (mpOver.activeSelf)
            {
                bool isHost = mp.role == Mp.Role.Host;
                againGo.SetActive(isHost); lobbyGo.SetActive(isHost); overMpWait.gameObject.SetActive(!isHost);
            }
        }

        void TickLobby(Mp mp)
        {
            bool isHost = mp.role == Mp.Role.Host, stage = isHost || mp.Settled; int n = mp.players.Count, waiting = 0; float scan = 0; string who = ""; foreach (var p in mp.players.Values) if (!p.aligned) { waiting++; if (p.scan > scan) { scan = p.scan; who = p.name; } } bool square = isHost && (waiting > 0 || squareOn);
            // the people on the stage follow the list of players
            int sum = mp.PeopleSum; if (stage && g.Stage && sum != peopleWas) { if (n > peopleN && peopleWas != 0 && Sfx.I) Sfx.I.Play("draw", .8f); peopleWas = sum; peopleN = n; g.Stage.People(mp.People()); } if (g.Stage) g.Stage.Look(square ? StageView.SquadLeft : StageView.Squad);
            lobbyDark.SetActive(stage); lobbyTitle.text = ModeName(mp.mode); lobbyList.text = n == 0 ? mp.Status : n == 1 ? "WAITING FOR FRIENDS ON THE SAME WI-FI" : n + " PLAYERS" + (waiting > 0 ? "  ·  " + waiting + (waiting == 1 ? " HAS TO SCAN" : " HAVE TO SCAN") : "  ·  EVERYONE IS READY");
            modeGo.SetActive(isHost && !square); for (int i = 0; i < 3; i++) lobMode[i].color = i == mp.mode ? new Color(.86f, .25f, .22f, .92f) : new Color(.05f, .04f, .09f, .84f);
            startGo.SetActive(isHost); startBtn.text = n < 2 ? "TEST ALONE" : waiting == 0 ? "START" : "START ANYWAY"; startBtn.fontSize = n < 2 || waiting > 0 ? 44 : 62; ((RectTransform)startGo.transform).anchorMin = ((RectTransform)startGo.transform).anchorMax = new Vector2(square ? 0 : 1, 0); ((RectTransform)startGo.transform).anchoredPosition = new Vector2(square ? 330 : -330, 116);
            codeGo.SetActive(isHost && !square && !string.IsNullOrEmpty(mp.Code)); if (isHost) lobbyCode.text = "JOIN NUMBER\n<size=54><color=#ffb033>" + mp.Code + "</color></size>"; squareGo.SetActive(isHost && !square || isHost && squareOn && waiting == 0); squareTxt.text = squareOn ? "HIDE THE SQUARE" : "SHOW THE SQUARE"; ((RectTransform)squareGo.transform).anchorMin = ((RectTransform)squareGo.transform).anchorMax = new Vector2(square ? 0 : 1, 0); ((RectTransform)squareGo.transform).anchoredPosition = new Vector2(square ? 330 : -330, 244); hostHint.gameObject.SetActive(!isHost && mp.Settled); hostHint.text = "WAITING FOR THE HOST TO START"; ((RectTransform)hostHint.transform).anchoredPosition = new Vector2(-330, 90);
            markerGo.SetActive(square); if (square)
            {
                // 6 cm on the real screen, the size the phones expect. The same number the canvas is scaled by, or the square would be the wrong real size
                float dpi = RealDpi(), px = dpi > 0 ? .06f / .0254f * dpi : Screen.height * .55f, units = px * CanvasK; markerImg.rectTransform.sizeDelta = Vector2.one * units; markerGo.GetComponent<RectTransform>().sizeDelta = Vector2.one * units * 1.03f; TickCrest(units * .5f, scan);
            }
            bool lining = !isHost && !mp.Settled; alignGo.SetActive(lining); alignBox.SetActive(lining || square); realignGo.SetActive(!isHost && mp.Settled); var br = (RectTransform)alignBox.transform; float freeW = canvas.rect.width * .75f - markerImg.rectTransform.sizeDelta.x * .56f - 640; bool beside = freeW > 590; br.anchorMin = br.anchorMax = new Vector2(square ? 0 : .5f, 0); br.anchoredPosition = !square ? new Vector2(0, 128) : beside ? new Vector2(640 + freeW * .5f, 120) : new Vector2(330, squareOn && waiting == 0 ? 400 : 312); br.sizeDelta = !square ? new Vector2(1120, 150) : new Vector2(beside ? Mathf.Min(freeW - 20, 760) : 580, 176); bool show = lining && !mp.Aligned && !mp.MarkSeen; if (findPic.gameObject.activeSelf != show) findPic.gameObject.SetActive(show); alignText.rectTransform.anchoredPosition = new Vector2(show ? 66 : 0, 0);
            if (square) alignText.text = scan > 0 ? "<size=36><color=#ffc152>" + who + " IS COMING IN</color></size>\n<size=40>" + Mathf.RoundToInt(scan * 100) + "%</size>\n<size=22><color=#ffffffb0>KEEP THIS PHONE STILL</color></size>" : "<size=38>SCAN TO ENTER THE ROOM</size>\n<size=22><color=#ffffffc0>FRIENDS: POINT YOUR CAMERA AT THE SQUARE\nHOST: KEEP THIS PHONE STILL</color></size>";
            if (lining) { TickFinder(mp); string hint = mp.Status; alignText.text = mp.Aligned ? "<size=44><color=#ffc152>YOU ARE IN</color></size>\n<size=24><color=#ffffffc0>BOTH PHONES KNOW THE SAME ROOM NOW</color></size>" : mp.MarkSeen ? "<size=42>HOLD STILL</size>\n<size=24><color=#ffc152>" + (string.IsNullOrEmpty(hint) ? "LOCKING YOUR PLACE IN THE ROOM" : hint.ToUpperInvariant()) + "</color></size>" : "<size=42>FIND THIS SQUARE</size>\n<size=24><color=#ffffffc0>" + (string.IsNullOrEmpty(hint) ? "IT IS ON THE HOST'S PHONE. POINT YOUR CAMERA AT IT." : hint.ToUpperInvariant()) + "</color></size>"; }
            // names above the heads
            int ti = 0; var size = canvas.rect.size; if (stage && g.Stage) foreach (var q in g.Stage.Everyone) { if (ti >= 8 || !g.Stage.TagAt(q.key, out var v)) continue; Net.Player p; if (!byte.TryParse(q.key.Substring(1), out byte id) || !mp.players.TryGetValue(id, out p)) continue; var t = lobTag[ti]; if (!t.gameObject.activeSelf) t.gameObject.SetActive(true); t.anchoredPosition = new Vector2((v.x - .5f) * size.x, (v.y - .5f) * size.y + 20); lobName[ti].text = p.name; lobState[ti].text = (p.id == 0 ? "HOST  ·  " : "") + "LEVEL " + p.level + (p.aligned ? "  ·  READY" : p.scan > 0 ? "  ·  SCANNING " + Mathf.RoundToInt(p.scan * 100) + "%" : "  ·  HAS TO SCAN"); lobState[ti].color = p.aligned ? new Color(.5f, 1, .7f) : Sun; lobEdge[ti].color = mp.mode == 1 ? mp.ColorOf(p.id) : p.aligned ? new Color(.5f, 1, .7f) : Sun; ti++; }
            for (; ti < 8; ti++) if (lobTag[ti].gameObject.activeSelf) lobTag[ti].gameObject.SetActive(false);
        }
        int peopleN;
        readonly Image[] overRow = new Image[8], overBar = new Image[8]; readonly Text[] overPos = new Text[8], overName = new Text[8], overKills = new Text[8], overDeaths = new Text[8]; readonly RawImage[] overFace = new RawImage[8];
        public void MpResults(Mp mp)
        {
            overMpTitle.text = mp.Winner; var list = new List<Net.Player>(mp.players.Values); list.Sort((x, y) => y.kills != x.kills ? y.kills.CompareTo(x.kills) : x.deaths.CompareTo(y.deaths)); int a = 0, b = 0; foreach (var p in list) if (p.team == 0) a += p.kills; else b += p.kills;
            overMpList.text = mp.mode == 2 ? "WAVE " + g.Coop.Wave + " OF " + Coop.Waves + "  ·  SQUAD SCORE " + g.Coop.Score : mp.mode == 1 ? "<color=#4db8ff>BLUE " + a + "</color>  –  <color=#ff5a50>" + b + " RED</color>" : ModeName(mp.mode);
            for (int i = 0; i < overRow.Length; i++)
            {
                bool on = i < list.Count; overRow[i].gameObject.SetActive(on); if (!on) continue; var p = list[i]; bool me = p.id == mp.myId; FacePic f; mp.Faces.TryGetValue(p.id, out f); if (me) f = Loadout.WearFace && !FighterData.Covered(p.fighter) ? FacePic.Mine : null;
                overPos[i].text = (i + 1).ToString(); overName[i].text = p.name; overName[i].color = me ? Sun : Color.white; overBar[i].color = mp.ColorOf(p.id); overKills[i].text = p.kills + "<size=20>  " + (mp.mode == 2 ? "ROBOTS" : "KILLS") + "</size>"; overDeaths[i].text = p.deaths + "<size=17>  " + (mp.mode == 2 ? "DOWN" : "DEATHS") + "</size>"; overFace[i].texture = Portraits.Get(p.fighter, f);
            }
            if (!g.Stage) return; g.Stage.People(mp.People()); int top = list.Count > 0 ? list[0].kills : 0; bool draw = mp.Winner.StartsWith("DRAW");
            g.Stage.Party(q => { Net.Player p; byte id; if (!byte.TryParse(q.key.Substring(1), out id) || !mp.players.TryGetValue(id, out p)) return false; return mp.mode == 2 ? mp.IWon : draw ? false : mp.mode == 1 ? p.team == (a > b ? 0 : 1) : p.kills == top; });
        }

        static string ModeName(byte m) => m == 2 ? "SQUAD VS ROBOTS" : m == 1 ? "TEAMS" : "FREE FOR ALL";

        float mpTextT;
        void MpTexts(Mp mp)
        {
            var me = mp.Me;
            if (mp.mode == 2)
            {
                var c = g.Coop; int core = Mathf.CeilToInt(c.CoreHp / Coop.CoreMax * 100);
                string cc = core > 50 ? "#4de6ff" : core > 25 ? "#ffc84a" : "#ff5a50";
                mpTop.text = "WAVE " + Mathf.Max(1, c.Wave) + "/" + Coop.Waves + "   ·   <color=" + cc + ">CORE " + core + "%</color>   ·   SQUAD " + c.Score;
                mpTime.text = c.RobotsLeft > 0 ? c.RobotsLeft + " ROBOTS LEFT  ·  YOU " + (me != null ? me.kills : 0) + " KILLS" : "NEXT WAVE INCOMING...";
            }
            else if (mp.mode == 1)
            {
                int a = 0, b = 0; foreach (var p in mp.players.Values) { if (p.team == 0) a += p.kills; else b += p.kills; }
                mpTop.text = "<color=#4db8ff>BLUE " + a + "</color>   –   <color=#ff5a50>" + b + " RED</color>";
            }
            else
            {
                int best = 0; foreach (var p in mp.players.Values) if (p.id != mp.myId) best = Mathf.Max(best, p.kills);
                mpTop.text = "YOU " + (me != null ? me.kills : 0) + "   ·   BEST RIVAL " + best;
            }
            int s = Mathf.CeilToInt(mp.TimeLeft);
            if (mp.mode != 2) mpTime.text = (mp.mode == 1 ? "FIRST TEAM TO " : "FIRST TO ") + mp.Target + "  ·  " + (s / 60) + ":" + (s % 60).ToString("00");
            mpFeed.text = string.Join("\n", mp.feed.ToArray());
        }

        // every frame in a multiplayer match
        public void TickMp(float dt, Mp mp)
        {
            if (!mpFight.activeSelf) return;
            // ten times a second is plenty for text; building it every frame made garbage and small hitches
            mpTextT -= dt; if (mpTextT <= 0) { mpTextT = .1f; MpTexts(mp); }

            bool dead = !mp.MeAlive && mp.Fighting;
            if (mpDeath.activeSelf != dead) mpDeath.SetActive(dead);
            if (dead) deathText.text = "ELIMINATED BY " + mp.KilledBy + "\n<size=40>BACK IN " + Mathf.CeilToInt(mp.RespawnIn) + "</size>";

            // name tags over the other players
            int ti = 0; var cam = g.Cam; var size = canvas.rect.size;
            foreach (var rm in mp.remotes.Values)
            {
                if (ti >= tags.Count) break;
                // a rival's name only where the camera has just seen him; a friend's always
                if (!rm.valid || rm.ringA < .3f && mp.Rival(rm)) continue;
                var sp = cam.WorldToViewportPoint(rm.HeadPos + Vector3.up * .32f);
                if (sp.z <= 0 || sp.x < -.1f || sp.x > 1.1f || sp.y < -.1f || sp.y > 1.1f) continue;
                Net.Player p; mp.players.TryGetValue(rm.id, out p);
                var t = tags[ti]; t.gameObject.SetActive(true);
                t.anchoredPosition = new Vector2((sp.x - .5f) * size.x, (sp.y - .5f) * size.y);
                float scale = Mathf.Clamp(2.5f / Mathf.Max(.5f, sp.z), .55f, 1.2f); t.localScale = Vector3.one * scale;
                var col = mp.ColorOf(rm.id);
                tagName[ti].text = p != null ? (p.alive ? p.name : p.name + "  DOWN") : "";
                tagName[ti].color = p != null && p.alive ? col : Dim;
                tagHp[ti].fillAmount = p != null ? p.hp / TT.MaxHp : 0; tagHp[ti].color = col;
                ti++;
            }
            for (int i = ti; i < tags.Count; i++) tags[i].gameObject.SetActive(false);
        }
    }
}
