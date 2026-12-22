// The three questions of the story: Vedha asks, the words come as it speaks, two answers. In the player's own room the camera
// stays on; after a film it is only a ring of light on black. Also the daily gift on the home screen.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject askBox, askBtns; Text askName, askText, askA, askB, askNote; Image askBlack, askShade, askShade2, askRing, askGlow; CanvasGroup askG; string askLine = ""; float askShown, askT, askLoud, askHold, askOn; bool asked, askRoom; System.Action<int> askDone; Question askQ; int askPick;
        void BuildChoice()
        {
            askBox = Panel("ask", new Color(0, 0, 0, 0)); var t = askBox.transform; askBlack = Img(t, "black", TT.SWhite, Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); askShade = Band(t, false, 760, .86f); askShade2 = Band(t, false, 1010, .72f); askGlow = Img(t, "glow", TT.SGlow, Color.clear, Mid, Mid, new Vector2(0, 236), new Vector2(760, 760)); askRing = Img(t, "ring", TT.SRing, Color.clear, Mid, Mid, new Vector2(0, 236), new Vector2(280, 280));
            askName = Label(t, "", 27, Red, new Vector2(.5f, 0), new Vector2(0, 566), new Vector2(1200, 40)); askText = Label(t, "", 50, Color.white, new Vector2(.5f, 0), new Vector2(0, 428), new Vector2(1840, 220), TextAnchor.UpperCenter); askText.lineSpacing = 1.04f; askText.supportRichText = true;
            askBtns = new GameObject("b", typeof(RectTransform)); askBtns.transform.SetParent(t, false); Stretch(askBtns.GetComponent<RectTransform>()); askG = askBtns.AddComponent<CanvasGroup>(); askA = Btn(askBtns.transform, "", new Vector2(.5f, 0), new Vector2(-430, 196), new Vector2(800, 150), () => Choose(1)); askB = Btn(askBtns.transform, "", new Vector2(.5f, 0), new Vector2(430, 196), new Vector2(800, 150), () => Choose(2)); askA.fontSize = askB.fontSize = 46; askNote = Label(askBtns.transform, "YOUR ANSWER IS REMEMBERED", 21, Dim, new Vector2(.5f, 0), new Vector2(0, 74), new Vector2(900, 30), TextAnchor.MiddleCenter, true); askBox.SetActive(false);
        }
        // Vedha asks. room: the camera stays on and the ring hangs in the player's room, otherwise everything is black
        public void Ask(Question q, bool room, System.Action<int> done)
        {
            askQ = q; askRoom = room; askDone = done; asked = false; askPick = 0; askHold = 0; askOn = 0; Show("ask"); askBox.SetActive(true); askBox.transform.SetAsLastSibling(); askBlack.enabled = !room; askShade.enabled = askShade2.enabled = room; askName.text = Story.Names[q.ask.who] + "   \u00b7   " + Story.Role(q.ask.who); askName.color = ColorOf(q.ask.who); askA.text = q.a; askB.text = q.b; askA.color = askB.color = Color.white; askBtns.SetActive(false); askLine = q.ask.text; askShown = 0; askText.text = ""; float v = Voice.I ? Voice.I.Say(q.ask.who, q.ask.text) : 0; askT = v > 0 ? v : 1.5f + askLine.Length * .05f; askLen = askT; if (!room && Sfx.I) Sfx.I.Play("vedha_on", .8f, .8f); TickAsk(0);
        }
        float askLen = 1; public bool Asking => askBox && askBox.activeSelf;
        void Choose(int k) { if (asked || askQ == null) return; asked = true; askPick = k; askHold = 1.15f; PlayerPrefs.SetInt("rw-ch-" + askQ.id, k); PlayerPrefs.Save(); TT.Vibrate(60); if (Sfx.I) Sfx.I.Play("answer", 1); }
        void TickAsk(float dt)
        {
            if (!Asking) return; askT -= dt; askOn = Mathf.Min(1, askOn + dt * 1.6f); askLoud = Mathf.Lerp(askLoud, Voice.I ? Voice.I.Loud : 0, Mathf.Min(1, dt * 14)); float ring = askRoom ? 0 : askOn; var c = ColorOf(4); askRing.enabled = askGlow.enabled = ring > .01f; askRing.color = new Color(c.r, c.g, c.b, (.60f + askLoud * .4f) * ring); askGlow.color = new Color(c.r, c.g, c.b, (.07f + askLoud * .15f) * ring); askRing.rectTransform.localScale = new Vector3(1, Mathf.Lerp(.03f, 1, ring), 1) * (1 + askLoud * .10f);
            // the words come as they are spoken
            askShown = Mathf.Min(1, askShown + dt / Mathf.Max(1, askLen * .93f)); int n = (int)(askShown * askLine.Length); askText.text = askLine.Substring(0, n) + "<color=#00000000>" + askLine.Substring(n) + "</color>";
            if (askT <= 0 && !asked && !askBtns.activeSelf) { askBtns.SetActive(true); askG.alpha = 0; askShown = 1; if (Sfx.I) Sfx.I.Play("cloth", .5f, .8f); } if (askBtns.activeSelf) { askG.alpha = Mathf.MoveTowards(askG.alpha, 1, dt * 2.2f); askG.interactable = askG.alpha > .6f; }
            if (!asked) return; askHold -= dt; float o = Mathf.Clamp01(askHold / .8f); var was = askPick == 1 ? askB : askA; var on = askPick == 1 ? askA : askB; was.color = new Color(1, 1, 1, Mathf.Clamp01((askHold - .7f) * 2.4f)); on.color = Sun; if (askHold < .5f) askG.alpha = o * 1.6f; if (askHold > 0) return; int k = askPick; var d = askDone; askDone = null; askQ = null; askBox.SetActive(false); d?.Invoke(k);
        }
        void CloseAsk() { if (askBox && askBox.activeSelf) askBox.SetActive(false); askQ = null; askDone = null; }
#if UNITY_EDITOR
        public void CheckAsk(int k) { askT = 0; askShown = 1; if (k > 0) Choose(k); } public bool CheckAskReady => Asking && askBtns.activeSelf && !asked;
#endif

        /* ---------- one gift a day, a bigger one for every day in a row ---------- */
        GameObject giftGo; Text giftTxt; static int DayNo => (int)(System.DateTime.Now.Date - new System.DateTime(2026, 1, 1)).TotalDays;
        void BuildGift(Transform t) { giftTxt = Btn(t, "", new Vector2(1, 0), new Vector2(-330, 512), new Vector2(560, 76), TakeGift, true); giftTxt.fontSize = 26; giftGo = giftTxt.transform.parent.gameObject; giftGo.SetActive(false); }
        static int GiftStreak { get { int last = PlayerPrefs.GetInt("rw-gift-day", -9), s = PlayerPrefs.GetInt("rw-gift-n", 0); return last == DayNo - 1 ? s + 1 : 1; } }
        static int GiftCoins(int n) => 100 + 50 * Mathf.Min(n, 7);
        void RefreshGift() { if (!giftGo) return; bool on = PlayerPrefs.GetInt("rw-gift-day", -9) != DayNo && Hud.HasProfile; giftGo.SetActive(on); if (on) { int n = GiftStreak; giftTxt.text = "DAY " + n + " GIFT  ·  TAKE " + GiftCoins(n) + " COINS"; } }
        void TakeGift() { int n = GiftStreak; PlayerPrefs.SetInt("rw-gift-n", n); PlayerPrefs.SetInt("rw-gift-day", DayNo); Progress.Add(0, GiftCoins(n)); Sfx.I.Play("victory", .7f); TT.Vibrate(40); if (g.Stage) g.Stage.Emote("me", FighterData.Female(Loadout.Fighter) ? "fCheer" : "cheer4"); RefreshMenu(); }
    }
}
