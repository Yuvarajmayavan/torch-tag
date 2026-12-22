// At the start of a mission your crew stands in your own room, life-size and made of light, and talks to you. When the
// speaker changes, the figure changes. Shooting starts, and it is gone.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Hologram : MonoBehaviour
    {
        Game g; readonly Dictionary<string, Fighter> men = new Dictionary<string, Fighter>(); readonly List<Material> mats = new List<Material>(); Fighter now; float show, left; bool want; Transform disc; Material discM; Light lamp; static Hologram I;
        public static void Make(Game game, Mission m)
        {
            End(true); var go = new GameObject("hologram"); I = go.AddComponent<Hologram>(); I.g = game; var sh = Shader.Find("RoomWars/Holo"); if (!sh) { End(true); return; }
            try
            {
                var c = game.Cam.transform; var f = c.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; f.Normalize(); var d = Quaternion.Euler(0, -13, 0) * f; float r = 2.3f, room = game.floor.RoomDistance(c.position, d); if (room < float.MaxValue) r = Mathf.Clamp(room - .5f, 1.2f, r); var p = c.position + d * r; p.y = game.floor.Y; go.transform.position = p; go.transform.rotation = Quaternion.LookRotation(-d);
                foreach (var l in m.talk) { if (l.act != null) continue; string id = Hud.CastOf[l.who]; if (id == null || I.men.ContainsKey(id)) continue; var x = Fighter.Make(id, go.transform, 0, 1024); if (!x) continue; x.SetFace(FacePic.Get(Hud.SlotOf(id))); x.Skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; x.Skin.receiveShadows = false; var old = x.Skin.sharedMaterials; var ms = new Material[old.Length]; for (int i = 0; i < ms.Length; i++) { ms[i] = new Material(sh); ms[i].mainTexture = old[i].mainTexture; ms[i].SetFloat("_Cut", old[i].GetFloat("_Cut")); ms[i].SetFloat("_FloorY", p.y); ms[i].SetFloat("_Show", 0); I.mats.Add(ms[i]); } x.Skin.sharedMaterials = ms; x.LookAt = game.Cam.transform; x.LookK = .8f; x.gameObject.SetActive(false); I.men[id] = x; }
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(go.transform, false); q.transform.localPosition = new Vector3(0, .01f, 0); q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = Vector3.one * 1.3f; I.discM = new Material(game.matAdd) { mainTexture = TT.Ring }; var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = I.discM; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; I.disc = q.transform;
            }
            catch (System.Exception e) { Debug.LogError("Room Wars: hologram: " + e); End(true); }
        }
        // this person speaks for that long
        public static void Say(int who, float len) { if (!I) return; string id = Hud.CastOf[who]; if (id == null || !I.men.TryGetValue(id, out var f)) { I.want = false; return; } if (I.now != f) { if (I.now) I.now.gameObject.SetActive(false); I.now = f; f.gameObject.SetActive(true); I.show = Mathf.Min(I.show, .15f); bool fem = FighterData.Female(id); f.Play(fem ? "fTalkSure" : who == 0 ? "talkCool" : who == 2 ? "talkHot" : "talkSure", 0); f.Speak(Voice.I ? Voice.I.Source : null); if (Sfx.I) Sfx.I.PlayAt("warp", f.transform.position, .45f, 1.7f); } I.want = true; I.left = len + .5f; }
        public static void End(bool atOnce = false) { if (!I) return; if (atOnce) { Destroy(I.gameObject); I = null; } else { I.want = false; I.left = 0; I.leave = true; } }
        bool leave;
        void LateUpdate()
        {
            float dt = Time.deltaTime; left -= dt; if (left <= 0) want = false; show = Mathf.MoveTowards(show, want ? 1 : 0, dt * (want ? 1.9f : 2.6f)); foreach (var m in mats) m.SetFloat("_Show", show); if (now) { if (show > 0) now.Tick(dt); else if (now.gameObject.activeSelf) { now.gameObject.SetActive(false); now = null; } }
            if (disc) { disc.Rotate(0, 0, dt * 60, Space.Self); discM.SetColor("_TintColor", new Color(.2f, .55f, .8f, .5f * show)); } if (leave && show <= 0) { Destroy(gameObject); if (I == this) I = null; }
        }
        void OnDestroy() { foreach (var m in mats) if (m) Destroy(m); if (discM) Destroy(discM); }
#if UNITY_EDITOR
        public static bool Here => I && I.show > .5f;
#endif
    }
}
