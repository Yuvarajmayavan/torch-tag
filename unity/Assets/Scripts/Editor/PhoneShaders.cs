// Every shader of the game, compiled the way the phone needs it (OpenGL ES 3). The checks draw with a computer's graphics, where
// a shader can work that the phone's compiler refuses: in 0.9.34 the seventh door was such a one, and nobody saw it.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace TorchTag.EditorTools
{
    public static class PhoneShaders
    {
        // how many do not compile
        public static int Check()
        {
            int ok = 0, passes = 0; var bad = new List<string>(); var mode = new ShaderTagId("LightMode");
            foreach (var id in AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(id); if (!path.EndsWith(".shader")) continue; var sh = AssetDatabase.LoadAssetAtPath<Shader>(path); if (!sh) continue; bool fine = true; var data = ShaderUtil.GetShaderData(sh);
                for (int s = 0; s < data.SubshaderCount && fine; s++) for (int p = 0; p < data.GetSubshader(s).PassCount && fine; p++)
                    {
                        var pass = data.GetSubshader(s).GetPass(p); string m = pass.FindTagValue(mode).name ?? ""; var sets = m == "ForwardBase" ? new[] { new[] { "DIRECTIONAL" }, new[] { "DIRECTIONAL", "LIGHTPROBE_SH" } } : m == "ForwardAdd" ? new[] { new[] { "POINT" }, new[] { "DIRECTIONAL" } } : m.ToUpperInvariant() == "SHADOWCASTER" ? new[] { new[] { "SHADOWS_DEPTH" }, new[] { "SHADOWS_CUBE" } } : sh.name == "RoomWars/Camera" ? new[] { new string[0], new[] { "ARCORE_ENVIRONMENT_DEPTH_ENABLED" } } : new[] { new string[0] };
                        foreach (var keys in sets) foreach (var type in new[] { ShaderType.Vertex, ShaderType.Fragment })
                            {
                                if (!fine || !pass.HasShaderStage(type)) continue; passes++; var info = pass.CompileVariant(type, keys, ShaderCompilerPlatform.GLES3x, BuildTarget.Android); string e = info.Success ? null : "did not compile";
                                if (info.Messages != null) foreach (var x in info.Messages) if (x.severity == ShaderCompilerMessageSeverity.Error) { e = x.message + " line " + x.line; break; }
                                // written in the phone's own language: Unity hands it on as it is, so tools/camera/test.py reads it, and tools/gpu counts the work
                                if (info.ShaderData != null) try { bool cam = sh.name == "RoomWars/Camera"; string to = cam ? "../build/studio/" : "../build/studio/glsl/"; Directory.CreateDirectory(to); File.WriteAllBytes(to + (cam ? "camera_" + type + keys.Length : sh.name.Replace('/', '-') + "_" + s + p + "_" + type + "_" + string.Join("-", keys)) + ".txt", info.ShaderData); } catch (Exception) { }
                                if (e != null) { fine = false; bad.Add(sh.name + " (" + type + " " + string.Join(" ", keys) + "): " + e); }
                            }
                    }
                if (fine) ok++;
            }
            Debug.Log("[TorchTag] shaders for the phone: " + ok + " fine, " + bad.Count + " broken, " + passes + " programs" + (bad.Count > 0 ? "\n  " + string.Join("\n  ", bad) : "")); return bad.Count;
        }
        // during the build: whatever the phone's compiler complains about
        public static readonly List<string> Said = new List<string>();
        public static void Listen(bool on) { Application.logMessageReceived -= Hear; if (on) { Said.Clear(); Application.logMessageReceived += Hear; } }
        static void Hear(string m, string stack, LogType t) { if (m != null && m.StartsWith("Shader error", StringComparison.Ordinal)) Said.Add(m.Split('\n')[0]); }
    }
}
