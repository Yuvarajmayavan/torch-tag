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
        GameObject mpBrowse, mpLobby, mpOver, mpFight, mpDeath;
        Text hostHint;
        Text mpStatus, nameBtn, lobbyTitle, lobbyList, lobbyCode, alignText, modeBtn, startBtn, realignBtn, overMpTitle, overMpList, overMpWait;
        Text mpTop, mpTime, mpFeed, deathText;
        GameObject startGo, modeGo, realignGo, againGo, lobbyGo, markerGo, alignGo;
        Image markerImg, alignRing;
        readonly List<Text> roomBtns = new List<Text>();
        readonly List<Net.Discovery.Room> shownRooms = new List<Net.Discovery.Room>();
        readonly List<RectTransform> tags = new List<RectTransform>(); readonly List<Text> tagName = new List<Text>(); readonly List<Image> tagHp = new List<Image>();
        TouchScreenKeyboard kb; string kbFor = "";
        bool mpMode; float brightBefore = -1;

        void BuildMp()
        {
            var c = new Vector2(.5f, .5f);
            /* browse */
            mpBrowse = Panel("mpbrowse", new Color(0, 0, 0, .78f));
            Label(mpBrowse.transform, "MULTIPLAYER", 92, Color.white, new Vector2(.5f, 1), new Vector2(0, -105), new Vector2(1400, 120));
            Label(mpBrowse.transform, "EVERYONE ON THE SAME WI-FI OR ONE PHONE'S HOTSPOT", 28, Cyan, new Vector2(.5f, 1), new Vector2(0, -180), new Vector2(1500, 44), TextAnchor.MiddleCenter, true);
            Btn(mpBrowse.transform, "HOST GAME", c, new Vector2(-420, 120), new Vector2(460, 130), () => g.Mp.Host(), true);
            nameBtn = Btn(mpBrowse.transform, "", c, new Vector2(-420, -40), new Vector2(460, 100), () => OpenKb("name", Mp.MyName));
            nameBtn.fontSize = 30;
            Btn(mpBrowse.transform, "JOIN BY CODE", c, new Vector2(-420, -170), new Vector2(460, 100), () => OpenKb("code", "")).fontSize = 30;
            Label(mpBrowse.transform, "GAMES NEARBY", 30, Dim, c, new Vector2(330, 210), new Vector2(700, 44), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var t = Btn(mpBrowse.transform, "", c, new Vector2(330, 120 - i * 120), new Vector2(700, 104), () => { if (k < shownRooms.Count) g.Mp.Join(shownRooms[k].ip, shownRooms[k].port); });
                t.fontSize = 30; t.transform.parent.gameObject.SetActive(false); roomBtns.Add(t);
            }
            // how to play, in 4 short steps along the bottom
            string[] steps = {
                "<b>1</b>  ALL PHONES ON THE SAME WI-FI\n<size=22>(or turn on one phone's hotspot and join it)</size>",
                "<b>2</b>  ONE PLAYER TAPS\nHOST GAME",
                "<b>3</b>  OTHERS TAP THE GAME ON THE RIGHT,\nOR TAP JOIN BY CODE AND TYPE ITS NUMBER",
                "<b>4</b>  POINT YOUR CAMERA AT THE SQUARE\nON THE HOST'S PHONE, THEN HOST TAPS START" };
            for (int i = 0; i < 4; i++)
            {
                var st = Label(mpBrowse.transform, steps[i], 24, Color.white, new Vector2(.125f + i * .25f, 0), new Vector2(0, 190), new Vector2(470, 110), TextAnchor.MiddleCenter, true);
                st.supportRichText = true;
            }
            mpStatus = Label(mpBrowse.transform, "", 30, Gold, new Vector2(.5f, 0), new Vector2(0, 85), new Vector2(1600, 70), TextAnchor.MiddleCenter, true);
            Btn(mpBrowse.transform, "BACK", new Vector2(0, 1), new Vector2(150, -70), new Vector2(220, 80), () => g.ToMenu()).fontSize = 28;

            /* lobby */
            mpLobby = Panel("mplobby", new Color(0, 0, 0, .6f));
            lobbyTitle = Label(mpLobby.transform, "", 64, Color.white, new Vector2(0, 1), new Vector2(520, -95), new Vector2(900, 90), TextAnchor.MiddleLeft);
            lobbyList = Label(mpLobby.transform, "", 34, Color.white, new Vector2(0, 1), new Vector2(520, -360), new Vector2(900, 420), TextAnchor.UpperLeft, true);
            lobbyList.supportRichText = true;
            modeBtn = Btn(mpLobby.transform, "", new Vector2(0, 0), new Vector2(300, 300), new Vector2(400, 100), () => g.Mp.SetMode((byte)((g.Mp.mode + 1) % 3)));
            modeBtn.fontSize = 30; modeGo = modeBtn.transform.parent.gameObject;
            startBtn = Btn(mpLobby.transform, "START", new Vector2(0, 0), new Vector2(300, 170), new Vector2(400, 120), () => g.Mp.StartMatch(), true);
            startGo = startBtn.transform.parent.gameObject;
            Btn(mpLobby.transform, "LEAVE", new Vector2(0, 1), new Vector2(150, -70), new Vector2(220, 80), () => g.ToMenu()).fontSize = 28;
            // host: the marker friends scan to line up (shown at a real size of 6 cm)
            markerGo = new GameObject("marker", typeof(RectTransform)); markerGo.transform.SetParent(mpLobby.transform, false);
            var mrt = markerGo.GetComponent<RectTransform>(); mrt.anchorMin = mrt.anchorMax = new Vector2(.75f, .52f); mrt.sizeDelta = Vector2.one * 520;
            var white = markerGo.AddComponent<Image>(); white.sprite = TT.SWhite; white.color = Color.white; white.raycastTarget = false;
            var tex = Resources.Load<Texture2D>("tt_marker");
            markerImg = Img(markerGo.transform, "m", tex ? TT.Spr(tex) : TT.SWhite, Color.white, c, c, Vector2.zero, Vector2.one * 480);
            lobbyCode = Label(mpLobby.transform, "", 30, Gold, new Vector2(.75f, 0), new Vector2(0, 95), new Vector2(1000, 110), TextAnchor.MiddleCenter, true);
            lobbyCode.supportRichText = true;
            hostHint = Label(mpLobby.transform, "WHEN EVERY FRIEND SHOWS <color=#7dffb0>READY</color>, TAP START", 24, Dim, new Vector2(0, 0), new Vector2(300, 400), new Vector2(560, 60), TextAnchor.MiddleCenter, true);
            hostHint.supportRichText = true;
            // friends: line-up progress
            alignGo = new GameObject("align", typeof(RectTransform)); alignGo.transform.SetParent(mpLobby.transform, false);
            var art = alignGo.GetComponent<RectTransform>(); art.anchorMin = art.anchorMax = new Vector2(.75f, .55f); art.sizeDelta = Vector2.one * 300;
            alignRing = Img(alignGo.transform, "ring", TT.SRing, Cyan, c, c, Vector2.zero, new Vector2(260, 260));
            alignRing.type = Image.Type.Filled; alignRing.fillMethod = Image.FillMethod.Radial360; alignRing.fillOrigin = 2;
            alignText = Label(mpLobby.transform, "", 36, Color.white, new Vector2(.75f, .5f), new Vector2(0, -230), new Vector2(900, 140));
            realignBtn = Btn(mpLobby.transform, "LINE UP AGAIN", new Vector2(.75f, 0), new Vector2(0, 110), new Vector2(380, 90), () => g.Mp.Realign());
            realignBtn.fontSize = 26; realignGo = realignBtn.transform.parent.gameObject;

            /* fight overlay */
            mpFight = Panel("mpfight", new Color(0, 0, 0, 0));
            mpTop = Label(mpFight.transform, "", 46, Color.white, new Vector2(.5f, 1), new Vector2(0, -60), new Vector2(1200, 64));
            mpTop.supportRichText = true;
            mpTime = Label(mpFight.transform, "", 26, Dim, new Vector2(.5f, 1), new Vector2(0, -112), new Vector2(760, 36), TextAnchor.MiddleCenter, true);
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

            /* results */
            mpOver = Panel("mpover", new Color(0, 0, 0, .78f));
            overMpTitle = Label(mpOver.transform, "", 96, Gold, new Vector2(.5f, 1), new Vector2(0, -130), new Vector2(1600, 130));
            overMpList = Label(mpOver.transform, "", 34, Color.white, c, new Vector2(0, 40), new Vector2(1100, 420), TextAnchor.UpperCenter, true);
            overMpList.supportRichText = true;
            var ag = Btn(mpOver.transform, "PLAY AGAIN", new Vector2(.5f, 0), new Vector2(210, 140), new Vector2(400, 120), () => g.Mp.StartMatch(), true); againGo = ag.transform.parent.gameObject;
            var lg = Btn(mpOver.transform, "LOBBY", new Vector2(.5f, 0), new Vector2(-210, 140), new Vector2(400, 120), () => g.Mp.BackToLobby()); lobbyGo = lg.transform.parent.gameObject;
            overMpWait = Label(mpOver.transform, "WAITING FOR THE HOST", 30, Dim, new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(900, 50), TextAnchor.MiddleCenter, true);
            Btn(mpOver.transform, "LEAVE", new Vector2(0, 1), new Vector2(150, -70), new Vector2(220, 80), () => g.ToMenu()).fontSize = 28;

            mpBrowse.SetActive(false); mpLobby.SetActive(false); mpOver.SetActive(false);
        }

        void ShowMp(string which)
        {
            FadeIn(mpBrowse, which == "mpbrowse"); FadeIn(mpLobby, which == "mplobby"); FadeIn(mpOver, which == "mpover");
            mpFight.SetActive(mpMode && (which == "play" || which == "pause"));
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
                for (int i = 0; i < roomBtns.Count; i++)
                {
                    bool on = i < shownRooms.Count;
                    roomBtns[i].transform.parent.gameObject.SetActive(on);
                    if (on) { var r = shownRooms[i]; roomBtns[i].text = r.name + "  ·  " + r.players + (r.players == 1 ? " PLAYER" : " PLAYERS") + "  ·  " + (r.old ? "NEEDS THE SAME APP VERSION" : ModeName(r.mode)); }
                }
                { var myIp = Net.Wire.LocalIPv4();
                  mpStatus.text = !string.IsNullOrEmpty(mp.Status) ? mp.Status
                    : string.IsNullOrEmpty(myIp) ? "THIS PHONE IS NOT ON WI-FI. JOIN THE SAME WI-FI OR HOTSPOT AS YOUR FRIENDS."
                    : shownRooms.Count == 0 ? "LOOKING FOR GAMES...  ASK YOUR FRIEND TO HOST, OR JOIN WITH THEIR NUMBER   <size=22>(this phone: " + myIp + ")</size>" : ""; mpStatus.supportRichText = true; }
            }
            if (mpLobby.activeSelf)
            {
                bool isHost = mp.role == Mp.Role.Host;
                lobbyTitle.text = ModeName(mp.mode);
                var sb = new StringBuilder();
                foreach (var p in mp.players.Values)
                {
                    string col = mp.mode == 1 ? (p.team == 0 ? "#4db8ff" : "#ff5a50") : "#ffffff";
                    sb.Append("<color=").Append(col).Append(">").Append(p.name).Append("</color>");
                    if (p.id == mp.myId) sb.Append("  (YOU)");
                    sb.Append(p.aligned ? "   <color=#7dffb0>READY</color>" : "   <color=#ffc84a>LINING UP</color>").Append('\n');
                }
                if (mp.players.Count == 0) sb.Append(mp.Status);
                lobbyList.text = sb.ToString();
                modeGo.SetActive(isHost); startGo.SetActive(isHost); hostHint.gameObject.SetActive(isHost && mp.players.Count > 1);
                modeBtn.text = "MODE: " + ModeName(mp.mode);
                bool allReady = true; foreach (var p in mp.players.Values) if (!p.aligned) allReady = false;
                startBtn.text = mp.players.Count < 2 ? "START (SOLO TEST)" : allReady ? "START" : "START ANYWAY";
                markerGo.SetActive(isHost);
                if (isHost)
                {
                    // 6 cm on the real screen, the size the phones expect
                    float dpi = RealDpi();
                    float px = dpi > 0 ? .06f / .0254f * dpi : Screen.height * .55f;
                    float units = px / Mathf.Max(.01f, Screen.height / 1080f);
                    markerImg.rectTransform.sizeDelta = Vector2.one * units;
                    markerGo.GetComponent<RectTransform>().sizeDelta = Vector2.one * units * 1.12f;
                    // the square is the line-up marker: each friend's camera reads it to put everyone's game world in the same place
                    lobbyCode.text = (string.IsNullOrEmpty(mp.Code) ? "" : "JOIN NUMBER  <size=44>" + mp.Code + "</size>\n") + "FRIENDS: POINT YOUR CAMERA AT THIS SQUARE SO EVERYONE'S GAME LINES UP";
                    alignText.text = "";
                }
                else lobbyCode.text = "";
                alignGo.SetActive(!isHost); realignGo.SetActive(!isHost && mp.Aligned);
                if (!isHost)
                {
                    alignRing.fillAmount = mp.AlignProgress;
                    alignRing.rectTransform.localRotation = Quaternion.Euler(0, 0, mp.Aligned ? 0 : -Time.unscaledTime * 90);
                    alignRing.color = mp.Aligned ? new Color(.5f, 1, .7f) : Cyan;
                    alignText.text = mp.Aligned ? "LINED UP\nWAITING FOR THE HOST TO START" : (!string.IsNullOrEmpty(mp.Status) ? mp.Status + "\n" : "") + "POINT YOUR CAMERA AT THE SQUARE ON THE HOST'S PHONE\nHOLD STILL UNTIL THE RING FILLS";
                }
            }
            if (mpOver.activeSelf)
            {
                bool isHost = mp.role == Mp.Role.Host;
                againGo.SetActive(isHost); lobbyGo.SetActive(isHost); overMpWait.gameObject.SetActive(!isHost);
            }
        }

        public void MpResults(Mp mp)
        {
            overMpTitle.text = mp.Winner;
            var list = new List<Net.Player>(mp.players.Values);
            list.Sort((a, b) => b.kills != a.kills ? b.kills.CompareTo(a.kills) : a.deaths.CompareTo(b.deaths));
            var sb = new StringBuilder();
            if (mp.mode == 2)
                sb.Append("<color=#4de6ff>WAVE ").Append(g.Coop.Wave).Append(" / ").Append(Coop.Waves).Append("   ·   SQUAD SCORE ").Append(g.Coop.Score).Append("</color>\n\n");
            if (mp.mode == 1)
            {
                int a = 0, b = 0; foreach (var p in list) { if (p.team == 0) a += p.kills; else b += p.kills; }
                sb.Append("<color=#4db8ff>BLUE ").Append(a).Append("</color>  –  <color=#ff5a50>").Append(b).Append(" RED</color>\n\n");
            }
            int rank = 1;
            foreach (var p in list)
            {
                string col = mp.mode == 1 ? (p.team == 0 ? "#4db8ff" : "#ff5a50") : (p.id == mp.myId ? "#ffc84a" : "#ffffff");
                sb.Append(rank++).Append(".  <color=").Append(col).Append(">").Append(p.name).Append("</color>     ")
                  .Append(p.kills).Append(mp.mode == 2 ? " ROBOTS  ·  " : " KILLS  ·  ").Append(p.deaths).Append(" DEATHS\n");
            }
            overMpList.text = sb.ToString();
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
                if (!rm.valid) continue;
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
