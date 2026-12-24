// A test report the player can send if something is wrong: numbers of the last fight (speed, shots, what the phone can do).
// No pictures, no names, no place. It never leaves the phone by itself: SEND TEST REPORT opens Android's own share sheet.
using System.Text;
using UnityEngine;

namespace TorchTag
{
    public static class Report
    {
        static readonly int[] ms = new int[201]; static int frames; static float time; static string mode = "";
        static readonly int[] hit = new int[4], covered = new int[4]; static int fired, aimedMiss, person, personLate, player, playerLate, playerMiss, looks, shapes, badShift; static float shotNear = 99; static int losses, doubts, marked, guessed; static float lostSum, lostLong; static string lostWhy = "";
        // shots at players, looked at again with the camera's own picture: on him, up to 12 cm beside, further beside, he was not seen; not counted / counted
        static readonly int[,] judge = new int[4, 2]; static readonly int[] gapCm = new int[101], newsMs = new int[101]; static int there, seenThere; static string others = "";
        public static void Judge(int kind, bool counted) { judge[kind, counted ? 1 : 0]++; }
        public static void Gap(float metres) { gapCm[Mathf.Clamp(Mathf.RoundToInt(metres * 100), 0, 100)]++; }       // how far beside him the network's word was
        public static void News(float age) { newsMs[Mathf.Clamp(Mathf.RoundToInt(age * 200), 0, 100)]++; }          // how old it was when it came (5 ms each)
        static int circleOnly; static readonly int[] mapJumps = new int[2]; static readonly float[] mapFar = new float[2];
        public static void CircleOnly() { circleOnly++; }                 // a shot at the place his phone gave, but the camera did not see him there
        public static void MapJump(bool mine, float far) { int i = mine ? 1 : 0; mapJumps[i]++; mapFar[i] = Mathf.Max(mapFar[i], far); }
        public static void Others(string learned) { if (learned.Length > 0) others = learned; }
        static int Part(int[] a, float part) { int n = 0, c = 0; foreach (int x in a) n += x; for (int i = 0; i < a.Length; i++) { c += a[i]; if (c >= n * part) return i; } return 0; }
        static readonly string[] Far = { "<1m", "1-2m", "2-4m", ">4m" }; static int Bin(float d) => d < 1 ? 0 : d < 2 ? 1 : d < 4 ? 2 : 3;
        public static bool Any => frames > 60;
        public static void Begin(string what) { System.Array.Clear(ms, 0, ms.Length); System.Array.Clear(hit, 0, 4); System.Array.Clear(covered, 0, 4); System.Array.Clear(judge, 0, judge.Length); System.Array.Clear(gapCm, 0, gapCm.Length); System.Array.Clear(newsMs, 0, newsMs.Length); there = seenThere = circleOnly = 0; mapJumps[0] = mapJumps[1] = 0; mapFar[0] = mapFar[1] = 0; others = ""; frames = fired = aimedMiss = person = personLate = player = playerLate = playerMiss = looks = shapes = badShift = 0; time = 0; shotNear = 99; losses = doubts = marked = guessed = 0; lostSum = lostLong = 0; lostWhy = ""; mode = what; SteadyView.Fresh(); PhoneWork.Begin(); System.Array.Clear(top, 0, top.Length); System.Array.Clear(did, 0, did.Length); }
        public static void Frame(float dt) { if (dt <= 0 || dt > 1) return; frames++; time += dt; ms[Mathf.Min(200, Mathf.RoundToInt(dt * 1000))]++; if (dt > .045f) Long(dt); }
        // the longest pictures and what had just happened (something new on the screen is the usual reason)
        static readonly float[] top = new float[6]; static readonly string[] topWhy = new string[6]; static readonly string[] did = new string[4]; static readonly float[] didAt = new float[4]; static int didN;
        public static void Note(string what) { didN = (didN + 1) % did.Length; did[didN] = what; didAt[didN] = Time.unscaledTime; }
        static int cleaned; static void Long(float dt) { int gc = System.GC.CollectionCount(0); bool clean = gc != cleaned; cleaned = gc; int w = 0; for (int i = 1; i < top.Length; i++) if (top[i] < top[w]) w = i; if (dt <= top[w]) return; string why = Mathf.RoundToInt(time) + " s" + (clean ? ", memory cleaned" : ""); for (int i = 0; i < did.Length; i++) { int k = (didN - i + did.Length) % did.Length; if (did[k] != null && Time.unscaledTime - didAt[k] < .35f + dt) why += ", " + did[k]; } top[w] = dt; topWhy[w] = why + PhoneWork.Late; }
        public static void Fired() { fired++; }
        public static void Robot(float d, bool ok) { if (ok) { hit[Bin(d)]++; shotNear = Mathf.Min(shotNear, d); } else covered[Bin(d)]++; }
        // the phone lost the room for a while; a wall was not believed; a shot at the room left its mark (guess: nothing was measured there)
        public static void LostRoom(float s, string why) { if (s < .25f) return; losses++; lostSum += s; if (s > lostLong) { lostLong = s; lostWhy = why; } }
        public static void Doubt() { doubts++; } public static void Marked(bool guess) { marked++; if (guess) guessed++; } public static int RobotHits => hit[0] + hit[1] + hit[2] + hit[3];
        public static void AimedMiss() { aimedMiss++; }                     // the crosshair was red, but the bullet's spread carried it past
        public static void Person(bool late) { person++; if (late) personLate++; }
        public static void Player(bool late) { player++; if (late) playerLate++; }
        public static void PlayerMiss() { playerMiss++; }
        public static void Look(bool shape, bool expected) { looks++; if (shape) shapes++; if (expected) { there++; if (shape) seenThere++; } }
        // the slowest frames: 1 of 100 takes longer than this
        static int Slow(float part) { int n = Mathf.Max(1, Mathf.RoundToInt(frames * part)), c = 0; for (int i = 200; i > 0; i--) { c += ms[i]; if (c >= n) return i; } return 0; }
        static string Row(int[] a) { var s = new StringBuilder(); for (int i = 0; i < 4; i++) s.Append(i > 0 ? "  " : "").Append(Far[i]).Append(' ').Append(a[i]); return s.ToString(); }
        public static string Text(Game g)
        {
            var s = new StringBuilder("WARDOOR TEST REPORT  v" + Application.version + "\n"); s.Append(SystemInfo.deviceModel).Append(" · ").Append(SystemInfo.operatingSystem).Append("\n").Append(SystemInfo.graphicsDeviceName).Append(" · ").Append(SystemInfo.systemMemorySize).Append(" MB · ").Append(SystemInfo.processorCount).Append(" cores\n");
            s.Append("Picture ").Append(Screen.width).Append("x").Append(Screen.height).Append(" · quality ").Append(Settings.Quality).Append(" · target ").Append(Settings.Fps).Append(" · smoother step ").Append(AutoSmooth.Step).Append(" · menus ").Append(Mathf.RoundToInt(AutoSmooth.I ? AutoSmooth.I.HomeFps : 0)).Append(" fps (step ").Append(AutoSmooth.Home).Append(")").Append(" · real world ").Append(g.floor && g.floor.RealWorld ? AutoSmooth.NoDepth ? "off (saves time)" : "on" : "off").Append(" · depth ").Append(g.floor && g.floor.DepthSeen ? "yes" : "no").Append("\n");
            if (SpeedTest.Told.Length > 0) s.Append("\n").Append(SpeedTest.Told).Append("\n\n"); if (Opening.Can && g.OpeningTell.Length > 0) s.Append("Opening: ").Append(g.OpeningTell).Append("\n"); if (!Any) return s.Append("No fight played yet.").ToString(); float f = frames / Mathf.Max(.01f, time); int late = 0; for (int i = 41; i <= 200; i++) late += ms[i];
            s.Append("\nLast fight: ").Append(mode).Append(", ").Append(Mathf.RoundToInt(time)).Append(" s\nSpeed ").Append(f.ToString("0")).Append(" fps, worst 1% ").Append(1000 / Mathf.Max(1, Slow(.01f))).Append(" fps, ").Append((100f * late / frames).ToString("0.0")).Append("% long frames\n"); for (int i = 0; i < top.Length; i++) if (top[i] > 0) s.Append("  ").Append(Mathf.RoundToInt(top[i] * 1000)).Append(" ms at ").Append(topWhy[i]).Append("\n"); s.Append("Prepared in ").Append(Warm.Took.ToString("0.0")).Append(" s").Append(Warm.Bad.Length > 0 ? ", not: " + Warm.Bad : "").Append("\n");
            s.Append("Work for one picture: ").Append(PhoneWork.Info); if (mode == "seven doors") return s.Append("\n").Append(SevenDoors.Told).ToString(); s.Append("\nCamera: ").Append(SteadyView.Info).Append("\n");
            s.Append("Shots ").Append(fired).Append(". Robot hits: ").Append(Row(hit)).Append(shotNear < 90 ? " (nearest " + shotNear.ToString("0.00") + " m)" : "").Append("\nStopped by a real thing: ").Append(Row(covered)).Append(doubts > 0 ? " (not believed " + doubts + " times)" : "").Append("\nRed crosshair but missed: ").Append(aimedMiss).Append(". Marks in the room: ").Append(marked).Append(" (").Append(guessed).Append(" on walls not measured)\n");
            s.Append("Room lost: ").Append(losses).Append(losses > 0 ? " times, " + Mathf.RoundToInt(lostSum) + " s, longest " + Mathf.RoundToInt(lostLong) + " s (" + lostWhy + ")" : " times").Append(". Turn sensor: ").Append(RoomKeep.Sense).Append("\n");
            s.Append("People: ").Append(person).Append(" hits (").Append(personLate).Append(" found a moment later)");  if (player + playerMiss > 0) s.Append(". Players: ").Append(player).Append(" hits (").Append(playerLate).Append(" late), ").Append(playerMiss - playerLate).Append(" beside");
            if (player + playerMiss > 0)
            {
                string[] what = { "on him ", ", up to 12 cm beside him ", ", further beside ", ", he was not seen " }; s.Append("\nChecked with the camera: "); for (int i = 0; i < 4; i++) s.Append(what[i]).Append(judge[i, 0] + judge[i, 1]).Append(" (counted ").Append(judge[i, 1]).Append(")");
                s.Append("\nHe should have been in the picture in ").Append(there).Append(" looks, seen in ").Append(there > 0 ? 100 * seenThere / there : 0).Append("%. The network had him ").Append(Part(gapCm, .5f)).Append(" cm beside (worst 10%: ").Append(Part(gapCm, .9f)).Append(" cm), its news were ").Append(Part(newsMs, .5f) * 5).Append(" ms old (worst 5%: ").Append(Part(newsMs, .95f) * 5).Append(" ms)");
                s.Append("\nShots at his place with nobody seen there (not counted): ").Append(circleOnly).Append(". Maps corrected: his ").Append(mapJumps[0]).Append(" times (up to ").Append(Mathf.RoundToInt(mapFar[0] * 100)).Append(" cm), mine ").Append(mapJumps[1]).Append(" times (up to ").Append(Mathf.RoundToInt(mapFar[1] * 100)).Append(" cm)");
                if (others.Length > 0) s.Append("\nLearned: ").Append(others);
            }
            var eyes = g.People ? g.People.Eyes : null; float ey = eyes ? eyes.Ms : 0; s.Append("\nPerson finder: ").Append((looks / Mathf.Max(.1f, time)).ToString("0.0")).Append(" a second, outline in ").Append(looks > 0 ? 100 * shapes / looks : 0).Append("%, ").Append(ey.ToString("0")).Append(" ms each"); if (eyes) s.Append(" (following ").Append(eyes.MsAlone.ToString("0")).Append(", searching ").Append(eyes.MsSearch.ToString("0")).Append("), ").Append(eyes.Half ? "half" : "full").Append(" precision, ").Append(Cores.Info); s.Append(eyes && eyes.Broken ? ", BROKEN" : ""); if (g.Mp && g.Mp.Active) s.Append("\nNetwork: ").Append(g.Mp.NetInfo);
            return s.ToString();
        }
        public static void Send(Game g)
        {
            string t = Text(g); GUIUtility.systemCopyBuffer = t; Debug.Log(t);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var ic = new AndroidJavaClass("android.content.Intent")) using (var i = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND")) using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    i.Call<AndroidJavaObject>("setType", "text/plain").Dispose(); i.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", t).Dispose(); using (var ch = ic.CallStatic<AndroidJavaObject>("createChooser", i, "Send the test report")) act.Call("startActivity", ch);
                }
            }
            catch (System.Exception e) { Debug.Log("Room Wars: share: " + e.Message); }
#endif
        }
    }
}
