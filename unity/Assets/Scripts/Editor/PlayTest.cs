// Lets a robot player (AutoPlay) play the whole game in the editor before a release: every mission, survival, training
// and a squad game. Fails the check when a mission can't be won or the game's code throws an error.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TorchTag.EditorTools
{
    public static class PlayTest
    {
        static double t0; static bool begun, over;
        public static void Begin(string scene, int code)
        {
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            t0 = EditorApplication.timeSinceStartup; AutoPlay.Listen();
            EditorApplication.update += () =>
            {
                if (over) return; if (AutoPlay.Dead != null) { over = true; Debug.Log("[PlayTest] the robot player stopped: " + AutoPlay.Dead); EditorApplication.Exit(1); return; }
                if (EditorApplication.timeSinceStartup - t0 > 1500) { over = true; Debug.LogError("[PlayTest] took too long"); EditorApplication.Exit(1); return; }
                if (begun || !Application.isPlaying) { if (begun) EditorApplication.QueuePlayerLoopUpdate(); return; }
                begun = true; string to = Path.GetFullPath(Path.Combine(Application.dataPath, "../../build/studio")); Directory.CreateDirectory(to);
                var a = new GameObject("AutoPlay").AddComponent<AutoPlay>(); a.dir = to; a.done = ok => { over = true; Debug.Log("[PlayTest] finished in " + (int)(EditorApplication.timeSinceStartup - t0) + " s: " + (ok ? "OK" : "PROBLEMS")); EditorApplication.Exit(code != 0 || !ok ? 1 : 0); };
            };
            EditorApplication.EnterPlaymode();
        }
    }
}
