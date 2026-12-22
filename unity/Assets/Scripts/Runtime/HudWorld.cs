// What floats in the room on the play screen: a health bar over every robot that is being fought, with the names of the friends
// who are on it, and a thin line of light around the real people the phone can see.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    // four free corners on the screen with a picture in between
    public class QuadGraphic : MaskableGraphic
    {
        public Texture tex; public readonly Vector2[] p = new Vector2[4]; public override Texture mainTexture => tex ? tex : s_WhiteTexture; public void Move() => SetVerticesDirty();
        protected override void OnPopulateMesh(VertexHelper vh) { vh.Clear(); var v = UIVertex.simpleVert; v.color = color; for (int i = 0; i < 4; i++) { v.position = p[i]; v.uv0 = new Vector2(i == 1 || i == 2 ? 1 : 0, i > 1 ? 1 : 0); vh.AddVert(v); } vh.AddTriangle(0, 2, 1); vh.AddTriangle(0, 3, 2); }
    }

    public partial class Hud
    {
        class RobotTag { public RectTransform r; public Image bg, fill, late, edge; public Text name, who, focus; public float k = 1, a; public Enemy e; public CanvasGroup cg; }
        readonly RobotTag[] botTags = new RobotTag[8]; RectTransform world; class Shape { public QuadGraphic q; public Texture2D t; public Seen seen; public float a; } readonly Shape[] shapes = new Shape[2]; Material outlineMat; string whoText;

        void BuildWorld()
        {
            world = new GameObject("world", typeof(RectTransform)).GetComponent<RectTransform>(); world.SetParent(play.transform, false); Stretch(world); world.SetAsFirstSibling(); var c = Mid;
            var sh = Shader.Find("RoomWars/Outline"); if (sh) outlineMat = new Material(sh); for (int i = 0; i < shapes.Length; i++) { var go = new GameObject("shape", typeof(RectTransform)); go.transform.SetParent(world, false); var r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = Vector2.zero; r.sizeDelta = Vector2.zero; var s = new Shape { q = go.AddComponent<QuadGraphic>() }; s.q.raycastTarget = false; s.t = new Texture2D(BodyMask.N, BodyMask.N, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; s.q.tex = s.t; if (outlineMat) s.q.material = outlineMat; go.SetActive(false); shapes[i] = s; }
            for (int i = 0; i < botTags.Length; i++)
            {
                var t = new RobotTag { r = new GameObject("bot", typeof(RectTransform)).GetComponent<RectTransform>() }; t.r.SetParent(world, false); t.r.anchorMin = t.r.anchorMax = Vector2.zero; t.r.sizeDelta = new Vector2(220, 60); t.cg = t.r.gameObject.AddComponent<CanvasGroup>(); t.cg.blocksRaycasts = false;
                t.edge = Img(t.r, "e", TT.SWhite, new Color(0, 0, 0, .62f), c, c, Vector2.zero, new Vector2(190, 15)); t.late = Img(t.r, "l", TT.SWhite, new Color(1, 1, 1, .85f), c, c, Vector2.zero, new Vector2(184, 9)); t.fill = Img(t.r, "f", TT.SWhite, Color.white, c, c, Vector2.zero, new Vector2(184, 9)); foreach (var x in new[] { t.late, t.fill }) { x.type = Image.Type.Filled; x.fillMethod = Image.FillMethod.Horizontal; }
                t.name = Label(t.r, "", 20, Color.white, c, new Vector2(0, 21), new Vector2(360, 28), TextAnchor.MiddleCenter, true); t.who = Label(t.r, "", 25, Color.white, c, new Vector2(0, 47), new Vector2(520, 34)); t.who.supportRichText = true; t.focus = Label(t.r, "", 22, Sun, c, new Vector2(0, -24), new Vector2(360, 30)); t.r.gameObject.SetActive(false); botTags[i] = t;
            }
        }
        readonly System.Text.StringBuilder sbW = new System.Text.StringBuilder(); float whoT;
        void TickWorld(float dt, Game game)
        {
            if (world == null) return; bool co = game.Coop != null && game.Coop.On; var cam = game.Cam; var size = canvas.rect.size; var off = play.GetComponent<RectTransform>().offsetMin.x; whoT -= dt; bool text = whoT <= 0; if (text) whoT = .12f; int n = 0;
            foreach (var e in game.Enemies)
            {
                if (n >= botTags.Length) break; bool aimed = game.Weapon.AimRobot == e; if (aimed) e.barT = Mathf.Max(e.barT, 1.2f); e.barT = Mathf.Max(0, e.barT - dt); int on = 0; if (co && e.alive) foreach (var p in game.Mp.players.Values) if (p.aim == e.netId && p.aim != 0 && p.alive) on++;
                if (!e.alive || e.InWarp || (e.barT <= 0 && on == 0 && !(e.Health < .999f && (e.T.big || e.T.boss)))) continue; var v = cam.WorldToViewportPoint(e.HeadTop + Vector3.up * .16f); if (v.z < .25f || v.x < -.05f || v.x > 1.05f || v.y < 0 || v.y > 1.3f) continue; v.y = Mathf.Min(v.y, .86f);
                var t = botTags[n++]; if (t.e != e) { t.e = e; t.k = e.Health; t.a = 0; text = true; whoT = .12f; } if (!t.r.gameObject.activeSelf) t.r.gameObject.SetActive(true); t.a = Mathf.MoveTowards(t.a, 1, dt * 8); t.cg.alpha = t.a * (aimed || on > 0 ? 1 : .8f); t.r.anchoredPosition = new Vector2(v.x * size.x - off, v.y * size.y); t.r.localScale = Vector3.one * Mathf.Clamp(3.2f / Mathf.Max(1, v.z), .55f, 1.05f) * (e.T.boss ? 1.5f : 1);
                float h = e.Health; t.k = t.k < h ? h : Mathf.Lerp(t.k, h, Mathf.Min(1, dt * 5)); t.fill.fillAmount = h; t.late.fillAmount = t.k; t.fill.color = e.shield ? new Color(.35f, .75f, 1f) : h > .5f ? new Color(1f, .42f, .3f) : new Color(1f, .25f, .22f); t.edge.color = aimed ? new Color(1, 1, 1, .8f) : new Color(0, 0, 0, .62f); if (!text) continue;
                t.name.text = e.T.id.ToUpperInvariant() + (e.shield ? "  ·  SHIELD" : ""); int hits = co ? game.Coop.Hitters(e) : 0; t.focus.text = hits > 1 ? "FOCUS x" + hits + "  ·  +25% DAMAGE" : ""; sbW.Length = 0;
                if (co) foreach (var p in game.Mp.players.Values) if (p.aim == e.netId && p.aim != 0 && p.alive) { if (sbW.Length > 0) sbW.Append("   "); sbW.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(game.Mp.ColorOf(p.id))).Append(">\u25BC ").Append(p.id == game.Mp.myId ? "YOU" : p.name).Append("</color>"); } t.who.text = sbW.ToString();
            }
            for (; n < botTags.Length; n++) if (botTags[n].r.gameObject.activeSelf) { botTags[n].r.gameObject.SetActive(false); botTags[n].e = null; }
            Shapes(dt, game, cam, size, off);
        }
        // the line follows the person between pictures: the shape is carried along with their speed and seen from where the phone is now
        void Shapes(float dt, Game game, Camera cam, Vector2 size, float off)
        {
            var P = game.People; var ey = P ? P.Eyes : null; bool pvp = game.Mp && game.Mp.Active && !game.Mp.IsCoop; var s = shapes[0]; Seen pic = null; Vector3 shift = Vector3.zero; float dist = 0; var col = new Color(1, .72f, .35f); bool hot = false;
            if (outlineMat && ey && ey.Wanted && !ey.Broken)
            {
                if (pvp) { if (game.Mp.Outline(out pic, out shift, out dist, out byte id, out hot)) col = game.Mp.ColorOf(id); }
                else if (P.Playing) { Track best = null; foreach (var t in P.All) if (t.Person && t.shapePic != null && P.Clock.T - t.shapeT < .4 && (best == null || t == P.Aimed)) best = t; if (best != null) { pic = best.shapePic; shift = best.At(P.Clock.T) - best.shapePos; dist = (best.shapePos - pic.pos).magnitude; hot = best == P.Aimed || best.aimT > 0; if (hot) col = new Color(1, .3f, .25f); if (game.Coop.On) col = new Color(.4f, .8f, 1f); } }
            }
            s.a = Mathf.MoveTowards(s.a, pic != null ? (hot ? 1 : .55f) : 0, dt * 6); bool show = s.a > .01f && pic != null; if (s.q.gameObject.activeSelf != show) s.q.gameObject.SetActive(show); if (!show) return; if (s.seen != pic || shapeAt != pic.t) { s.seen = pic; shapeAt = pic.t; s.t.SetPixelData(pic.shape.m, 0); s.t.Apply(false); }
            var m = pic.shape; const int N = BodyMask.N; bool ok = true; for (int i = 0; i < 4; i++) { float cx = i == 1 || i == 2 ? N : 0, cy = i > 1 ? N : 0; float u = (cx - m.bu) / m.au, v = (cy - m.bv) / m.av; var w = pic.pos + pic.rot * new Vector3(u, v, 1) * dist + shift; var q = cam.WorldToViewportPoint(w); if (q.z < .1f) ok = false; s.q.p[i] = new Vector2(q.x * size.x - off, q.y * size.y); } if (!ok) { s.q.gameObject.SetActive(false); return; } col.a = s.a; s.q.color = col; s.q.Move();
        }
        double shapeAt;
    }
}
