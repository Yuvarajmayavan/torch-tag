// 0.6 home-screen lobby: a squad of four armed soldiers behind sandbags, shipping containers, crates, barrels and
// a street lamp, standing in the dark showroom behind the turning gun (Toon Shooter Game Kit by Quaternius, CC0).
// Drawn by the gun camera; shown only on the home screen.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    [Serializable]
    public class LobbyItem
    {
        public GameObject prefab; public AnimationClip[] clips;
        public Vector3 pos; public float yaw, scale = 1; public string gun = "", anim = ""; public float t0;
        public Color tint = Color.white;
    }

    public class Lobby : MonoBehaviour
    {
        static readonly string[] Guns = { "AK", "GrenadeLauncher", "Knife_1", "Knife_2", "Pistol", "Revolver", "Revolver_Small", "RocketLauncher", "ShortCannon", "Shotgun", "Shovel", "SMG", "Sniper", "Sniper_2" };
        readonly List<ClipPlayer> players = new List<ClipPlayer>();
        Transform root;
        Light lamp;
        public void Build(Transform viewCam, LobbyItem[] items, Material floorMat)
        {
            root = new GameObject("lobby").transform; root.SetParent(viewCam, false);
            root.localPosition = new Vector3(0, -1.55f, 0); root.localRotation = Quaternion.Euler(-3, 0, 0);
            if (items != null)
                foreach (var it in items)
                {
                    if (it == null || !it.prefab) continue;
                    var go = Instantiate(it.prefab, root, false);
                    go.transform.localPosition = it.pos; go.transform.localRotation = Quaternion.Euler(0, it.yaw, 0); go.transform.localScale = Vector3.one * it.scale;
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                        if (it.tint != Color.white)
                        {
                            var ms = r.materials;
                            foreach (var m in ms) { if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", m.GetColor("baseColorFactor") * it.tint); else if (m.HasProperty("_Color")) m.color *= it.tint; }
                            r.materials = ms;
                        }
                        if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                    }
                    if (!string.IsNullOrEmpty(it.gun))
                        foreach (var t in go.GetComponentsInChildren<Transform>(true))
                            if (Array.IndexOf(Guns, t.name) >= 0 && t.name != it.gun) t.gameObject.SetActive(false);
                    if (!string.IsNullOrEmpty(it.anim))
                    {
                        try { var p = new ClipPlayer(go, it.clips); p.Base(it.anim, 0); p.Tick(it.t0); players.Add(p); }
                        catch (Exception e) { Debug.LogWarning("Room Wars lobby anim: " + e.Message); }
                    }
                }
            // floor: dark wet concrete that catches a little light
            var fl = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(fl.GetComponent<Collider>());
            fl.name = "floor"; fl.transform.SetParent(root, false); fl.transform.localPosition = new Vector3(0, .005f, 16); fl.transform.localRotation = Quaternion.Euler(90, 0, 0); fl.transform.localScale = new Vector3(80, 32, 1);
            if (floorMat)
            {
                var fm = new Material(floorMat) { color = new Color(.1f, .105f, .12f) };
                if (fm.HasProperty("_Gloss")) fm.SetFloat("_Gloss", .3f); if (fm.HasProperty("_Metal")) fm.SetFloat("_Metal", 0);
                fl.GetComponent<MeshRenderer>().sharedMaterial = fm;
            }
            // lights for the lobby only: a warm street lamp, a cool rim from behind, a soft front fill
            lamp = L(new Vector3(-4.3f, 5.2f, 8.4f), new Color(1f, .75f, .45f), 3.2f, 14);
            L(new Vector3(3, 3.5f, 14), new Color(.35f, .7f, 1f), 2.6f, 16);
            L(new Vector3(0, 2.2f, 1.2f), new Color(.85f, .88f, .95f), 1.3f, 10);
            TT.SetLayer(root.gameObject, Weapon.ViewLayer);
            root.gameObject.SetActive(false);
        }
        Light L(Vector3 p, Color c, float k, float range)
        {
            var go = new GameObject("lobbyLight"); go.transform.SetParent(root, false); go.transform.localPosition = p;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = k; l.range = range;
            l.cullingMask = 1 << Weapon.ViewLayer; l.renderMode = LightRenderMode.ForcePixel; l.shadows = LightShadows.None;
            return l;
        }
        public void Show(bool on) { if (root && root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }
        void Update()
        {
            if (!root || !root.gameObject.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            foreach (var p in players) p.Tick(dt);
            if (lamp) lamp.intensity = 3.2f + Mathf.PerlinNoise(Time.unscaledTime * 3, 0) * .4f;      // a slight flicker
        }
    }
}
