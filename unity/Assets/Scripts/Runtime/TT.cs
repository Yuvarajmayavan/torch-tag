// Torch Tag native: shared data (weapons, robots, waves), procedural textures and small helpers.
using System;
using UnityEngine;

namespace TorchTag
{
    public enum Zone { Legs = -1, Body = 0, Weak = 1, Shield = 2 }

    [Serializable]
    public class WeaponStats
    {
        public string id, name;
        public int mag;
        public float rate, reload, damage, spread, kick;
        public bool auto;
        public int pellets = 1;
        public bool scope;
        // 0.5 arsenal: handling family (hands, poses, reload style), sound set, model file, burst size, class label
        public string cls = "rifle", snd, model, type = "";
        public int burst;
        public float range = .6f, zoom = 1;
        public string Snd => string.IsNullOrEmpty(snd) ? id : snd;
        public string from;                     // a player's own gun (Gun Studio): the built-in gun whose strength it has
        public bool quiet;                      // silencer: small flash, soft sound
        public string Base => string.IsNullOrEmpty(from) ? id : from;
        public WeaponStats Copy() => (WeaponStats)MemberwiseClone();
    }

    // Gun model calibration, measured by the editor build script from the mesh vertices.
    [Serializable]
    public class GunModel
    {
        public string id;
        public GameObject prefab;
        public float rotY, scale = 1f;
        public Vector3 offset;          // applied after rotation and scale: sight line at y = 0, grip point at z = 0
        public Vector3 muzzle;          // in gun space (forward = +Z)
        public float low;               // lowest point (for the reload dip)
        [NonSerialized] public GunCard card;    // a player's own gun: measured when it is loaded
        public bool fbx;                // has hands and paint; the older note: Quaternius FBX: its colours are linear and need converting for this gamma project
    }

    public class RobotType
    {
        public string id, model;
        public float scale = 1, hp = 1, speed = 1, rMin = 5, rMax = 9, fire, dmg, walk = 1, run;
        public int score;
        public bool fly, kamikaze, big, boss, kneels;
        public Color tint = Color.white;
        public Color eye = new Color(1f, .17f, .25f);
        public float[][] hits;          // x, y, z, radius, zone (model space, glTF axes: x mirrored below)
        public Vector3 muzzle;
        public string aIdle = "Idle", aMove = "Idle", aRun, aAttack, aHit, aDie;
        public RobotType Copy() => (RobotType)MemberwiseClone();
    }

    public static class TT
    {
        // Unity leaves out of the app what no script names. Its ready-made shapes bring these along: without the capsule every energy drink
        // wrote an error into the phone's log, with a search for where it came from, in the middle of the fight (until 0.9.38)
        // (link.xml names them for the builder; this line names them once more, and is never run)
        static void Shapes(GameObject o) { o.AddComponent<CapsuleCollider>(); o.AddComponent<SphereCollider>(); o.AddComponent<BoxCollider>(); o.AddComponent<MeshCollider>(); }
        // a line in the log is a line, nobody has to find out where it came from: that takes a weak phone a millisecond or two
        public static void QuietLog() { if (Application.isEditor) return; if (Time.frameCount < -5) Shapes(new GameObject()); Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None); Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None); }
        // random numbers in a cube, for the grain and the camouflage of guns (Gun.shader). Never the filter for slanted pictures: it is of no use
        // here and takes many looks a dot (on the computer that builds the app one picture took 20 minutes with it)
        static Texture3D noise; public static void Noise()
        {
            if (!noise)
            {
                const int N = 32; noise = new Texture3D(N, N, N, TextureFormat.R8, false) { name = "noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 0 }; var b = new byte[N * N * N]; var r = new System.Random(20261223); r.NextBytes(b); noise.SetPixelData(b, 0); noise.Apply(false);
            }
            Shader.SetGlobalTexture("_RWNoise", noise);
        }
        // what has just been done: the build check measures with this where the time goes, and on the phone the test report says what a late picture was busy with
        public static void Step(string what)
        {
#if UNITY_EDITOR
            if (Application.isPlaying) AutoPlay.Mark(what);
#else
            PhoneWork.Mark(what);
#endif
        }
        public static readonly WeaponStats[] Weapons =
        {
            new WeaponStats { id = "pistol",  name = "VIPER-9",     type = "PISTOL",          cls = "pistol",  model = "RW_pistol",  mag = 12, rate = .2f,   reload = 1.5f, damage = 34,  spread = .008f, kick = .7f,  range = .45f },
            new WeaponStats { id = "magnum",  name = "HAMMER .44",  type = "HEAVY PISTOL",        cls = "pistol",  model = "RW_magnum",  mag = 6,  rate = .55f,  reload = 2.2f, damage = 72,  spread = .006f, kick = 1.5f, range = .6f },
            new WeaponStats { id = "smg",     name = "WASP",        type = "SMG",             cls = "smg",     model = "RW_smg",     mag = 32, rate = .068f, reload = 1.7f, damage = 13,  spread = .018f, kick = .32f, range = .35f, auto = true },
            new WeaponStats { id = "spectre", quiet = true, name = "SPECTRE-SD",  type = "SILENCED SMG",    cls = "smg",     model = "RW_spectre", mag = 30, rate = .085f, reload = 1.8f, damage = 15,  spread = .014f, kick = .25f, range = .4f,  auto = true },
            new WeaponStats { id = "rifle",   name = "AR-7",        type = "ASSAULT RIFLE",   cls = "rifle",   model = "RW_rifle",   mag = 30, rate = .105f, reload = 2.0f, damage = 20,  spread = .012f, kick = .5f,  range = .7f,  auto = true },
            new WeaponStats { id = "burst",   name = "TALON-3",     type = "BURST RIFLE",     cls = "rifle",   model = "RW_burst",   mag = 24, rate = .07f,  reload = 2.0f, damage = 26,  spread = .009f, kick = .45f, range = .75f, burst = 3 },
            new WeaponStats { id = "dmr",     name = "WARDEN",      type = "MARKSMAN RIFLE",  cls = "rifle",   model = "RW_dmr",     mag = 10, rate = .32f,  reload = 2.3f, damage = 58,  spread = .003f, kick = 1.1f, range = .9f,  scope = true, zoom = 1.8f },
            new WeaponStats { id = "lmg",     name = "TITAN",       type = "LIGHT MACHINE GUN", cls = "rifle", model = "RW_lmg",     mag = 80, rate = .09f,  reload = 3.6f, damage = 19,  spread = .02f,  kick = .55f, range = .7f,  auto = true },
            new WeaponStats { id = "shotgun", name = "BREACHER",    type = "PUMP SHOTGUN",    cls = "shotgun", model = "RW_shotgun", mag = 6,  rate = .75f,  reload = 2.4f, damage = 14,  spread = .06f,  kick = 1.4f, range = .25f, pellets = 8 },
            new WeaponStats { id = "riot",    name = "RIOT-12",     type = "AUTO SHOTGUN",    cls = "shotgun", model = "RW_riot",    mag = 8,  rate = .3f,   reload = 2.6f, damage = 11,  spread = .07f,  kick = 1.1f, range = .2f,  pellets = 7, auto = true },
            new WeaponStats { id = "sniper",  name = "LONGSHOT",    type = "SNIPER RIFLE",    cls = "sniper",  model = "RW_sniper",  mag = 5,  rate = 1.3f,  reload = 2.7f, damage = 150, spread = 0f,    kick = 2f,   range = 1f,   scope = true, zoom = 3f },
            new WeaponStats { id = "goliath", name = "GOLIATH .50", type = "HEAVY SNIPER",    cls = "sniper",  model = "RW_goliath", mag = 3,  rate = 1.8f,  reload = 3.2f, damage = 260, spread = 0f,    kick = 3f,   range = 1f,   scope = true, zoom = 4f },
        };
        public static int WeaponIndex(string id) { for (int i = 0; i < Weapons.Length; i++) if (Weapons[i].id == id) return i; return 0; }

        public static float ZoneMul(Zone z) => z == Zone.Weak ? 2.2f : z == Zone.Legs ? .6f : 1f;

        static readonly float[][] QuadHits =
        {
            new[] { 0f, 1.0f, .45f, .26f, 1 }, new[] { 0f, 1.02f, 0f, .62f, 0 },
            new[] { .72f, .42f, .72f, .3f, -1 }, new[] { -.72f, .42f, .72f, .3f, -1 }, new[] { .72f, .42f, -.72f, .3f, -1 }, new[] { -.72f, .42f, -.72f, .3f, -1 },
        };
        static readonly float[][] TriloHits =
        {
            new[] { 0f, 2.2f, .8f, .34f, 1 }, new[] { 0f, 2.25f, .3f, .62f, 0 }, new[] { 0f, 2.25f, -.75f, .75f, 0 },
            new[] { .95f, 2.25f, -.4f, .42f, 0 }, new[] { -.95f, 2.25f, -.4f, .42f, 0 },
            new[] { .85f, 1.5f, -.3f, .42f, -1 }, new[] { -.85f, 1.5f, -.3f, .42f, -1 }, new[] { .85f, .6f, -.1f, .38f, -1 }, new[] { -.85f, .6f, -.1f, .38f, -1 },
        };

        public static readonly RobotType Drone = new RobotType
        {
            id = "drone", model = "Enemy_EyeDrone", scale = .95f, hp = 45, speed = 3.6f, rMin = 5, rMax = 9, fire = 2.6f, dmg = 5, score = 100, fly = true,
            hits = new[] { new[] { 0f, -.03f, .36f, .17f, 1 }, new[] { 0f, 0f, -.02f, .5f, 0 } }, muzzle = new Vector3(0, -.03f, .46f),
            aIdle = "Idle", aMove = "Idle", aAttack = "Attack", aHit = "Hit", aDie = "BackFlip"
        };
        public static readonly RobotType Wasp = new RobotType
        {
            id = "wasp", model = "Enemy_EyeDrone", scale = .55f, hp = 25, speed = 6.5f, dmg = 22, score = 150, fly = true, kamikaze = true,
            tint = new Color(1f, .45f, .1f), eye = new Color(1f, .6f, .12f),
            hits = new[] { new[] { 0f, 0f, 0f, .5f, 0 } }, aIdle = "Charging", aMove = "Charging"
        };
        public static readonly RobotType Walker = new RobotType
        {
            id = "walker", model = "Enemy_QuadShell", scale = 1.05f, hp = 110, speed = 1.7f, rMin = 5, rMax = 8, fire = 2.4f, dmg = 6, score = 150, walk = 1.2f, run = 2.4f,
            hits = QuadHits, muzzle = new Vector3(0, 1.1f, .8f), aIdle = "Idle", aMove = "Walk", aRun = "Run", aAttack = "Attack", aHit = "Hit", aDie = "TurnOff"
        };
        public static readonly RobotType Brute = new RobotType
        {
            id = "brute", model = "Enemy_Trilobite", scale = 1.25f, hp = 340, speed = 1.1f, rMin = 6.5f, rMax = 10, fire = 3.2f, dmg = 18, score = 400, big = true, walk = 1, run = 2.4f,
            hits = TriloHits, muzzle = new Vector3(0, 2.2f, 1.05f), aIdle = "Idle", aMove = "Walk", aRun = "Run", aAttack = "AttackAuto", aHit = "Hit", aDie = "TurnOff"
        };
        public static readonly RobotType Titan = new RobotType
        {
            id = "titan", model = "Enemy_Trilobite", scale = 3, hp = 1800, speed = .75f, rMin = 10, rMax = 14, fire = 1.5f, dmg = 12, score = 3000, big = true, boss = true, walk = 1,
            tint = new Color(.75f, .2f, .25f), hits = TriloHits, muzzle = new Vector3(0, 2.2f, 1.05f),
            aIdle = "Idle", aMove = "Walk", aAttack = "AttackAuto", aHit = "Hit", aDie = "TurnOff"
        };

        // every robot type by number (multiplayer sends the number); keep the order: phones on other versions read it
        public static readonly RobotType[] RobotTypes = { Drone, Wasp, Walker, Brute, Titan };
        public static int RobotIndex(RobotType t) { for (int i = 0; i < RobotTypes.Length; i++) if (RobotTypes[i] == t) return i; return 2; }
        // player health everywhere (0.9: 30% more than the old 100)
        public static float MaxHp = 130;          // live content can change it (LiveContent balance)

        public static RobotType[] WaveList(int n, bool training)
        {
            var L = new System.Collections.Generic.List<RobotType>();
            if (training) { for (int i = 0; i < 6; i++) L.Add(i % 3 == 2 ? Walker : Drone); return L.ToArray(); }
            int total = 3 + Mathf.FloorToInt(n * 1.9f);
            for (int i = 0; i < total; i++)
            {
                float r = UnityEngine.Random.value;
                if (n >= 3 && r < .12f + n * .01f) L.Add(Brute);
                else if (n >= 2 && r < .36f) L.Add(Wasp);
                else if (r < .68f) L.Add(Walker);
                else L.Add(Drone);
            }
            if (n % 5 == 0) L.Insert(Mathf.Min(2, L.Count), Titan);
            return L.ToArray();
        }

        /* ---------- procedural textures (made once, no downloads) ---------- */
        static Texture2D Make(int w, int h, Func<float, float, Color> f, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = wrap, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + .5f) / w, (y + .5f) / h);
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }
        static Texture2D glow, star, mark, markGround, shadow, ring, vignette, white, scorch, beam;
        // a soft vertical column of light: bright core, fading at the sides and towards the top
        public static Texture2D Beam => beam ? beam : beam = Make(32, 128, (u, v) =>
        {
            float x = Mathf.Abs(u - .5f) * 2; float side = Mathf.Clamp01(1 - x); side = side * side * (3 - 2 * side);
            float core = Mathf.Exp(-x * x * 30);
            float up = Mathf.Clamp01(1 - v) * Mathf.Clamp01(v * 8);
            return new Color(1, 1, 1, Mathf.Clamp01((side * .55f + core) * up));
        });
        public static Texture2D Glow => glow ? glow : glow = Make(64, 64, (u, v) => { float r = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2; float a = Mathf.Clamp01(1 - r); a = a * a * (3 - 2 * a); return new Color(1, 1, 1, a * a); });
        public static Texture2D Star => star ? star : star = Make(128, 128, (u, v) =>
        {
            float x = u - .5f, y = v - .5f, r = Mathf.Sqrt(x * x + y * y) * 2, ang = Mathf.Atan2(y, x);
            float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 3)), 18) * Mathf.Clamp01(1 - r) * 1.2f;
            float core = Mathf.Clamp01(1 - r * 2.2f);
            float a = Mathf.Clamp01(core * core + spikes);
            return new Color(1, Mathf.Lerp(.75f, 1, core), Mathf.Lerp(.35f, 1, core), a);
        });
        // bullet hole: dark crater, burnt ring; the hot glow is a separate tint fading over time
        public static Texture2D Mark => mark ? mark : mark = Make(64, 64, (u, v) =>
        {
            float x = u - .5f, y = v - .5f, r = Mathf.Sqrt(x * x + y * y) * 2, ang = Mathf.Atan2(y, x);
            float jag = .08f * Mathf.Sin(ang * 7) + .05f * Mathf.Sin(ang * 13 + 1);
            float hole = Mathf.Clamp01((.32f + jag - r) * 12);
            float soot = Mathf.Clamp01((1 - r) * 1.6f) * .85f;
            float a = Mathf.Max(hole, soot * soot);
            float c = Mathf.Lerp(.16f, .02f, hole);
            return new Color(c, c * .95f, c * .9f, a);
        });
        public static Texture2D Scorch => scorch ? scorch : scorch = Make(64, 64, (u, v) =>
        {
            float x = u - .5f, y = v - .5f, r = Mathf.Sqrt(x * x + y * y) * 2, ang = Mathf.Atan2(y, x);
            float rim = Mathf.Exp(-Mathf.Pow((r - .45f - .06f * Mathf.Sin(ang * 9)) * 6, 2));
            float a = Mathf.Clamp01(rim * 1.2f + Mathf.Clamp01(.4f - r) * 2);
            return new Color(1, .55f, .15f, a);
        });
        public static Texture2D MarkGround => markGround ? markGround : markGround = Make(64, 64, (u, v) =>
        {
            float x = u - .5f, y = v - .5f, r = Mathf.Sqrt(x * x + y * y) * 2, ang = Mathf.Atan2(y, x);
            float n = .12f * Mathf.Sin(ang * 5) + .07f * Mathf.Sin(ang * 11 + 2);
            float a = Mathf.Clamp01((1 - r + n) * 1.5f); a *= a;
            return new Color(.05f, .045f, .04f, a * .9f);
        });
        static Texture2D window; public static Texture2D Window => window ? window : window = Make(128, 192, (u, v) => { float bar(float x, float n) { float q = Mathf.Abs(Mathf.Repeat(x * n, 1) - .5f) * 2; return Mathf.Clamp01((.90f - q) * 9); } float e = Mathf.Clamp01(Mathf.Min(u, 1 - u) * 11) * Mathf.Clamp01(Mathf.Min(v, 1 - v) * 14), a = bar(u, 6) * bar(v, 3) * e; return new Color(1, 1, 1, a * (.75f + .25f * v)); });
        public static Texture2D Shadow => shadow ? shadow : shadow = Make(64, 64, (u, v) => { float r = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2; float a = Mathf.Clamp01(1 - r); return new Color(0, 0, 0, a * a * .75f); });
        public static Texture2D Ring => ring ? ring : ring = Make(128, 128, (u, v) => { float r = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2; float a = Mathf.Exp(-Mathf.Pow((r - .8f) * 14, 2)) + Mathf.Clamp01((r - .95f) * 20) * 0; return new Color(1, 1, 1, Mathf.Clamp01(a)); });
        public static Texture2D Vignette => vignette ? vignette : vignette = Make(128, 128, (u, v) => { float x = (u - .5f) * 2, y = (v - .5f) * 2; float r = Mathf.Sqrt(x * x * .8f + y * y); float a = Mathf.Clamp01((r - .55f) * 1.6f); return new Color(1, 1, 1, a * a); });
        // you are hit: red only along the edge of the screen, the middle stays clean
        static Texture2D edge; static Sprite sEdge; public static Sprite SEdge => sEdge ? sEdge : sEdge = Spr(edge ? edge : edge = Make(128, 128, (u, v) => { float x = Mathf.Clamp01((Mathf.Abs(u - .5f) * 2 - .87f) / .13f), y = Mathf.Clamp01((Mathf.Abs(v - .5f) * 2 - .76f) / .24f); float a = Mathf.Clamp01(Mathf.Sqrt(x * x + y * y)); return new Color(1, 1, 1, a * a); }));
        public static Texture2D White => white ? white : white = Make(4, 4, (u, v) => Color.white);

        // glass panels (frosted look): soft light fill brighter at the top, a thin bright rim, rounded corners (9-sliced)
        static float RoundBox(float px, float py, float w, float h, float r)
        {
            float dx = Mathf.Max(Mathf.Abs(px - w * .5f) - (w * .5f - r), 0), dy = Mathf.Max(Mathf.Abs(py - h * .5f) - (h * .5f - r), 0);
            return Mathf.Sqrt(dx * dx + dy * dy) - r;                 // < 0 inside
        }
        static Texture2D glassFill, glassEdge, glassDisc;
        public static Texture2D GlassFill => glassFill ? glassFill : glassFill = Make(96, 96, (u, v) =>
        {
            float d = RoundBox(u * 96, v * 96, 96, 96, 30); float a = Mathf.Clamp01(.5f - d);
            return new Color(1, 1, 1, a * Mathf.Lerp(.55f, 1f, v));
        });
        public static Texture2D GlassEdge => glassEdge ? glassEdge : glassEdge = Make(96, 96, (u, v) =>
        {
            float d = RoundBox(u * 96, v * 96, 96, 96, 30); float a = Mathf.Clamp01(1.4f - Mathf.Abs(d + 1.4f));
            return new Color(1, 1, 1, a * Mathf.Lerp(.35f, 1f, v));
        });
        public static Texture2D GlassDisc => glassDisc ? glassDisc : glassDisc = Make(192, 192, (u, v) =>
        {
            float r = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 192, R = 92;
            float fill = Mathf.Clamp01(R - r) * Mathf.Lerp(.10f, .24f, v);
            float rim = Mathf.Clamp01(1.6f - Mathf.Abs(r - (R - 2))) * Mathf.Lerp(.35f, .85f, v);
            float shine = Mathf.Clamp01(R - r) * Mathf.Clamp01((v - .62f) * 3) * .12f;
            return new Color(1, 1, 1, Mathf.Clamp01(fill + rim + shine));
        });
        static Sprite sGlassFill, sGlassEdge, sGlassDisc;
        static Sprite Sliced(Texture2D t, float b) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        public static Sprite SGlassFill => sGlassFill ? sGlassFill : sGlassFill = Sliced(GlassFill, 34);
        public static Sprite SGlassEdge => sGlassEdge ? sGlassEdge : sGlassEdge = Sliced(GlassEdge, 34);
        public static Sprite SGlassDisc => sGlassDisc ? sGlassDisc : sGlassDisc = Spr(GlassDisc);

        static Sprite sWhite, sGlow, sRing, sVig;
        // the particle shader doubles its colour: gold would come out yellow, and blue white. hot > 1: a white-hot middle
        public static Color Lamp(Color c, float a, float hot = 1) => new Color(c.r * .5f * hot, c.g * .5f * hot, c.b * .5f * hot, Mathf.Clamp01(a) * .5f);
        public static Sprite Spr(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100);
        public static Sprite SWhite => sWhite ? sWhite : sWhite = Spr(White);
        public static Sprite SGlow => sGlow ? sGlow : sGlow = Spr(Glow);
        public static Sprite SRing => sRing ? sRing : sRing = Spr(Ring);
        static Sprite sDisc; public static Sprite SPlainDisc { get { if (sDisc) return sDisc; const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var c = new Color32[N * N]; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = Mathf.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 127.5f) * (y - 127.5f)); c[y * N + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(127.5f - d))); } t.SetPixels32(c); t.Apply(false, true); return sDisc = Spr(t); } }
        public static Sprite SVignette => sVig ? sVig : sVig = Spr(Vignette);

        /* ---------- haptics (short pulses; Handheld.Vibrate is too long) ---------- */
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vib;
#endif
        public static bool HapticsOn = true;
        public static void Vibrate(long ms)
        {
            if (!HapticsOn) return;
            if (ms < 0) { Handheld.Vibrate(); return; }   // never runs: makes Unity add the VIBRATE permission
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (vib == null)
                {
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                        vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                vib?.Call("vibrate", ms);
            }
            catch (Exception) { }
#endif
        }

        public static string Commas(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        public static void SetLayer(GameObject g, int layer)
        {
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        // smallest signed angle between two yaws (radians)
        public static float AngDiff(float a, float b) { float d = a - b; return Mathf.Atan2(Mathf.Sin(d), Mathf.Cos(d)); }
    }
}
