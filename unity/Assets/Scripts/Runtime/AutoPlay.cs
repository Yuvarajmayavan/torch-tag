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
        // (the test computer draws without a graphics chip; its slanted-texture filter can count to two billion for one dot of the picture and stand still for an hour)
        void Awake() { I = this; Time.captureDeltaTime = 1 / 30f; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; }
        void Say(string s) { report.Add(s); Debug.Log("[PlayTest] " + s); }
        IEnumerator Start()
        {
            g = FindObjectOfType<Game>(); PlayerPrefs.DeleteAll(); PlayerPrefs.SetInt("tt-profile", 1); PlayerPrefs.SetInt("rw-intro", 1); rt = new RenderTexture(1800, 810, 24) { antiAliasing = 4 };
            for (int i = 0; i < 3000 && (g.CheckState != "Menu" || !Warm.Done); i++) yield return null; yield return null; Say("start: " + g.CheckState + ", warm-up " + (Warm.Done ? Warm.Took.ToString("0.0") + " s" : "not done") + ", still there: " + Left());
            var cv = g.Hud.CheckCanvas; ui = new GameObject("uiCam").AddComponent<Camera>(); ui.enabled = false; ui.targetTexture = rt; ui.orthographic = true; ui.clearFlags = CameraClearFlags.Depth; ui.cullingMask = 1 << 5; ui.nearClipPlane = .1f; ui.farClipPlane = 50; ui.transform.position = Vector3.down * 500; cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = ui; cv.planeDistance = 10;
            Room(); yield return Wait(20); Shot("play_menu");
            var tr = g.cam.transform; tr.position = new Vector3(0, 1.5f, 0);
            if (File.Exists(Path.Combine(Application.dataPath, "../speed.txt"))) { Story.CheckAll(); foreach (int m in new[] { 1, 5, 1, 0 }) yield return Mission(m); Waste(); Say("speed only: " + slowN + " slow pictures, " + slowSum.ToString("0") + " s"); foreach (var e in errs) Say("ERROR x" + e.Value + " " + e.Key); File.WriteAllLines(Path.Combine(dir, "playtest.txt"), report.ToArray()); done?.Invoke(true); yield break; }
            if (File.Exists(Path.Combine(Application.dataPath, "../doors.txt"))) { if (File.Exists(Path.Combine(Application.dataPath, "../net.txt"))) yield return Friends(); else yield return Doors(true); foreach (var e in errs) { Say("ERROR x" + e.Value + " " + e.Key); if (e.Key.Contains("TorchTag.") || e.Key.StartsWith("Exception")) ok = false; } File.WriteAllLines(Path.Combine(dir, "playtest.txt"), report.ToArray()); Time.captureDeltaTime = 0; done?.Invoke(ok); yield break; }
            { var sf = Path.Combine(Application.dataPath, "../story.txt"); if (File.Exists(sf)) { string part = File.ReadAllText(sf).Trim(); if (part.StartsWith("films")) yield return Films(part); else yield return Tales(part); foreach (var e in errs) { Say("ERROR x" + e.Value + " " + e.Key); if (e.Key.Contains("TorchTag.") || e.Key.StartsWith("Exception")) ok = false; } File.WriteAllLines(Path.Combine(dir, "playtest.txt"), report.ToArray()); Time.captureDeltaTime = 0; done?.Invoke(ok); yield break; } }
            yield return Opening(); yield return Guns(); yield return Close(); yield return Walls(); { Say(SteadyView.Check(g.cam, dir, out bool same)); if (!same) ok = false; }
            bool quick = File.Exists(Path.Combine(Application.dataPath, "../quick.txt")); if (quick) { Story.CheckAll(); yield return Mission(1); yield return Shares(); }
            for (int m = 0; m < Story.All.Length && !quick; m++) { cheat = false; yield return Mission(m); if (Story.Stars(m) == 0) { cheat = true; yield return Mission(m); } if (Story.Stars(m) == 0) { Say("MISSION " + (m + 1) + " NOT WON"); ok = false; } }
            Say("story finished: " + Story.Finished + ", stars " + Story.Total + ", level " + Progress.Level);
            if (!quick) yield return Survival();
            yield return Squad(); { Say(g.Mp.CheckDuel(out bool fine)); if (!fine) ok = false; }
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
            room = new GameObject("room"); void Q(Vector3 p, Vector3 e, Vector3 s, Color c) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(room.transform); q.transform.position = p; q.transform.rotation = Quaternion.Euler(e); q.transform.localScale = s; q.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = c, renderQueue = 900 }; }
            Q(Vector3.zero, new Vector3(90, 0, 0), new Vector3(16, 16, 1), new Color(.44f, .37f, .31f)); Q(new Vector3(0, 1.5f, 8), Vector3.zero, new Vector3(16, 3.4f, 1), new Color(.74f, .72f, .67f)); Q(new Vector3(0, 1.5f, -8), new Vector3(0, 180, 0), new Vector3(16, 3.4f, 1), new Color(.7f, .68f, .64f)); Q(new Vector3(8, 1.5f, 0), new Vector3(0, 90, 0), new Vector3(16, 3.4f, 1), new Color(.64f, .63f, .6f)); Q(new Vector3(-8, 1.5f, 0), new Vector3(0, -90, 0), new Vector3(16, 3.4f, 1), new Color(.66f, .64f, .61f)); Q(new Vector3(0, 3.2f, 0), new Vector3(-90, 0, 0), new Vector3(16, 16, 1), new Color(.85f, .84f, .82f));
        }
        public void Shot(string name)
        {
            skip = true; var cv = g.Hud.CheckCanvas; bool shown = cv.enabled; cv.enabled = true; TT.SetLayer(cv.gameObject, 5); Canvas.ForceUpdateCanvases(); float asp = rt.width / (float)rt.height; var c = g.cam; var v = g.viewCam; var cf = c.clearFlags; int cm = c.cullingMask;
            c.targetTexture = rt; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.5f, .5f, .5f); c.projectionMatrix = Matrix4x4.Perspective(46, asp, .05f, 60); c.Render(); c.targetTexture = null; c.ResetProjectionMatrix(); c.clearFlags = cf;
            var vp = v.projectionMatrix; v.targetTexture = rt; v.projectionMatrix = Matrix4x4.Perspective(ViewSync.Home ? ViewSync.Lens : ViewSync.GunFov, asp, v.nearClipPlane, v.farClipPlane); g.Hud.CheckPlaces(); Canvas.ForceUpdateCanvases(); v.Render(); v.targetTexture = null; v.projectionMatrix = vp; ui.Render();
            RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG()); RenderTexture.active = null; Destroy(t); cv.enabled = shown;
        }

        /* ---------- how long a picture takes ---------- */
        // there is no graphics chip here, so pixels cost most: a picture that takes much longer than usual is one that would make a
        // phone stutter too. Says what filled the screen, with a picture of it
        double lastAt; float usual = .1f, slowSum; int slowN, slowPic; bool skip = true;
        // where the time of a picture goes: a list of (moment, what just ended)
        static readonly List<(double t, string n)> marks = new List<(double, string)>(); static string was = "", seen = "";
        public static void Mark(string n) { double now = Time.realtimeSinceStartupAsDouble; if (fighting) { timeBy[n] = (timeBy.TryGetValue(n, out double u) ? u : 0) + now - markAt; if (n == "start") timeN++; } markAt = now; marks.Add((now, n)); long m = GC.GetTotalMemory(false), d = m - memWas; if (d > 0 && fighting) memBy[n] = memBy.TryGetValue(n, out long q) ? q + d : d; memWas = GC.GetTotalMemory(false); }
        static readonly Dictionary<string, double> timeBy = new Dictionary<string, double>(); static double markAt; static int timeN; static readonly Dictionary<string, long> memBy = new Dictionary<string, long>(); static long memWas; static bool fighting;
        [DefaultExecutionOrder(-32000)] class First : MonoBehaviour { void Update() { Mark("graphics"); was = Parts(); marks.Clear(); Mark("start"); I.Slow(); fighting = I.g && (I.g.CheckState == "Play" || I.g.CheckState == "Mp" || I.g.CheckState == "Doors"); mem = memWas = GC.GetTotalMemory(false); } void LateUpdate() { Mark("updates"); } }
        [DefaultExecutionOrder(32000)] class Last : MonoBehaviour { void LateUpdate() { long d = GC.GetTotalMemory(false) - mem; if (d >= 0 && I.g && (I.g.CheckState == "Play" || I.g.CheckState == "Mp")) { memN++; memSum += d; if (d > 60000) memBig++; } Mark("late updates"); if (I.g && Time.frameCount % 2 == 0) seen = Seen(I.g.cam); } }
        // memory the scripts throw away in a fight (it has to be cleaned up again), and how often the letters are painted anew
        static long mem, memSum; static int memN, memBig, fontAll, fontFight; static string fontSay = "";
        void Waste() { { var tl = new List<KeyValuePair<string, double>>(timeBy); tl.Sort((x, y) => y.Value.CompareTo(x.Value)); var tb = new System.Text.StringBuilder("time by part in a fight, hundredths of a ms a picture (this computer): "); foreach (var x in tl) if (x.Value / Mathf.Max(1, timeN) > 2e-6) tb.Append(x.Key).Append(' ').Append((x.Value / Mathf.Max(1, timeN) * 1e5).ToString("0")).Append(", "); Say(tb.ToString()); } Say("memory used by scripts in a fight: " + (memSum / Mathf.Max(1, memN)) + " bytes a picture, big ones " + memBig + " of " + memN + "; letters painted anew " + fontFight + " times in fights, " + fontAll + " in all" + fontSay); var l = new List<KeyValuePair<string, long>>(memBy); l.Sort((x, y) => y.Value.CompareTo(x.Value)); var sb = new System.Text.StringBuilder("memory by part, bytes a picture: "); for (int i = 0; i < Mathf.Min(16, l.Count); i++) sb.Append(l[i].Key).Append(' ').Append(l[i].Value / Mathf.Max(1, memN)).Append(", "); Say(sb.ToString()); }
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
        // a film: a picture in the middle of every shot (two of long ones), the time between them runs without drawing
        IEnumerator OneFilm(string film, string tag, bool all)
        {
            bool end = false; Film.Play(g, film, () => { g.ToMenu(); end = true; }); for (int i = 0; i < 40 && Film.I && Film.I.CheckCount == 0; i++) yield return null; int n = Film.I ? Film.I.CheckCount : 0, black = 0; if (n == 0) { Say("FILM " + film + " DID NOT START"); ok = false; yield break; }
            float began = Time.realtimeSinceStartup; for (int k = 0; k < n && Film.I; k++)
            {
                var f = Film.I; Debug.Log("[Film] " + tag + " shot " + k + " " + f.CheckSay + " at " + (Time.realtimeSinceStartup - began).ToString("0") + " s"); if (all && tag == "opening" && k == n - 2) { f.CheckRun(.24f); yield return null; Shot("film_opening_title"); } f.CheckRun(.45f); Debug.Log("[Film]   ran to " + f.CheckT.ToString("0.0") + " of " + f.CheckLen.ToString("0.0") + " at " + (Time.realtimeSinceStartup - began).ToString("0") + " s"); yield return null; if (!Film.I) break; bool show = f.CheckShows; if (!show) black++; if (all && show) Shot("film_" + tag + "_" + k.ToString("00") + "a"); if (all && f.CheckLen > 3.4f) { f.CheckRun(.88f); yield return null; if (Film.I && f.CheckShows) Shot("film_" + tag + "_" + k.ToString("00") + "b"); } if (!Film.I) break; f.CheckRun(1.05f); yield return null;
            }
            for (int i = 0; i < 60 && !end; i++) { if (Film.I) Film.I.CheckRun(1.1f); yield return null; } Say("film " + tag + ": " + n + " shots, " + Film.CheckTime.ToString("0") + " s, " + (end ? "home is " + g.CheckState : "DID NOT END")); if (!end) ok = false; yield return Wait(3);
        }
        // (the home screen runs on real time)
        IEnumerator Seconds(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) yield return null; }
        IEnumerator Films(string part)
        {
            Story.CheckAll(); bool all = part == "films"; void Pick(int major, int whose) { PlayerPrefs.SetInt("rw-ch-major", major); PlayerPrefs.SetInt("rw-ch-whose", whose); }
            if (all || part == "films1") { yield return OneFilm("opening", "opening", true); yield return OneFilm("interval", "interval", true); }
            if (all || part == "films2") { yield return OneFilm("wait", "wait", true); Pick(1, 1); yield return OneFilm("punish", "punish", true); Pick(2, 2); yield return OneFilm("forgive", "forgive", true); }
            if (all || part == "films3") { Stage.Hour = 12; g.ToMenu(); g.Stage.Show(false); g.Stage.Show(true); yield return Wait(90); Shot("play_menu_day"); Stage.Hour = 21; g.Stage.Show(false); g.Stage.Show(true); Fireworks.Bursts = 0; yield return Seconds(5); Say("fireworks over the garage: " + Fireworks.Bursts + " in 5 s"); if (Fireworks.Bursts < 2) { Say("NO FIREWORKS"); ok = false; } for (int i = 2; i < 8; i++) { Shot("play_menu" + i); yield return Seconds(.4f); } g.Hud.Show("story"); yield return Wait(12); Shot("play_story2"); g.Hud.Show("hero"); yield return Wait(20); Shot("play_hero2"); g.ToMenu(); yield return Wait(3); Pick(1, 1); yield return OneFilm("last", "last1", true); Pick(2, 2); yield return OneFilm("last", "last2", true); }
        }
        IEnumerator Opening() { yield return OneFilm("opening", "opening", false); Shot("intro_arrive"); }
        // missions of the story without drawing the pictures between the interesting moments
        void Blind(bool on) { g.cam.enabled = !on; if (g.viewCam) g.viewCam.enabled = !on; g.Hud.CheckCanvas.enabled = !on; }
        IEnumerator Tales(string part)
        {
            int from = part == "a" ? 0 : part == "b" ? 4 : part == "c" ? 8 : 11, to = part == "a" ? 4 : part == "b" ? 8 : 12; for (int m = 0; m < from; m++) PlayerPrefs.SetInt("rw-st-" + m, 2); if (part == "d") { PlayerPrefs.SetInt("rw-ch-major", 1); from = 10; } else if (part == "c") PlayerPrefs.SetInt("rw-ch-major", 2);
            int pick = part == "d" ? 2 : 1; for (int m = from; m < to; m++) { cheat = m > 0; yield return Tale(m, m == 7 ? 2 : m == 3 ? 1 : pick, part); if (Story.Stars(m) == 0) { Say("MISSION " + (m + 1) + " NOT WON"); ok = false; PlayerPrefs.SetInt("rw-st-" + m, 1); } }
        }
        IEnumerator Tale(int m, int answer, string part)
        {
            Blind(false); g.ToMenu(); yield return Wait(2); g.cam.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 0), Quaternion.identity); yaw = pitch = 0; g.StartStory(m); yield return Wait(3); g.floor.CheckFloor(0); yield return null; Blind(true);
            float t = 0, actAt = 0, real = Time.realtimeSinceStartup; string act = "", line = ""; int lines = 0, shots = 0; var want = new List<(float at, string n, bool back)>(); var heard = new List<string>(); bool film = false, asked = false; string tag = "tale_" + (m + 1).ToString("00") + (part == "d" ? "x" : "") + "_";
            while (t < 600 && (g.CheckState == "Play" || g.CheckState == "Film" || Film.On || g.Hud.Asking))
            {
                if (Film.On) { film = true; Film.I.CheckRun(1.05f); yield return null; continue; } t += Time.deltaTime;
                if (Story.CheckAct != act) { act = Story.CheckAct; actAt = t; string a = act.Split(' ')[0]; if (a == "souls") { want.Add((t + 1.6f, "souls1", false)); want.Add((t + 5f, "souls2", false)); want.Add((t + 9f, "souls3", false)); } else if (a == "squad") { want.Add((t + 1.9f, "squad", true)); want.Add((t + 4.5f, "squad2", false)); } else if (a == "volley") want.Add((t + .25f, "volley", true)); else if (a == "unveil") want.Add((t + .12f, "unveil", false)); else if (a == "kneel") want.Add((t + 2.8f, "kneel", false)); else if (a == "leaf") want.Add((t + 5.5f, "leaf", false)); else if (a == "stand") want.Add((t + 2.2f, "stand", false)); else if (a == "gohome") { if (!heard.Contains("home")) { heard.Add("home"); want.Add((t + 2.0f, "gohome1", false)); want.Add((t + 4.2f, "gohome2", false)); } } else if (a == "door") want.Add((t + 1.2f, "door", false)); else if (a == "knock") { want.Add((t + 1.0f, "knock", false)); if (m < 2) want.Add((t + 1.6f, "foot", false)); } else if (a == "veil") want.Add((t + 1.6f, "veil", false)); else if (a == "open" || a == "red" || a == "gold" || a == "golden" || a == "holders" || a == "chapter" || a == "sunrise" || a == "cover" || a == "lastshot" || a == "stillness" || a == "rescue" || a == "goldopen" || a == "shut") want.Add((t + (a == "rescue" ? .62f : a == "cover" || a == "holders" ? 1.7f : a == "sunrise" ? 4.5f : a == "chapter" ? 1.6f : 1.3f), a, false)); }
                if (Story.CheckLine != line) { line = Story.CheckLine; if (line.Length > 0) { heard.Add(line); lines++; if (lines == 2 || m == 0 && line.Contains("behind you") || line.Contains("Filter coffee") || line.Contains("Whose room")) want.Add((t + .8f, "line" + lines, false)); } }
                if (g.Hud.CheckAskReady) { if (!asked) { asked = true; Look(Spotlight(), false); g.cam.transform.rotation = Quaternion.LookRotation(Spotlight() - g.cam.transform.position); yield return Wait(12); Shot(tag + "ask"); shots++; Say("  asked: " + Story.Now.choice.ask.text); g.Hud.CheckAsk(answer); } yield return null; continue; }
                if (g.CheckState == "Play") { if (Story.CheckShotWanted && Story.CheckBoss != null) Look(Story.CheckBoss.CoreAt, true); else if (Story.CheckOver || Story.Scene || act == "" || t < 3.5f && m == 0) { Fire = false; Look(Spotlight(), false); } else if (Story.LookAt is Vector3 there) { Fire = false; Look(there, false); } else Play(); } yield return null;
                for (int i = want.Count - 1; i >= 0; i--) if (t >= want[i].at) { var w = want[i]; want.RemoveAt(i); var keep = g.cam.transform.rotation; if (w.n == "foot" && Door7.I) { var down = Quaternion.LookRotation(Door7.I.Foot + Vector3.up * .42f - g.cam.transform.position); g.cam.transform.rotation = down; yield return null; g.cam.transform.rotation = down; } if (w.back) { g.cam.transform.rotation = Quaternion.Euler(6, keep.eulerAngles.y + 180, 0); yield return null; g.cam.transform.rotation = Quaternion.Euler(6, keep.eulerAngles.y + 180, 0); } Shot(tag + w.n); shots++; g.cam.transform.rotation = keep; }
            }
            Fire = false; Blind(false); int said = 0; foreach (var l in heard) if (l.Contains(": ")) said++; Say("tale " + (m + 1) + " " + Story.All[m].title + ": " + g.CheckState + " after " + t.ToString("0") + " s (" + (Time.realtimeSinceStartup - real).ToString("0") + " s real), stars " + Story.Stars(m) + ", " + said + " lines, " + shots + " pictures" + (film ? ", film played" : "") + (asked ? ", answered " + answer : "") + ", damage " + Story.CheckHurt.ToString("0")); foreach (var l in heard) if (l.Contains(": ")) Say("    " + l); yield return Wait(40); Shot(tag + "result");
        }
        // what a player would look at now
        Vector3 Spotlight() { if (Story.LookAt is Vector3 there) return there; if (Story.CheckBoss != null && !Story.CheckBoss.gone) return Story.CheckBoss.CoreAt; if (Story.CheckAct == "leaf") return g.cam.transform.position + Vector3.ProjectOnPlane(g.cam.transform.forward, Vector3.up).normalized * 1.15f + Vector3.down * 1.45f; if (Door7.I) return Door7.I.Mid; return g.cam.transform.position + g.cam.transform.forward * 3; }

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

        // What the parts of a fight cost the graphics: the same picture is drawn with and without them, in turn, and the fastest try of each
        // counts. This computer has no graphics chip, it works every dot out itself, so the shares follow the work per dot, which is what a
        // weak phone suffers from
        IEnumerator Shares()
        {
            var to = new RenderTexture(1800, 810, 24); Loadout.SetGun(0, "rifle"); g.StartRun(true); yield return Wait(4); if (g.CheckState == "Scan") g.floor.CheckFloor(0); yield return Wait(40); var eye = new Vector3(0, 1.5f, 0); g.cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(8, 0, 0)); var c = g.cam; var v = g.viewCam; float asp = to.width / (float)to.height;
            void Crowd(params (RobotType t, Vector3 p)[] who) { foreach (var x in g.Enemies) x.Destroy(); g.Enemies.Clear(); foreach (var w in who) { var e = g.CoopPuppet(w.t, w.p, 180); for (int k = 0; k < 12; k++) e.TickPuppet(.05f, eye, 0, g); } }
            Crowd((TT.Walker, new Vector3(-1.15f, 0, 2.7f)), (TT.Brute, new Vector3(0, 0, 3.4f)), (TT.Drone, new Vector3(1.15f, 1.5f, 2.7f))); yield return Wait(8);
            var guns = new List<Renderer>(); var arms = new List<Renderer>(); var robots = new List<Renderer>(); var gm = new List<(Material m, Material was)>(); foreach (var x in g.viewRoot.GetComponentsInChildren<Renderer>()) { if (!x.enabled || !x.gameObject.activeInHierarchy || !x.sharedMaterial) continue; if (x is SkinnedMeshRenderer || !x.sharedMaterial.shader.name.Contains("Gun")) arms.Add(x); else guns.Add(x); }
            foreach (var x in guns) foreach (var m in x.sharedMaterials) if (m && m.HasProperty("_Skin") && !gm.Exists(k => k.m == m)) gm.Add((m, new Material(m)));
            void Bots() { robots.Clear(); foreach (var e in g.Enemies) if (e.root) robots.AddRange(e.root.GetComponentsInChildren<Renderer>()); }
            void Camo(bool on) { var s = Skins.All[3]; foreach (var k in gm) { k.m.CopyPropertiesFromMaterial(k.was); if (!on) continue; k.m.SetFloat("_Skin", 1); k.m.SetFloat("_Paint", 1); k.m.SetColor("_C1", s.c1); k.m.SetColor("_C2", s.c2); k.m.SetColor("_C3", s.c3); } }
            void Old(bool on) { foreach (var x in robots) if (x) x.sharedMaterial = Enemy.CheckPaint(x.sharedMaterial, on); }
            void See(List<Renderer> l, bool on) { foreach (var x in l) if (x) x.enabled = on; }
            void Shade(bool on) { if (on) g.floor.ShadowsAgain(); else QualitySettings.shadows = ShadowQuality.Disable; }
            Bots(); var cv = g.Hud.CheckCanvas; cv.enabled = true; TT.SetLayer(cv.gameObject, 5); Canvas.ForceUpdateCanvases(); skip = true;
            void Draw(bool main, bool view, bool hud) { if (main) { c.targetTexture = to; c.clearFlags = CameraClearFlags.SolidColor; c.projectionMatrix = Matrix4x4.Perspective(40, asp, .05f, 60); c.Render(); c.targetTexture = null; c.ResetProjectionMatrix(); } if (view) { var vp = v.projectionMatrix; v.targetTexture = to; v.projectionMatrix = Matrix4x4.Perspective(ViewSync.GunFov, asp, v.nearClipPlane, v.farClipPlane); v.Render(); v.targetTexture = null; v.projectionMatrix = vp; } if (hud) { var ut = ui.targetTexture; ui.targetTexture = to; ui.Render(); ui.targetTexture = ut; } RenderTexture.active = to; var px = new Texture2D(1, 1, TextureFormat.RGB24, false); px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); DestroyImmediate(px); RenderTexture.active = null; }
            var parts = new (string n, Action<bool> set, bool view, bool hud)[] { ("all", null, true, true), ("screen display", null, true, false), ("gun camera in all", null, false, true), ("gun", on => See(guns, !on), true, true), ("arms", on => See(arms, !on), true, true), ("3 robots", on => See(robots, !on), true, true), ("cast shadows", on => Shade(!on), true, true), ("floor for shadows", on => g.floor.CheckPlane(!on), true, true), ("robots' old paint", Old, true, true), ("camouflage", Camo, true, true) };
            var best = new double[parts.Length]; for (int i = 0; i < best.Length; i++) best[i] = 1e9; for (int round = 0; round < 7; round++) for (int i = 0; i < parts.Length; i++) { parts[i].set?.Invoke(true); Draw(true, parts[i].view, parts[i].hud); double a = Time.realtimeSinceStartupAsDouble; Draw(true, parts[i].view, parts[i].hud); Draw(true, parts[i].view, parts[i].hud); best[i] = Math.Min(best[i], (Time.realtimeSinceStartupAsDouble - a) / 2 * 1000); parts[i].set?.Invoke(false); }
            var sb = new System.Text.StringBuilder("cost of a fight's picture (1800x810, this computer): all " + best[0].ToString("0.0") + " ms"); for (int i = 1; i < parts.Length; i++) { double d = best[0] - best[i]; sb.Append(", ").Append(i >= parts.Length - 2 ? "with " : "").Append(parts[i].n).Append(i >= parts.Length - 2 ? " " + (-d).ToString("+0.0;-0.0") : " " + d.ToString("0.0")); } var dp = Shader.GetGlobalTexture("_CameraDepthTexture"); Say(sb + "; second picture of distances: " + (dp && dp.width > 16 ? dp.width + "x" + dp.height : "none")
                + ", shadows " + QualitySettings.shadows + ", quality step " + AutoSmooth.Step);
            var names = new SortedDictionary<string, int>(); foreach (var l in new[] { guns, arms, robots }) foreach (var x in l) { if (!x) continue; string n = (l == guns ? "gun " : l == arms ? "arms " : "robot ") + x.sharedMaterial.shader.name; int tri = 0; var mf = x.GetComponent<MeshFilter>(); var me = x is SkinnedMeshRenderer sm ? sm.sharedMesh : mf ? mf.sharedMesh : null; if (me) tri = (int)(me.GetIndexCount(0) / 3); names[n] = (names.TryGetValue(n, out int q) ? q : 0) + tri; } var nb = new System.Text.StringBuilder("painted by (triangles): "); foreach (var x in names) nb.Append(x.Key).Append(' ').Append(x.Value).Append(", "); Say(nb.ToString());
            // the robots as they are seen in a fight, new paint and old
            Shot("cost_new"); Camo(true); Shot("cost_camo"); Camo(false);
            Crowd((TT.Drone, new Vector3(-2.6f, 1.6f, 3.6f)), (TT.Wasp, new Vector3(-1.5f, 1.7f, 3.4f)), (TT.Walker, new Vector3(-1.1f, 0, 4.2f)), (TT.Brute, new Vector3(.5f, 0, 4.6f)), (TT.Titan, new Vector3(2.5f, 0, 5.4f))); yield return Wait(30); g.cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(4, 0, 0)); Bots(); See(guns, false); See(arms, false); Shot("robots_new"); Old(true); Shot("robots_old"); Old(false);
            // do they need their inner sides? The same robots from all around, with and without
            {
                Color32[] Pic() { c.targetTexture = to; c.clearFlags = CameraClearFlags.SolidColor; c.projectionMatrix = Matrix4x4.Perspective(46, asp, .05f, 60); c.Render(); c.targetTexture = null; c.ResetProjectionMatrix(); RenderTexture.active = to; var px = new Texture2D(to.width, to.height, TextureFormat.RGB24, false); px.ReadPixels(new Rect(0, 0, to.width, to.height), 0, 0); RenderTexture.active = null; var r = px.GetPixels32(); DestroyImmediate(px); return r; }
                void Sides(float k) { foreach (var x in robots) if (x && x.sharedMaterial.HasProperty("_Cull")) x.sharedMaterial.SetFloat("_Cull", k); }
                int Other(Color32[] p, Color32[] q) { int n = 0; for (int i = 0; i < p.Length; i++) if (Mathf.Abs(p[i].r - q[i].r) + Mathf.Abs(p[i].g - q[i].g) + Mathf.Abs(p[i].b - q[i].b) > 24) n++; return n; }
                var sides = new System.Text.StringBuilder("robots without their inner sides, share of their dots that look different (worst side): "); float top = 0, topAt = 0; RobotType topT = null; Vector3 Mid(RobotType t) => g.Enemies[0].Middle; void Stand(RobotType t, float w) { var mid = Mid(t); float d = Mathf.Max(1.7f, g.Enemies[0].Top * 1.25f); g.cam.transform.position = mid + Quaternion.Euler(0, w, 0) * new Vector3(0, (int)(w / 40) % 2 == 0 ? d * .3f : -d * .2f, -d); g.cam.transform.rotation = Quaternion.LookRotation(mid - g.cam.transform.position); }
                foreach (var t in new[] { TT.Drone, TT.Walker, TT.Brute, TT.Titan })          // (the wasp is the drone's model, and flies away)
                {
                    Crowd((t, new Vector3(0, t.fly ? 1.5f : 0, 4.4f))); for (int k = 0; k < 40; k++) g.Enemies[0].TickPuppet(.05f, eye, 0, g); Bots(); long body = 0, other = 0; float worst = 0; for (int k = 0; k < 9; k++) { Stand(t, k * 40); Sides(2); var a1 = Pic(); Sides(0); var a0 = Pic(); See(robots, false); var no = Pic(); See(robots, true); int d = Other(a1, a0), b = Other(a0, no); body += b; other += d; float part = 100f * d / Math.Max(1, b); worst = Mathf.Max(worst, part); if (part > top) { top = part; topAt = k * 40; topT = t; } } if (body < 20000) { ok = false; sides.Append("NOT SEEN: "); } sides.Append(t.id).Append(' ').Append((100.0 * other / Math.Max(1, body)).ToString("0.00")).Append("% of ").Append(body / 1000).Append(" thousand (").Append(worst.ToString("0.0")).Append("%), "); yield return null;
                }
                Say(sides.ToString()); if (topT != null) { Crowd((topT, new Vector3(0, topT.fly ? 1.5f : 0, 4.4f))); for (int k = 0; k < 40; k++) g.Enemies[0].TickPuppet(.05f, eye, 0, g); Bots(); Stand(topT, topAt); Sides(0); Shot("robots_sides_all"); Sides(2); Shot("robots_sides_out"); } g.cam.transform.SetPositionAndRotation(eye, Quaternion.identity);
            }
            Crowd((Story.Vedhalam, new Vector3(0, 0, 4.4f))); yield return Wait(30); g.cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(-2, 0, 0)); Bots(); Shot("robots_boss_new"); Old(true); Shot("robots_boss_old"); Old(false); See(guns, true); See(arms, true); foreach (var k in gm) Destroy(k.was); g.ToMenu(); yield return Wait(3); Destroy(to);
        }

        // every shot at the room leaves a mark, whether it goes up, level or down, and no invisible thing catches it
        IEnumerator Walls()
        {
            Loadout.SetGun(0, "rifle"); g.StartRun(true); yield return Wait(4); if (g.CheckState == "Scan") g.floor.CheckFloor(0); yield return Wait(1); var eye = new Vector3(0, 1.5f, 0); int all = 0, m0 = Fx.I.Marks.Made; string low = "";
            foreach (float p in new[] { -50f, -30, -12, -4, 0, 3, 8, 15, 25, 40, 60 }) { foreach (var x in g.Enemies) x.Destroy(); g.Enemies.Clear(); g.NoDrink(); g.cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(p, all * 31, 0)); int was = Fx.I.Marks.Made; g.Weapon.CheckShot(); if (Fx.I.Marks.Made != was + 1) low += " " + p; all++; yield return null; }
            int made = Fx.I.Marks.Made - m0; Say("marks on walls, floor and ceiling: " + made + " / " + all + (low.Length > 0 ? ", missing at" + low : "") + ", now " + Fx.I.Marks.Count); if (made != all) ok = false;
            // looking at a robot, every bullet of a long burst counts, spread or not
            g.cam.transform.SetPositionAndRotation(eye, Quaternion.identity); int hits = 0; const int N = 60; for (int i = 0; i < N; i++) { foreach (var x in g.Enemies) x.Destroy(); g.Enemies.Clear(); var e = g.CoopPuppet(TT.Walker, new Vector3(0, 0, 4 + i % 4), 180); for (int k = 0; k < 12; k++) e.TickPuppet(.05f, eye, 0, g); g.cam.transform.rotation = Quaternion.LookRotation(e.CheckMid - eye); g.Weapon.CheckAim(); int was = Fx.I.Marks.Made; Report.Begin("check"); g.Weapon.CheckShot(true); if (Report.RobotHits > 0) hits++; if (i % 12 == 0) yield return null; } foreach (var x in g.Enemies) x.Destroy(); g.Enemies.Clear();
            Say("bullets of a long burst at the robot under the crosshair: " + hits + " / " + N); if (hits < N) ok = false; g.ToMenu(); yield return Wait(3);
        }

        IEnumerator Mission(int m)
        {
            g.ToMenu(); yield return Wait(3); g.Hud.Show("story"); yield return Wait(8); if (m == 0) Shot("play_story");
            Loadout.SetGun(0, g.Weapon.IdOf((m * 5 + 4) % 12)); g.cam.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 0), Quaternion.identity); yaw = pitch = 0; g.StartStory(m); yield return Wait(4); if (m == 0) Shot("play_scan"); g.floor.CheckFloor(0); yield return null;
            string gun = g.Weapon.NameOf(g.Weapon.Cur); float t = 0; int pics = 0, reloads = 0; bool was = false, man = false, boss = false; float low = 999;
            while (t < 420 && (g.CheckState == "Play" || Film.On || g.Hud.Asking))
            {
                if (Film.On) { Film.I.CheckRun(1.05f); yield return null; continue; } if (g.Hud.CheckAskReady) { g.Hud.CheckAsk(1); yield return null; continue; } if (Story.CheckShotWanted && Story.CheckBoss != null) { Look(Story.CheckBoss.CoreAt, true); yield return null; t += Time.deltaTime; continue; }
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
        // the scan: on the host's phone, then the way a friend sees it. A phone with the crest on its screen hangs in the room
        /* ---------- SEVEN DOORS: a whole match, played by the computer ---------- */
        // what the camera sees now, with its own lens. hud: with the gun and the play screen
        void See(string name, bool hud = true)
        {
            skip = true; var cv = g.Hud.CheckCanvas; var c = g.cam; var v = g.viewCam; float asp = rt.width / (float)rt.height; c.targetTexture = rt; c.projectionMatrix = Matrix4x4.Perspective(c.fieldOfView, asp, c.nearClipPlane, c.farClipPlane); c.Render(); c.targetTexture = null; c.ResetProjectionMatrix();
            if (hud) { if (v.enabled) { var vp = v.projectionMatrix; v.targetTexture = rt; v.projectionMatrix = Matrix4x4.Perspective(ViewSync.GunFov, asp, v.nearClipPlane, v.farClipPlane); v.Render(); v.targetTexture = null; v.projectionMatrix = vp; } bool shown = cv.enabled; cv.enabled = true; TT.SetLayer(cv.gameObject, 5); Canvas.ForceUpdateCanvases(); ui.Render(); cv.enabled = shown; }
            RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG()); RenderTexture.active = null; Destroy(t);
        }
        void From(string name, Vector3 p, Vector3 at, float fov = 54) { var c = g.cam; float f = c.fieldOfView; c.transform.SetPositionAndRotation(p, Quaternion.LookRotation(at - p)); c.fieldOfView = fov; if (SdStreet.I) SdStreet.I.Tick(0, c); See(name, false); c.fieldOfView = f; }
        // somebody close by, from the front
        void Portrait(string name, SdMan m) { var W = SdStreet.I.W; var mid = m.p + Vector3.up * (m.Up ? 1.15f : .4f); for (int k = 0; k < 8; k++) { var d = Quaternion.Euler(-6, m.yaw + new[] { 28, -28, 55, -55, 95, -95, 150, 180 }[k], 0) * Vector3.forward; if (W.Ray(mid, d, 3.4f, out _, out _, out _, 3)) continue; From(name, mid + d * 3.1f, mid, 40); return; } From(name, mid + Vector3.up * 1.2f + Quaternion.Euler(0, m.yaw, 0) * Vector3.forward * 1.8f, mid, 60); }
        // triangles that the camera really has to draw now
        static string Count(Camera c) { var pl = GeometryUtility.CalculateFrustumPlanes(c); long street = 0, men = 0, rest = 0; int calls = 0; foreach (var r in FindObjectsOfType<Renderer>()) { if (!r.enabled || !r.gameObject.activeInHierarchy || (c.cullingMask & 1 << r.gameObject.layer) == 0 || !GeometryUtility.TestPlanesAABB(pl, r.bounds)) continue; var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; long n = 0; if (m) for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; int p = r.sharedMaterial ? r.sharedMaterial.passCount : 1; calls += p * Mathf.Max(1, r.sharedMaterials.Length); if (r is SkinnedMeshRenderer || r.name.StartsWith("held")) men += n * p; else if (r.transform.parent && r.transform.parent.name == "Street") street += n; else rest += n; } return "street " + street / 1000 + "k, people " + men / 1000 + "k, rest " + rest / 1000 + "k triangles, " + calls + " calls"; }
        static string Stat(string n) { try { var t = Type.GetType("UnityEditor.UnityStats, UnityEditor.CoreModule") ?? Type.GetType("UnityEditor.UnityStats, UnityEditor"); return t.GetProperty(n).GetValue(null).ToString(); } catch { return "?"; } }
        // twelve pictures, one fifteenth of a second apart, on one sheet: how somebody moves. own: with your own eyes
        IEnumerator Strip(string name, SdMan m, bool own)
        {
            const int W = 600, H = 270; var sheet = new Texture2D(W * 3, H * 4, TextureFormat.RGB24, false); var small = new RenderTexture(W, H, 0); float side = 0; for (int k = 0; k < 12 && g.Doors; k++)
            {
                float t0 = Time.time; while (Time.time - t0 < .066f) yield return null; var c = g.cam; float f0 = c.fieldOfView; skip = true; var p0 = c.transform.position; var q0 = c.transform.rotation;
                if (!own) { var w = SdStreet.I.W; var mid = m.p + Vector3.up * (m.Up ? 1.0f : .6f); if (side == 0) { side = 90; foreach (float y in new[] { 75f, -75f, 45f, -45f, 120f, -120f }) if (!w.Ray(mid, Quaternion.Euler(0, m.yaw + y, 0) * Vector3.forward, 3.8f, out _, out _, out _, 3)) { side = y; break; } side += m.yaw; } var eye = mid + Quaternion.Euler(-4, side, 0) * Vector3.forward * 3.5f; c.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(mid - eye)); c.fieldOfView = 38; }
                float asp = rt.width / (float)rt.height; c.targetTexture = rt; c.projectionMatrix = Matrix4x4.Perspective(c.fieldOfView, asp, c.nearClipPlane, c.farClipPlane); c.Render(); c.targetTexture = null; c.ResetProjectionMatrix(); var v = g.viewCam; if (own && v.enabled) { var vp = v.projectionMatrix; v.targetTexture = rt; v.projectionMatrix = Matrix4x4.Perspective(ViewSync.GunFov, asp, v.nearClipPlane, v.farClipPlane); v.Render(); v.targetTexture = null; v.projectionMatrix = vp; }
                c.transform.SetPositionAndRotation(p0, q0); c.fieldOfView = f0; Graphics.Blit(rt, small); RenderTexture.active = small; sheet.ReadPixels(new Rect(0, 0, W, H), k % 3 * W, (3 - k / 3) * H); RenderTexture.active = null;
            }
            sheet.Apply(); File.WriteAllBytes(Path.Combine(dir, name + ".png"), sheet.EncodeToPNG()); Destroy(sheet); small.Release(); Destroy(small);
        }
        void Blind2(bool on) { g.cam.enabled = !on; g.viewCam.enabled = !on; g.Hud.CheckCanvas.enabled = !on; }
        IEnumerator Doors(bool all)
        {
            g.ToMenu(); yield return Wait(3); g.Hud.CheckModes(); yield return Wait(30); Shot("sd_modes"); if (room) room.SetActive(false); SevenDoors.Demo = true; var sw = System.Diagnostics.Stopwatch.StartNew(); g.StartDoors(); yield return Wait(3); Shot("sd_loading"); int n = 0; while (g.Doors && !g.Doors.Live && n++ < 4000) yield return null;
            if (!g.Doors || !g.Doors.Live) { Say("SEVEN DOORS DID NOT START: " + (SdStreet.I ? SdStreet.I.Broken : "no street")); ok = false; yield break; } var D = g.Doors; var M = D.M; var S = D.S; Say("seven doors: ready after " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s, " + n + " pictures"); for (int i = 0; i < 8; i++) { var b = D.BodyOf(i); if (b == null) { Say("NO BODY for " + M.men[i].name); ok = false; } }
            yield return Wait(12); See("sd_flight1"); yield return Wait(24); See("sd_flight2"); yield return Wait(40); See("sd_flight3"); while (g.Doors && M.phase == SdPhase.Ready) yield return null; yield return Wait(8); See("sd_go");
            float Way(SdDoor d) => M.W.Ray(d.p + d.o * .15f + Vector3.up * 1.62f, d.o, 5.6f, out float t, out _, out _, 3) ? Mathf.Max(.8f, t - .35f) : 5.2f; foreach (var d in M.W.doors) { float w = Way(d); From("sd_door" + d.n, d.p + d.o * w + Vector3.Cross(Vector3.up, d.o) * (w > 4 ? 1.1f : .2f) + Vector3.up * 1.62f, d.p + Vector3.up * 1.35f, 60); } From("sd_street_e", new Vector3(-20, 1.62f, 0), new Vector3(10, 2.2f, .5f), 62); From("sd_street_w", new Vector3(20, 1.62f, .3f), new Vector3(-10, 2.2f, 0), 62); From("sd_above", new Vector3(-27, 15, -14), new Vector3(2, 0, 1), 58);
            yield return null; yield return null; Say("in view: " + Count(g.cam)); Say("to draw: " + Stat("batches") + " batches, " + Stat("setPassCalls") + " changes, " + Stat("triangles") + " triangles");
            // the match itself; between two pictures nothing is drawn, so it runs fast
            var got = new HashSet<string>(); bool Once(string k) => got.Add(k); float next = 4, played = 0; int faces = 0; long cpu = 0; int cn = 0; sw.Restart(); SdRule was = SdRule.None; int at = M.at; float opened = -1; Blind2(true);
            while (g.Doors && M.phase == SdPhase.Play && played < (all ? 700 : 120))
            {
                yield return null; played += Time.deltaTime; cpu += 0; cn++; string want = null; var me = D.Me;
                if (played > next && got.Count < 70 && faces < 14) { SdMan b = null; foreach (var m in M.men) if (m.id != 0 && m.alive && (b == null || UnityEngine.Random.value < .3f)) b = m; if (b != null) { next = played + (faces < 6 ? 3.5f : 22); string kind = b.lying ? "lying" : b.air ? "jump" : b.reload > 0 ? "reload" : b.sprint ? "run" : b.ads ? "aim" : b.stand < .5f ? "low" : "walk"; if (Once("face_" + kind) || faces < 6) { faces++; Blind2(false); yield return null; Portrait("sd_man" + faces + "_" + kind, b); Blind2(true); } } }
                { SdMan b = null; string film = null; foreach (var m in M.men) { if (m.id == 0 || (m.p - me.p).magnitude < 2) continue; float sp = m.vel.magnitude; string f = !m.alive && m.back > SdMatch.BackIn - .12f ? "fall" : m.lying ? null : m.air && m.vy > 3 ? "jump" : m.slide > .5f ? "slide" : m.reload > 1.2f && m.Up ? "reload" : m.sprint && sp > 5.6f ? "run" : !m.sprint && sp > 3.4f && m.Up ? "walk" : null; if (f != null && !got.Contains("film_" + f)) { b = m; film = f; break; } } if (film != null) { got.Add("film_" + film); Blind2(false); yield return Strip("sd_film_" + film, b, false); Blind2(true); continue; } }
                if (me.Up && me.sprint && me.vel.magnitude > 5 && Once("own_run")) { Blind2(false); yield return Strip("sd_film_own_run", me, true); Blind2(true); continue; } if (me.Up && me.brain != null && me.brain.Wants > 0 && Once("own_shot")) { Blind2(false); yield return Strip("sd_film_own_shot", me, true); Blind2(true); continue; }
                if (D.Guide.Shown && D.Guide.Metres > 9 && !got.Contains("way3")) { string wn = D.Guide.What == SdDo.Shoot ? "way1" : D.Guide.What == SdDo.Key ? "way2" : "way3"; if (Once(wn)) { Blind2(false); yield return Wait(4); if (D.Guide.Shown) { var a5 = D.Guide.Ahead(5); var dw = a5 - me.p; dw.y = 0; dw = dw.normalized; From("sd_" + wn, me.Eye - dw * .3f, me.Eye + dw * 6 + Vector3.down * 1.6f, 62); } else got.Remove(wn); Blind2(true); continue; } } if (me.ads && me.Up && g.Weapon.Aim > .9f && Once("aim")) want = "sd_aim"; else if (!me.alive && me.back < 3.4f && Once("fallen")) want = "sd_fallen"; else if (me.keys > 1 && Once("keys")) want = "sd_keys"; else if (M.rule != was) { was = M.rule; if (was != SdRule.None && Once("rule" + was)) want = "sd_rule_" + was; } else if (me.lying && Once("lie")) want = "sd_lie"; else if (played > 12 && me.Up && Once("p1")) want = "sd_play1"; else if (played > 32 && me.Up && Once("p2")) want = "sd_play2"; else if (played > 75 && me.Up && Once("p3")) want = "sd_play3"; else if (M.Last && me.Up && Once("last")) want = "sd_last";
                if (M.at != at) { int dn = M.order[Mathf.Clamp(at, 0, 6)]; at = M.at; opened = .8f; if (Once("open" + (at < 3 ? at : 9))) { Blind2(false); yield return Wait(26); var d = M.W.doors[dn - 1]; From("sd_open" + dn, d.p + d.o * Mathf.Min(4.2f, Way(d)) + Vector3.up * 1.6f, d.p + Vector3.up * 1.3f, 58); Blind2(true); } }
                if (want != null) { int wait = want.StartsWith("sd_rule") ? 75 : want == "sd_fallen" ? 1 : 10; Blind2(false); yield return Wait(wait); if (g.Doors) See(want); Blind2(true); }
            }
            Blind2(false); Say("match: " + played.ToString("0") + " s played in " + sw.Elapsed.TotalSeconds.ToString("0") + " s, " + M.score[0] + ":" + M.score[1] + ", doors " + M.at + ", winner " + M.winner + ", my kills " + D.Me.kills + ", falls " + D.Me.deaths + ", shots " + M.shots + ", hits " + M.hits + ", one picture without drawing " + (sw.Elapsed.TotalMilliseconds / Mathf.Max(1, cn)).ToString("0.0") + " ms"); if (D.Me.kills + D.Me.deaths == 0) { Say("NOBODY FOUGHT WITH ME"); ok = false; }
            if (M.phase != SdPhase.Over) { M.Finish(0); } yield return Wait(40); See("sd_won"); yield return Wait(170); See("sd_results");
            // the lesson before the first match, done by the computer
            SevenDoors.LessonInCheck = true; g.Again(); n = 0; while (g.Doors && !g.Doors.Live && n++ < 4000) yield return null; SevenDoors.LessonInCheck = false; if (g.Doors) { var q = g.Doors; int step = -1; float t = 0, since = 0; string steps = ""; while (g.Doors && q.InLesson && t < 90) { yield return null; t += Time.deltaTime; since += Time.deltaTime; if (q.Guide.Step != step) { step = q.Guide.Step; since = 0; steps += " " + step + " at " + t.ToString("0") + " s,"; } if (since > (step == 4 ? 1.6f : .5f) && Once("les" + step)) See("sd_lesson" + step); if (since > 5.5f && step == 4 && Once("les5")) See("sd_lesson5"); } Say("lesson:" + steps + (q.InLesson ? " NOT finished" : " then the match") + ", " + q.M.phase); if (q.InLesson) ok = false; yield return Wait(60); See("sd_after"); }
            // buttons, pause and the control editor, played by hand
            SevenDoors.Demo = false; g.Again(); n = 0; while (g.Doors && !g.Doors.Live && n++ < 4000) yield return null; while (g.Doors && g.Doors.M.phase == SdPhase.Ready) yield return null; if (g.Doors) { var q = g.Doors; yield return Wait(20); q.CheckWalk(new Vector2(0, 1), 60); yield return Wait(70); See("sd_hand"); q.Pause(true); yield return Wait(3); See("sd_pause"); g.Hud.CheckEdit(1); yield return Wait(3); See("sd_edit1"); g.Hud.CheckEdit(2); yield return Wait(3); See("sd_edit2"); g.Hud.EditDone(); q.Pause(false); yield return Wait(5); Say("again: " + g.CheckState + ", walked " + q.Walked.ToString("0.0") + " m"); }
            // match after match: nothing may be left behind
            string Things() { int N<T>() where T : UnityEngine.Object => Resources.FindObjectsOfTypeAll<T>().Length; return N<Mesh>() + " shapes, " + N<Material>() + " materials, " + N<Texture>() + " pictures, " + N<GameObject>() + " things, " + N<AudioSource>() + " speakers, " + UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576 + " MB"; }
            for (int k = 0; k < 5; k++) { g.Again(); n = 0; while (g.Doors && !g.Doors.Live && n++ < 4000) yield return null; yield return Wait(30); if (k % 2 == 1) { g.Doors.M.Finish(k % 4 == 1 ? 0 : 1); yield return Wait(150); } Resources.UnloadUnusedAssets(); GC.Collect(); yield return Wait(4); Say("match " + (k + 3) + ": " + Things()); }
            yield return Friends(); Waste(); g.ToMenu(); if (room) room.SetActive(true); yield return Wait(40); Shot("sd_home"); Resources.UnloadUnusedAssets(); GC.Collect(); yield return Wait(4); Say("at home: " + Things()); Say("home again: " + g.CheckState + ", camera " + g.cam.clearFlags + ", street " + (SdStreet.I ? "STILL THERE" : "gone"));
        }
        // with friends: first this app leads and five pretended phones come in over real sockets, then somebody else leads and this app is a guest
        IEnumerator Friends()
        {
            SevenDoors.Demo = true; if (room) room.SetActive(false); g.ToMenu(); yield return Wait(5); g.OpenStreet(); yield return Wait(40); Shot("net_where"); g.Hud.Show("sdfind"); yield return Wait(40); Shot("net_find0"); if (!SdParty.Make()) { Say("NO ROOM: " + SdParty.Note); ok = false; yield break; } g.Hud.Show("sdroom"); yield return Wait(4); var cr = SdCrowd.Come(g, 5); float t = 0; while (!cr.AllIn && (t += Time.unscaledDeltaTime) < 12) yield return null; yield return Wait(50); Shot("net_room1"); Say("friends: " + SdParty.N.People + " people in the room after " + t.ToString("0.0") + " s, number " + SdParty.Number); if (SdParty.N.People != 6) ok = false;
            for (int turn = 0; turn < 2; turn++)
            {
                SdCrowd lead = null; if (turn == 1) { g.ToMenu(); yield return Wait(10); lead = SdCrowd.Lead(g, 5); g.OpenStreet("sdfind"); t = 0; while (SdParty.Found.Count == 0 && (t += Time.unscaledDeltaTime) < 6) yield return null; yield return Wait(20); Shot("net_find1"); Say("rooms in the list: " + SdParty.Found.Count + (SdParty.Found.Count > 0 ? ", " + SdParty.Found[0].name + " " + SdParty.Found[0].people + " people" : " (no broadcast here)")); SdParty.Join("127.0.0.1", SdCrowd.Port); t = 0; while (SdParty.Joining && (t += Time.unscaledDeltaTime) < 8) yield return null; yield return Wait(40); Shot("net_room2"); Say("this app as a guest: " + (SdParty.N != null ? "seat " + SdParty.N.My + ", " + SdParty.N.People + " people" : "NOT IN THE ROOM: " + SdParty.Note)); if (SdParty.N == null) { ok = false; lead.Go(); yield break; } }
                if (turn == 0) SdParty.Start(); else lead.Leader.Start(new System.Random(4)); int n = 0; while (!(g.Doors && g.Doors.Live) && n++ < 6000) { yield return null; if (n == 40) Shot("net_wait" + (turn + 1)); } if (!g.Doors || !g.Doors.Live) { Say("MATCH WITH FRIENDS DID NOT START, turn " + turn); ok = false; yield break; } var D = g.Doors; var M = D.M; n = 0; while (g.Doors && M.phase == SdPhase.Ready && n++ < 2000) yield return null; Blind2(true); float played = 0; var who = turn == 0 ? cr : lead; string pic = "net_play" + (turn + 1); int pics = 0; Vector3[] at = new Vector3[8]; int fr = 0, jerk = 0; float up = 0; for (int i = 0; i < 8; i++) at[i] = M.men[i].p;
                while (g.Doors && M.phase == SdPhase.Play && played < 50) { yield return null; float dt = Time.deltaTime; played += dt; if (D.Me.Up) up += dt; for (int i = 0; i < 8; i++) { var m = M.men[i]; float d = (m.p - at[i]).magnitude; if (m != D.Me && m.alive && !m.lying && d < 3) { fr++; if (d > .06f + m.vel.magnitude * dt * 2.4f) jerk++; } at[i] = m.p; } if (played > 9 + pics * 14 && pics < 3 && D.Me.Up) { pics++; Blind2(false); yield return Wait(6); if (g.Doors) See(pic + pics); Blind2(true); } }
                Blind2(false); var H = SdParty.N as SdHostNet; Say((turn == 0 ? "leading" : "as a guest") + ": " + played.ToString("0") + " s, " + M.score[0] + ":" + M.score[1] + ", my kills " + D.Me.kills + ", falls " + D.Me.deaths + ", others jerk in " + jerk + " of " + fr + " steps, " + who.Tell + (H != null ? ", hits taken " + H.Accepted + ", refused " + H.Refused : ", late " + ((SdGuestNet)SdParty.N).DelayNow.ToString("0.00") + " s") + "; " + SevenDoors.Told); if (fr == 0 || jerk > fr * .02f || M.phase == SdPhase.Ready) { Say("NOT GOOD: friends do not move well"); ok = false; }
                (turn == 0 ? M : lead.Leader.M).Finish(0); { float t9 = Time.unscaledTime; while (Time.unscaledTime - t9 < 6.5f) yield return null; } See("net_over" + (turn + 1)); if (turn == 0) { SdParty.ToRoom(); yield return Wait(60); Shot("net_room3"); Say("back in the room: " + g.CheckState + ", " + (SdParty.N != null ? SdParty.N.People + " people" : "no room")); cr.Go(); yield return Wait(20); Say("the friends have gone: " + SdParty.N.People + " left"); if (SdParty.N.People != 1) ok = false; }
                else { SdParty.ToRoom(); lead.Leader.Lobby(); yield return Wait(40); lead.Go(); t = 0; while (SdParty.N != null && (t += Time.unscaledDeltaTime) < 12) yield return null; yield return Wait(10); Shot("net_gone"); Say("the leader has gone: " + g.CheckState + ", " + (SdParty.N == null ? "out of the room, \"" + SdParty.Note + "\"" : "STILL IN THE ROOM")); if (SdParty.N != null) ok = false; }
            }
            SevenDoors.Demo = false; g.ToMenu(); if (room) room.SetActive(true); yield return Wait(10); Say("after friends: " + g.CheckState + ", street " + (SdStreet.I ? "STILL THERE" : "gone"));
        }
        IEnumerator Scan()
        {
            g.Mp.CheckScanner(0); yield return Wait(30); Shot("scan_host1"); g.Mp.CheckScanner(.62f); yield return Wait(45); Shot("scan_host2"); g.Mp.CheckScanner(-1); yield return Wait(4); var eye = new Vector3(0, 1.5f, 0); g.cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(9, 0, 0));
            var ph = GameObject.CreatePrimitive(PrimitiveType.Cube); ph.name = "host's phone"; ph.transform.localScale = new Vector3(.160f, .074f, .008f); ph.transform.SetPositionAndRotation(eye + g.cam.transform.rotation * new Vector3(-.02f, -.01f, .30f), Quaternion.Euler(24, 17, -7)); ph.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = new Color(.04f, .045f, .07f) }; Destroy(ph.GetComponent<Collider>()); var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetPositionAndRotation(ph.transform.position + ph.transform.rotation * new Vector3(.0375f, 0, -.0046f), ph.transform.rotation); q.transform.localScale = Vector3.one * Mp.SquareSize; q.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Texture")) { mainTexture = Resources.Load<Texture2D>("rw_square") };
            var pose = new Pose(q.transform.position, Quaternion.LookRotation(q.transform.up, -q.transform.forward)); for (int i = 0; i < 40; i++) { g.Mp.CheckScan(null, 0, false); yield return null; } Shot("scan_find"); for (int i = 0; i < 9; i++) { g.Mp.CheckScan(pose, i / 75f, false); yield return null; } Shot("scan_snap"); for (int i = 9; i < 52; i++) { g.Mp.CheckScan(pose, i / 75f, false); yield return null; } Shot("scan_hold"); g.Mp.CheckScan(pose, 1, true); yield return null; float t0 = Time.unscaledTime; while (Time.unscaledTime - t0 < .42f) yield return null; Shot("scan_done"); yield return Wait(4); g.Mp.CheckScanEnd(); Destroy(ph); Destroy(q); yield return Wait(10); Say("scan screens drawn, state " + g.CheckState);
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
            { var fp = Path.GetFullPath(Path.Combine(Application.dataPath, "../../tools/studiocheck/face.rwf")); g.Mp.CheckFriends(4, File.Exists(fp) ? FacePic.From(File.ReadAllBytes(fp)) : null); yield return Wait(200); Shot("play_lobby5"); yield return Scan(); if (g.Mp.Me != null) g.Mp.Me.kills = 8; g.Mp.CheckEnd(Mp.MyName + " WINS"); yield return Wait(120); Shot("play_results"); }
            g.ToMenu(); yield return Wait(10); Say("back home: " + g.CheckState);
        }
    }
}
#endif
