// Keeps a fight smooth by itself. If the frame rate stays clearly under the target for a few seconds, the picture gets one
// step lighter (first a few fewer pixels, then softer edges off, then shadows, then a smaller picture). The step is
// remembered, so the next fight starts smooth. Menus and the lobby always run at full sharpness.
using UnityEngine;

namespace TorchTag
{
    public class AutoSmooth : MonoBehaviour
    {
        public static AutoSmooth I; public static int Step { get => PlayerPrefs.GetInt("rw-auto", 0); private set => PlayerPrefs.SetInt("rw-auto", value); }
        const int Max = 4; int w0, h0, used = -1, frames; float t, slow, quiet; bool fight; public float Fps { get; private set; }
        void Awake() { I = this; w0 = Mathf.Max(Screen.width, Screen.height); h0 = Mathf.Min(Screen.width, Screen.height); }
        // the player chose a quality: start over from there
        public static void Again() { Step = 0; if (I) { I.used = -1; I.slow = 0; } }
        public static bool FewerLooks => I && I.fight && Step >= 3;
        public void Tick(bool playing)
        {
            if (Application.isEditor) return; if (playing != fight) { fight = playing; quiet = 3; slow = 0; frames = 0; t = 0; Apply(); } if (!fight) return; float dt = Time.unscaledDeltaTime; if (dt > .5f) { quiet = 1.5f; return; } if (quiet > 0) { quiet -= dt; return; }
            t += dt; frames++; if (t < 1) return; Fps = frames / t; t = 0; frames = 0; float want = Settings.Fps; slow = Fps < want * .82f ? slow + 1 : Mathf.Max(0, slow - .5f); if (slow < 4 || Step >= Max) return; slow = 0; quiet = 2.5f; Step++; PlayerPrefs.Save(); Apply(); Debug.Log("Room Wars: smoother picture, step " + Step + " (" + Fps.ToString("0") + " fps)");
        }
        void Apply()
        {
            int s = fight ? Step : 0; if (s == used) return; used = s; int tall = s == 0 ? h0 : s < 4 ? Mathf.Min(h0, 900) : Mathf.Min(h0, 740); if (Mathf.Abs(Mathf.Min(Screen.width, Screen.height) - tall) > 4) { float k = tall / (float)h0; Screen.SetResolution(Mathf.RoundToInt(w0 * k / 2) * 2, Mathf.RoundToInt(h0 * k / 2) * 2, true); }
            QualitySettings.antiAliasing = s >= 2 ? 0 : Settings.Quality == 0 ? 2 : 4; if (s >= 3) QualitySettings.shadows = ShadowQuality.Disable; else if (fight && Settings.Floor) Settings.Floor.ShadowsAgain();
        }
    }
}
