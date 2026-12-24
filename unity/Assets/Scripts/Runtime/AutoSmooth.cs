// Keeps a fight smooth by itself. If the frame rate stays clearly under the target for a few seconds, the picture gets one
// step lighter: 1 no cast shadows (the soft spot under every robot stays; on a Mali-G615 this was what helped), 2 a few fewer
// pixels and ARCore only says how bright the room is, 3 no softened edges and no real furniture in front of robots, 4 a smaller
// picture. If even the last step isn't enough, the best-looking step that ran almost as
// fast as the best one is kept, so no phone loses picture for nothing. Remembered for the next fight. A new phone starts at
// a step that fits its graphics chip, so the first fight is smooth too (0.9.39). The home screen and the films have steps of their
// own: 1 a few fewer pixels, 2 simpler shadows, 3 a smaller picture and no shadows.
using UnityEngine;

namespace TorchTag
{
    public class AutoSmooth : MonoBehaviour
    {
        public static AutoSmooth I; public static int Step { get => PlayerPrefs.GetInt("rw-auto", 0); private set => PlayerPrefs.SetInt("rw-auto", value); }
        public static int Home { get => PlayerPrefs.GetInt("rw-auto-home", 0); private set => PlayerPrefs.SetInt("rw-auto-home", value); } float homeT, homeQuiet = 5, homeSlow; int homeN; public float HomeFps { get; private set; }
        // every step was tried on this phone: nothing more to find
        static bool Done { get => PlayerPrefs.GetInt("rw-auto-done", 0) == 1; set => PlayerPrefs.SetInt("rw-auto-done", value ? 1 : 0); }
        int w0, h0, used = -1, frames, judged, paint;       // paint: letters are painted for the new picture size, a few pictures after it changed
        float t, slow, quiet, sum; bool fight, low, judge, enough; readonly float[] ran = new float[5]; public float Fps { get; private set; }          // enough: nothing more to try in this fight
        const int Kind = 3;                                   // raised when the game's own load has changed a lot: what a phone could not do before is tried again
        Game g; void Awake() { I = this; g = GetComponent<Game>(); if (PlayerPrefs.GetInt("rw-auto-kind", 1) != Kind) { PlayerPrefs.SetInt("rw-auto-kind", Kind); Done = false; int k = Guess(SystemInfo.graphicsDeviceName); Step = k; Home = Mathf.Max(0, k - 1); PlayerPrefs.SetInt("rw-even45", 0); PlayerPrefs.DeleteKey("sd-step"); PlayerPrefs.DeleteKey("sd-rate-cap"); PlayerPrefs.DeleteKey("sd-done"); } w0 = Mathf.Max(Screen.width, Screen.height); h0 = Mathf.Min(Screen.width, Screen.height); }
        // where a phone starts, by the name of its graphics chip (how many times it can paint the screen, very roughly): 0 strong .. 3 weak
        public static int Guess(string chip)
        {
            chip = chip ?? ""; int No(string s, int from) { int i = from; while (i < s.Length && !char.IsDigit(s[i])) i++; int v = 0; while (i < s.Length && char.IsDigit(s[i]) && v < 100000) v = v * 10 + s[i++] - '0'; return v; }
            if (chip.Contains("Adreno")) { int a = No(chip, chip.IndexOf("Adreno", System.StringComparison.Ordinal)); return a >= 800 ? a < 820 ? 1 : 0 : a >= 725 ? a == 732 ? 1 : 0 : a >= 720 ? 1 : a >= 700 ? 2 : a >= 650 && a < 680 || a == 640 ? 0 : a == 630 || a == 680 || a == 690 ? 1 : a >= 620 ? 2 : 3; }
            if (chip.Contains("Mali") || chip.Contains("Immortalis"))
            {
                int k = chip.IndexOf("-G", System.StringComparison.Ordinal), mc = chip.IndexOf("MC", System.StringComparison.Ordinal); if (mc < 0) mc = chip.IndexOf("MP", System.StringComparison.Ordinal); int g = k < 0 ? 0 : No(chip, k), n = mc < 0 ? 0 : No(chip, mc); if (g == 0) return 3; if (n == 0) return g >= 700 ? 0 : g >= 600 ? 2 : g >= 76 && g < 100 ? 1 : 3;
                float one = g >= 720 ? 2.9f : g >= 715 ? 2.6f : g >= 700 ? 2.3f : g >= 615 ? 2.6f : g >= 600 ? 2.3f : g >= 77 ? 1.3f : g >= 76 ? 1.2f : g >= 71 ? .8f : g >= 57 ? 1 : .6f, all = one * n; return all < 2.5f ? 3 : all < 6 ? 2 : all < 10 ? 1 : 0;
            }
            if (chip.Contains("Xclipse")) return No(chip, 0) >= 900 ? 0 : 1; if (chip.Contains("PowerVR")) return chip.Contains("DXT") ? 0 : 3; return 1;
        }
        // the player chose a quality: start over from there. (SMOOTH: from what suits this phone)
        public static void Again() { int k = Settings.Quality == 0 ? Guess(SystemInfo.graphicsDeviceName) : 0; Step = k; Home = Mathf.Max(0, k - 1); Done = false; if (I) { I.used = -1; I.slow = 0; I.judge = false; I.homeSlow = 0; if (!Application.isEditor) I.Apply(); } }
        public static bool NoDepth => I && Step >= 3;                       // real furniture in front of robots
        public static bool NoShadows => I && (I.low || I.fight) && Step >= 1;
        // the person finder rests longer between two looks
        public static float Ease => !I || !I.fight || Step < 1 ? 1 : Step < 3 ? 1.2f : 1.5f;
        // light: the phone's camera is on. The picture changes its size while the floor is looked for, not in the first second of the fight and not in a pause: that takes a tenth of a second
        public void Tick(bool playing, bool light)
        {
            if (Application.isEditor) return; if (paint > 0 && --paint == 0) { var h = GetComponent<Hud>(); if (h) h.WarmText(); } if (light != low) { low = light; if (light) { enough = false; Pace.Set(); } Apply(); } else if (used == -1) Apply(); if (playing != fight) { fight = playing; quiet = 3; slow = 0; frames = 0; t = 0; judge = false; Apply(); } if (!low && !fight) { Rest(); return; } homeQuiet = 3; if (!fight) return; float dt = Time.unscaledDeltaTime; if (dt > .5f) { quiet = 1.5f; frames = 0; t = 0; return; } if (quiet > 0) { quiet -= dt; return; }
            t += dt; frames++; if (t < 1) return; Fps = frames / t; t = 0; frames = 0; float want = Pace.Want;
            if (Done || enough) return; bool ok = Fps >= want * .9f;
            if (!judge) { slow = ok ? Mathf.Max(0, slow - .5f) : slow + 1; sum = slow <= 1 ? Fps : sum + Fps; if (slow < 3) return; ran[Step] = sum / slow; if (Step >= 4) { Choose(); return; } To(Step + 1); return; }
            // three seconds of the new step
            sum += Fps; if (++judged < 3) return; ran[Step] = sum / judged; judge = false; slow = 0; if (ran[Step] >= want * .93f) return; if (Step < 4) To(Step + 1); else Choose();
        }
        // the home screen, the menus, the films
        void Rest()
        {
            float dt = Time.unscaledDeltaTime; if (dt > .25f) { homeQuiet = 1.5f; homeT = 0; homeN = 0; return; } if (homeQuiet > 0) { homeQuiet -= dt; homeT = 0; homeN = 0; return; }
            homeT += dt; homeN++; if (homeT < 1) return; float f = homeN / homeT; homeT = 0; homeN = 0; HomeFps = HomeFps <= 0 ? f : Mathf.Lerp(HomeFps, f, .3f); homeSlow = f < Pace.Want * .85f ? homeSlow + 1 : Mathf.Max(0, homeSlow - .5f); if (homeSlow < 3 || Home >= 3) return;
            Home++; homeSlow = 0; homeQuiet = 2.5f; used = -1; PlayerPrefs.Save(); Apply(); Debug.Log("Room Wars: lighter home screen, step " + Home + " (" + f.ToString("0") + " fps)");
        }
        // the settings were put on anew: the next picture brings back what this phone needs
        public void Refresh() { used = -1; }
        void To(int s) { sum = 0; judged = 0; judge = true; slow = 0; quiet = 2.5f; Step = s; PlayerPrefs.Save(); Apply(); Debug.Log("Room Wars: smoother picture, step " + s + " (" + Fps.ToString("0") + " fps)"); }
        void Choose()
        {
            float best = 0; foreach (float f in ran) best = Mathf.Max(best, f); int s = 0; while (s < 4 && (ran[s] <= 0 || ran[s] < best * .94f)) s++; judge = false; slow = 0; quiet = 2; Step = s; Done = true; if (best < Pace.Want * .83f && Pace.TryEven()) { Step = Mathf.Max(s, Guess(SystemInfo.graphicsDeviceName)); Done = false; enough = true; for (int i = 0; i < ran.Length; i++) ran[i] = 0; } PlayerPrefs.Save(); Apply(); Debug.Log("Room Wars: picture stays at step " + s + " (" + ran[s].ToString("0") + " of " + best.ToString("0") + " fps)");
        }
        void Apply()
        {
            int s = low || fight ? Step : 0; int mark = low || fight ? s : 100 + Home; if (mark == used) return; used = mark; bool rest = !low && !fight; int tall = rest ? Home < 1 ? h0 : Mathf.Min(h0, Home < 3 ? 900 : 740) : s < 2 ? h0 : s < 4 ? Mathf.Min(h0, 900) : Mathf.Min(h0, 740); if (Mathf.Abs(Mathf.Min(Screen.width, Screen.height) - tall) > 4) { float k = tall / (float)h0; Screen.SetResolution(Mathf.RoundToInt(w0 * k / 2) * 2, Mathf.RoundToInt(h0 * k / 2) * 2, true); paint = 4; }
            QualitySettings.antiAliasing = s >= 3 ? 0 : Settings.Quality == 0 || s > 0 || rest && Home > 0 ? 2 : 4; if (g && g.Stage && g.Stage.On) g.Stage.Lamps(); else if (!rest && Settings.Floor) Settings.Floor.ShadowsAgain(); if (!rest && Settings.Floor && g) Settings.Floor.AskFor(Step < 2 && !(g.Mp && g.Mp.Active));
        }
    }
}
