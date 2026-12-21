// Live-content guns: a .glb gun model downloaded by LiveContent replaces the look of one of the built-in guns
// (stats, sounds and hands stay those of the gun it replaces). glTFast reads the file; every material becomes the
// Room Wars gun paint with the model's own texture, so skins, reflections and the muzzle light work on it too.
using System;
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
            readonly UnityEngine.Material proto;
            public Mats(UnityEngine.Material p) { proto = p; }
            UnityEngine.Material Make(Color linear, Texture2D tex, float metal, float rough)
            {
                var m = proto ? new UnityEngine.Material(proto) : new UnityEngine.Material(Shader.Find("RoomWars/Gun"));
                // glTF colours are linear; this project draws in gamma
                m.color = new Color(Mathf.LinearToGammaSpace(linear.r), Mathf.LinearToGammaSpace(linear.g), Mathf.LinearToGammaSpace(linear.b), 1);
                if (tex) { m.mainTexture = tex; m.SetFloat("_UseTex", 1); }
                m.SetFloat("_Metal", Mathf.Clamp(metal, 0, 1) * .8f);
                m.SetFloat("_Gloss", Mathf.Clamp(1 - rough, .15f, .85f));
                return m;
            }
            public UnityEngine.Material GetDefaultMaterial(bool pointsSupport = false) => Make(new Color(.4f, .4f, .42f), null, .3f, .5f);
            public UnityEngine.Material GenerateMaterial(MaterialBase gm, IGltfReadable gltf, bool pointsSupport = false)
            {
                var pbr = gm != null ? gm.PbrMetallicRoughness : null;
                if (pbr == null) return GetDefaultMaterial();
                Texture2D tex = null;
                var ti = pbr.BaseColorTexture;
                if (ti != null && ti.index >= 0) { try { tex = gltf.GetTexture(ti.index); } catch { } }
                var m = Make(pbr.BaseColor, tex, pbr.metallicFactor, pbr.roughnessFactor);
                m.name = gm.name ?? "live";
                return m;
            }
            public void SetLogger(ICodeLogger logger) { }
        }

        public static async void Load(string path, LiveContent.GunDef d, Weapon w)
        {
            GameObject root = null;
            try
            {
                var gltf = new GltfImport(null, null, new Mats(w.GunMaterial));
                bool ok = await gltf.LoadFile(path);
                if (!ok || w == null) { Debug.Log("Room Wars: live gun unreadable: " + path); return; }
                root = new GameObject("live-" + d.replace); root.SetActive(false);
                ok = await gltf.InstantiateMainSceneAsync(root.transform);
                if (!ok) { UnityEngine.Object.Destroy(root); Debug.Log("Room Wars: live gun failed: " + path); return; }
                if (!w.SwapModel(d, root)) UnityEngine.Object.Destroy(root);
            }
            catch (Exception e) { Debug.Log("Room Wars: live gun error: " + e.Message); if (root) UnityEngine.Object.Destroy(root); }
        }
    }
}
