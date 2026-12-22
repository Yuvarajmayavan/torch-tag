// Before every build: read real Gun Studio exports (tools/studiocheck) with the same code the phone uses, put them in the
// hands, and take pictures (build/studio). Throws if a gun doesn't load, so a broken build never reaches players.
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace TorchTag.EditorTools
{
    public static class StudioCheck
    {
        static T Wait<T>(Task<T> t)
        {
            var ctx = SynchronizationContext.Current; MethodInfo exec = null;
            if (ctx != null) exec = ctx.GetType().GetMethod("Exec", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var end = DateTime.UtcNow.AddSeconds(60);
            while (!t.IsCompleted)
            {
                if (DateTime.UtcNow > end) throw new Exception("studio check: loading timed out (context " + (ctx == null ? "none" : ctx.GetType().Name) + ")");
                if (exec != null) exec.Invoke(ctx, null);
                Thread.Sleep(1);
            }
            return t.GetAwaiter().GetResult();
        }

        public static void Run()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../..")), from = Path.Combine(root, "tools/studiocheck"), to = Path.Combine(root, "build/studio");
            var cards = Directory.Exists(from) ? Directory.GetFiles(from, "*.json") : new string[0];
            if (cards.Length == 0) throw new Exception("studio check: no samples in " + from);
            Directory.CreateDirectory(to); ShaderUtil.allowAsyncCompilation = false;
            var game = UnityEngine.Object.FindObjectOfType<Game>();
            var w = game.viewRoot.gameObject.AddComponent<Weapon>();
            w.Init(game, game.cam, game.viewRoot, game.guns, game.matAdd, game.matGlove);
            bool draw = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            Debug.Log("[StudioCheck] graphics " + SystemInfo.graphicsDeviceType + " " + SystemInfo.graphicsDeviceName);
            foreach (var j in cards)
            {
                var c = JsonUtility.FromJson<MyGuns.Card>(File.ReadAllText(j)); c.id = Path.GetFileNameWithoutExtension(j);
                int before = w.Count;
                if (!Wait(MyGuns.Fit(w, c, File.ReadAllBytes(Path.ChangeExtension(j, ".glb")))) || w.Count != before + 1) throw new Exception("studio check: " + c.id + " did not load");
                int i = w.Count - 1; Debug.Log("[StudioCheck] " + c.id + ": " + w.CheckInfo(i));
                if (!w.CheckInfo(i).Contains("magazine moves")) throw new Exception("studio check: " + c.id + " lost its magazine");
                if (!draw) continue;
                Shot(game, w, i, 0, Path.Combine(to, c.id + "_hip.png")); Shot(game, w, i, 1, Path.Combine(to, c.id + "_aim.png")); Shot(game, w, i, -1, Path.Combine(to, c.id + "_side.png"));
            }
            if (draw)
            {
                // the built-in guns in the hands, and the home screen at a phone's shape
                foreach (var id in new[] { "smg", "spectre", "rifle", "burst", "dmr", "lmg", "shotgun", "riot", "sniper", "goliath" })
                    for (int i = 0; i < w.Count; i++) if (w.IdOf(i) == id) { Shot(game, w, i, 0, Path.Combine(to, id + "_hip.png")); Shot(game, w, i, 1, Path.Combine(to, id + "_aim.png")); Shot(game, w, i, -1, Path.Combine(to, id + "_side.png")); }
                foreach (var i in new[] { 0, 4, 8, w.Count - 1 }) if (i < w.Count) Home(game, w, i, Path.Combine(to, "home_" + i + ".png"));
            }
            Debug.Log("[StudioCheck] ok, " + cards.Length + " guns, pictures " + draw);
        }

        static void Home(Game g, Weapon w, int i, string file)
        {
            const int W = 1600, H = 720;
            var cam = g.viewCam; var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.nearClipPlane = .01f;
            g.CheckHome(true, W / (float)H); w.CheckHome(i); cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply();
            File.WriteAllBytes(file, t.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; w.CheckHomeEnd(); g.CheckHome(false, 1);
            UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
        }

        static void Shot(Game g, Weapon w, int i, int how, string file)
        {
            var h = w.CheckPose(i, Mathf.Max(0, how));
            var cam = g.viewCam; var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .69f, .72f); cam.targetTexture = rt; cam.fieldOfView = 48; cam.nearClipPlane = .01f; cam.farClipPlane = 10;
            var ct = cam.transform; var p0 = ct.position; var r0 = ct.rotation; var hp = h.localPosition;
            if (how < 0) { h.localPosition = Vector3.zero; h.localRotation = Quaternion.Euler(0, -90, 0); h.localPosition = new Vector3(.15f, .05f, 1.25f); }
            cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
            File.WriteAllBytes(file, t.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; h.localPosition = hp; ct.SetPositionAndRotation(p0, r0);
            UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
        }
    }
}
