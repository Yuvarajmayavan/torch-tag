// The first time a phone draws something new, its graphics chip has to translate the look of it, and the picture stands still
// for a moment: at the first robot, the first shot, the first explosion, the first gate. So everything a fight can show is
// drawn once while the loading screen is up: very small, far away from everything, by a camera of its own. The chip remembers
// it, so this is slow only at the first start after an update.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TorchTag
{
    public static class Warm
    {
        // far from the room, the stage, the portraits and the player (a data core would be "collected" at his feet)
        static readonly Vector3 At = new Vector3(400, -700, 400);
        public static bool Done { get; private set; } public static float Part { get; private set; } public static float Took { get; private set; } public static string Bad { get; private set; } = "";

        public static IEnumerator Run(Game g)
        {
            Done = false; Part = 0; Bad = ""; float t0 = Time.realtimeSinceStartup; bool sound = Sfx.I && Sfx.I.soundOn; if (Sfx.I) Sfx.I.soundOn = false;
            var root = new GameObject("warm").transform; root.position = At; RenderTexture rt = null; Camera eye = null; Light lamp = null, shot = null; var now = new List<GameObject>(); Enemy robot = null; var made = new List<Material>();
            void Try(string what, Action a) { try { a(); } catch (Exception e) { Bad += what + " "; Debug.LogWarning("Room Wars: warm-up " + what + ": " + e); } }
            Transform Bit(PrimitiveType t, Material m, Vector3 p, float s, int layer, bool shade)
            {
                var b = GameObject.CreatePrimitive(t); var c = b.GetComponent<Collider>(); if (c) UnityEngine.Object.Destroy(c); b.layer = layer; b.transform.SetParent(root, false); b.transform.localPosition = p; b.transform.localScale = Vector3.one * s; var r = b.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.receiveShadows = shade; r.shadowCastingMode = shade ? ShadowCastingMode.On : ShadowCastingMode.Off; now.Add(b); return b.transform;
            }
            Material New(string shader, Texture tx) { var s = Shader.Find(shader); if (!s) return null; var m = new Material(s) { mainTexture = tx }; made.Add(m); return m; }
            void Clear() { if (Voice.I) Voice.I.OnceEnd(); foreach (var o in now) if (o) UnityEngine.Object.Destroy(o); now.Clear(); if (robot != null) { robot.Destroy(); robot = null; } }
            // once with the light of a shot, once without
            void Draw() { if (!eye) return; bool sun = g.sun && g.sun.enabled; if (g.sun) g.sun.enabled = true; if (lamp) lamp.enabled = shot.enabled = true; eye.Render(); if (lamp) lamp.enabled = shot.enabled = false; eye.Render(); if (g.sun) g.sun.enabled = sun; }

            Try("camera", () =>
            {
                rt = new RenderTexture(128, 128, 24) { antiAliasing = QualitySettings.antiAliasing > 1 ? QualitySettings.antiAliasing : 1, name = "warm" }; eye = new GameObject("eye").AddComponent<Camera>(); eye.CopyFrom(g.cam); eye.enabled = false; eye.targetTexture = rt; eye.cullingMask = ~0; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = Color.gray; eye.ResetProjectionMatrix(); eye.fieldOfView = 60; eye.nearClipPlane = .05f; eye.farClipPlane = 14;
                eye.transform.SetParent(root, false); eye.transform.localPosition = new Vector3(0, 1.3f, -4); eye.transform.localRotation = Quaternion.Euler(5, 0, 0);
                lamp = new GameObject("lamp").AddComponent<Light>(); lamp.transform.SetParent(root, false); lamp.transform.localPosition = new Vector3(0, 1.4f, -1.2f); lamp.type = LightType.Point; lamp.range = 6; lamp.intensity = 1; lamp.shadows = LightShadows.None; lamp.renderMode = LightRenderMode.ForcePixel; lamp.cullingMask = 1 << Weapon.ViewLayer; lamp.enabled = false;
                // the light of a shot is a light of another kind (Weapon.cs): it falls on robots, arms and things too
                shot = new GameObject("shot").AddComponent<Light>(); shot.transform.SetParent(root, false); shot.transform.localPosition = new Vector3(.2f, 1.2f, -1.4f); shot.type = LightType.Point; shot.range = 6; shot.intensity = 1; shot.shadows = LightShadows.None; shot.renderMode = LightRenderMode.ForceVertex; shot.enabled = false;
            });
            var jobs = new List<KeyValuePair<string, Action>>(); void Job(string n, Action a) => jobs.Add(new KeyValuePair<string, Action>(n, a));
            // the gun, the hands, the glass of a sight, shadows on the floor
            Job("gun", () =>
            {
                if (g.matGun) { Bit(PrimitiveType.Cube, g.matGun, new Vector3(-1, 1, 0), .4f, 0, true); Bit(PrimitiveType.Cube, g.matGun, new Vector3(-.5f, 1, 0), .4f, 0, false); Bit(PrimitiveType.Cube, g.matGun, new Vector3(0, 1, 0), .4f, Weapon.ViewLayer, true); Bit(PrimitiveType.Cube, g.matGun, new Vector3(.5f, 1, 0), .4f, Weapon.ViewLayer, false); }
                if (Arms.Mat) { Bit(PrimitiveType.Cube, Arms.Mat, new Vector3(1, 1, 0), .4f, Weapon.ViewLayer, true); Bit(PrimitiveType.Cube, Arms.Mat, new Vector3(1, 1.5f, 0), .4f, Weapon.ViewLayer, false); }
                var gl = New("RoomWars/GunGlass", null); if (gl) Bit(PrimitiveType.Quad, gl, new Vector3(0, 1.6f, 0), .3f, Weapon.ViewLayer, false); if (g.floor && g.floor.shadowMat) Bit(PrimitiveType.Quad, g.floor.shadowMat, Vector3.zero, 4, 0, true).localRotation = Quaternion.Euler(90, 0, 0);
            });
            // sparks, smoke, fire, flashes, tracers, bullet marks, wreckage, the whirl a robot comes out of
            Job("effects", () => { if (Fx.I) Fx.I.Once(At + Vector3.up); });
            Job("effects 2", () => { if (Fx.I) Fx.I.Once(At + Vector3.up); });
            foreach (var t in TT.RobotTypes) { var type = t; Job(type.id, () => { robot = g.WarmRobot(type, At + new Vector3(0, type.fly ? 1 : 0, 0)); if (robot != null) robot.model.localScale = Vector3.one * Mathf.Min(1, type.scale); if (g.ShieldMat) Bit(PrimitiveType.Sphere, g.ShieldMat, new Vector3(0, 1, 0), 1.5f, 0, false); }); }
            // a gate, a core, the circle, the energy drink
            Job("mission", () => { var a = Gate.Make(g, At + Vector3.left, 100); a.transform.localScale = Vector3.one; now.Add(a.gameObject); var b = Core.Make(g, At + Vector3.right); now.Add(b.gameObject); var c = Circle.Make(g, At); now.Add(c.gameObject); var d = EnergyDrink.Make(g, At + Vector3.up * 1.5f); now.Add(d.gameObject); });
            Job("people", () => { var h = New("RoomWars/Holo", Texture2D.whiteTexture); if (h) { h.SetFloat("_Show", 1); Bit(PrimitiveType.Cube, h, new Vector3(-.5f, 1, 0), .5f, 0, false); } var o = New("RoomWars/Outline", Texture2D.whiteTexture); if (o) Bit(PrimitiveType.Quad, o, new Vector3(.5f, 1, 0), .5f, 0, false); });

            // the story: the seventh door with the place behind it, the last boss with its tree and veil, a person in the room
            Job("door", () => { var d = Door7.Make(root, 0, g.matAdd, false); if (!d) return; now.Add(d.gameObject); d.There(); d.Snap(.7f, Door7.Gold, 1); });
            Job("last boss", () => { robot = g.WarmRobot(Story.Vedhalam, At); if (robot != null) robot.model.localScale = Vector3.one; var v = New("RoomWars/Veil", null); if (v) Bit(PrimitiveType.Sphere, v, new Vector3(0, 1, 0), 1.6f, 0, false); var p = New("RoomWars/Fighter", Texture2D.whiteTexture); if (p) Bit(PrimitiveType.Cube, p, new Vector3(1.2f, 1, 0), .4f, 0, true); });
            Job("night", () => { var n = New("RoomWars/Room", null); if (!n) return; var q = Bit(PrimitiveType.Quad, n, Vector3.zero, 1, 0, false); q.GetComponent<MeshFilter>().sharedMesh = RoomShade.Sheet; });
            Job("letters", () => { if (g.Hud) g.Hud.WarmText(); });
            Job("voice", () => { if (Voice.I) Voice.I.Once(); });
            Job("person finder", () => { if (Settings.CameraLock && g.People && g.People.Eyes) g.People.Eyes.Ready(); });

            for (int i = 0; i < jobs.Count; i++)
            {
                Try(jobs[i].Key, jobs[i].Value); yield return null; Try(jobs[i].Key, Draw); yield return null; Try(jobs[i].Key, Clear); Part = (i + 1f) / jobs.Count;
            }
            if (eye) eye.targetTexture = null; UnityEngine.Object.Destroy(root.gameObject); if (rt) { rt.Release(); UnityEngine.Object.Destroy(rt); } foreach (var m in made) UnityEngine.Object.Destroy(m); if (Sfx.I) Sfx.I.soundOn = sound;
            Took = Time.realtimeSinceStartup - t0; Done = true; Debug.Log("Room Wars: warm-up " + Took.ToString("0.0") + " s" + (Bad.Length > 0 ? ", not done: " + Bad : ""));
        }
    }
}
