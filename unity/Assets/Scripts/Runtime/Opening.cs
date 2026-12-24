// The opening film (StreamingAssets/opening.mp4 and a light copy for weak phones, made with tools/opening): Android plays it over the game while the game loads
// (Plugins/Android/Opening.java). This is the game's side of it: start it, say how far the loading is, say when it may end.
using System;
using UnityEngine;

namespace TorchTag
{
    public static class Opening
    {
        public const string Film = "opening.mp4", Small = "opening_light.mp4"; public const float Hold = 6.50f, White = 7.42f;        // seconds in the film: where it can wait, and from where there is only light (tools/opening/times.py)
        public static readonly Color Light = new Color(1, .957f, .862f); static bool on;
#if UNITY_ANDROID && !UNITY_EDITOR
        public static bool Can => true; static AndroidJavaClass j;
        static AndroidJavaObject Activity() { using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) return up.GetStatic<AndroidJavaObject>("currentActivity"); }
        public static bool Begin()
        {
            try { j = new AndroidJavaClass("com.yuvaraj.roomwars.Opening"); float v = Sfx.I && Sfx.I.musicOn ? Mathf.Clamp01(.25f + .8f * Settings.MusicVol) : 0; using (var a = Activity()) j.CallStatic("play", a, Film, Small, PlayerPrefs.GetInt("rw-film-slow", 0) >= 2, Mathf.RoundToInt(Hold * 1000), Mathf.RoundToInt(White * 1000), Settings.MusicVol < .02f ? 0f : v); on = true; }
            catch (Exception e) { Debug.Log("Room Wars: opening: " + e.Message); on = false; } return on;
        }
        // 1 plays, 2 waits at the name, 3 flies through the door, 4 only light, 5 over or not possible
        public static int State { get { if (!on) return 5; try { return j.CallStatic<int>("state"); } catch (Exception e) { Debug.Log("Room Wars: opening: " + e.Message); on = false; return 5; } } }
        public static string Tell { get { try { return on ? j.CallStatic<string>("tell") : "not here"; } catch { return "?"; } } }
        public static void Part(float p) { if (on) try { j.CallStatic("part", p); } catch { on = false; } }
        public static void Ready() { if (on) try { j.CallStatic("ready"); } catch { on = false; } }
        public static void Close() { if (!on) return; on = false; try { int s = PlayerPrefs.GetInt("rw-film-slow", 0); if (s < 2) PlayerPrefs.SetInt("rw-film-slow", j.CallStatic<bool>("slow") ? s + 1 : 0); j.CallStatic("close"); } catch (Exception e) { Debug.Log("Room Wars: opening: " + e.Message); } }
        // the sound output must never keep the game waiting (Plugins/Android/SoundGuard.java); how often it had to help
        public static int Freed { get { try { using (var g = new AndroidJavaClass("com.yuvaraj.roomwars.SoundGuard")) return g.CallStatic<int>("helped"); } catch { return -1; } } }
        public static void GuardSound() { try { using (var g = new AndroidJavaClass("com.yuvaraj.roomwars.SoundGuard")) using (var a = Activity()) g.CallStatic("watch", a); } catch (Exception e) { Debug.Log("Room Wars: sound guard: " + e.Message); } }
#else
        public static bool Can => false; public static bool Begin() => on = false; public static int State => 5; public static string Tell => "not here"; public static void Part(float p) { } public static void Ready() { } public static void Close() { } public static void GuardSound() { } public static int Freed => 0;
#endif
    }
}
