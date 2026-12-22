// The opening scene: thirty seconds in the garage before anybody knows you. Real people, real voices, cuts and slow camera
// moves like in a film, words at the bottom. Plays once after the first start; the campaign map can show it again. A tap skips it.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public class Intro : MonoBehaviour
    {
        class Cut { public Line say; public string who, move, name; public Vector3 a, b, la, lb; public float blur = .5f, dim = .1f, fov = 1, hold = .45f, mood; public string[] all; }
        static Line K(string t) => new Line(0, t); static Line M(string t) => new Line(1, t); static Line A(string t) => new Line(2, t); static Line V(string t) => new Line(3, t); static Line O(string t) => new Line(4, t);
        static readonly Cut[] Film =
        {
            new Cut { say = O("Good evening. The doors are locked. The lights are off. You are safe."), name = "YOUR HOME ASSISTANT", hold = .8f },
            new Cut { say = K("Six rooms this month. One minute it is a wall. The next minute, it is a door."), who = "kabir", move = "talkCool", a = new Vector3(.64f, 1.40f, -2.80f), b = new Vector3(.44f, 1.45f, -2.30f), la = new Vector3(.54f, 1.36f, 0), lb = new Vector3(.37f, 1.41f, 0), blur = .42f, mood = -.4f },
            new Cut { say = M("We call them rifts. Nobody knows who opens them. We only know where the next one will be."), who = "meera", move = "fTalkSure", a = new Vector3(-.40f, 1.50f, -1.85f), b = new Vector3(-.29f, 1.53f, -1.62f), la = new Vector3(-.48f, 1.47f, 0), lb = new Vector3(-.34f, 1.49f, 0), blur = .75f, mood = -.2f },
            new Cut { say = V("Found it. Small room, one person inside. And boss... they are holding a phone."), who = "vix", move = "talkSure", a = new Vector3(.46f, 1.06f, -2.20f), b = new Vector3(.34f, 1.18f, -1.85f), la = new Vector3(.54f, 1.42f, 0), lb = new Vector3(.40f, 1.49f, 0), blur = .6f },
            new Cut { say = A("A phone. Against robots. I love this job."), who = "arjun", move = "talkHot", a = new Vector3(-.32f, 1.52f, -1.62f), b = new Vector3(-.24f, 1.54f, -1.44f), la = new Vector3(-.40f, 1.52f, 0), lb = new Vector3(-.30f, 1.52f, 0), blur = .8f, mood = .9f },
            new Cut { say = K("It will have to do. Get me a line to that room."), who = "kabir", move = "talkAngry", a = new Vector3(.10f, 1.62f, -1.45f), b = new Vector3(.05f, 1.62f, -1.10f), la = new Vector3(.05f, 1.60f, 0), lb = new Vector3(.03f, 1.61f, 0), blur = .9f, dim = .2f, mood = -.7f, hold = .7f },
        };
        public static bool Seen => PlayerPrefs.GetInt("rw-intro", 0) == 1; public static Intro I;
        Game g; Hud hud; int at = -1; float t, len, black = 1, wantBlack = 1, titleT = -1; Action done; bool ending; Stage st;

        public static void Play(Game game, Action after)
        {
            if (I || !game.Stage) { after?.Invoke(); return; } PlayerPrefs.SetInt("rw-intro", 1); PlayerPrefs.Save(); I = new GameObject("intro").AddComponent<Intro>(); I.g = game; I.hud = game.Hud; I.st = game.Stage; I.done = after; I.Begin();
        }
        void Begin()
        {
            hud.Show("intro"); hud.IntroFrame(1, 0, "", "", 0, 0); st.Free = true; var l = new List<Stage.Person>(); foreach (var (id, gun) in new[] { ("kabir", "pistol"), ("meera", "smg"), ("vix", "shotgun"), ("arjun", "sniper") }) l.Add(new Stage.Person { key = id, name = "", fighter = id, gun = gun, face = FacePic.Get(Hud.SlotOf(id)), still = true }); st.People(l); st.Only = "nobody"; st.Aim(new Vector3(0, 1.3f, -3), new Vector3(0, 1.2f, 0), 1, .6f); if (Sfx.I) Sfx.I.Music("calm"); Next();
        }
        void Next()
        {
            at++; t = 0; if (at >= Film.Length) { titleT = 0; st.Only = null; st.Aim(Wide(0), new Vector3(0, .98f, 0), 0, 0); foreach (var q in st.Everyone) { var f = st.Of(q.key); if (f) { f.Idle(0); f.Mood = -.1f; f.Speak(null); } } if (Sfx.I) { Sfx.I.Play("blast1", .55f, .8f); Sfx.I.Play("waveclear", .7f); } TT.Vibrate(80); black = 0; wantBlack = 0; return; }
            var c = Film[at]; len = (Voice.I ? Voice.I.Say(c.say.who, c.say.text) : 0); if (len <= 0) len = 1.2f + c.say.text.Length * .055f; len += c.hold; wantBlack = c.who == null ? 1 : 0; if (c.who != null) { black = 0; st.Only = c.who; var f = st.Of(c.who); if (f) { f.Speak(Voice.I ? Voice.I.Source : null); f.Mood = c.mood; st.Emote(c.who, c.move); f.Mood = c.mood; } if (Sfx.I) Sfx.I.Play("cloth", .5f, .8f); }
        }
        static Vector3 Wide(float k) => Vector3.Lerp(new Vector3(-.5f, .92f, -3.55f), new Vector3(0, 1.22f, -4.5f), k);
        public void Skip() { if (ending) return; End(); }
        void End() { ending = true; if (Voice.I) Voice.I.Stop(); st.Only = null; st.Free = false; I = null; Destroy(gameObject); done?.Invoke(); }
        void LateUpdate()
        {
            if (ending || !g) return; float dt = Mathf.Min(.05f, Time.unscaledDeltaTime); t += dt; black = Mathf.MoveTowards(black, wantBlack, dt * 2.5f);
            if (titleT >= 0)
            {
                titleT += dt; float k = Mathf.Clamp01(titleT / 3.4f); k = 1 - (1 - k) * (1 - k); st.Aim(Wide(k), new Vector3(0, .98f, 0), 0, 0); float logo = Mathf.Clamp01(titleT / .22f) * Mathf.Clamp01((3.6f - titleT) / .5f); hud.IntroFrame(Mathf.Clamp01((titleT - 3.2f) / .4f), 1, "", "", logo, titleT); if (titleT > 3.7f) End(); return;
            }
            var c = Film[Mathf.Clamp(at, 0, Film.Length - 1)]; float q = Mathf.Clamp01(t / len); if (c.who != null) st.Aim(Vector3.Lerp(c.a, c.b, q), Vector3.Lerp(c.la, c.lb, q), c.blur, c.dim);
            hud.IntroFrame(black, 1, c.name ?? Story.Names[c.say.who], c.say.text, 0, t); if (t >= len) Next();
        }
#if UNITY_EDITOR
        public static int CheckAt => I ? I.at : -9; public static bool CheckTitle => I && I.titleT > 1.2f; public static void CheckNext() { if (I && I.titleT < 0) I.t = I.len; }
#endif
    }

    public partial class Hud
    {
        GameObject introBox; Image inBlack, inTop, inBottom, inLogo; RawImage inEye; Text inName, inText;
        void BuildIntro()
        {
            introBox = Panel("intro", new Color(0, 0, 0, 0)); var t = introBox.transform; var hit = introBox.GetComponent<Image>(); if (!hit) hit = introBox.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true; var b = introBox.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(() => { if (Intro.I) Intro.I.Skip(); });
            inBlack = Img(t, "black", TT.SWhite, Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); inEye = Raw(t, Resources.Load<Texture2D>("rw_eye"), Mid, new Vector2(0, 70), new Vector2(560, 560));
            inTop = Img(t, "top", TT.SWhite, Color.black, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero); inBottom = Img(t, "bottom", TT.SWhite, Color.black, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, Vector2.zero); inTop.rectTransform.sizeDelta = inBottom.rectTransform.sizeDelta = new Vector2(400, 0);
            inName = Label(t, "", 24, Sun, new Vector2(.5f, 0), new Vector2(0, 118), new Vector2(1600, 32)); inText = Label(t, "", 36, Color.white, new Vector2(.5f, 0), new Vector2(0, 62), new Vector2(1900, 90), TextAnchor.MiddleCenter, true); Label(t, "TAP TO SKIP", 20, new Color(1, 1, 1, .4f), new Vector2(1, 1), new Vector2(-150, -48), new Vector2(240, 30), TextAnchor.MiddleRight, true);
            var lt = Resources.Load<Texture2D>("rw_logo"); inLogo = Img(t, "logo", lt ? TT.Spr(lt) : TT.SGlow, Color.clear, Mid, Mid, new Vector2(0, 40), new Vector2(1300, 330)); inLogo.preserveAspect = true; introBox.SetActive(false);
        }
        // black: 0..1 over the picture, bars: the film's black edges, logo: 0..1
        public void IntroFrame(float black, float bars, string who, string text, float logo, float t)
        {
            inBlack.color = new Color(0, 0, 0, black); float h = 150 * bars; inTop.rectTransform.sizeDelta = new Vector2(400, h * .72f * 2); inBottom.rectTransform.sizeDelta = new Vector2(400, h * 2); if (inName.text != who) inName.text = who; if (inText.text != text) inText.text = text; float a = Mathf.Clamp01(t * 5); inText.color = new Color(1, 1, 1, a); inName.color = new Color(Sun.r, Sun.g, Sun.b, a);
            inEye.color = black > .5f && logo <= 0 && who.Length > 0 ? new Color(1, 1, 1, (.72f + .28f * Mathf.Sin(t * 2.6f)) * Mathf.Clamp01(t * .8f) * black) : Color.clear; inEye.rectTransform.localScale = Vector3.one * (1 + .04f * Mathf.Sin(t * 2.6f) + t * .015f); inLogo.color = new Color(1, 1, 1, logo); inLogo.rectTransform.localScale = Vector3.one * (1 + .5f * Mathf.Pow(1 - Mathf.Clamp01(t / .3f), 2) + t * .012f);
        }
    }
}
