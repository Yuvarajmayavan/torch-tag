// The game and the screen in step. A screen shows a new picture 60, 90, 120 or 144 times a second, and a picture of the game can only
// stay for a whole number of these beats. 60 pictures do not fit a screen of 90: there the engine shows just 45, however strong the
// phone is. So the screen is asked for a beat that fits (its own list says what it can do); a screen that has none is given pictures
// in its own beat. And a phone that cannot hold 60, whatever the picture looks like, gets an even 45 if its screen can do 90: evenly
// spaced pictures look smoother than more of them with gaps (0.9.39).
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TorchTag
{
    public static class Pace
    {
        public static int Target { get; private set; } = 60;       // pictures a second the game makes
        public static int Want { get; private set; } = 60;         // AutoSmooth makes the picture lighter when it gets clearly fewer than this
        static int[] ids = new int[0]; static float[] rates = new float[0]; static bool read; static int asked = -1; static string said = "";
        static bool Even { get => PlayerPrefs.GetInt("rw-even45", 0) == 1; set => PlayerPrefs.SetInt("rw-even45", value ? 1 : 0); }

        // rates: what the screen can do, the running one first. want: pictures a second. Gives the place in the list to ask for (-1: nothing fits) and how many pictures to make
        public static int Fit(float[] rates, int want, out int target)
        {
            target = want; int best = -1; for (int i = 0; i < rates.Length; i++) if (Goes(rates[i], want) && (best < 0 || rates[i] > rates[best] + .5f)) best = i; if (best >= 0 || rates.Length == 0) return best;
            float hz = rates[0]; if (hz > want) target = Mathf.RoundToInt(hz / Mathf.Floor(hz / want + .02f)); return -1;
        }
        static bool Goes(float hz, int want) { float k = hz / want; int n = Mathf.RoundToInt(k); return n >= 1 && Mathf.Abs(k - n) < .025f; }

        // the street (no camera, no room to find) can be faster than a fight in your room: 90 or 120, where the screen can. 0: as in the settings
        public static float Real => Now(); public static int High; public static bool Can(int want) { if (!read) { read = true; Read(); } foreach (float f in rates) if (Goes(f, want)) return true; return false; }
        // called at the start, when a setting changes and before every fight
        public static void Set()
        {
            if (!read) { read = true; Read(); } int want = High > 0 ? High : Settings.Fps; if (want == 60 && Even && Can45) want = 45; int k = Fit(rates, want, out int t); Target = t; Want = Mathf.Min(want, t); if (Application.targetFrameRate != t) Application.targetFrameRate = t; int id = k < 0 ? 0 : ids[k]; if (id != asked) { asked = id; Ask(id); }
        }
        static bool Can45 { get { foreach (float f in rates) if (Goes(f, 45)) return true; return false; } }
        // no step of AutoSmooth came near 60. From the next fight on: an even 45, if this screen can do it
        public static bool TryEven() { if (Even || Settings.Fps != 60 || !Can45) return false; Even = true; return true; }
        public static void Again() { Even = false; Set(); }

        public static string Info { get { var s = new System.Text.StringBuilder("aims at " + Target + ", screen "); s.Append(Now().ToString("0")).Append(" a second"); if (rates.Length > 0) { s.Append(" (can"); foreach (float f in rates) s.Append(' ').Append(f.ToString("0")); s.Append(asked > 0 ? ", asked for " + rates[Mathf.Max(0, Array.IndexOf(ids, asked))].ToString("0") : ", not asked").Append(')'); } return s.Append(said).ToString(); } }

        static void Parse(string l)
        {
            var i = new List<int>(); var r = new List<float>(); foreach (var p in l.Split(' ')) { int c = p.IndexOf(':'); if (c > 0 && int.TryParse(p.Substring(0, c), out int id) && float.TryParse(p.Substring(c + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && f > 20 && f < 400) { i.Add(id); r.Add(f); } } ids = i.ToArray(); rates = r.ToArray();
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        static T With<T>(Func<AndroidJavaClass, AndroidJavaObject, T> f) { using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var act = up.GetStatic<AndroidJavaObject>("currentActivity")) using (var c = new AndroidJavaClass("com.yuvaraj.roomwars.ScreenBeat")) return f(c, act); }
        static void Read() { try { Parse(With((c, a) => c.CallStatic<string>("list", a))); } catch (Exception e) { said = ", not read: " + e.GetType().Name; Debug.Log("Room Wars: screen beats: " + e.Message); } }
        static void Ask(int id) { try { With((c, a) => { c.CallStatic("ask", a, id); return 0; }); } catch (Exception e) { said = ", not asked: " + e.GetType().Name; Debug.Log("Room Wars: screen beat: " + e.Message); } }
        static float Now() { try { return With((c, a) => c.CallStatic<float>("now", a)); } catch { return 0; } }
#else
        static void Read() { } static void Ask(int id) { Asked = id; } static float Now() => rates.Length > 0 ? rates[0] : 0;
        public static int Asked; public static void CheckList(string l) { read = true; asked = -1; Parse(l); }
#endif
    }
}
