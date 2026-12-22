// Front of the app: loading screen, the profile screen (name and badge, saved on the phone, no account needed),
// the profile chip on the home screen, and the little press "pop" every button gets.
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
        GameObject loading, profile;
        Image loadFill; Text loadTip, profName, chipName, chipInfo;
        Image chipBadge, chipBadgeIn;
        readonly Image[] badgeOpts = new Image[6];
        int badgeSel;
        public static readonly Color[] BadgeColors = { new Color(.3f, .9f, 1f), new Color(1f, .55f, .18f), new Color(1f, .3f, .32f), new Color(.45f, 1f, .55f), new Color(.7f, .45f, 1f), new Color(1f, .82f, .3f) };
        static readonly string[] Tips =
        {
            "TIP: HEADSHOTS DO MORE THAN DOUBLE DAMAGE",
            "TIP: WALLS AND DOORS STOP BULLETS. USE COVER",
            "TIP: HOLD THE LEFT HALF OF THE SCREEN TO AIM",
            "TIP: ONE PHONE'S HOTSPOT IS ENOUGH FOR MULTIPLAYER",
            "TIP: MOVE YOUR PHONE TO DODGE ROBOT PLASMA",
            "TIP: RELOADING WITH ROUNDS LEFT IS FASTER THAN RELOADING EMPTY",
            "TIP: IN THE STORY, TURN AROUND. GATES OPEN BEHIND YOU TOO",
        };

        public static bool HasProfile => PlayerPrefs.GetInt("tt-profile", 0) == 1;
        public static int Badge => Mathf.Clamp(PlayerPrefs.GetInt("tt-badge", 0), 0, 5);

        void BuildFront()
        {
            var c = new Vector2(.5f, .5f);
            /* loading */
            loading = Panel("loading", new Color(0, 0, 0, 1));
            // 0.5: a quiet showroom, the logo in the middle, one thin line of progress (no busy poster)
            var bgTex = Resources.Load<Texture2D>("rw_studio") ?? Resources.Load<Texture2D>("rw_poster");
            if (bgTex)
            {
                var pi = Img(loading.transform, "bg", TT.Spr(bgTex), Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var fit = pi.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = bgTex.width / (float)bgTex.height;
            }
            Img(loading.transform, "shade", TT.SVignette, new Color(0, 0, 0, .5f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var logoTex = Resources.Load<Texture2D>("rw_logo");
            if (logoTex)
            {
                Img(loading.transform, "glow", TT.SGlow, new Color(1f, .5f, .15f, .22f), c, c, new Vector2(0, 60), new Vector2(1300, 520));
                Img(loading.transform, "logo", TT.Spr(logoTex), Color.white, c, c, new Vector2(0, 60), new Vector2(900, 228)).preserveAspect = true;
            }
            Img(loading.transform, "barbg", TT.SWhite, new Color(1, 1, 1, .1f), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(620, 4));
            loadFill = Img(loading.transform, "bar", TT.SWhite, new Color(1f, .6f, .22f), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(620, 4));
            loadFill.type = Image.Type.Filled; loadFill.fillMethod = Image.FillMethod.Horizontal; loadFill.fillAmount = 0;
            loadTip = Label(loading.transform, Tips[Random.Range(0, Tips.Length)], 24, Dim, new Vector2(.5f, 0), new Vector2(0, 100), new Vector2(1300, 36), TextAnchor.MiddleCenter, true);
            Label(loading.transform, "v" + Application.version, 20, new Color(1, 1, 1, .3f), new Vector2(1, 0), new Vector2(-110, 40), new Vector2(200, 30), TextAnchor.MiddleRight, true);
            loading.SetActive(false);

            /* profile */
            profile = Panel("profile", new Color(0, .02f, .05f, .86f));
            Label(profile.transform, "CREATE YOUR SOLDIER", 76, Color.white, new Vector2(.5f, 1), new Vector2(0, -120), new Vector2(1400, 100));
            Label(profile.transform, "SAVED ON THIS PHONE. NO ACCOUNT OR PASSWORD NEEDED.", 26, Cyan, new Vector2(.5f, 1), new Vector2(0, -185), new Vector2(1400, 40), TextAnchor.MiddleCenter, true);
            Label(profile.transform, "CALL SIGN", 26, Dim, c, new Vector2(0, 210), new Vector2(600, 36), TextAnchor.MiddleCenter, true);
            profName = Btn(profile.transform, "", c, new Vector2(0, 140), new Vector2(620, 100), () => OpenKb("name", Mp.MyName));
            profName.fontSize = 40;
            Label(profile.transform, "BADGE", 26, Dim, c, new Vector2(0, 40), new Vector2(600, 36), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                var b = Img(profile.transform, "badge", TT.SWhite, new Color(.04f, .07f, .11f, .85f), c, c, new Vector2(-375 + i * 150, -60), new Vector2(124, 124));
                b.raycastTarget = true;
                var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = b;
                btn.onClick.AddListener(() => { badgeSel = k; Sfx.I.Play("tap", .8f); TT.Vibrate(10); RefreshProfile(); });
                b.gameObject.AddComponent<Pop>();
                MakeBadge(b.transform, k, 100);
                badgeOpts[i] = b;
            }
            Btn(profile.transform, "ENTER THE WAR", new Vector2(.5f, 0), new Vector2(0, 150), new Vector2(560, 130), () =>
            {
                PlayerPrefs.SetInt("tt-badge", badgeSel); PlayerPrefs.SetInt("tt-profile", 1); PlayerPrefs.Save();
                g.ToMenu();
            }, true);
            profile.SetActive(false);
        }

        // a badge: coloured ring, a diamond and a dot, rotated per badge so each looks different
        void MakeBadge(Transform p, int k, float size)
        {
            var c = new Vector2(.5f, .5f); var col = BadgeColors[k];
            Img(p, "ring", TT.SRing, col, c, c, Vector2.zero, Vector2.one * size);
            var dm = Img(p, "diamond", TT.SWhite, new Color(col.r, col.g, col.b, .85f), c, c, Vector2.zero, Vector2.one * size * (.3f + .04f * k));
            dm.rectTransform.localRotation = Quaternion.Euler(0, 0, 45 + k * 15);
            Img(p, "core", TT.SGlow, Color.white, c, c, Vector2.zero, Vector2.one * size * .3f);
        }

        void BuildProfileChip(Transform menuT)
        {
            var chip = Glass(menuT, new Vector2(0, 1), new Vector2(330, -78), new Vector2(540, 100), new Color(.03f, .04f, .075f, .6f));
            chip.raycastTarget = true;
            chip.raycastTarget = true; var b = chip.gameObject.AddComponent<Button>(); b.targetGraphic = chip;
            b.onClick.AddListener(() => { Sfx.I.Play("tap", .8f); ShowProfile(); });
            chip.gameObject.AddComponent<Pop>();
            var holder = new GameObject("badge", typeof(RectTransform)); holder.transform.SetParent(chip.transform, false);
            var hr = holder.GetComponent<RectTransform>(); hr.anchorMin = hr.anchorMax = new Vector2(0, .5f); hr.anchoredPosition = new Vector2(52, 0); hr.sizeDelta = Vector2.one * 72;
            chipBadge = Img(holder.transform, "ring", TT.SRing, Cyan, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.one * 70);
            chipBadgeIn = Img(holder.transform, "diamond", TT.SWhite, Cyan, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.one * 24);
            chipBadgeIn.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            chipName = Label(chip.transform, "", 34, Color.white, new Vector2(0, .5f), new Vector2(330, 14), new Vector2(440, 44), TextAnchor.MiddleLeft);
            chipInfo = Label(chip.transform, "", 22, Dim, new Vector2(0, .5f), new Vector2(330, -22), new Vector2(440, 30), TextAnchor.MiddleLeft, true);
        }

        void RefreshChip()
        {
            if (!chipName) return;
            var col = BadgeColors[Badge];
            chipBadge.color = col; chipBadgeIn.color = col; chipBadgeIn.rectTransform.localRotation = Quaternion.Euler(0, 0, 45 + Badge * 15);
            chipName.text = Mp.MyName;
            int best = PlayerPrefs.GetInt("tt-best", 0);
            chipInfo.text = "LEVEL " + Progress.Level + (best > 0 ? "  ·  BEST " + TT.Commas(best) : "");
        }

        void RefreshProfile()
        {
            if (!profile) return;
            profName.text = Mp.MyName;
            for (int i = 0; i < 6; i++)
            {
                badgeOpts[i].color = i == badgeSel ? new Color(BadgeColors[i].r * .3f, BadgeColors[i].g * .3f, BadgeColors[i].b * .3f, .95f) : new Color(.04f, .07f, .11f, .85f);
                badgeOpts[i].transform.localScale = Vector3.one * (i == badgeSel ? 1.12f : 1f);
            }
        }

        public void ShowProfile()
        {
            badgeSel = Badge;
            Show("profile");
            RefreshProfile();
        }

        public void ShowLoading(float k) { if (loadFill) loadFill.fillAmount = Mathf.Clamp01(k); }

        // called from Show(): the front screens
        void ShowFront(string which)
        {
            FadeIn(profile, which == "profile");
            if (loading) loading.SetActive(which == "loading");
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
