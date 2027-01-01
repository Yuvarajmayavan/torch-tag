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
                foreach (var i in new[] { 4, 0, 8, 10, 7, w.Count - 1 }) foreach (var r in new[] { .08f, .2f, .5f, .61f, .69f, .83f }) if (i < w.Count) { w.CheckReload(i, r, r != .2f); Snap(game, Path.Combine(to, "reload_" + i + "_" + Mathf.RoundToInt(r * 100) + ".png"), 1066, 480, ViewSync.GunFov); }
                w.CheckIdle(0, 5); Things(game, Path.Combine(to, "room.png"));
                try { Poses(game, w, to); } catch (Exception e) { Debug.LogError("[StudioCheck] poses: " + e); }
                People(game, w, to);
                Screens(game, w, to);
            }
            Debug.Log("[StudioCheck] ok, " + cards.Length + " guns, pictures " + draw);
        }

        static void Save(RenderTexture rt, string file) { RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); File.WriteAllBytes(file, t.EncodeToPNG()); RenderTexture.active = null; UnityEngine.Object.DestroyImmediate(t); }
        static void Snap(Game g, string file, int W, int H, float fov)
        {
            var cam = g.viewCam; var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .69f, .72f); cam.nearClipPlane = .01f; cam.farClipPlane = 4; cam.projectionMatrix = Matrix4x4.Perspective(fov, W / (float)H, .01f, 4); cam.Render(); Save(rt, file); cam.targetTexture = null; cam.ResetProjectionMatrix(); UnityEngine.Object.DestroyImmediate(rt);
        }
        // a wall with every kind of mark, a gate, a core, the uplink circle and some wreckage
        static void Things(Game g, string file)
        {
            var root = new GameObject("things"); var fx = root.AddComponent<Fx>(); fx.matAdd = g.matAdd; fx.matAlpha = g.matAlpha; fx.matParticle = g.matParticle; fx.Init(g.cam); fx.bitMat = new Material(g.matGun); fx.RoomLight(1);
            var ct = g.cam.transform; ct.SetPositionAndRotation(new Vector3(0, 1.5f, 0), Quaternion.identity); var wall = GameObject.CreatePrimitive(PrimitiveType.Quad); wall.transform.SetParent(root.transform); wall.transform.position = new Vector3(0, 1.5f, 4); wall.transform.localScale = new Vector3(12, 5, 1); var wm = new Material(Shader.Find("Unlit/Color")) { color = new Color(.66f, .64f, .6f) }; wall.GetComponent<MeshRenderer>().sharedMaterial = wm;
            var fl = GameObject.CreatePrimitive(PrimitiveType.Quad); fl.transform.SetParent(root.transform); fl.transform.position = new Vector3(0, 0, 3); fl.transform.rotation = Quaternion.Euler(90, 0, 0); fl.transform.localScale = new Vector3(14, 10, 1); fl.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = new Color(.4f, .35f, .31f) };
            for (int i = 0; i < 8; i++) fx.AddMark(new Vector3(-1.75f + i * .5f, 2.35f, 3.99f), Vector3.back, null, .42f, (MarkKind)i); fx.CheckCool(); fx.AddMark(new Vector3(1.6f, 1.95f, 3.99f), Vector3.back, null, .42f, MarkKind.Plaster); fx.AddMark(new Vector3(2.1f, 1.95f, 3.99f), Vector3.back, null, .42f, MarkKind.Metal);
            var gate = Gate.Make(g, new Vector3(-1.1f, 0, 3.2f), 200); gate.CheckOpen(); var core = Core.Make(g, new Vector3(.5f, 0, 2.8f)); var circle = Circle.Make(g, new Vector3(1.7f, 0, 2.9f)); circle.k = .5f; circle.CheckLook();
            var cam = g.cam; var rt = new RenderTexture(1600, 720, 24) { antiAliasing = 4 }; var bg = cam.GetComponent<UnityEngine.XR.ARFoundation.ARCameraBackground>(); cam.targetTexture = rt; cam.clearFlags = CameraClearFlags.SolidColor; cam.projectionMatrix = Matrix4x4.Perspective(38, 1600 / 720f, .05f, 50); cam.Render(); Save(rt, file); cam.targetTexture = null; cam.ResetProjectionMatrix();
            foreach (var x in new[] { gate.gameObject, core.gameObject, circle.gameObject, root }) UnityEngine.Object.DestroyImmediate(x); UnityEngine.Object.DestroyImmediate(rt);
        }
        // every screen of the interface at a phone's shape
        static void Screens(Game g, Weapon w, string to)
        {
            const int W = 1800, H = 810; var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; var ui = new GameObject("uiCam").AddComponent<Camera>(); ui.enabled = false; ui.targetTexture = rt; ui.orthographic = true; ui.clearFlags = CameraClearFlags.Depth; ui.cullingMask = 1 << 5; ui.nearClipPlane = .1f; ui.farClipPlane = 50; Canvas cv = null;
            g.CheckHud(w, (name, home) =>
            {
                if (cv == null) { cv = g.Hud.CheckCanvas; cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = ui; cv.planeDistance = 10; }
                if (home || name == "scan") foreach (var cg in cv.GetComponentsInChildren<CanvasGroup>()) { cg.alpha = 1; cg.transform.localScale = Vector3.one; }
                TT.SetLayer(cv.gameObject, 5); var sc = cv.GetComponent<UnityEngine.UI.CanvasScaler>(); sc.enabled = false; sc.enabled = true; cv.scaleFactor = Mathf.Min(W / 2240f, H / 1080f); Canvas.ForceUpdateCanvases();
                var vc = g.viewCam; vc.targetTexture = rt; vc.nearClipPlane = .01f; if (home) { g.CheckHome(true, W / (float)H, g.checkView); w.CheckHome(4); w.CheckHide(g.Hud.CoversGun); } else { g.CheckHome(false, 1); vc.clearFlags = CameraClearFlags.SolidColor; vc.backgroundColor = new Color(.42f, .45f, .47f); vc.projectionMatrix = Matrix4x4.Perspective(ViewSync.GunFov, W / (float)H, .01f, 4); }
                vc.Render(); vc.targetTexture = null; vc.ResetProjectionMatrix(); if (home) w.CheckHomeEnd(); ui.Render(); Save(rt, Path.Combine(to, "ui_" + name + ".png"));
            });
            UnityEngine.Object.DestroyImmediate(ui.gameObject);
        }
        // the people: everybody alone and close up, a test face on three of them, the whole crew in the lobby, a talking mouth
        static void People(Game g, Weapon w, string to)
        {
            const int W = 1600, H = 720; w.SetPreview(true); w.CheckHide(true); FacePic face = null; var fp = Path.GetFullPath(Path.Combine(Application.dataPath, "../../tools/studiocheck/face.rwf")); if (File.Exists(fp)) { face = FacePic.From(File.ReadAllBytes(fp)); Debug.Log("[StudioCheck] test face, skin " + face.skin); } g.CheckHome(true, W / (float)H);
            void Pic(string name, StageView v, bool talk = false) { var cam = g.viewCam; var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.nearClipPlane = .01f; g.CheckHome(true, W / (float)H, v); if (talk) g.Stage.Me.CheckTalk(.8f); cam.Render(); Save(rt, Path.Combine(to, name + ".png")); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); }
            var guns = new[] { "rifle", "smg", "spectre", "sniper", "lmg", "pistol", "goliath" }; Stage.Person Who(int i, bool me, FacePic f) => new Stage.Person { key = "p" + i, me = me, name = FighterData.Names[i], fighter = FighterData.Ids[i], gun = guns[i], face = f, ready = true };
            for (int i = 0; i < 7; i++) { g.Stage.People(new System.Collections.Generic.List<Stage.Person> { Who(i, true, null) }); Pic("people_" + FighterData.Ids[i], StageView.Home); Pic("people_" + FighterData.Ids[i] + "_face", StageView.Face, i == 1); }
            if (face != null) foreach (var i in new[] { 0, 1, 5 }) { g.Stage.People(new System.Collections.Generic.List<Stage.Person> { Who(i, true, face) }); Pic("face_" + FighterData.Ids[i], StageView.Face); Pic("face_" + FighterData.Ids[i] + "_hero", StageView.Hero); }
            { g.Stage.People(new System.Collections.Generic.List<Stage.Person> { Who(0, true, face) }); g.Stage.Me.CheckAt("dance1", 3); Pic("people_dance", StageView.Home); }
            var all = new System.Collections.Generic.List<Stage.Person>(); for (int i = 0; i < 5; i++) all.Add(Who(i, i == 0, i == 1 ? face : null)); g.Stage.People(all); Pic("people_squad", StageView.Squad); Pic("people_squad_left", StageView.SquadLeft);
            var pt = Portraits.Get("kabir", null) as RenderTexture; if (pt) Save(pt, Path.Combine(to, "portrait.png")); g.Stage.Solo(); w.CheckHide(false); w.CheckHomeEnd(); g.CheckHome(false, 1);
        }

        // the poses for the pictures on the buttons (tools/art/keys.py cuts them out): SEVEN from the side with a rifle, dark on white
        static void Poses(Game g, Weapon w, string to)
        {
            var at = new Vector3(0, -400, 0); var root = new GameObject("poses").transform; root.position = at; var cam = new GameObject("pose eye").AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.white; cam.nearClipPlane = .1f; cam.farClipPlane = 30; cam.cullingMask = 1; cam.orthographic = true; cam.orthographicSize = 1.15f; var rt = new RenderTexture(768, 768, 24) { antiAliasing = 4 }; cam.targetTexture = rt;
            void One(string name, FightPose p, float s, float turn, float up = .95f)
            {
                var f = Fighter.MakeFor("seven", root, 0); if (!f) return; var h = w.Copy("rifle", 0); if (h != null) { f.Take(h); TT.SetLayer(h.go, 0); } f.transform.localPosition = Vector3.zero; f.transform.localRotation = Quaternion.identity; p.aim = new Vector3(0, 1.45f, 9); p.gunUp = !p.sprint; p.near = true; p.ads = !p.sprint; if (p.reload == 0) p.reload = -1; for (float t = 0; t < s; t += .03f) f.Fight(.03f, p);
                var c = at + Vector3.up * up; cam.transform.position = c + Quaternion.Euler(0, turn, 0) * Vector3.right * 8; cam.transform.LookAt(c); cam.Render(); Save(rt, Path.Combine(to, "pose_" + name + ".png")); UnityEngine.Object.DestroyImmediate(f.gameObject);
            }
            foreach (float a in new[] { 0f, -38f }) { string x = a == 0 ? "" : "_b"; One("stand" + x, new FightPose(), 2, a); One("crouch" + x, new FightPose { low = 1 }, 2, a); One("jump" + x, new FightPose { air = true }, 1, a); One("slide" + x, new FightPose { slide = true, speed = 5, low = 1 }, 1, a); One("lie" + x, new FightPose { lying = true }, 3.2f, a, .6f); for (int i = 0; i < 4; i++) One("run" + i + x, new FightPose { speed = 6, sprint = true }, 2 + i * .15f, a); }
            cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(cam.gameObject); UnityEngine.Object.DestroyImmediate(root.gameObject);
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
