// Player settings (saved on the phone) and how they are applied: graphics quality, frame rate, sound and music volume,
// vibration, aim assist, fire controls, left-handed layout and crosshair colour.
using UnityEngine;

namespace TorchTag
{
    public static class Settings
    {
        public static int Quality { get => PlayerPrefs.GetInt("rw-quality", 0); set { PlayerPrefs.SetInt("rw-quality", value); Apply(); AutoSmooth.Again(); } }     // 0 smooth, 1 balanced, 2 ultra
        public static int Fps { get => PlayerPrefs.GetInt("rw-fps", 60); set { PlayerPrefs.SetInt("rw-fps", value); Pace.Again(); Apply(); AutoSmooth.Again(); } }
        public static bool ShowFps { get => PlayerPrefs.GetInt("tt-fps", 0) == 1; set => PlayerPrefs.SetInt("tt-fps", value ? 1 : 0); }
        public static float SoundVol { get => PlayerPrefs.GetFloat("rw-svol", 1); set { PlayerPrefs.SetFloat("rw-svol", value); Apply(); } }
        public static float MusicVol { get => PlayerPrefs.GetFloat("rw-mvol", .55f); set { PlayerPrefs.SetFloat("rw-mvol", value); Apply(); } }
        public static float VoiceVol { get => PlayerPrefs.GetFloat("rw-vvol", 1); set { PlayerPrefs.SetFloat("rw-vvol", value); Apply(); } }
        public static float Bright { get => PlayerPrefs.GetFloat("rw-bright", .43f); set { PlayerPrefs.SetFloat("rw-bright", value); SdStreet.Bright(); } }        // SEVEN DOORS: 0 dark .. 1 very bright
        public static bool Vibration { get => PlayerPrefs.GetInt("rw-vib", 1) == 1; set { PlayerPrefs.SetInt("rw-vib", value ? 1 : 0); Apply(); } }
        public static bool AimAssist { get => PlayerPrefs.GetInt("rw-assist", 1) == 1; set => PlayerPrefs.SetInt("rw-assist", value ? 1 : 0); }
        public static bool CameraLock { get => PlayerPrefs.GetInt("rw-lock", 1) == 1; set => PlayerPrefs.SetInt("rw-lock", value ? 1 : 0); }   // multiplayer: find people in the camera picture
        public static bool Steady { get => PlayerPrefs.GetInt("rw-steady", 1) == 1; set => PlayerPrefs.SetInt("rw-steady", value ? 1 : 0); }           // the room moves on between two camera pictures (SteadyView)
        public static int Controls { get => PlayerPrefs.GetInt("rw-ctrl", 1); set => PlayerPrefs.SetInt("rw-ctrl", value); }                // 0 split screen, 1 buttons (what a new player has)
        public static bool LeftHanded { get => PlayerPrefs.GetInt("rw-left", 0) == 1; set => PlayerPrefs.SetInt("rw-left", value ? 1 : 0); }
        public static int Crosshair { get => PlayerPrefs.GetInt("rw-cross", 0); set => PlayerPrefs.SetInt("rw-cross", value); }
        public static readonly Color[] CrossColors = { Color.white, new Color(.35f, 1f, .45f), new Color(1f, .3f, .35f), new Color(.3f, .9f, 1f), new Color(1f, .82f, .2f) };
        public static readonly string[] CrossNames = { "WHITE", "GREEN", "RED", "CYAN", "YELLOW" };
        public static Color CrossColor => CrossColors[Mathf.Clamp(Crosshair, 0, CrossColors.Length - 1)];

        public static ARFloor Floor;

        // the whole look and speed of the game follows these; called at start and whenever a setting changes
        public static void Apply()
        {
            // 60 fps: render the gun, hands and robots at 60 even when the camera feed comes in at 30
            Pace.Set();
            QualitySettings.vSyncCount = 0;
            int q = Quality;
            if (AutoSmooth.I && !Application.isEditor) AutoSmooth.I.Refresh(); else QualitySettings.antiAliasing = q == 0 ? 2 : 4;          // (AutoSmooth may have taken it away: a new volume must not bring it back)
            QualitySettings.pixelLightCount = q == 0 ? 1 : 2;
            QualitySettings.shadowResolution = q == 2 ? ShadowResolution.High : ShadowResolution.Medium;
            if (Floor) Floor.SetQuality(q);
            TT.HapticsOn = Vibration;
            if (Sfx.I) { Sfx.I.sfxVol = SoundVol; Sfx.I.musVol = MusicVol; Sfx.I.voiVol = VoiceVol; Sfx.I.ApplyVolumes(); }
        }
    }
}
