// Reads .glb guns while the game runs, with glTFast: guns the player builds in Gun Studio (MyGuns) and guns from a live
// update (LiveContent). Every material becomes the Room Wars gun paint with the model's own texture, glow and glass, so
// reflections and the muzzle light work on it too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Logging;
using GLTFast.Materials;
using GLTFast.Schema;
using UnityEngine;

namespace TorchTag
{
    public static class LiveGun
    {
        class Mats : IMaterialGenerator
        {
            readonly UnityEngine.Material proto; readonly float unit;
            public Mats(UnityEngine.Material p, float u) { proto = p; unit = u; }
            // glTF colours are linear; this project draws in gamma
            static Color Gamma(Color c) => new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), 1);
            UnityEngine.Material Make(Color linear, Texture2D tex, float metal, float rough)
            {
                TT.Noise(); var m = proto ? new UnityEngine.Material(proto) : new UnityEngine.Material(Shader.Find("RoomWars/Gun"));
                m.color = Gamma(linear);
                if (tex) { m.mainTexture = tex; m.SetFloat("_UseTex", 1); }
                m.SetFloat("_Metal", Mathf.Clamp(metal, 0, 1) * .8f);
                m.SetFloat("_Gloss", Mathf.Clamp(1 - rough, .15f, .85f));
                m.SetFloat("_Skin", 0); m.SetFloat("_Paint", 0); m.SetFloat("_Unit", unit);
                return m;
            }
            static Texture2D Tex(IGltfReadable g, TextureInfoBase t)
            {
                if (t == null || t.index < 0) return null;
                try { return g.GetTexture(t.index); } catch { return null; }
            }
            public UnityEngine.Material GetDefaultMaterial(bool pointsSupport = false) => Make(new Color(.4f, .4f, .42f), null, .3f, .5f);
            public UnityEngine.Material GenerateMaterial(MaterialBase gm, IGltfReadable gltf, bool pointsSupport = false)
            {
                var pbr = gm != null ? gm.PbrMetallicRoughness : null;
                if (pbr == null) return GetDefaultMaterial();
                if (gm.GetAlphaMode() == MaterialBase.AlphaMode.Blend)
                {
                    var gs = Shader.Find("RoomWars/GunGlass");
                    if (gs)
                    {
                        var c = Gamma(pbr.BaseColor); bool lens = gm.name == "Glass";
                        c.a = lens ? .14f : Mathf.Clamp(pbr.BaseColor.a, .1f, .6f);       // look through the sight, not at it
                        return new UnityEngine.Material(gs) { name = gm.name ?? "glass", color = c };
                    }
                }
                var bt = pbr.BaseColorTexture; var m = Make(pbr.BaseColor, Tex(gltf, bt), pbr.metallicFactor, pbr.roughnessFactor);
                var tt = bt != null && bt.Extensions != null ? bt.Extensions.KHR_texture_transform : null;
                if (tt != null && tt.scale != null && tt.scale.Length > 1) m.mainTextureScale = new Vector2(tt.scale[0], tt.scale[1]);     // skins are tiles: only their size matters
                var em = gm.Emissive;
                if (em.r + em.g + em.b > .01f)
                {
                    m.SetColor("_Glow", Gamma(em));
                    var et = Tex(gltf, gm.EmissiveTexture); if (et) m.SetTexture("_GlowTex", et);
                }
                m.name = gm.name ?? "live";
                return m;
            }
            public void SetLogger(ICodeLogger logger) { }
        }

        // the model as an inactive object, or null. unit = metres per unit inside its meshes (Gun Studio draws in cm)
        public static async Task<GameObject> Import(byte[] data, string name, UnityEngine.Material proto, float unit)
        {
            var log = new CollectingLogger();
            var gltf = new GltfImport(null, Application.isPlaying ? null : new UninterruptedDeferAgent(), new Mats(proto, unit), log);
            GameObject root = null;
            bool ok = await gltf.LoadGltfBinary(data, null, new ImportSettings { GenerateMipMaps = true, AnisotropicFilterLevel = 4 });
            if (ok)
            {
                root = new GameObject(name); root.SetActive(false);
                ok = await gltf.InstantiateMainSceneAsync(root.transform);
            }
            if (ok) return root;
            if (root) Kill(root);
            string why = ""; if (log.Items != null) foreach (var i in log.Items) why += i + "; ";
            Debug.Log("Room Wars: gun model unreadable: " + name + " " + why);
            return null;
        }
        public static void Kill(UnityEngine.Object o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

        // guns come in 30 or so small pieces; everything that never moves on its own is joined per material, so the phone
        // draws about ten things instead
        public static void Join(GameObject root, params Transform[] keep)
        {
            var by = new Dictionary<UnityEngine.Material, List<CombineInstance>>(); var used = new List<MeshFilter>();
            var inv = root.transform.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh;
                if (!mr || !mesh || !mesh.isReadable || mesh.subMeshCount != 1 || System.Array.Exists(keep, k => k && mf.transform.IsChildOf(k))) continue;
                var mat = mr.sharedMaterial; if (!mat) continue;
                if (!by.TryGetValue(mat, out var l)) by[mat] = l = new List<CombineInstance>();
                l.Add(new CombineInstance { mesh = mesh, transform = inv * mf.transform.localToWorldMatrix }); used.Add(mf);
            }
            foreach (var kv in by)
            {
                var m = new UnityEngine.Mesh { name = "joined", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(kv.Value.ToArray(), true, true, false); m.UploadMeshData(true);
                var go = new GameObject("joined-" + kv.Key.name); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                // the joined pieces are in metres now
                if (kv.Key.HasProperty("_Unit")) { var own = new UnityEngine.Material(kv.Key); own.SetFloat("_Unit", 1); go.GetComponent<MeshRenderer>().sharedMaterial = own; }
            }
            foreach (var mf in used) { var mr = mf.GetComponent<MeshRenderer>(); Kill(mr); Kill(mf); }
        }

        // a live update's model takes the look of a built-in gun
        public static async void Load(string path, LiveContent.GunDef d, Weapon w)
        {
            GameObject root = null;
            try
            {
                root = await Import(File.ReadAllBytes(path), "live-" + d.replace, w.GunMaterial, 1);
                if (!root) return;
                if (!w || !w.SwapModel(d, root)) Kill(root);
            }
            catch (Exception e) { Debug.Log("Room Wars: live gun error: " + e.Message); if (root) Kill(root); }
        }
    }
}
