// The question at the end of some missions: who asks, two answers, and what they say to it. The last one ends the story, with
// a knock on another door. Also the daily gift on the home screen.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject askBox, askBtns; RawImage askFace; Text askName, askText, askA, askB, askEnd; readonly Queue<Line> askQ = new Queue<Line>(); float askT; bool asked, askOver; int askWho; string askLine; float askShown; Choice2 askNow; class Choice2 { public Question c; public bool finale; }

        void BuildChoice()
        {
            askBox = Panel("ask", new Color(.015f, .01f, .03f, .94f)); var t = askBox.transform; askFace = Raw(t, null, Mid, new Vector2(-690, 110), new Vector2(440, 440)); Img(t, "fe", TT.SWhite, Sun, Mid, Mid, new Vector2(-690, -116), new Vector2(440, 6)); askName = Label(t, "", 30, Sun, Mid, new Vector2(230, 290), new Vector2(1240, 44), TextAnchor.MiddleLeft); askText = Label(t, "", 52, Color.white, Mid, new Vector2(230, 110), new Vector2(1240, 300), TextAnchor.UpperLeft); askText.lineSpacing = 1.05f; askText.supportRichText = true;
            askBtns = new GameObject("b", typeof(RectTransform)); askBtns.transform.SetParent(t, false); Stretch(askBtns.GetComponent<RectTransform>()); askA = Btn(askBtns.transform, "", Mid, new Vector2(-400, -300), new Vector2(740, 150), () => Answer(1)); askB = Btn(askBtns.transform, "", Mid, new Vector2(400, -300), new Vector2(740, 150), () => Answer(2)); askA.fontSize = askB.fontSize = 46; Label(askBtns.transform, "YOUR ANSWER IS REMEMBERED", 21, Dim, Mid, new Vector2(0, -412), new Vector2(900, 30), TextAnchor.MiddleCenter, true); askEnd = Label(t, "", 30, Dim, Mid, new Vector2(0, -330), new Vector2(1700, 220), TextAnchor.MiddleCenter, true); askEnd.supportRichText = true; Tap(Img(t, "tap", TT.SWhite, new Color(0, 0, 0, .004f), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-200, 90), new Vector2(380, 150)), AskNext, "none"); Label(t, "TAP TO GO ON", 22, Dim, new Vector2(1, 0), new Vector2(-200, 90), new Vector2(380, 60), TextAnchor.MiddleCenter, true); askBox.SetActive(false);
        }
        // the mission had a question: it comes when the stars have been counted
        void Ask(Mission m, bool finale) { askNow = m.choice == null ? null : new Choice2 { c = m.choice, finale = finale }; }
        void OpenAsk() { var c = askNow; if (c == null) return; asked = askOver = false; askQ.Clear(); FadeIn(askBox, true); askBox.transform.SetAsLastSibling(); askA.text = c.c.a; askB.text = c.c.b; askBtns.SetActive(false); askEnd.text = ""; Sfx.I.Music("calm"); SayAsk(c.c.ask); }
        void SayAsk(Line l) { askWho = l.who; askName.text = Story.Names[l.who] + "  <size=20><color=#ffffff88>" + Story.Roles[l.who] + "</color></size>"; askName.supportRichText = true; askName.color = l.who == 4 ? Red : Sun; askLine = l.text; askShown = 0; if (!head) head = new GameObject("radioHead").AddComponent<RadioHead>(); float v = Voice.I ? Voice.I.Say(l.who, l.text) : 0; askFace.texture = head.Show(l.who); askT = v > 0 ? v + .5f : 1.5f + l.text.Length * .05f; }
        void Answer(int k) { if (asked) return; asked = true; PlayerPrefs.SetInt("rw-ch-" + askNow.c.id, k); PlayerPrefs.Save(); TT.Vibrate(40); Sfx.I.Play("confirm", 1); askBtns.SetActive(false); foreach (var l in k == 1 ? askNow.c.ra : askNow.c.rb) askQ.Enqueue(l); askT = 0; }
        void AskNext() { if (askT > .2f && askShown < 1) askShown = 1; else if (asked) askT = 0; }
        void TickAsk(float dt)
        {
            if (!askBox || !askBox.activeSelf) return; if (head) head.Tick(dt); askT -= dt; askShown = Mathf.Min(1, askShown + dt * 38 / Mathf.Max(12, askLine.Length)); int n = (int)(askShown * askLine.Length); askText.text = askLine.Substring(0, n) + "<color=#00000000>" + askLine.Substring(n) + "</color>"; if (askT > 0) return; if (!asked) { if (!askBtns.activeSelf) askBtns.SetActive(true); return; }
            if (askQ.Count > 0) { SayAsk(askQ.Dequeue()); return; } if (askNow.finale && !askOver) { askOver = true; askT = 9; askEnd.text = "<size=64><color=#ffffff>TO BE CONTINUED</color></size>\n<size=34><color=#ffb033>DOOR EIGHT</color></size>\n<size=20>YOU CAN PLAY ANY MISSION AGAIN AND ANSWER DIFFERENTLY</size>"; Sfx.I.Play("victory", .8f); return; }
            CloseAsk();
        }
        void CloseAsk() { if (askBox && askBox.activeSelf) { askBox.SetActive(false); if (head) head.Hide(); if (Voice.I) Voice.I.Stop(); } askNow = null; }

        /* ---------- one gift a day, a bigger one for every day in a row ---------- */
        GameObject giftGo; Text giftTxt; static int DayNo => (int)(System.DateTime.Now.Date - new System.DateTime(2026, 1, 1)).TotalDays;
        void BuildGift(Transform t) { giftTxt = Btn(t, "", new Vector2(.5f, 1), new Vector2(0, -174), new Vector2(620, 74), TakeGift, true); giftTxt.fontSize = 27; giftGo = giftTxt.transform.parent.gameObject; giftGo.SetActive(false); }
        static int GiftStreak { get { int last = PlayerPrefs.GetInt("rw-gift-day", -9), s = PlayerPrefs.GetInt("rw-gift-n", 0); return last == DayNo - 1 ? s + 1 : 1; } }
        static int GiftCoins(int n) => 100 + 50 * Mathf.Min(n, 7);
        void RefreshGift() { if (!giftGo) return; bool on = PlayerPrefs.GetInt("rw-gift-day", -9) != DayNo && Hud.HasProfile; giftGo.SetActive(on); if (on) { int n = GiftStreak; giftTxt.text = "DAY " + n + " GIFT  ·  TAKE " + GiftCoins(n) + " COINS"; } }
        void TakeGift() { int n = GiftStreak; PlayerPrefs.SetInt("rw-gift-n", n); PlayerPrefs.SetInt("rw-gift-day", DayNo); Progress.Add(0, GiftCoins(n)); Sfx.I.Play("victory", .7f); TT.Vibrate(40); if (g.Stage) g.Stage.Emote("me", FighterData.Female(Loadout.Fighter) ? "fCheer" : "cheer4"); RefreshMenu(); }
    }
}
