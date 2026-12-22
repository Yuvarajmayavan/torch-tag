#if UNITY_EDITOR
// A robot player for the build check: plays the real game in the editor (menus, missions, survival, a squad game),
// collects every error and takes pictures on the way. Never part of the app.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public class AutoPlay : MonoBehaviour
    {
        public static bool Fire; public string dir; public Action<bool> done; Game g; Camera ui; RenderTexture rt; readonly Dictionary<string, int> errs = new Dictionary<string, int>(); readonly List<string> report = new List<string>(); bool ok = true; GameObject room;
        static AutoPlay I; public static string Dead;
        public static void Listen() { Application.logMessageReceived += (m, st, t) => { if (I == null || t == LogType.Log || t == LogType.Warning) return; if (t == LogType.Exception && (st ?? "").Contains("AutoPlay")) { Dead = m + "\n" + st; File.WriteAllText(Path.Combine(I.dir, "playtest_stopped.txt"), string.Join("\n", I.report) + "\n" + Dead); } if (m.Contains("FMOD") || m.Contains("audio device")) return; string f = ""; foreach (var l in (st ?? "").Split('\n')) if (l.Contains("TorchTag.")) { f = l.Trim(); break; } var k = t + ": " + m.Split('\n')[0] + "  @ " + f; I.errs[k] = I.errs.TryGetValue(k, out int n) ? n + 1 : 1; }; }
        void Awake() { I = this; Time.captureDeltaTime = 1 / 30f; }
        void Say(string s) { report.Add(s); Debug.Log("[PlayTest] " + s); }
        IEnumerator Start()
        {
            g = FindObjectOfType<Game>(); PlayerPrefs.DeleteAll(); PlayerPrefs.SetInt("tt-profile", 1); PlayerPrefs.SetInt("rw-intro", 1); rt = new RenderTexture(1800, 810, 24) { antiAliasing = 4 };
            for (int i = 0; i < 3000 && (g.CheckState != "Menu" || !Warm.Done); i++) yield return null; yield return null; Say("start: " + g.CheckState + ", warm-up " + (Warm.Done ? Warm.Took.ToString("0.0") + " s" : "not done") + ", still there: " + Left());
            var cv = g.Hud.CheckCanvas; ui = new GameObject("uiCam").AddComponent<Camera>(); ui.enabled = false; ui.targetTexture = rt; ui.orthographic = true; ui.clearFlags = CameraClearFlags.Depth; ui.cullingMask = 1 << 5; ui.nearClipPlane = .1f; ui.farClipPlane = 50; ui.transform.position = Vector3.down * 500; cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = ui; cv.planeDistance = 10;
            Room(); yield return Wait(20); Shot("play_menu");
            var tr = g.cam.transform; tr.position = new Vector3(0, 1.5f, 0);
            if (File.Exists(Path.Combine(Application.dataPath, "../speed.txt"))) { Story.CheckAll(); foreach (int m in new[] { 1, 5, 1, 0 }) yield return Mission(m); Waste(); Say("speed only: " + slowN + " slow pictures, " + slowSum.ToString("0") + " s"); foreach (var e in errs) Say("ERROR x" + e.Value + " " + e.Key); File.WriteAllLines(Path.Combine(dir, "playtest.txt"), report.ToArray()); done?.Invoke(true); yield break; }
            yield return Opening(); yield return Guns(); yield return Close();
            bool quick = File.Exists(Path.Combine(Application.dataPath, "../quick.txt")); if (quick) { Story.CheckAll(); yield return Mission(1); }
            for (int m = 0; m < Story.All.Length && !quick; m++) { cheat = false; yield return Mission(m); if (Story.Stars(m) == 0) { cheat = true; yield return Mission(m); } if (Story.Stars(m) == 0) { Say("MISSION " + (m + 1) + " NOT WON"); ok = false; } }
            Say("story finished: " + Story.Finished + ", stars " + Story.Total + ", level " + Progress.Level);
            if (!quick) yield return Survival();
            yield return Squad();
            Waste(); Say("warm-up: " + (Warm.Done ? "done" : "NOT DONE") + (Warm.Bad.Length > 0 ? ", FAILED: " + Warm.Bad : "")); if (!Warm.Done || Warm.Bad.Length > 0) ok = false;
            Say("pictures much slower than usual: " + slowN + ", together " + slowSum.ToString("0") + " s, usual " + usual.ToString("0.000") + " s"); foreach (var e in errs) { Say("ERROR x" + e.Value + " " + e.Key); if (e.Key.Contains("TorchTag.") || e.Key.StartsWith("Exception")) ok = false; }
            File.WriteAllLines(Path.Combine(dir, "playtest.txt"), report.ToArray()); Time.captureDeltaTime = 0; done?.Invoke(ok);
        }
        // nothing of the warm-up may stay behind
        string Left() { string l = ""; foreach (var r in FindObjectsOfType<Renderer>()) if (r.enabled && r.transform.position.x > 300 && !r.GetComponent<ParticleSystem>()) l += r.name + " "; return l.Length == 0 ? "nothing" : l; }
        IEnumerator Wait(int n) { for (int i = 0; i < n; i++) yield return null; }

        // a plain room, so the pictures show how things sit in it
        void Room()
        {
            room = new GameObject("room"); void Q(Vector3 p, Vector3 e, Vector3 s, Color c) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(room.transform); q.transform.position = p; q.transform.rotation = Quaternion.Euler(e); q.transform.localScale = s; q.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = c }; }
            Q(Vector3.zero, new Vector3(90, 0, 0), new Vector3(16, 16, 1), new Color(.44f, .37f, .31f)); Q(new Vector3(0, 1.5f, 8), Vector3.zero, new Vector3(16, 3.4f, 1), new Color(.74f, .72f, .67f)); Q(new Vector3(0, 1.5f, -8), new Vector3(0, 180, 0), new Vector3(16, 3.4f, 1), new Color(.7f, .68f, .64f)); Q(new Vector3(8, 1.5f, 0), new Vector3(0, 90, 0), new Vector3(16, 3.4f, 1), new Color(.64f, .63f, .6f)); Q(new Vector3(-8, 1.5f, 0), new Vector3(0, -90, 0), new Vector3(16, 3.4f, 1), new Color(.66f, .64f, .61f)); Q(new Vector3(0, 3.2f, 0), new Vector3(-90, 0, 0), new Vector3(16, 16, 1), new Color(.85f, .84f, .82f));
        }
        public void Shot(string name)
        {
            skip = true; var cv = g.Hud.CheckCanvas; TT.SetLayer(cv.gameObject, 5); Canvas.ForceUpdateCanvases(); float asp = rt.width / (float)rt.height; var c = g.cam; var v = g.viewCam; var cf = c.clearFlags; int cm = c.cullingMask;
            c.targetTexture = rt; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.5f, .5f, .5f); c.projectionMatrix = Matrix4x4.Perspective(46, asp, .05f, 60); c.Render(); c.targetTexture = null; c.ResetProjectionMatrix(); c.clearFlags = cf;
            var vp = v.projectionMatrix; v.targetTexture = rt; v.projectionMatrix = Matrix4x4.Perspective(ViewSync.Home ? ViewSync.HomeFov : ViewSync.GunFov, asp, v.nearClipPlane, v.farClipPlane); g.Hud.CheckPlaces(); Canvas.ForceUpdateCanvases(); v.Render(); v.targetTexture = null; v.projectionMatrix = vp; ui.Render();
            RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG()); RenderTexture.active = null; Destroy(t);
        }

        /* ---------- how long a picture takes ---------- */
        // there is no graphics chip here, so pixels cost most: a picture that takes much longer than usual is one that would make a
        // phone stutter too. Says what filled the screen, with a picture of it
        double lastAt; float usual = .1f, slowSum; int slowN, slowPic; bool skip = true;
        // where the time of a picture goes: a list of (moment, what just ended)
        static readonly List<(double t, string n)> marks = new List<(double, string)>(); static string was = "", seen = "";
        public static void Mark(string n) { marks.Add((Time.realtimeSinceStartupAsDouble, n)); long m = GC.GetTotalMemory(false), d = m - memWas; if (d > 0 && fighting) memBy[n] = memBy.TryGetValue(n, out long q) ? q + d : d; memWas = GC.GetTotalMemory(false); }
        static readonly Dictionary<string, long> memBy = new Dictionary<string, long>(); static long memWas; static bool fighting;
        [DefaultExecutionOrder(-32000)] class First : MonoBehaviour { void Update() { Mark("graphics"); was = Parts(); marks.Clear(); Mark("start"); I.Slow(); fighting = I.g && (I.g.CheckState == "Play" || I.g.CheckState == "Mp"); mem = memWas = GC.GetTotalMemory(false); } void LateUpdate() { Mark("updates"); } }
        [DefaultExecutionOrder(32000)] class Last : MonoBehaviour { void LateUpdate() { long d = GC.GetTotalMemory(false) - mem; if (d >= 0 && I.g && (I.g.CheckState == "Play" || I.g.CheckState == "Mp")) { memN++; memSum += d; if (d > 60000) memBig++; } Mark("late updates"); if (I.g && Time.frameCount % 2 == 0) seen = Seen(I.g.cam); } }
        // memory the scripts throw away in a fight (it has to be cleaned up again), and how often the letters are painted anew
        static long mem, memSum; static int memN, memBig, fontAll, fontFight; static string fontSay = "";
        void Waste() { Say("memory used by scripts in a fight: " + (memSum / Mathf.Max(1, memN)) + " bytes a picture, big ones " + memBig + " of " + memN + "; letters painted anew " + fontFight + " times in fights, " + fontAll + " in all" + fontSay); var l = new List<KeyValuePair<string, long>>(memBy); l.Sort((x, y) => y.Value.CompareTo(x.Value)); var sb = new System.Text.StringBuilder("memory by part, bytes a picture: "); for (int i = 0; i < Mathf.Min(16, l.Count); i++) sb.Append(l[i].Key).Append(' ').Append(l[i].Value / Mathf.Max(1, memN)).Append(", "); Say(sb.ToString()); }
        static string Parts() { var sb = new System.Text.StringBuilder(); for (int i = 1; i < marks.Count; i++) { double d = marks[i].t - marks[i - 1].t; if (d > .08) sb.Append(marks[i].n).Append(' ').Append(d.ToString("0.0")).Append(" s, "); } return sb.ToString(); }
        static string Seen(Camera c) { var pl = GeometryUtility.CalculateFrustumPlanes(c); var n = new SortedDictionary<string, int>(); foreach (var r in FindObjectsOfType<Renderer>()) { if (!r.enabled || !r.sharedMaterial || !GeometryUtility.TestPlanesAABB(pl, r.bounds)) continue; var ps = r.GetComponent<ParticleSystem>(); if (ps && ps.particleCount == 0) continue; string k = r.name + (ps ? "(" + ps.particleCount + ")" : "") + ":" + r.sharedMaterial.shader.name; n[k] = n.TryGetValue(k, out int q) ? q + 1 : 1; } var sb = new System.Text.StringBuilder(); foreach (var e in n) sb.Append(e.Key).Append(e.Value > 1 ? " x" + e.Value : "").Append(", "); return sb.ToString(); }
        // a mark after every part of the engine's round
        static void Rounds()
        {
            var l = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop(); if (l.subSystemList == null) return;
            for (int i = 0; i < l.subSystemList.Length; i++)
            {
                var p = l.subSystemList[i]; if (p.subSystemList == null) continue; var n = new List<UnityEngine.LowLevel.PlayerLoopSystem>();
                foreach (var s in p.subSystemList) { n.Add(s); string name = s.type != null ? s.type.Name : "part"; n.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(First), updateDelegate = () => Mark(name) }); }
                p.subSystemList = n.ToArray(); l.subSystemList[i] = p;
            }
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(l);
        }
        void OnEnable() { Rounds(); Font.textureRebuilt += f => { fontAll++; if (g && (g.CheckState == "Play" || g.CheckState == "Mp")) { fontFight++; if (fontSay.Length < 600) fontSay += ", " + f.name + " " + f.material.mainTexture.width + "x" + f.material.mainTexture.height + " at " + Time.frameCount; } }; gameObject.AddComponent<First>(); gameObject.AddComponent<Last>(); Camera.onPreCull += c => Mark("before " + c.name); Camera.onPostRender += c => Mark(c.name); }
        void Slow()
        {
            double now = Time.realtimeSinceStartupAsDouble; float real = (float)(now - lastAt); lastAt = now; if (skip || !g) { skip = false; return; } if (real < Mathf.Max(.45f, usual * 4)) { usual = Mathf.Lerp(usual, real, .03f); return; }
            slowN++; slowSum += real; if (slowN < 60) Say("slow " + slowN + ": " + real.ToString("0.0") + " s = " + was + " | " + g.CheckState + (Story.On ? " mission " + (Story.Index + 1) : "") + " | in view: " + seen); if (slowN > 400 || slowN % 12 != 1) return; var l = new List<(float a, string n)>(); var c = g.cam; if (ViewSync.Home) c = g.viewCam; int parts = 0;
            foreach (var r in FindObjectsOfType<Renderer>()) { if (!r.enabled || !r.isVisible) continue; var ps = r.GetComponent<ParticleSystem>(); if (ps) parts += ps.particleCount; var b = r.bounds; float x0 = 1, x1 = 0, y0 = 1, y1 = 0; bool behind = false; for (int i = 0; i < 8; i++) { var v = c.WorldToViewportPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1))); if (v.z < .02f) { behind = true; continue; } x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y); } float a = Mathf.Max(0, Mathf.Clamp01(x1) - Mathf.Clamp01(x0)) * Mathf.Max(0, Mathf.Clamp01(y1) - Mathf.Clamp01(y0)); if (behind) a = Mathf.Max(a, .5f); l.Add((a, r.name + (ps ? "(" + ps.particleCount + ")" : "") + " " + a.ToString("0.00"))); }
            l.Sort((p, q) => q.a.CompareTo(p.a)); var sb = new System.Text.StringBuilder(); for (int i = 0; i < Mathf.Min(14, l.Count); i++) sb.Append(l[i].n).Append(", "); Say("slow picture " + slowN + ": " + real.ToString("0.0") + " s (usual " + usual.ToString("0.00") + ") " + g.CheckState + (Story.On ? " mission " + (Story.Index + 1) : "") + ", " + l.Count + " things, " + parts + " particles: " + sb); if (slowPic < 8 && ui) Shot("slow_" + slowPic++);
        }

        /* ---------- the player ---------- */
        float yaw, pitch; int frame; bool cheat;
        // turns towards a point like a person does, shoots when it is in the crosshair
        void Look(Vector3 at, bool shoot)
        {
            var tr = g.cam.transform; var d = at - tr.position; float ty = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, tp = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; float dt = Time.deltaTime; yaw = Mathf.MoveTowardsAngle(yaw, ty, dt * 190); pitch = Mathf.MoveTowardsAngle(pitch, tp, dt * 120); tr.rotation = Quaternion.Euler(pitch, yaw, 0);
            Fire = shoot && Vector3.Angle(tr.forward, d) < 2.5f && frame % 12 < 9;
        }
        void Walk(Vector3 to, float speed) { var tr = g.cam.transform; var p = tr.position; to.y = p.y; tr.position = Vector3.MoveTowards(p, to, speed * Time.deltaTime); }
        Enemy Near() { Enemy b = null; float bd = 1e9f; foreach (var e in g.Enemies) if (e.alive) { float d = (e.Pos - g.cam.transform.position).sqrMagnitude * (e.T.boss ? .4f : 1); if (d < bd) { bd = d; b = e; } } return b; }
        void Play()
        {
            frame++; if (cheat) g.Hp = Mathf.Max(g.Hp, 90); var e = Near(); var marks = Story.On ? Story.Marks() : null; var goal = Story.On ? Story.Now.goal : Goal.Clear;
            if (marks != null && marks.Count > 0 && (goal == Goal.Gates ? e == null || frame / 90 % 3 != 0 : true))
            {
                Vector3 best = marks[0]; foreach (var m in marks) if ((m - g.cam.transform.position).sqrMagnitude < (best - g.cam.transform.position).sqrMagnitude) best = m;
                if (goal == Goal.Gates) { Look(best, true); return; }
                if (goal == Goal.Cores || goal == Goal.Uplink) { Walk(best, 1.1f); if (e == null || goal == Goal.Cores && frame / 60 % 2 == 0) { Look(best, false); return; } }
            }
            if (e != null) Look(e.AimPoint, true); else { yaw += Time.deltaTime * 25; Look(g.cam.transform.position + Quaternion.Euler(8, yaw + 20, 0) * Vector3.forward * 3, false); Fire = frame % 200 < 3; }
        }

        // every gun on the turntable, two rounds: the parts have to stay where they belong
        IEnumerator Guns()
        {
            g.Hud.Show("armory"); yield return Wait(12); Shot("play_armory"); int n = g.Weapon.Count; var first = new Vector3[n]; float worst = 0; for (int k = 0; k < n * 2 + 3; k++) { int i = k % n; g.Weapon.PreviewTo(i); yield return Wait(9); var at = g.Weapon.CheckMag(i); if (k < n) first[i] = at; else worst = Mathf.Max(worst, (at - first[i]).magnitude); worst = Mathf.Max(worst, g.Weapon.CheckParts(i)); if (k == n + 4) Shot("play_armory2"); }
            Say("guns: two rounds of " + n + ", worst part " + (worst * 1000).ToString("0.0") + " mm out of place"); if (worst > .002f) ok = false; g.Hud.Show("hero"); yield return Wait(25); Shot("play_hero"); g.Hud.Show("menu"); yield return Wait(10);
        }
        // robots at every distance, all around, also right in front of the lens: what is in the crosshair has to be hit
        // the opening scene: a picture of every cut, then home again
        IEnumerator Opening()
        {
            bool end = false; Intro.Play(g, () => { g.ToMenu(); if (g.Stage) g.Stage.Arrive(); end = true; }); for (int k = 0; k < 6; k++) { for (int i = 0; i < 400 && Intro.CheckAt < k; i++) yield return null; yield return Wait(28); Shot("intro_" + k); Intro.CheckNext(); yield return null; }
            for (int i = 0; i < 400 && !Intro.CheckTitle; i++) yield return null; Shot("intro_title"); for (int i = 0; i < 600 && !end; i++) yield return null; yield return Wait(4); Shot("intro_arrive"); yield return Wait(60); Say("opening scene: " + (end ? "played, home is " + g.CheckState : "DID NOT END")); if (!end) ok = false;
        }
        IEnumerator Close()
        {
            Loadout.SetGun(0, "rifle"); g.StartRun(true); yield return Wait(4); if (g.CheckState == "Scan") g.floor.CheckFloor(0); yield return Wait(2); foreach (var x in g.Enemies) x.Destroy(); g.Enemies.Clear(); int hit = 0, all = 0, side = 0, sideAll = 0; string bad = ""; var eye = new Vector3(0, 1.5f, 0); g.cam.transform.position = eye;
            foreach (var t in new[] { TT.Walker, TT.Drone, TT.Wasp, TT.Brute }) foreach (float d in new[] { .35f, .6f, .9f, 1.3f, 2, 3.5f, 6 }) for (int a = 0; a < 360; a += 90)
                    {
                        var dir = Quaternion.Euler(0, a, 0) * Vector3.forward; var p = eye + dir * d; p.y = t.fly ? 1.4f : 0; var e = g.CoopPuppet(t, p, a + 180); if (e == null) continue; for (int i = 0; i < 12; i++) e.TickPuppet(.05f, eye, 0, g); yield return null; if (!e.alive) { e.Destroy(); g.Enemies.Remove(e); continue; } all++; var ray = new Ray(eye, (e.AimPoint - eye).normalized); if (e.RayHit(ray, .015f, .002f, out _, out _) || e.RayHit(new Ray(eye, (e.CheckMid - eye).normalized), .015f, .002f, out _, out _)) hit++; else bad += " " + t.id + "@" + d;
                        // past the shoulder by a hand's width or more: a miss
                        sideAll++; var off = Vector3.Cross(Vector3.up, dir) * (e.Half + .9f); if (!e.RayHit(new Ray(eye + off, dir), .015f, .002f, out _, out _)) side++; e.Destroy(); g.Enemies.Remove(e);
                    }
            Say("shots at robots: " + hit + " / " + all + " hit, beside them " + side + " / " + sideAll + " missed" + (bad.Length > 0 ? ", NOT HIT:" + bad : "")); if (hit < all || side < sideAll) ok = false; g.ToMenu(); yield return Wait(4);
        }

        IEnumerator Mission(int m)
        {
            g.ToMenu(); yield return Wait(3); g.Hud.Show("story"); yield return Wait(8); if (m == 0) Shot("play_story");
            Loadout.SetGun(0, g.Weapon.IdOf((m * 5 + 4) % 12)); g.cam.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 0), Quaternion.identity); yaw = pitch = 0; g.StartStory(m); yield return Wait(4); if (m == 0) Shot("play_scan"); g.floor.CheckFloor(0); yield return null;
            string gun = g.Weapon.NameOf(g.Weapon.Cur); float t = 0; int pics = 0, reloads = 0; bool was = false, man = false, boss = false; float low = 999;
            while (t < 420 && g.CheckState == "Play")
            {
                Mark("other updates"); Play(); Mark("robot player"); yield return null; t += Time.deltaTime; low = Mathf.Min(low, g.Hp); bool r = g.Weapon.Reloading; if (!boss && Story.Now.goal == Goal.Boss) foreach (var e in g.Enemies) if (e.T.boss && e.alive && !e.InWarp && Vector3.Angle(g.cam.transform.forward, e.AimPoint - g.cam.transform.position) < 5) { boss = true; Say("  boss: " + e.Top.ToString("0.0") + " m tall, eye at " + e.AimPoint.y.ToString("0.0") + " m, " + (e.Pos - g.cam.transform.position).magnitude.ToString("0.0") + " m away"); Shot("play_boss" + (m + 1)); break; } if (r && !was) reloads++; was = r;
                if (pics == 0 && t > 5.5f) { pics++; Shot("play_m" + (m + 1) + "a"); }
                if (pics == 1 && Story.Progress01 > .35f && Near() != null) { pics++; Shot("play_m" + (m + 1) + "b"); }
                if (!man && t > 9) { man = true; var tk = new Track { id = 900 + m, pos = g.cam.transform.position + g.cam.transform.forward * 3, dist = 3, half = .25f, tall = 1.7f }; g.Weapon.ManHit(tk, Zone.Weak, 40, tk.pos); yield return null; if (m == 1) Shot("play_person"); }
            }
            Fire = false; Say("mission " + (m + 1) + " " + Story.All[m].title + " with " + gun + ": " + g.CheckState + " after " + t.ToString("0") + " s, stars " + Story.Stars(m) + ", score " + g.Score + ", reloads " + reloads + ", damage taken " + Story.CheckHurt.ToString("0") + ", lowest health " + low.ToString("0") + (cheat ? " (helped)" : "")); yield return Wait(60); if (m == 0 || m == 11) Shot("play_end" + (m + 1));
        }
        IEnumerator Survival()
        {
            g.ToMenu(); yield return Wait(3); Loadout.SetGun(0, "rifle"); g.cam.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 0), Quaternion.identity); cheat = true; g.StartRun(false); yield return Wait(4); if (g.CheckState == "Scan") g.floor.CheckFloor(0); yield return Wait(2); float t = 0; bool pic = false, paused = false;
            while (t < 150 && g.CheckState == "Play") { Play(); yield return null; t += Time.deltaTime; if (!pic && t > 25 && Near() != null) { pic = true; Shot("play_wave"); } if (!paused && t > 30) { paused = true; g.Pause(true); yield return Wait(5); Say("pause: " + g.CheckState); Shot("play_pause"); g.Pause(false); yield return Wait(2); int s0 = g.Weapon.Slot; g.Weapon.Take(1 - s0); yield return Wait(20); Shot("play_slot2"); if (g.Weapon.Slot == s0) { Say("GUN DID NOT CHANGE"); ok = false; } } }
            Say("survival: " + g.CheckState + " after " + t.ToString("0") + " s, score " + g.Score); for (int i = 0; i < 40 && g.CheckState == "Play"; i++) { g.DamagePlayer(20, g.cam.transform.position + Vector3.left * 3); yield return Wait(3); } yield return Wait(20); Say("after the last hit: " + g.CheckState); Shot("play_over"); if (g.CheckState != "Over") ok = false;
            g.StartRun(true); yield return Wait(4); if (g.CheckState == "Scan") g.floor.CheckFloor(0); yield return Wait(2); t = 0; while (t < 120 && g.CheckState == "Play") { Play(); yield return null; t += Time.deltaTime; } Say("training: " + g.CheckState + " after " + t.ToString("0") + " s");
        }
        IEnumerator Squad()
        {
            g.ToMenu(); yield return Wait(3); g.OpenMultiplayer(); yield return Wait(12); Shot("play_mp"); bool up = false;
            try { g.Mp.Host(); up = true; } catch (Exception e) { Say("host failed: " + e.Message); ok = false; } if (!up) yield break; yield return Wait(20); Shot("play_lobby"); Say("lobby: " + g.CheckState + " role " + g.Mp.role + " players " + g.Mp.players.Count);
            foreach (byte mode in new byte[] { 2, 0 })
            {
                g.Mp.SetMode(mode); yield return Wait(5); g.Mp.StartMatch(); yield return Wait(30); g.floor.CheckFloor(0); float t = 0; bool pic = false; while (t < 45 && g.CheckState == "Mp") { if (mode == 2) Play(); else { frame++; Look(g.cam.transform.position + Quaternion.Euler(4, frame * .8f, 0) * Vector3.forward * 3, true); } yield return null; t += Time.deltaTime; if (!pic && t > 14) { pic = true; Shot("play_mp" + mode); if (mode == 2) { g.Mp.CheckFriends(2, null); for (int i = 0, had = 0; i < 400 && had < 2; i++) { Play(); var e = Near(); g.Mp.CheckAim(e != null ? e.netId : 0); yield return null; if (e == null || i < 30 + had * 60) continue; var v = g.cam.WorldToViewportPoint(e.Middle); if (v.z > .5f && v.x > .3f && v.x < .7f && v.y > .2f && v.y < .8f) Shot("play_mp2_tag" + had++); } g.Mp.CheckAlone(); } } }
                Say("match, mode " + mode + ": " + g.CheckState + " after " + t.ToString("0") + " s, squad score " + g.Coop.Score); Fire = false; g.Mp.BackToLobby(); yield return Wait(10);
            }
            { var fp = Path.GetFullPath(Path.Combine(Application.dataPath, "../../tools/studiocheck/face.rwf")); g.Mp.CheckFriends(4, File.Exists(fp) ? FacePic.From(File.ReadAllBytes(fp)) : null); yield return Wait(200); Shot("play_lobby5"); if (g.Mp.Me != null) g.Mp.Me.kills = 8; g.Mp.CheckEnd(Mp.MyName + " WINS"); yield return Wait(120); Shot("play_results"); }
            g.ToMenu(); yield return Wait(10); Say("back home: " + g.CheckState);
        }
    }
}
#endif
