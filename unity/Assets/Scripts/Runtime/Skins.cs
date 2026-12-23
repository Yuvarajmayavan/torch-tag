// 0.6 weapon skins: every gun can wear any of these. The choice is saved per gun on the phone.
// Skins that need a level are unlocked by playing (see Progress).
using UnityEngine;

namespace TorchTag
{
    public static class Skins
    {
        public class Skin { public string name; public int mode, level; public Color c1, c2, c3, paint; }
        public static Skin[] All =
        {
            new Skin { name = "FACTORY",   mode = 0, level = 1 },
            new Skin { name = "BLACK OPS", mode = 0, level = 1, paint = new Color(.11f, .115f, .125f) },
            new Skin { name = "DESERT",    mode = 1, level = 2, c1 = new Color(.72f, .6f, .42f), c2 = new Color(.55f, .43f, .28f), c3 = new Color(.84f, .74f, .56f) },
            new Skin { name = "WOODLAND",  mode = 1, level = 3, c1 = new Color(.24f, .3f, .16f), c2 = new Color(.13f, .14f, .09f), c3 = new Color(.42f, .36f, .22f) },
            new Skin { name = "ARCTIC",    mode = 1, level = 5, c1 = new Color(.88f, .9f, .93f), c2 = new Color(.55f, .6f, .66f), c3 = new Color(.32f, .35f, .4f) },
            new Skin { name = "CHROME",    mode = 2, level = 7, c1 = new Color(.86f, .88f, .92f), c2 = new Color(.45f, .47f, .5f) },
            new Skin { name = "NEON",      mode = 3, level = 9, c1 = new Color(.1f, .95f, 1f), c2 = new Color(.05f, .06f, .08f) },
            new Skin { name = "GOLD",      mode = 2, level = 12, c1 = new Color(1f, .76f, .3f), c2 = new Color(.72f, .5f, .18f) },
            // 0.8 (added at the end: saved choices are stored by position)
            new Skin { name = "CARBON",    mode = 4, level = 4, c1 = new Color(.34f, .36f, .4f), c2 = new Color(.05f, .055f, .065f) },
            new Skin { name = "DIGITAL",   mode = 5, level = 6, c1 = new Color(.32f, .36f, .4f), c2 = new Color(.16f, .18f, .21f), c3 = new Color(.55f, .6f, .66f) },
            new Skin { name = "PLASMA",    mode = 6, level = 10, c1 = new Color(1f, .35f, .08f), c2 = new Color(.04f, .04f, .05f), c3 = new Color(1f, .85f, .3f) },
            new Skin { name = "SPECTRE",   mode = 7, level = 15, c1 = new Color(.5f, .4f, .9f), c2 = new Color(.08f, .08f, .1f) },
        };
        // live-content skins go after the built-in ones (a saved choice is a position, so built-ins never move)
        static int builtIn = -1;
        public static void AddLive(System.Collections.Generic.List<Skin> add)
        {
            if (builtIn < 0) builtIn = All.Length;
            var l = new System.Collections.Generic.List<Skin>(All); if (l.Count > builtIn) l.RemoveRange(builtIn, l.Count - builtIn);
            l.AddRange(add); All = l.ToArray();
        }
        // the people of the story carry dark steel, never the white factory paint: black, Anitha carbon, Arjun woodland
        public static int Story(string who) => who == "meera" ? 8 : who == "arjun" ? 3 : 1;
        public static int Of(string gunId) => Mathf.Clamp(PlayerPrefs.GetInt("rw-skin-" + gunId, 0), 0, All.Length - 1);
        public static void Set(string gunId, int i) => PlayerPrefs.SetInt("rw-skin-" + gunId, i);
        public static bool Unlocked(int i) => Progress.Level >= All[i].level || PlayerPrefs.GetInt("rw-own-" + All[i].name, 0) == 1;
        // a skin can be opened before its level with coins you earned
        public static int Price(int i) => 150 + All[i].level * 110;
        public static bool Buy(int i) { if (!Progress.Pay(Price(i))) return false; PlayerPrefs.SetInt("rw-own-" + All[i].name, 1); PlayerPrefs.Save(); return true; }

        static readonly int SkinId = Shader.PropertyToID("_Skin"), C1 = Shader.PropertyToID("_C1"), C2 = Shader.PropertyToID("_C2"), C3 = Shader.PropertyToID("_C3"),
            PaintId = Shader.PropertyToID("_Paint"), ColorId = Shader.PropertyToID("_Color"), Gloss = Shader.PropertyToID("_Gloss"), Metal = Shader.PropertyToID("_Metal");
        // apply skin i to one gun's materials (base = the part's own colour, paint = this part takes the skin)
        public static void Apply(Material m, Color baseCol, bool paint, int i)
        {
            var s = All[i];
            m.SetFloat(SkinId, s.mode);
            m.SetFloat(PaintId, paint ? 1 : 0);
            m.SetColor(C1, s.c1); m.SetColor(C2, s.c2); m.SetColor(C3, s.c3);
            var col = baseCol;
            if (i == 1) col = paint ? s.paint : baseCol * .6f;
            m.SetColor(ColorId, col);
            m.SetFloat(Gloss, i == 1 ? .55f : .45f); m.SetFloat(Metal, paint ? .1f : .45f);
        }
    }

    // player level, XP and coins, earned in every game (saved on the phone)
    public static class Progress
    {
        public static int Xp { get => PlayerPrefs.GetInt("rw-xp", 0); private set => PlayerPrefs.SetInt("rw-xp", value); }
        public static int Coins { get => PlayerPrefs.GetInt("rw-coins", 0); set => PlayerPrefs.SetInt("rw-coins", value); }
        public static int Need(int level) => 400 + (level - 1) * 250;          // XP to go from this level to the next
        public static int Level { get { int l = 1, x = Xp; while (x >= Need(l) && l < 60) { x -= Need(l); l++; } return l; } }
        public static float LevelK { get { int l = 1, x = Xp; while (x >= Need(l) && l < 60) { x -= Need(l); l++; } return x / (float)Need(l); } }
        public static bool Pay(int n) { if (n > Coins) return false; Coins -= n; PlayerPrefs.Save(); return true; }
        // returns true when this gain reached a new level
        public static bool Add(int xp, int coins)
        {
            int before = Level; Xp += Mathf.Max(0, xp); Coins += Mathf.Max(0, coins); PlayerPrefs.Save();
            return Level > before;
        }
    }
}
