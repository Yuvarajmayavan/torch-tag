// The control editor of SEVEN DOORS: every button can be moved with a finger, made bigger or smaller, clearer or fainter, or switched off;
// three layouts are kept. The second page has the speeds for looking, the turn sensor and how stick, aim and fire work.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TorchTag
{
    // something that follows the finger
    public class SdDrag : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public Action Pick; public Action<Vector2> Move; Vector2 last; public void OnPointerDown(PointerEventData e) { last = e.position; Pick?.Invoke(); } public void OnDrag(PointerEventData e) { Move?.Invoke(e.position - last); last = e.position; }
    }

    public partial class Hud
    {
        List<SdKeyPlace> edKeys; SdKeyPlace edSel; readonly SdBtn[] edBtn = new SdBtn[9]; Image edRing; Text edName; Slider edSize, edAlpha; Text edSizeT, edAlphaT, edShow; readonly Image[] edLay = new Image[3]; GameObject edPage1, edPage2; readonly List<Action> edLive = new List<Action>(); Action edBack; bool edQuiet; Image edTab1, edTab2;

        void BuildEdit()
        {
            if (sdEdit) return; var c = Mid; sdEdit = Panel("edit", new Color(.015f, .02f, .045f, .90f)); Solid(sdEdit); var t = sdEdit.transform; for (int i = 1; i < 14; i++) Img(t, "g", TT.SWhite, new Color(1, 1, 1, .035f), new Vector2(i / 14f, 0), new Vector2(i / 14f, 1), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(2, 0); for (int i = 1; i < 7; i++) Img(t, "g", TT.SWhite, new Color(1, 1, 1, .035f), new Vector2(0, i / 7f), new Vector2(1, i / 7f), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(0, 2);
            edPage1 = new GameObject("page1", typeof(RectTransform)); edPage1.transform.SetParent(t, false); Stretch(edPage1.GetComponent<RectTransform>()); edRing = Img(edPage1.transform, "sel", TT.SRing, SdGold, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one * 100);
            for (int i = 0; i < 9; i++)
            {
                int k = i; SdBtn b; if (i == (int)SdKeyId.Map) { b = new SdBtn { r = new GameObject("map", typeof(RectTransform)).GetComponent<RectTransform>() }; b.r.SetParent(edPage1.transform, false); b.r.anchorMin = b.r.anchorMax = Vector2.zero; b.g = b.r.gameObject.AddComponent<CanvasGroup>(); b.disc = Img(b.r, "p", SPanel, new Color(.1f, .14f, .2f, .9f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); b.disc.type = Image.Type.Sliced; b.ico = Img(b.r, "i", SdIcon(16), Color.white, new Vector2(.35f, .35f), new Vector2(.65f, .65f), Vector2.zero, Vector2.zero); } else { var keep = sdStickR; var knob = sdKnob; b = Button(edPage1.transform, i); if (i == 0) { sdStickR = keep; sdKnob = knob; } }
                b.g.blocksRaycasts = true; b.disc.raycastTarget = true; if (b.t == null) b.t = Tx(b.r, "", 20, Color.white, new Vector2(.5f, 0), new Vector2(0, -16), new Vector2(240, 26)); var d = b.disc.gameObject.AddComponent<SdDrag>(); d.Pick = () => Select(k); d.Move = v => Drag(k, v); edBtn[i] = b;
            }
            var p = Glass(edPage1.transform, new Vector2(.5f, 1), new Vector2(0, -262), new Vector2(900, 250), new Color(.04f, .045f, .09f, .94f)); edName = Tx(p.transform, "", 32, SdGold, new Vector2(0, 1), new Vector2(230, -40), new Vector2(400, 44), TextAnchor.MiddleLeft, false); edSize = Slide2(p.transform, -108, "SIZE", 70, 460, () => edSel.size, v => { edSel.size = v; ShowKeys(); }, v => Mathf.RoundToInt(v / 2.1f) + " %", out edSizeT, 380); edAlpha = Slide2(p.transform, -178, "CLEAR", .15f, 1, () => edSel.alpha, v => { edSel.alpha = v; ShowKeys(); }, v => Mathf.RoundToInt(v * 100) + " %", out edAlphaT, 380); var sh = Glass(p.transform, new Vector2(1, 1), new Vector2(-130, -40), new Vector2(220, 56)); edShow = Tx(sh.transform, "", 22, Color.white, c, Vector2.zero, new Vector2(210, 50)); Tap(sh, () => { if (edSel.id == SdKeyId.Stick || edSel.id == SdKeyId.Fire || edSel.id == SdKeyId.Act) { Sfx.I.Play("dryfire", .6f); return; } edSel.on = !edSel.on; ShowKeys(); });
            Tx(p.transform, "TOUCH A BUTTON AND MOVE IT WITH YOUR FINGER", 19, Dim, new Vector2(.5f, 0), new Vector2(0, 22), new Vector2(800, 28));

            edPage2 = new GameObject("page2", typeof(RectTransform)); edPage2.transform.SetParent(t, false); Stretch(edPage2.GetComponent<RectTransform>()); var q = Glass(edPage2.transform, c, new Vector2(0, -60), new Vector2(2040, 880), new Color(.04f, .045f, .09f, .95f)).transform; Text x; string Pc(float v) => Mathf.RoundToInt(v * 100) + " %";
            Tx(q, "HOW FAST YOU LOOK AROUND", 24, SdGold, new Vector2(0, 1), new Vector2(360, -44), new Vector2(640, 34), TextAnchor.MiddleLeft, false); Slide2(q, -108, "NORMAL", .2f, 3, () => SdKeys.Look, v => SdKeys.Look = v, Pc, out x); Slide2(q, -184, "WHILE AIMING", .2f, 3, () => SdKeys.LookAim, v => SdKeys.LookAim = v, Pc, out x); Slide2(q, -260, "THROUGH A SCOPE", .1f, 3, () => SdKeys.LookScope, v => SdKeys.LookScope = v, Pc, out x); Slide2(q, -336, "THUMB ON FIRE", 0, 3, () => SdKeys.LookFire, v => SdKeys.LookFire = v, Pc, out x);
            Tx(q, "TURN THE PHONE TO AIM (GYRO)", 24, SdGold, new Vector2(0, 1), new Vector2(360, -420), new Vector2(640, 34), TextAnchor.MiddleLeft, false); Pick2(q, 0, -484, "GYRO", new[] { "OFF", "WHILE AIMING", "ALWAYS" }, () => SdKeys.GyroMode, v => SdKeys.GyroMode = v); Slide2(q, -564, "SPEED", .2f, 4, () => SdKeys.Gyro, v => SdKeys.Gyro = v, Pc, out x); Slide2(q, -640, "THROUGH A SCOPE", .1f, 4, () => SdKeys.GyroScope, v => SdKeys.GyroScope = v, Pc, out x);
            Tx(q, "HOW IT WORKS", 24, SdGold, new Vector2(.5f, 1), new Vector2(370, -44), new Vector2(640, 34), TextAnchor.MiddleLeft, false); string[] off = { "OFF", "ON" }; Pick2(q, 1, -108, "STICK", new[] { "WHERE I TOUCH", "FIXED" }, () => SdKeys.StickMode, v => SdKeys.StickMode = v); Pick2(q, 1, -190, "AIM", new[] { "HOLD", "TAP" }, () => SdKeys.AimMode, v => SdKeys.AimMode = v); Pick2(q, 1, -272, "AIM HELP", off, () => Settings.AimAssist ? 1 : 0, v => Settings.AimAssist = v == 1); Pick2(q, 1, -354, "FIRE BY ITSELF", off, () => SdKeys.Auto ? 1 : 0, v => SdKeys.Auto = v == 1); Pick2(q, 1, -436, "SHH! LISTENS", off, () => PlayerPrefs.GetInt("sd-mic", 1), v => { PlayerPrefs.SetInt("sd-mic", v); if (v == 1) SdEar.Ask(); }); Pick2(q, 1, -518, "ENEMIES", new[] { "EASY", "NORMAL", "HARD" }, () => SdKeys.Level, v => SdKeys.Level = v); var hz = new List<int> { 0, 60 }; if (Pace.Can(90)) hz.Add(90); if (Pace.Can(120)) hz.Add(120); Pick2(q, 1, -600, "PICTURES / SECOND", hz.ConvertAll(h => h == 0 ? "AUTO" : h.ToString()).ToArray(), () => Mathf.Max(0, hz.IndexOf(SdKeys.Rate)), v => { SdKeys.Rate = hz[v]; SdSmooth.Again(); }); Pick2(q, 1, -682, "SHOW FPS", off, () => Settings.ShowFps ? 1 : 0, v => Settings.ShowFps = v == 1); Pick2(q, 1, -764, "SHOW THE WAY", new[] { "OFF", "LINE ONLY", "ARROWS TOO" }, () => SdKeys.Way && SdKeys.Help ? 2 : SdKeys.Help ? 1 : 0, v => { SdKeys.Help = v > 0; SdKeys.Way = v == 2; });
            Tx(q, "SHH! ONLY MEASURES HOW LOUD IT IS. THE SOUND IS NEVER RECORDED OR SENT.   ENEMIES: FROM THE NEXT MATCH.", 19, Dim, new Vector2(.5f, 0), new Vector2(0, 40), new Vector2(1900, 28));

            // top line: pages, layouts, reset, done
            edTab1 = Tab(t, "BUTTONS", -640, () => Page(1)); edTab2 = Tab(t, "SPEED AND AIM", -400, () => Page(2)); for (int i = 0; i < 3; i++) { int k = i; var b = Glass(t, new Vector2(.5f, 1), new Vector2(-150 + i * 120, -62), new Vector2(110, 76)); edLay[i] = b; Tx(b.transform, (i + 1).ToString(), 32, Color.white, c, new Vector2(0, -6), new Vector2(100, 50), TextAnchor.MiddleCenter, false); Tx(b.transform, "LAYOUT", 13, Dim, new Vector2(.5f, 1), new Vector2(0, -13), new Vector2(100, 18)); Tap(b, () => { SdKeys.Save(SdKeys.Layout, edKeys); SdKeys.Layout = k; edKeys = SdKeys.Load(k); Select(1); }); }
            var rs = Btn(t, "RESET", new Vector2(.5f, 1), new Vector2(330, -62), new Vector2(230, 76), () => { SdKeys.Reset(SdKeys.Layout); edKeys = SdKeys.Load(SdKeys.Layout); Select(1); }); rs.fontSize = 27; Btn(t, "DONE", new Vector2(.5f, 1), new Vector2(610, -62), new Vector2(280, 84), EditDone, true).fontSize = 36; sdEdit.SetActive(false);
        }
        // nothing underneath can be touched through this screen
        static void Solid(GameObject panel) { if (panel.transform.childCount > 0) { var i = panel.transform.GetChild(0).GetComponent<Image>(); if (i) i.raycastTarget = true; } }
        Image Tab(Transform t, string s, float x, Action a) { var b = Glass(t, new Vector2(.5f, 1), new Vector2(x, -62), new Vector2(230, 76)); Tx(b.transform, s, 24, Color.white, Mid, Vector2.zero, new Vector2(224, 50)); Tap(b, a); return b; }
        // a line with a name, a bar to pull and the value
        Slider Slide2(Transform p, float y, string name, float lo, float hi, Func<float> get, Action<float> set, Func<float, string> say, out Text val, float wide = 520)
        {
            Tx(p, name, 23, Color.white, new Vector2(0, 1), new Vector2(160, y), new Vector2(230, 40), TextAnchor.MiddleLeft); var go = new GameObject("bar", typeof(RectTransform)); go.transform.SetParent(p, false); var r = go.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.anchoredPosition = new Vector2(290 + wide * .5f, y); r.sizeDelta = new Vector2(wide, 64); go.AddComponent<Image>().color = new Color(0, 0, 0, .004f); Img(go.transform, "bg", TT.SWhite, new Color(1, 1, 1, .15f), new Vector2(0, .5f), new Vector2(1, .5f), Vector2.zero, Vector2.zero).rectTransform.sizeDelta = new Vector2(0, 12);
            var fa = new GameObject("fa", typeof(RectTransform)).GetComponent<RectTransform>(); fa.SetParent(go.transform, false); fa.anchorMin = new Vector2(0, .5f); fa.anchorMax = new Vector2(1, .5f); fa.sizeDelta = new Vector2(0, 12); var fill = Img(fa, "fill", TT.SWhite, SdGold, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); var ha = new GameObject("ha", typeof(RectTransform)).GetComponent<RectTransform>(); ha.SetParent(go.transform, false); ha.anchorMin = new Vector2(0, .5f); ha.anchorMax = new Vector2(1, .5f); ha.sizeDelta = Vector2.zero; var h = Img(ha, "h", TT.SPlainDisc, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(40, 40));
            var v0 = Tx(p, "", 23, new Color(1, 1, 1, .85f), new Vector2(0, 1), new Vector2(290 + wide + 74, y), new Vector2(110, 40)); val = v0; var s = go.AddComponent<Slider>(); s.targetGraphic = h; s.fillRect = fill.rectTransform; s.handleRect = h.rectTransform; s.minValue = lo; s.maxValue = hi; s.onValueChanged.AddListener(v => { if (edQuiet) return; set(v); v0.text = say(v); }); edLive.Add(() => { if (edSel == null) return; edQuiet = true; s.value = get(); edQuiet = false; v0.text = say(get()); }); return s;
        }
        void Pick2(Transform p, int col, float y, string name, string[] o, Func<int> get, Action<int> set)
        {
            float x0 = col == 0 ? 0 : 1020; Tx(p, name, 23, Color.white, new Vector2(0, 1), new Vector2(x0 + 160, y), new Vector2(230, 40), TextAnchor.MiddleLeft); float w = 640f / o.Length; for (int i = 0; i < o.Length; i++) { int k = i; var b = Glass(p, new Vector2(0, 1), new Vector2(x0 + 290 + w * (i + .5f), y), new Vector2(w - 10, 68)); Tx(b.transform, o[i], o.Length > 2 ? 21 : 23, Color.white, Mid, Vector2.zero, new Vector2(w - 14, 60)); Tap(b, () => { set(k); foreach (var a in edLive) a(); }); edLive.Add(() => b.color = get() == k ? new Color(.86f, .42f, .12f, .92f) : new Color(1, 1, 1, .09f)); }
        }

        public void EditControls(Action back = null)
        {
            BuildDoors(); BuildEdit(); edBack = back; edKeys = SdKeys.Load(SdKeys.Layout); edSel = edKeys[1]; if (g.Doors) g.Doors.Edit(true); if (pause) pause.SetActive(false); sdEdit.SetActive(true); sdEdit.transform.SetAsLastSibling(); Page(1); Select(1);
        }
        public void EditDone() { if (!sdEdit || !sdEdit.activeSelf) return; SdKeys.Save(SdKeys.Layout, edKeys); PlayerPrefs.Save(); sdEdit.SetActive(false); if (g.Doors) { g.Doors.Edit(false); pause.SetActive(true); pause.transform.SetAsLastSibling(); } edBack?.Invoke(); }
        public bool Editing => sdEdit && sdEdit.activeSelf;
        void Page(int n) { edPage1.SetActive(n == 1); edPage2.SetActive(n == 2); edTab1.color = n == 1 ? new Color(.86f, .42f, .12f, .92f) : Ink; edTab2.color = n == 2 ? new Color(.86f, .42f, .12f, .92f) : Ink; foreach (var a in edLive) a(); }
        void Select(int i) { foreach (var p in edKeys) if ((int)p.id == i) edSel = p; foreach (var a in edLive) a(); ShowKeys(); for (int k = 0; k < 3; k++) edLay[k].color = k == SdKeys.Layout ? new Color(.86f, .42f, .12f, .92f) : Ink; }
        Vector2 EdAt(SdKeyPlace p) { var s = canvas.rect.size; float w = s.x - SdSide * 2; return new Vector2(p.x >= 0 ? p.x : w + p.x, p.y >= 0 ? p.y : s.y + p.y); }
        void Drag(int i, Vector2 px) { if (edSel == null || (int)edSel.id != i) Select(i); var s = canvas.rect.size; float k = s.x / Mathf.Max(1, Screen.width), w = s.x - SdSide * 2, h = edSel.size * .5f; var at = EdAt(edSel) + px * k; at.x = Mathf.Clamp(at.x, h * .7f, w - h * .7f); at.y = Mathf.Clamp(at.y, h * .7f, s.y - h * .7f); edSel.x = at.x <= w * .5f ? at.x : at.x - w; edSel.y = edSel.id == SdKeyId.Map ? at.y - s.y : at.y; if (edSel.x == 0) edSel.x = 1; ShowKeys(); }
        void ShowKeys()
        {
            foreach (var p in edKeys) { var b = edBtn[(int)p.id]; b.r.anchoredPosition = EdAt(p); b.r.sizeDelta = Vector2.one * p.size; b.g.alpha = p.on ? Mathf.Max(.25f, p.alpha) : .16f; b.t.text = p == edSel ? "" : p.name; if (p.id == SdKeyId.Stick && edBtn[0].r.childCount > 3) { var kn = edBtn[0].r.GetChild(3) as RectTransform; if (kn) kn.sizeDelta = Vector2.one * p.size * .42f; } }
            edRing.rectTransform.anchoredPosition = EdAt(edSel); edRing.rectTransform.sizeDelta = Vector2.one * (edSel.size * 1.24f + 20); edName.text = edSel.name; edShow.text = edSel.on ? "SHOWN" : "HIDDEN"; edRing.transform.SetAsFirstSibling();
        }
#if UNITY_EDITOR
        public void CheckEdit(int page) { EditControls(); Page(page); }
#endif
    }
}
