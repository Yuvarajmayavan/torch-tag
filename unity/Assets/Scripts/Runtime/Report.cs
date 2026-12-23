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
        static readonly string[] Far = { "<1m", "1-2m", "2-4m", ">4m" }; static int Bin(float d) => d < 1 ? 0 : d < 2 ? 1 : d < 4 ? 2 : 3;
        public static bool Any => frames > 60;
        public static void Begin(string what) { System.Array.Clear(ms, 0, ms.Length); System.Array.Clear(hit, 0, 4); System.Array.Clear(covered, 0, 4); frames = fired = aimedMiss = person = personLate = player = playerLate = playerMiss = looks = shapes = badShift = 0; time = 0; shotNear = 99; losses = doubts = marked = guessed = 0; lostSum = lostLong = 0; lostWhy = ""; mode = what; System.Array.Clear(top, 0, top.Length); System.Array.Clear(did, 0, did.Length); }
        public static void Frame(float dt) { if (dt <= 0 || dt > 1) return; frames++; time += dt; ms[Mathf.Min(200, Mathf.RoundToInt(dt * 1000))]++; if (dt > .045f) Long(dt); }
        // the longest pictures and what had just happened (something new on the screen is the usual reason)
        static readonly float[] top = new float[6]; static readonly string[] topWhy = new string[6]; static readonly string[] did = new string[4]; static readonly float[] didAt = new float[4]; static int didN;
        public static void Note(string what) { didN = (didN + 1) % did.Length; did[didN] = what; didAt[didN] = Time.unscaledTime; }
        static void Long(float dt) { int w = 0; for (int i = 1; i < top.Length; i++) if (top[i] < top[w]) w = i; if (dt <= top[w]) return; string why = Mathf.RoundToInt(time) + " s"; for (int i = 0; i < did.Length; i++) { int k = (didN - i + did.Length) % did.Length; if (did[k] != null && Time.unscaledTime - didAt[k] < .35f + dt) why += ", " + did[k]; } top[w] = dt; topWhy[w] = why; }
        public static void Fired() { fired++; }
        public static void Robot(float d, bool ok) { if (ok) { hit[Bin(d)]++; shotNear = Mathf.Min(shotNear, d); } else covered[Bin(d)]++; }
        // the phone lost the room for a while; a wall was not believed; a shot at the room left its mark (guess: nothing was measured there)
        public static void LostRoom(float s, string why) { if (s < .25f) return; losses++; lostSum += s; if (s > lostLong) { lostLong = s; lostWhy = why; } }
        public static void Doubt() { doubts++; } public static void Marked(bool guess) { marked++; if (guess) guessed++; } public static int RobotHits => hit[0] + hit[1] + hit[2] + hit[3];
        public static void AimedMiss() { aimedMiss++; }                     // the crosshair was red, but the bullet's spread carried it past
        public static void Person(bool late) { person++; if (late) personLate++; }
        public static void Player(bool late) { player++; if (late) playerLate++; }
        public static void PlayerMiss() { playerMiss++; }
        public static void Look(bool shape) { looks++; if (shape) shapes++; }
        // the slowest frames: 1 of 100 takes longer than this
        static int Slow(float part) { int n = Mathf.Max(1, Mathf.RoundToInt(frames * part)), c = 0; for (int i = 200; i > 0; i--) { c += ms[i]; if (c >= n) return i; } return 0; }
        static string Row(int[] a) { var s = new StringBuilder(); for (int i = 0; i < 4; i++) s.Append(i > 0 ? "  " : "").Append(Far[i]).Append(' ').Append(a[i]); return s.ToString(); }
        public static string Text(Game g)
        {
            var s = new StringBuilder("ROOM WARS TEST REPORT  v" + Application.version + "\n"); s.Append(SystemInfo.deviceModel).Append(" · ").Append(SystemInfo.operatingSystem).Append("\n").Append(SystemInfo.graphicsDeviceName).Append(" · ").Append(SystemInfo.systemMemorySize).Append(" MB · ").Append(SystemInfo.processorCount).Append(" cores\n");
            s.Append("Picture ").Append(Screen.width).Append("x").Append(Screen.height).Append(" · quality ").Append(Settings.Quality).Append(" · target ").Append(Settings.Fps).Append(" · smoother step ").Append(AutoSmooth.Step).Append(" · real world ").Append(g.floor && g.floor.RealWorld ? "on" : "off").Append(" · depth ").Append(g.floor && g.floor.DepthSeen ? "yes" : "no").Append("\n");
            if (!Any) return s.Append("No fight played yet.").ToString(); float f = frames / Mathf.Max(.01f, time); int late = 0; for (int i = 41; i <= 200; i++) late += ms[i];
            s.Append("\nLast fight: ").Append(mode).Append(", ").Append(Mathf.RoundToInt(time)).Append(" s\nSpeed ").Append(f.ToString("0")).Append(" fps, worst 1% ").Append(1000 / Mathf.Max(1, Slow(.01f))).Append(" fps, ").Append((100f * late / frames).ToString("0.0")).Append("% long frames\n"); for (int i = 0; i < top.Length; i++) if (top[i] > 0) s.Append("  ").Append(Mathf.RoundToInt(top[i] * 1000)).Append(" ms at ").Append(topWhy[i]).Append("\n"); s.Append("Prepared in ").Append(Warm.Took.ToString("0.0")).Append(" s").Append(Warm.Bad.Length > 0 ? ", not: " + Warm.Bad : "").Append("\n");
            s.Append("Shots ").Append(fired).Append(". Robot hits: ").Append(Row(hit)).Append(shotNear < 90 ? " (nearest " + shotNear.ToString("0.00") + " m)" : "").Append("\nStopped by a real thing: ").Append(Row(covered)).Append(doubts > 0 ? " (not believed " + doubts + " times)" : "").Append("\nRed crosshair but missed: ").Append(aimedMiss).Append(". Marks in the room: ").Append(marked).Append(" (").Append(guessed).Append(" on walls not measured)\n");
            s.Append("Room lost: ").Append(losses).Append(losses > 0 ? " times, " + Mathf.RoundToInt(lostSum) + " s, longest " + Mathf.RoundToInt(lostLong) + " s (" + lostWhy + ")" : " times").Append(". Turn sensor: ").Append(RoomKeep.Sense).Append("\n");
            s.Append("People: ").Append(person).Append(" hits (").Append(personLate).Append(" found a moment later)");  if (player + playerMiss > 0) s.Append(". Players: ").Append(player).Append(" hits (").Append(playerLate).Append(" late), ").Append(playerMiss).Append(" near misses");
            var eyes = g.People ? g.People.Eyes : null; float ey = eyes ? eyes.Ms : 0; s.Append("\nPerson finder: ").Append((looks / Mathf.Max(.1f, time)).ToString("0.0")).Append(" a second, outline in ").Append(looks > 0 ? 100 * shapes / looks : 0).Append("%, ").Append(ey.ToString("0")).Append(" ms each").Append(eyes && eyes.Broken ? ", BROKEN" : ""); if (g.Mp && g.Mp.Active) s.Append("\nNetwork: ").Append(g.Mp.NetInfo);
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
