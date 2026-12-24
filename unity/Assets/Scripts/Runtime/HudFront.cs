// Front of the app: loading screen, the first-start screen (name, saved on the phone, no account needed),
// the player card on the home screen, and the little press "pop" every button gets.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TorchTag
{
    public class Pop : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float target = 1;
        public void OnPointerDown(PointerEventData e) { target = .93f; }
        public void OnPointerUp(PointerEventData e) { target = 1; }
        public void OnPointerExit(PointerEventData e) { target = 1; }
        void Update()
        {
            float s = transform.localScale.x;
            if (Mathf.Abs(s - target) > .001f) transform.localScale = Vector3.one * Mathf.Lerp(s, target, Time.unscaledDeltaTime * 22);
        }
    }

    public partial class Hud
    {
        GameObject loading, profile; static void Alpha(GameObject go, float a) { var cg = go.GetComponent<CanvasGroup>(); if (!cg) cg = go.AddComponent<CanvasGroup>(); cg.alpha = a; cg.blocksRaycasts = a > .5f; }
        System.Collections.IEnumerator LoadOff() { for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .55f) { Alpha(loading, 1 - t * t * (3 - 2 * t)); yield return null; } loading.SetActive(false); }
        // while the opening film lies over the game: nothing but black below it; at its end the same light, which then goes away from the home screen
        Image loadDark, bright; public void LoadDark(bool on) { if (on && !loadDark) loadDark = Img(loading.transform, "dark", TT.SWhite, Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); if (loadDark) { loadDark.gameObject.SetActive(on); loadDark.transform.SetAsLastSibling(); } }
        public void Bright(bool on) { if (on) { if (!bright) { bright = Img(loading.transform.parent, "bright", TT.SWhite, Opening.Light, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); bright.raycastTarget = false; } bright.color = Opening.Light; bright.gameObject.SetActive(true); bright.transform.SetAsLastSibling(); } else if (bright && bright.gameObject.activeSelf) StartCoroutine(BrightOff()); }
        System.Collections.IEnumerator BrightOff() { bright.transform.SetAsLastSibling(); for (float t = 0; t < 1; t += Mathf.Min(.05f, Time.unscaledDeltaTime) / 1.1f) { float a = 1 - t; var c = Opening.Light; c.a = a * a * (3 - 2 * a); bright.color = c; yield return null; } bright.gameObject.SetActive(false); }
        Image loadFill; Text loadTip, profName, chipName, chipInfo;
        static readonly string[] Tips =
        {
            "TIP: HEADSHOTS DO MORE THAN DOUBLE DAMAGE",
            "TIP: WALLS AND DOORS STOP BULLETS. USE COVER",
            "TIP: HOLD FIRE AND AIM TOGETHER FOR THE BEST SHOTS",
            "TIP: ONE PHONE'S HOTSPOT IS ENOUGH FOR MULTIPLAYER",
            "TIP: MOVE YOUR PHONE TO DODGE ROBOT PLASMA",
            "TIP: RELOADING WITH ROUNDS LEFT IS FASTER THAN RELOADING EMPTY",
            "TIP: IN THE STORY, TURN AROUND. GATES OPEN BEHIND YOU TOO",
        };

        public static bool HasProfile => PlayerPrefs.GetInt("tt-profile", 0) == 1;

        void BuildFront()
        {
            var c = new Vector2(.5f, .5f);
            /* loading */
            loading = Panel("loading", new Color(0, 0, 0, 1));
            // the garage, soft, the logo in the middle, one thin line of progress
            var bgTex = Resources.Load<Texture2D>("Stage/home_c");
            if (bgTex)
            {
                var pi = Img(loading.transform, "bg", TT.Spr(bgTex), Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var fit = pi.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 2.4f; pi.color = new Color(.62f, .58f, .62f);
            }
            Img(loading.transform, "shade", TT.SVignette, new Color(0, 0, 0, .5f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var logoTex = Resources.Load<Texture2D>("rw_logo2");
            if (logoTex)
            {
                Img(loading.transform, "glow", TT.SGlow, new Color(1f, .5f, .15f, .22f), c, c, new Vector2(0, 70), new Vector2(1400, 760));
                Img(loading.transform, "logo", TT.Spr(logoTex), Color.white, c, c, new Vector2(0, 78), new Vector2(900, 560)).preserveAspect = true;
            }
            Img(loading.transform, "barbg", TT.SWhite, new Color(1, 1, 1, .1f), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(620, 4));
            loadFill = Img(loading.transform, "bar", TT.SWhite, new Color(1f, .6f, .22f), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(620, 4));
            loadFill.type = Image.Type.Filled; loadFill.fillMethod = Image.FillMethod.Horizontal; loadFill.fillAmount = 0;
            loadTip = Label(loading.transform, Tips[Random.Range(0, Tips.Length)], 24, Dim, new Vector2(.5f, 0), new Vector2(0, 100), new Vector2(1300, 36), TextAnchor.MiddleCenter, true);
            Label(loading.transform, "v" + Application.version, 20, new Color(1, 1, 1, .3f), new Vector2(1, 0), new Vector2(-110, 40), new Vector2(200, 30), TextAnchor.MiddleRight, true);
            loading.SetActive(false);

            /* first start: a name, and off you go */
            profile = Panel("profile", new Color(0, 0, 0, 0)); var pt = profile.transform; Side(pt, true, 1500, .9f); Band(pt, false, 260, .5f);
            Label(pt, "WHO IS\nDOOR SEVEN?", 104, Color.white, new Vector2(0, .5f), new Vector2(610, 270), new Vector2(980, 240), TextAnchor.MiddleLeft).lineSpacing = .86f; Label(pt, "SAVED ON THIS PHONE. NO ACCOUNT, NO PASSWORD.", 25, Sun, new Vector2(0, .5f), new Vector2(610, 118), new Vector2(980, 40), TextAnchor.MiddleLeft, true);
            Label(pt, "YOUR NAME", 25, Dim, new Vector2(0, .5f), new Vector2(430, 40), new Vector2(620, 36), TextAnchor.MiddleLeft, true); profName = Btn(pt, "", new Vector2(0, .5f), new Vector2(430, -36), new Vector2(620, 104), () => OpenKb("name", Mp.MyName)); profName.fontSize = 42;
            Btn(pt, "ENTER", new Vector2(0, .5f), new Vector2(430, -186), new Vector2(620, 140), () => { PlayerPrefs.SetInt("tt-profile", 1); PlayerPrefs.Save(); if (Film.Seen) g.ToMenu(); else Film.First(g); }, true).fontSize = 58; Label(pt, "NEXT: SCAN YOUR FACE UNDER CHARACTER, AND YOUR FIGHTER LOOKS LIKE YOU", 22, Dim, new Vector2(0, .5f), new Vector2(610, -292), new Vector2(980, 60), TextAnchor.MiddleLeft, true); profile.SetActive(false);
        }

        void BuildProfileChip(Transform t)
        {
            var chip = Glass(t, new Vector2(0, 1), new Vector2(312, -88), new Vector2(548, 128), new Color(.03f, .04f, .075f, .6f)); Slide(chip, new Vector2(-120, 0)); Fade(chip, Color.white, new Color(1, 1, 1, .35f)); chipFace = Raw(chip.transform, null, new Vector2(0, .5f), new Vector2(68, 0), new Vector2(112, 112)); Img(chip.transform, "fe", TT.SWhite, Sun, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(127, 0), new Vector2(4, 112));
            chipName = Label(chip.transform, "", 38, Color.white, new Vector2(0, .5f), new Vector2(344, 26), new Vector2(400, 48), TextAnchor.MiddleLeft); chipInfo = Label(chip.transform, "", 21, Dim, new Vector2(0, .5f), new Vector2(344, -10), new Vector2(400, 30), TextAnchor.MiddleLeft, true);
            Img(chip.transform, "xpbg", TT.SWhite, new Color(1, 1, 1, .14f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(330, -40), new Vector2(372, 7)); xpFill = Img(chip.transform, "xp", TT.SWhite, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(330, -40), new Vector2(372, 7)); xpFill.type = Image.Type.Filled; xpFill.fillMethod = Image.FillMethod.Horizontal; Fade(xpFill, Sun, Rose); Tap(chip, () => Show("hero"));
        }
        void RefreshChip()
        {
            if (!chipName) return; chipName.text = Mp.MyName; int best = PlayerPrefs.GetInt("tt-best", 0); chipInfo.text = "LEVEL " + Progress.Level + (best > 0 ? "  ·  BEST " + TT.Commas(best) : ""); chipFace.texture = Portraits.Get(Loadout.Fighter, Loadout.WearFace ? FacePic.Mine : null);
        }
        void RefreshProfile() { if (profile) profName.text = Mp.MyName; }
        public void ShowProfile() { Show("profile"); RefreshProfile(); }

        public void ShowLoading(float k) { if (loadFill) loadFill.fillAmount = Mathf.Clamp01(k); }

        // called from Show(): the front screens
        void ShowFront(string which)
        {
            FadeIn(profile, which == "profile");
            if (loading) { if (which == "loading") { loading.SetActive(true); Alpha(loading, 1); } else if (loading.activeSelf) { if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(LoadOff()); else loading.SetActive(false); } }
            if (which == "menu") RefreshChip();
            if (which == "profile") RefreshProfile();
        }

        // keyboard results while on the profile screen (the name is applied by the multiplayer keyboard code too)
        public void TickFront()
        {
            if (profile && profile.activeSelf)
            {
                if (kb != null && kb.status != TouchScreenKeyboard.Status.Visible)
                {
                    if (kb.status == TouchScreenKeyboard.Status.Done && kbFor == "name") Mp.MyName = kb.text;
                    kb = null;
                }
                profName.text = Mp.MyName;
            }
        }
    }
}
