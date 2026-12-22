// Keeps a fight smooth by itself. If the frame rate stays clearly under the target for a few seconds, the picture gets one
// step lighter (first a few fewer pixels, then softer edges off, then shadows and a few looks for people less, then a smaller
// picture), until it is smooth. If even the last step isn't enough, the lightest-looking step that ran almost as fast as the
// best one is kept, so no phone loses picture for nothing. Remembered for the next fight. Menus always run at full sharpness.
using UnityEngine;

namespace TorchTag
{
    public class AutoSmooth : MonoBehaviour
    {
        public static AutoSmooth I; public static int Step { get => PlayerPrefs.GetInt("rw-auto", 0); private set => PlayerPrefs.SetInt("rw-auto", value); }
        // every step was tried on this phone: nothing more to find
        static bool Done { get => PlayerPrefs.GetInt("rw-auto-done", 0) == 1; set => PlayerPrefs.SetInt("rw-auto-done", value ? 1 : 0); }
        int w0, h0, used = -1, frames, judged, paint;       // paint: letters are painted for the new picture size, a few pictures after it changed
         float t, slow, quiet, sum; bool fight, judge; readonly float[] ran = new float[5]; public float Fps { get; private set; }
        void Awake() { I = this; w0 = Mathf.Max(Screen.width, Screen.height); h0 = Mathf.Min(Screen.width, Screen.height); }
        // the player chose a quality: start over from there
        public static void Again() { Step = 0; Done = false; if (I) { I.used = -1; I.slow = 0; I.judge = false; } }
        public static bool FewerLooks => I && I.fight && Step >= 3;
        public void Tick(bool playing)
        {
            if (Application.isEditor) return; if (paint > 0 && --paint == 0) { var h = GetComponent<Hud>(); if (h) h.WarmText(); } if (playing != fight) { fight = playing; quiet = 3; slow = 0; frames = 0; t = 0; judge = false; Apply(); } if (!fight) return; float dt = Time.unscaledDeltaTime; if (dt > .5f) { quiet = 1.5f; frames = 0; t = 0; return; } if (quiet > 0) { quiet -= dt; return; }
            t += dt; frames++; if (t < 1) return; Fps = frames / t; t = 0; frames = 0; float want = Settings.Fps;
            if (Done) return; bool ok = Fps >= want * .82f;
            if (!judge) { slow = ok ? Mathf.Max(0, slow - .5f) : slow + 1; sum = slow <= 1 ? Fps : sum + Fps; if (slow < 4) return; ran[Step] = sum / slow; if (Step >= 4) { Choose(); return; } To(Step + 1); return; }
            // four seconds of the new step
            sum += Fps; if (++judged < 4) return; ran[Step] = sum / judged; judge = false; slow = 0; if (ran[Step] >= want * .88f) return; if (Step < 4) To(Step + 1); else Choose();
        }
        void To(int s) { sum = 0; judged = 0; judge = true; slow = 0; quiet = 2.5f; Step = s; PlayerPrefs.Save(); Apply(); Debug.Log("Room Wars: smoother picture, step " + s + " (" + Fps.ToString("0") + " fps)"); }
        void Choose()
        {
            float best = 0; foreach (float f in ran) best = Mathf.Max(best, f); int s = 0; while (s < 4 && (ran[s] <= 0 || ran[s] < best * .94f)) s++; judge = false; slow = 0; quiet = 2; Step = s; Done = true; PlayerPrefs.Save(); Apply(); Debug.Log("Room Wars: picture stays at step " + s + " (" + ran[s].ToString("0") + " of " + best.ToString("0") + " fps)");
        }
        void Apply()
        {
            int s = fight ? Step : 0; if (s == used) return; used = s; int tall = s == 0 ? h0 : s < 4 ? Mathf.Min(h0, 900) : Mathf.Min(h0, 740); if (Mathf.Abs(Mathf.Min(Screen.width, Screen.height) - tall) > 4) { float k = tall / (float)h0; Screen.SetResolution(Mathf.RoundToInt(w0 * k / 2) * 2, Mathf.RoundToInt(h0 * k / 2) * 2, true); if (fight) paint = 4; }
            QualitySettings.antiAliasing = s >= 2 ? 0 : Settings.Quality == 0 ? 2 : 4; if (s >= 3) QualitySettings.shadows = ShadowQuality.Disable; else if (fight && Settings.Floor) Settings.Floor.ShadowsAgain();
        }
    }
}
