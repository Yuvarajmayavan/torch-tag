// The live face in the radio window: the real 3D person who is speaking (with a friend's face if you gave them one), lips on
// the voice. ORACLE has no face: it is a ring of light that moves with its words. Drawn small, about 25 times a second.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class RadioHead : MonoBehaviour
    {
        class Man { public Fighter f; public int face; } readonly Dictionary<string, Man> men = new Dictionary<string, Man>(); RenderTexture rt; Fighter f; float t, now; bool on; Transform ring, core; Material mr, mc; readonly float[] buf = new float[256]; float loud;
        static readonly Vector3 At = new Vector3(0, -950, 0);
        // makes a person ready before they are needed, so nothing stutters when they start to speak
        public Fighter Ready(int w)
        {
            string id = Hud.CastOf[w]; if (id == null) return null; var pic = FacePic.Get(Hud.SlotOf(id)); int key = pic != null ? pic.Id : 0; if (!men.TryGetValue(id, out var m) || !m.f) { var x = Fighter.Make(id, transform, 30, 1024); if (!x) return null; x.transform.position = At; Portraits.Lit(x); m = new Man { f = x, face = 0 }; men[id] = m; x.gameObject.SetActive(false); }
            if (m.face != key) { m.f.SetFace(pic); Portraits.Lit(m.f); m.face = key; } else m.f.Refresh(); return m.f;
        }
        public Texture Show(int w)
        {
            try
            {
                if (!rt) rt = new RenderTexture(224, 224, 16, RenderTextureFormat.ARGB32) { antiAliasing = 2, name = "radio" }; if (!rt.IsCreated()) rt.Create(); string id = Hud.CastOf[w]; var x = Ready(w); if (id != null && !x) return null; if (f && f != x) f.gameObject.SetActive(false); f = x; on = true; Orb(id == null);
                if (f) { f.gameObject.SetActive(true); f.Play(w == 0 ? "talkSure" : FighterData.Female(id) ? "fTalk" : w == 2 ? "talkHot" : "talk", 0); f.Mood = w == 2 ? .35f : w == 0 ? -.15f : .1f; f.Speak(Voice.I ? Voice.I.Source : null); } t = 1; Tick(.03f); return rt;
            }
            catch (System.Exception e) { Debug.LogError("Room Wars: radio face: " + e); return null; }
        }
        public void Hide() { on = false; if (f) f.gameObject.SetActive(false); Orb(false); }
        void Orb(bool show)
        {
            if (show && !ring) { Transform Q(string n, float s, Texture tx, out Material m) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = n; q.layer = 30; q.transform.SetParent(transform, false); q.transform.position = At + Vector3.up * 1.6f; q.transform.localScale = Vector3.one * s; var g = FindObjectOfType<Game>(); m = new Material(g.matAdd) { mainTexture = tx }; q.GetComponent<MeshRenderer>().sharedMaterial = m; return q.transform; } ring = Q("ring", .36f, TT.Ring, out mr); core = Q("core", .30f, TT.Glow, out mc); }
            if (ring) { ring.gameObject.SetActive(show); core.gameObject.SetActive(show); }
        }
        public void Tick(float dt)
        {
            if (!on) return; now += dt; t += dt; if (t < .038f) return; float el = Mathf.Min(t, .1f); t = 0; if (rt && !rt.IsCreated()) rt.Create();
            if (f) { TT.Step("before head"); f.Tick(el); TT.Step("head moves"); Portraits.Shoot(f, rt, new Color(.10f, .09f, .14f)); TT.Step("head picture"); return; }
            float e = 0; if (Voice.I && Voice.I.Speaking) { Voice.I.Source.GetOutputData(buf, 0); foreach (var x in buf) e += x * x; e = Mathf.Clamp01(Mathf.Sqrt(e / buf.Length) * 6); } loud = Mathf.Lerp(loud, e, e > loud ? .7f : .25f);
            var c = Portraits.Eye; var p = At + Vector3.up * 1.6f; c.transform.SetPositionAndRotation(p + Vector3.back * 1.2f, Quaternion.identity); ring.rotation = Quaternion.Euler(0, 0, now * 40); ring.localScale = Vector3.one * (.25f + .11f * loud); core.localScale = Vector3.one * (.16f + .30f * loud + .02f * Mathf.Sin(now * 3)); mr.SetColor("_TintColor", new Color(1f, .22f, .18f, .5f + .4f * loud)); mc.SetColor("_TintColor", new Color(1f, .30f, .16f, .4f + .5f * loud)); c.backgroundColor = new Color(.07f, .02f, .03f); c.targetTexture = rt; c.aspect = 1; c.Render(); c.targetTexture = null;
        }
        void OnDestroy() { if (rt) rt.Release(); }
    }
}
