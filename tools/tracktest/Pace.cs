// Does every kind of phone end up with an even picture? AutoSmooth.cs (how heavy the picture is) and Pace.cs (how many pictures a second,
// and in which beat the screen runs) play a scan, a fight and the menus on pretended phones. Each phone has a graphics chip that needs so
// many milliseconds for a picture at each step, and a screen that can run at some beats. A picture is shown at a beat of the screen, so a
// picture that needs a little longer than one beat stays for two. sh pace.sh
using System; using System.Collections.Generic; using System.Reflection;
namespace UnityEngine
{
    public class Obj { public static implicit operator bool(Obj o) => o != null; }
    public class MonoBehaviour : Obj { public T GetComponent<T>() where T : class => null; }
    public static class Mathf { public static float Max(float a, float b) => Math.Max(a, b); public static int Max(int a, int b) => Math.Max(a, b); public static float Min(float a, float b) => Math.Min(a, b); public static int Min(int a, int b) => Math.Min(a, b); public static float Lerp(float a, float b, float k) => a + (b - a) * Math.Min(1, Math.Max(0, k)); public static float Abs(float a) => Math.Abs(a); public static int Abs(int a) => Math.Abs(a); public static int RoundToInt(float a) => (int)Math.Round(a); public static float Floor(float a) => (float)Math.Floor(a); }
    public static class Time { public static float unscaledDeltaTime, unscaledTime; }
    public static class PlayerPrefs { public static Dictionary<string, int> d = new Dictionary<string, int>(); public static int GetInt(string k, int v) { int x; return d.TryGetValue(k, out x) ? x : v; } public static void SetInt(string k, int v) { d[k] = v; } public static void Save() { } }
    public static class Screen { public static int width, height, changes; public static void SetResolution(int w, int h, bool f) { width = w; height = h; changes++; } }
    public static class SystemInfo { public static string graphicsDeviceName = ""; } public static class Application { public static bool isEditor => false; public static int targetFrameRate = -1; }
    public enum ShadowQuality { Disable, HardOnly, All } public static class QualitySettings { public static int antiAliasing; public static ShadowQuality shadows; } public static class Debug { public static void Log(string s) { PaceTest.Say(s); } }
}
namespace TorchTag
{
    using UnityEngine;
    public class Stage : Obj { public bool On = false; public void Lamps() { } } public class MpX : Obj { public bool Active = false; } public class Game : Obj { public Stage Stage = new Stage(); public MpX Mp = new MpX(); } public class Hud : Obj { public void WarmText() { } }
    public class FloorX : Obj { public void ShadowsAgain() { QualitySettings.shadows = AutoSmooth.NoShadows ? ShadowQuality.Disable : ShadowQuality.HardOnly; } public void AskFor(bool l) { } }
    public static class Settings { public static int Quality = 0, Fps = 60; public static FloorX Floor = new FloorX(); }
}
static class PaceTest
{
    static double T; static bool loud; public static void Say(string s) { if (loud) Console.WriteLine("        " + T.ToString("0") + " s: " + s); }
    class Phone { public string what, chip, screen; public double[] fight, home; public bool obeys = true; public double least; public int most; }
    static double Hz(Phone p, int asked) { double now = 0; foreach (var m in p.screen.Split(' ')) { var x = m.Split(':'); double f = double.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture); if (now == 0) now = f; if (p.obeys && x[0] == asked.ToString()) return f; } return now; }
    static int Main(string[] a)
    {
        loud = a.Length > 0; int bad = 0; var F = BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (var c in new[] { new { l = "1:60", w = 60, id = 1, t = 60 }, new { l = "2:90 1:60", w = 60, id = 1, t = 60 }, new { l = "2:90.00001", w = 60, id = 0, t = 90 }, new { l = "3:120.00001 1:60 2:90", w = 60, id = 3, t = 60 }, new { l = "1:60 3:120", w = 60, id = 3, t = 60 }, new { l = "4:144 1:60", w = 60, id = 1, t = 60 }, new { l = "4:144", w = 60, id = 0, t = 72 }, new { l = "1:59.94 2:89.9", w = 30, id = 2, t = 30 }, new { l = "1:60 2:90", w = 45, id = 2, t = 45 }, new { l = "1:48", w = 60, id = 0, t = 60 }, new { l = "5:75", w = 60, id = 0, t = 75 }, new { l = "", w = 60, id = 0, t = 60 } })
        {
            var r = new List<float>(); var ids = new List<int>(); foreach (var m in c.l.Split(' ')) if (m.Length > 0) { ids.Add(int.Parse(m.Split(':')[0])); r.Add(float.Parse(m.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture)); } int t; int k = TorchTag.Pace.Fit(r.ToArray(), c.w, out t); int id = k < 0 ? 0 : ids[k]; bool ok = id == c.id && t == c.t; if (!ok) bad++; Console.WriteLine((ok ? "  ok   " : "  FAIL ") + "screen " + (c.l.Length > 0 ? c.l : "not known") + ", " + c.w + " wanted: asks for " + id + ", makes " + t);
        }
        // fight: milliseconds a picture takes at step 0..4. home: the same for the menus at step 0..3
        foreach (var p in new[] {
            new Phone { what = "his phone", chip = "Mali-G615 MC2", screen = "3:120 1:60 2:90", fight = new[] { 19.0, 16.4, 13.5, 11.9, 10 }, home = new[] { 18.0, 14, 12, 9 }, least = 57, most = 2 },
            new Phone { what = "cheap phone, screen of 90", chip = "Mali-G57 MC2", screen = "2:90 1:60", fight = new[] { 34.0, 28, 23, 18, 14 }, home = new[] { 30.0, 22, 18, 13 }, least = 57, most = 4 },
            new Phone { what = "the same, its screen stays at 90", chip = "Mali-G57 MC2", screen = "2:90", fight = new[] { 34.0, 28, 23, 18, 14 }, home = new[] { 30.0, 22, 18, 13 }, least = 44, most = 4, obeys = false },
            new Phone { what = "very weak, screen of 90", chip = "PowerVR Rogue GE8320", screen = "2:90 1:60", fight = new[] { 60.0, 46, 36, 27, 20.5 }, home = new[] { 45.0, 33, 27, 19 }, least = 44, most = 4 },
            new Phone { what = "very weak, screen of 60", chip = "Adreno (TM) 610", screen = "1:60", fight = new[] { 60.0, 46, 36, 27, 20.5 }, home = new[] { 45.0, 33, 27, 19 }, least = 29, most = 4 },
            new Phone { what = "middle, screen of 90", chip = "Adreno (TM) 619", screen = "2:90 1:60", fight = new[] { 30.0, 25, 21, 16.0, 12.5 }, home = new[] { 26.0, 20, 16, 12 }, least = 57, most = 3 },
            new Phone { what = "strong, screen of 120", chip = "Adreno (TM) 740", screen = "3:120 1:60", fight = new[] { 11.0, 9.5, 8, 7, 6 }, home = new[] { 10.0, 8, 7, 5 }, least = 57, most = 0 },
            new Phone { what = "strong, screen stays at 90", chip = "Adreno (TM) 730", screen = "2:90", fight = new[] { 10.5, 9, 8, 7, 6 }, home = new[] { 10.0, 8, 7, 5 }, least = 57, most = 0, obeys = false },
            new Phone { what = "strong, screen of 144", chip = "Adreno (TM) 830", screen = "4:144 1:60 3:120", fight = new[] { 8.0, 7, 6, 5, 4 }, home = new[] { 8.0, 7, 6, 5 }, least = 57, most = 0 },
            new Phone { what = "held back by its processor", chip = "Mali-G68 MC4", screen = "3:120 1:60", fight = new[] { 24.0, 24, 24, 24, 24 }, home = new[] { 12.0, 11, 10, 9 }, least = 39, most = 2 } })
        {
            UnityEngine.PlayerPrefs.d.Clear(); UnityEngine.Screen.width = 2392; UnityEngine.Screen.height = 1080; UnityEngine.Screen.changes = 0; UnityEngine.SystemInfo.graphicsDeviceName = p.chip; T = 0; TorchTag.Pace.CheckList(p.screen); TorchTag.Pace.Set(); if (loud) Console.WriteLine("  " + p.what); double fps = 0, first = 0, menu = 0; int step = 0;
            for (int start = 0; start < 2; start++)
            {
                var s = new TorchTag.AutoSmooth(); typeof(TorchTag.AutoSmooth).GetMethod("Awake", F).Invoke(s, null); typeof(TorchTag.AutoSmooth).GetField("g", F).SetValue(s, new TorchTag.Game()); var R = new Random(3); TorchTag.Pace.Set();
                Func<double, bool, bool, double> Go = (secs, fight, cam) =>
                {
                    double e = T + secs, sum = 0; int n = 0; while (T < e) { double hz = Hz(p, TorchTag.Pace.Asked), ms = (cam || fight ? p.fight[TorchTag.AutoSmooth.Step] : p.home[TorchTag.AutoSmooth.Home]) * (.96 + .08 * R.NextDouble()); int beats = Math.Max((int)Math.Ceiling(ms * hz / 1000 - .02), (int)Math.Ceiling(hz / UnityEngine.Application.targetFrameRate - .05)); double dt = beats / hz; UnityEngine.Time.unscaledDeltaTime = (float)dt; UnityEngine.Time.unscaledTime = (float)T; s.Tick(fight, cam); T += dt; if (T > e - 10) { sum += dt; n++; } } double f = n / sum; if (loud) Console.WriteLine("      " + (fight ? "fight" : cam ? "scan " : "home ") + " " + f.ToString("0") + " fps, step " + TorchTag.AutoSmooth.Step + ", home step " + TorchTag.AutoSmooth.Home + ", " + UnityEngine.Screen.height + " lines, screen " + Hz(p, TorchTag.Pace.Asked).ToString("0") + ", aims at " + TorchTag.Pace.Target); return f;
                };
                Go(15, false, false); Go(6, false, true); double f1 = Go(70, true, true); if (start == 0) first = f1; Go(5, false, false); Go(6, false, true); fps = Go(70, true, true); step = TorchTag.AutoSmooth.Step; menu = Go(12, false, false);
            }
            bool ok = fps >= p.least && step <= p.most; if (!ok) bad++; Console.WriteLine((ok ? "  ok   " : "  FAIL ") + p.what + " (" + p.chip + "): first fight " + first.ToString("0") + ", later " + fps.ToString("0") + " fps at step " + step + ", menus " + menu.ToString("0") + " fps, screen " + Hz(p, TorchTag.Pace.Asked).ToString("0") + ", aims at " + TorchTag.Pace.Target + ", picture size changed " + UnityEngine.Screen.changes + " times");
        }
        Console.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED"); return bad;
    }
}
