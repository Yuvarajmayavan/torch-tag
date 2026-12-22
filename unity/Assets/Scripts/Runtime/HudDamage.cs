// floating damage numbers: every hit shows "-32" over whoever got hit (robots and players, every mode).
// gold and bigger for a head / weak-spot hit, blue for a shield. Each number floats up and fades in about 0.9 s.
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        class DmgNum { public Text t; public Outline o; public Vector3 at; public float life, amt, side; public bool big; }
        readonly DmgNum[] dmgNums = new DmgNum[18];
        RectTransform dmgLayer; int dmgNext;

        void BuildDamage()
        {
            var go = new GameObject("dmgNums", typeof(RectTransform)); go.transform.SetParent(canvas, false);
            dmgLayer = go.GetComponent<RectTransform>(); Stretch(dmgLayer);
            for (int i = 0; i < dmgNums.Length; i++)
            {
                var t = Label(dmgLayer, "", 46, Color.white, Vector2.zero, Vector2.zero, new Vector2(260, 80), TextAnchor.MiddleCenter, true);
                t.fontStyle = FontStyle.Bold;
                var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .75f); o.effectDistance = new Vector2(2.5f, -2.5f);
                t.gameObject.SetActive(false);
                dmgNums[i] = new DmgNum { t = t, o = o };
            }
        }

        public void DamageNumber(Vector3 at, float dmg, bool weak, bool shield = false)
        {
            if (dmgLayer == null || dmg <= 0) return;
            // a second hit on the same spot within a moment adds to the number that's already flying
            foreach (var n in dmgNums)
                if (n.life > 0 && n.life < .25f && (n.at - at).sqrMagnitude < .09f && n.big == weak) { n.amt += dmg; n.life = .05f; n.t.text = "-" + Mathf.RoundToInt(n.amt); return; }
            var d = dmgNums[dmgNext]; dmgNext = (dmgNext + 1) % dmgNums.Length;
            d.at = at; d.life = .001f; d.amt = dmg; d.big = weak; d.side = Random.Range(-.6f, .6f);
            d.t.text = "-" + Mathf.RoundToInt(dmg) + (weak ? "!" : "");
            d.t.color = shield ? new Color(.45f, .85f, 1f) : weak ? new Color(1f, .82f, .25f) : Color.white;
            d.t.fontSize = weak ? 62 : shield ? 38 : 46;
            d.t.gameObject.SetActive(true);
        }

        // numbers still in the air and the red edges of the last hit must not hang over the next screen
        void ClearDamage() { foreach (var d in dmgNums) if (d != null) { d.life = 0; d.t.gameObject.SetActive(false); } dmgT = lowPulse = 0; if (vignette) vignette.color = new Color(1, .06f, .1f, 0); for (int i = 0; i < 4; i++) { hurtT[i] = 0; if (hurtArc[i]) hurtArc[i].color = new Color(1, .12f, .12f, 0); } }

        void TickDamage(float dt, Camera cam)
        {
            if (dmgLayer == null || cam == null) return;
            var size = canvas.rect.size; float sx = size.x / Mathf.Max(1, Screen.width), sy = size.y / Mathf.Max(1, Screen.height);
            foreach (var d in dmgNums)
            {
                if (d.life <= 0) continue;
                d.life += dt;
                const float Len = .9f;
                if (d.life >= Len) { d.life = 0; d.t.gameObject.SetActive(false); continue; }
                var sp = cam.WorldToScreenPoint(d.at);
                if (sp.z <= .05f) { d.t.enabled = false; continue; }
                d.t.enabled = true;
                float k = d.life / Len;
                // pop in, rise and drift sideways, then fade
                float pop = d.life < .12f ? Mathf.Lerp(1.6f, 1f, d.life / .12f) : 1;
                d.t.rectTransform.anchoredPosition = new Vector2(sp.x * sx + d.side * 60 * k, sp.y * sy + 40 + 110 * (1 - (1 - k) * (1 - k)));
                d.t.rectTransform.localScale = Vector3.one * pop;
                float a = k < .6f ? 1 : 1 - (k - .6f) / .4f;
                var c = d.t.color; c.a = a; d.t.color = c;
                d.o.effectColor = new Color(0, 0, 0, .75f * a);
            }
        }
    }
}
