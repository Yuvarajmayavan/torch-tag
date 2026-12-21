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
    }

    public class RobotType
    {
        public string id, model;
        public float scale = 1, hp = 1, speed = 1, rMin = 5, rMax = 9, fire, dmg, walk = 1, run;
        public int score;
        public bool fly, kamikaze, big, boss;
        public Color tint = Color.white;
        public Color eye = new Color(1f, .17f, .25f);
        public float[][] hits;          // x, y, z, radius, zone (model space, glTF axes: x mirrored below)
        public Vector3 muzzle;
        public string aIdle = "Idle", aMove = "Idle", aRun, aAttack, aHit, aDie;
    }

    public static class TT
    {
        public static readonly WeaponStats[] Weapons =
        {
            new WeaponStats { id = "rifle",   name = "AR-7",     mag = 30, rate = .105f, reload = 2.0f, damage = 20,  spread = .012f, kick = .5f, auto = true },
            new WeaponStats { id = "shotgun", name = "BREACHER", mag = 6,  rate = .75f,  reload = 2.4f, damage = 14,  spread = .06f,  kick = 1.4f, pellets = 8 },
            new WeaponStats { id = "sniper",  name = "LONGSHOT", mag = 5,  rate = 1.3f,  reload = 2.7f, damage = 150, spread = 0f,    kick = 2f, scope = true },
            new WeaponStats { id = "pistol",  name = "VIPER-9",  mag = 12, rate = .22f,  reload = 1.5f, damage = 34,  spread = .008f, kick = .7f },
        };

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
        public static Texture2D Shadow => shadow ? shadow : shadow = Make(64, 64, (u, v) => { float r = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2; float a = Mathf.Clamp01(1 - r); return new Color(0, 0, 0, a * a * .75f); });
        public static Texture2D Ring => ring ? ring : ring = Make(128, 128, (u, v) => { float r = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2; float a = Mathf.Exp(-Mathf.Pow((r - .8f) * 14, 2)) + Mathf.Clamp01((r - .95f) * 20) * 0; return new Color(1, 1, 1, Mathf.Clamp01(a)); });
        public static Texture2D Vignette => vignette ? vignette : vignette = Make(128, 128, (u, v) => { float x = (u - .5f) * 2, y = (v - .5f) * 2; float r = Mathf.Sqrt(x * x * .8f + y * y); float a = Mathf.Clamp01((r - .55f) * 1.6f); return new Color(1, 1, 1, a * a); });
        public static Texture2D White => white ? white : white = Make(4, 4, (u, v) => Color.white);

        static Sprite sWhite, sGlow, sRing, sVig;
        public static Sprite Spr(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100);
        public static Sprite SWhite => sWhite ? sWhite : sWhite = Spr(White);
        public static Sprite SGlow => sGlow ? sGlow : sGlow = Spr(Glow);
        public static Sprite SRing => sRing ? sRing : sRing = Spr(Ring);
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
