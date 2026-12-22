// The live face in the radio window: the real 3D person who is speaking (with a friend's face if you gave them one), lips on
// the voice. Vedha has no face: it is a ring of light that moves with its words. Drawn small, about 25 times a second.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class RadioHead : MonoBehaviour
    {
        class Man { public Fighter f; public int face; } readonly Dictionary<string, Man> men = new Dictionary<string, Man>(); RenderTexture rt; Fighter f; float t, now; bool on; Transform ring, core; Material mr, mc; readonly float[] buf = new float[256]; float loud;
        static readonly Vector3 At = new Vector3(0, -950, 0);
        // a camera of its own, switched on for one picture at a time: it is drawn together with the game's other pictures.
        // (Drawing it by hand in the middle of the game's work made everything wait for the graphics, 25 times a second)
        Camera eye; int drawAt = -1; Camera Own { get { if (!eye) { eye = new GameObject("radio camera").AddComponent<Camera>(); eye.transform.SetParent(transform, false); eye.CopyFrom(Portraits.Eye); eye.enabled = false; eye.depth = -60; } return eye; } }
        void Draw(Vector3 from, Vector3 to, Color bg) { var c = Own; c.transform.position = from; c.transform.rotation = Quaternion.LookRotation(to - from); c.backgroundColor = bg; if (c.targetTexture != rt) c.targetTexture = rt; c.aspect = 1; c.enabled = true; drawAt = Time.frameCount; }
        void LateUpdate() { if (eye && eye.enabled && Time.frameCount > drawAt) eye.enabled = false; }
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
                if (!rt) rt = new RenderTexture(224, 224, 16, RenderTextureFormat.ARGB32) { antiAliasing = 2, name = "radio" }; if (!rt.IsCreated()) rt.Create(); string id = Hud.CastOf[w]; var x = Ready(w); if (id != null && !x) return null; if (f && f != x) f.gameObject.SetActive(false); f = x; on = true; kind = w; Orb(id == null);
                if (f) { f.gameObject.SetActive(true); f.Play(w == 0 ? "talkSure" : FighterData.Female(id) ? "fTalk" : w == 2 ? "talkHot" : "talk", 0); f.Mood = w == 2 ? .35f : w == 0 ? -.15f : .1f; f.Speak(Voice.I ? Voice.I.Source : null); } t = 1; Tick(.03f); return rt;
            }
            catch (System.Exception e) { Debug.LogError("Room Wars: radio face: " + e); return null; }
        }
        static Color A(Color c, float a) { c.a = a; return c; }
        int kind; public void Hide() { on = false; if (f) f.gameObject.SetActive(false); Orb(false); }
        void Orb(bool show)
        {
            if (show && !ring) { Transform Q(string n, float s, Texture tx, out Material m) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = n; q.layer = 30; q.transform.SetParent(transform, false); q.transform.position = At + Vector3.up * 1.6f; q.transform.localScale = Vector3.one * s; var g = FindObjectOfType<Game>(); m = new Material(g.matAdd) { mainTexture = tx }; q.GetComponent<MeshRenderer>().sharedMaterial = m; return q.transform; } ring = Q("ring", .36f, TT.Ring, out mr); core = Q("core", .30f, TT.Glow, out mc); }
            if (ring) { ring.gameObject.SetActive(show); core.gameObject.SetActive(show); }
        }
        public void Tick(float dt)
        {
            if (!on) return; now += dt; t += dt; if (t < .038f) return; float el = Mathf.Min(t, .1f); t = 0; if (rt && !rt.IsCreated()) rt.Create();
            if (f) { TT.Step("before head"); f.Tick(el); TT.Step("head moves"); var h = Portraits.HeadOf(f); Draw(h + f.transform.rotation * Portraits.From, h, new Color(.10f, .09f, .14f)); TT.Step("head picture"); return; }
            float e = 0; if (Voice.I && Voice.I.Speaking) { Voice.I.Source.GetOutputData(buf, 0); foreach (var x in buf) e += x * x; e = Mathf.Clamp01(Mathf.Sqrt(e / buf.Length) * 6); } loud = Mathf.Lerp(loud, e, e > loud ? .7f : .25f);
            var p = At + Vector3.up * 1.6f; ring.rotation = Quaternion.Euler(0, 0, now * 40); ring.localScale = Vector3.one * (.25f + .11f * loud); core.localScale = Vector3.one * (.16f + .30f * loud + .02f * Mathf.Sin(now * 3)); bool child = kind >= 8; mr.SetColor("_TintColor", child ? new Color(1f, .74f, .34f, (.10f + .3f * loud)) : A(Hud.ColorOf(kind == 7 ? 4 : kind), .5f + .4f * loud)); mc.SetColor("_TintColor", child ? new Color(1f, .78f, .42f, .5f + .5f * loud) : A(Hud.ColorOf(kind == 7 ? 4 : kind), .4f + .5f * loud)); Draw(p + Vector3.back * 1.2f, p, child ? new Color(.08f, .05f, .03f) : new Color(.07f, .02f, .03f));
        }
        void OnDestroy() { if (eye) eye.targetTexture = null; if (rt) rt.Release(); }
    }
}
