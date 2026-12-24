// How much work one picture of the game is: for the game's own thread, and for the thread that hands the drawing to the graphics
// chip. Android 13 and newer is told both numbers after every picture (performance hints), so it keeps the cores just fast enough
// for an even game instead of finding out too late that a picture was late. The numbers, the heat and the battery saver also stand
// in the test report: they show why a phone is not smooth.
using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace TorchTag
{
    [DefaultExecutionOrder(-32000)]                 // the very first script of a picture
    public class PhoneWork : MonoBehaviour
    {
        static PhoneWork I; Game g; double from, drawn = -1; int drawer = -1, heat = -1, heatMost = -1; int[] drawers = new int[0]; bool saver, fight; float heatAt, hintAt, nowMain, nowDraw; int hints; static string said = "";
        static readonly int[] mainMs = new int[101], drawMs = new int[101], cpuMs = new int[101]; double cpu0 = -1;          // half milliseconds
        int openFor; public static int HeatNow => I ? I.heat : -1; public static float Main { get; private set; } public static float Draw { get; private set; }

        // how long the game's own thread has worked so far (ms), -1: not known
        public static double Worked => I ? Cpu(I.Me) : -1;
        public static void Make(Game game) { if (I) return; I = game.gameObject.AddComponent<PhoneWork>(); I.g = game; }
        IEnumerator Start()
        {
            Find(); var end = new WaitForEndOfFrame(); while (true) { yield return end; Done(); }
        }
        void OnDestroy() { Close(); if (I == this) I = null; }
        void OnApplicationPause(bool p) { if (p) Close(); }
        // the longest piece of a picture's work, and the numbers of the picture before this one: a late picture is noticed one picture later
        static double markAt; static float top; static string topName = ""; static float wasMain, wasDraw, wasTop; static string wasName = "";
        public static void Mark(string what) { double t = Time.realtimeSinceStartupAsDouble; float d = (float)(t - markAt) * 1000; markAt = t; if (d > top) { top = d; topName = what; } }
        public static string Late => wasMain <= 0 ? "" : ", main thread " + Mathf.RoundToInt(wasMain) + (wasTop > 3 ? " (" + wasName + " " + Mathf.RoundToInt(wasTop) + ")" : "") + ", drawing " + Mathf.RoundToInt(wasDraw);
        void Update()
        {
            from = Time.realtimeSinceStartupAsDouble; cpu0 = fight ? Cpu(Me) : -1; wasMain = nowMain; wasDraw = nowDraw; wasTop = top; wasName = topName; nowMain = nowDraw = top = 0; markAt = from; bool on = g && (g.Fighting || g.Doors && g.Doors.Live); if (on != fight) { fight = on; drawn = -1; openFor = Pace.Target; if (on) { Busiest(); Open(); } else Close(); } else if (on && openFor != Pace.Target) { openFor = Pace.Target; Close(); Open(); }
            if (on && Time.unscaledTime - heatAt > 6) { heatAt = Time.unscaledTime; heat = Heat(); heatMost = Mathf.Max(heatMost, heat); }
        }
        // the helpers of the graphics driver carry the drawing thread's name too, and do nothing (five of them in Android 14 on an ARM computer:
        // 0.9.41 took an idle one). The one that has worked most is it
        void Busiest() { double top = 0; foreach (int t in drawers) { double c = Cpu(t); if (c > top) { top = c; drawer = t; } } }
        // everything is handed over: the rest of the picture's time is waiting
        void Done()
        {
            if (!fight) return; TT.Step("drawing list"); float m = (float)(Time.realtimeSinceStartupAsDouble - from) * 1000, d = 0; double c = Cpu(drawer); if (drawn >= 0 && c >= 0) d = Mathf.Clamp((float)(c - drawn), 0, 100); drawn = c; nowMain = m; nowDraw = d; if (m > 200) return; { double e = Cpu(Me); if (cpu0 >= 0 && e >= 0) cpuMs[Mathf.Clamp((int)((e - cpu0) * 2), 0, 100)]++; }
            Main = Mathf.Lerp(Main, m, .03f); Draw = Mathf.Lerp(Draw, d, .03f); mainMs[Mathf.Min(100, (int)(m * 2))]++; drawMs[Mathf.Min(100, (int)(d * 2))]++; Tell(Mathf.Max(m, d));
        }
        static int Part(int[] a, float part) { int n = 0, c = 0; foreach (int x in a) n += x; for (int i = 0; i < a.Length; i++) { c += a[i]; if (n > 0 && c >= n * part) return i; } return 0; }
        public static void Begin()
        {
            Array.Clear(mainMs, 0, mainMs.Length); Array.Clear(drawMs, 0, drawMs.Length); Array.Clear(cpuMs, 0, cpuMs.Length); if (!I) return; I.heatMost = -1; I.heatAt = 0; I.saver = Saving();
            if (I.saver) { I.hints++; I.hintAt = Time.unscaledTime; }
        }
        // while the floor is looked for, the first two games. Null: nothing to say
        public static bool Saver { get { if (!I) return false; I.saver = Saving(); return I.saver; } }
        public static string Hint => I && I.saver && I.hints < 3 && Time.unscaledTime - I.hintAt < 5 ? "BATTERY SAVER IS ON  \u00b7  SWITCH IT OFF FOR A SMOOTH GAME" : null;
        public static string Info => "main thread " + (Part(mainMs, .5f) * .5f).ToString("0.0") + " ms (worst 5%: " + (Part(mainMs, .95f) * .5f).ToString("0.0") + "), of it real work " + (Part(cpuMs, .5f) * .5f).ToString("0.0") + " ms (worst 5%: " + (Part(cpuMs, .95f) * .5f).ToString("0.0") + "), drawing thread " + (Part(drawMs, .5f) * .5f).ToString("0.0") + " ms (worst 5%: " + (Part(drawMs, .95f) * .5f).ToString("0.0") + "). " + (said.Length > 0 ? said + ". " : "") + (I ? "Heat " + (I.heatMost < 0 ? "not known" : I.heatMost + " of 6") + ", battery saver " + (I.saver ? "ON" : "off") : "") + ". Beat: " + Pace.Info;

#if UNITY_ANDROID && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential)] struct Span { public long s, ns; }
        [DllImport("c")] static extern int clock_gettime(int clock, out Span t);
        [DllImport("c")] static extern int gettid();
        [DllImport("android")] static extern IntPtr APerformanceHint_getManager();
        [DllImport("android")] static extern IntPtr APerformanceHint_createSession(IntPtr manager, int[] threads, UIntPtr n, long target);
        [DllImport("android")] static extern int APerformanceHint_reportActualWorkDuration(IntPtr session, long ns);
        [DllImport("android")] static extern void APerformanceHint_closeSession(IntPtr session);
        IntPtr session; int me; int Me => me; bool can; static AndroidJavaObject power; static int sdk;
        // how long a thread of this app has worked so far (ms)
        static double Cpu(int thread) { if (thread <= 0) return -1; try { return clock_gettime((~thread << 3) | 6, out var t) == 0 ? t.s * 1000.0 + t.ns * 1e-6 : -1; } catch { return -1; } }
        void Find()
        {
            try { me = gettid(); var all = new System.Collections.Generic.List<int>(); foreach (var d in Directory.GetDirectories("/proc/self/task")) { string n = ""; try { n = File.ReadAllText(d + "/comm").Trim(); } catch { } if (n.StartsWith("UnityGfxDevice", StringComparison.Ordinal) && int.TryParse(Path.GetFileName(d), out int id)) all.Add(id); } drawers = all.ToArray(); Busiest(); } catch (Exception e) { Debug.Log("Room Wars: threads: " + e.Message); }
            try
            {
                using (var v = new AndroidJavaClass("android.os.Build$VERSION")) sdk = v.GetStatic<int>("SDK_INT"); can = sdk >= 33;
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var act = up.GetStatic<AndroidJavaObject>("currentActivity")) power = act.Call<AndroidJavaObject>("getSystemService", "power");
            }
            catch (Exception e) { Debug.Log("Room Wars: power: " + e.Message); }
        }
        void Open()
        {
            if (!can || session != IntPtr.Zero) return;
            try
            {
                var m = APerformanceHint_getManager(); if (m == IntPtr.Zero) { can = false; said = "Android takes no hints"; return; }
                var t = drawer > 0 ? new[] { me, drawer } : new[] { me }; session = APerformanceHint_createSession(m, t, (UIntPtr)(uint)t.Length, (long)(1e9 / Mathf.Max(30, Pace.Target) * .72)); if (session == IntPtr.Zero) { can = false; said = "Android takes no hints"; } else said = "Android gets hints";
            }
            catch (Exception e) { can = false; session = IntPtr.Zero; said = "no hints: " + e.GetType().Name; }
        }
        void Tell(float ms) { if (session == IntPtr.Zero || ms <= 0) return; if (APerformanceHint_reportActualWorkDuration(session, (long)(ms * 1e6f)) != 0 && ++failed > 60) { said = "hints refused"; can = false; Close(); } } int failed;
        void Close() { if (session == IntPtr.Zero) return; var s = session; session = IntPtr.Zero; try { APerformanceHint_closeSession(s); } catch { } }
        static int Heat() { if (power == null || sdk < 29) return -1; try { return power.Call<int>("getCurrentThermalStatus"); } catch { return -1; } }
        static bool Saving() { try { return power != null && power.Call<bool>("isPowerSaveMode"); } catch { return false; } }
#else
        int Me => -1; static double Cpu(int thread) => -1; void Find() { } void Open() { } void Tell(float ms) { } void Close() { } static int Heat() => -1; static bool Saving() => false;
#endif
    }
}
