// The controls of SEVEN DOORS: a thumb stick, buttons that can stand anywhere in any size, looking around with the other thumb or by
// turning the phone. Three layouts are kept; speeds for looking free, while aiming, through a scope and for the turn sensor.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TorchTag
{
    public enum SdKeyId { Stick, Fire, FireLeft, Aim, Jump, Crouch, Reload, Act, Map, View, Bomb, PeekL, PeekR }

    // one control on the screen: x from the left edge (positive) or the right edge (negative), y from the bottom, in units of a 1080 high screen
    public class SdKeyPlace { public SdKeyId id; public string name; public int icon; public float x, y, size, alpha; public bool on = true; }

    public static class SdKeys
    {
        static float F(string k, float d) => PlayerPrefs.GetFloat("sd-" + k, d); static void F(string k, float v, bool set) { PlayerPrefs.SetFloat("sd-" + k, v); } static int I(string k, int d) => PlayerPrefs.GetInt("sd-" + k, d);
        public static float Look { get => F("look", 1); set => F("look", value, true); }                 // looking around
        public static float LookAim { get => F("aim", .8f); set => F("aim", value, true); }             // while aiming
        public static float LookScope { get => F("scope", .55f); set => F("scope", value, true); }      // through a scope
        public static float LookFire { get => F("fire", 1); set => F("fire", value, true); }            // with the thumb on FIRE
        public static float Gyro { get => F("gyro", 1); set => F("gyro", value, true); }
        public static float GyroScope { get => F("gyros", .7f); set => F("gyros", value, true); }
        public static int GyroMode { get => I("gyromode", 0); set => PlayerPrefs.SetInt("sd-gyromode", value); }        // 0 off, 1 while aiming, 2 always
        public static int StickMode { get => I("stick", 0); set => PlayerPrefs.SetInt("sd-stick", value); }             // 0 starts where the thumb lands, 1 stays in its place
        public static int AimMode { get => I("aimmode", 1); set => PlayerPrefs.SetInt("sd-aimmode", value); }           // 0 hold, 1 tap
        public static bool Auto { get => I("auto", 0) == 1; set => PlayerPrefs.SetInt("sd-auto", value ? 1 : 0); }      // fires by itself when the crosshair is on an enemy
        public static int Level { get => I("level", 1); set => PlayerPrefs.SetInt("sd-level", value); }                 // 0 easy, 1 normal, 2 hard
        public static int Rate { get => I("rate", 0); set => PlayerPrefs.SetInt("sd-rate", value); }                    // pictures a second: 0 by itself, 60, 90, 120
        public static bool Way { get => I("way", 1) == 1; set => PlayerPrefs.SetInt("sd-way", value ? 1 : 0); }           // the arrows on the ground
        public static bool Help { get => I("help", 1) == 1; set => PlayerPrefs.SetInt("sd-help", value ? 1 : 0); }         // the line that says what to do now
        public static int View { get => I("view", 0); set => PlayerPrefs.SetInt("sd-view", value); }                    // 0 with your own eyes (FPP), 1 from behind the shoulder (TPP)
        public static int Map { get => SdStreet.Force >= 0 ? SdStreet.Force : Mathf.Clamp(I("map", 0), 0, 1); set => PlayerPrefs.SetInt("sd-map", value); }     // 0 the street, 1 the harbour
        public static int PeekMode { get => I("peek", 1); set => PlayerPrefs.SetInt("sd-peek", value); }                // 0 hold, 1 tap
        public static bool FppOnly { get => I("fpponly", 0) == 1; set => PlayerPrefs.SetInt("sd-fpponly", value ? 1 : 0); }     // a room that you lead
        public static int Layout { get => Mathf.Clamp(I("layout", 0), 0, 2); set => PlayerPrefs.SetInt("sd-layout", value); }

        static SdKeyPlace P(SdKeyId id, string name, int icon, float x, float y, float size, float alpha = .8f, bool on = true) => new SdKeyPlace { id = id, name = name, icon = icon, x = x, y = y, size = size, alpha = alpha, on = on };
        public static List<SdKeyPlace> Fresh(int layout)
        {
            var l = new List<SdKeyPlace> { P(SdKeyId.Stick, "MOVE", 15, 330, 330, 300, .7f), P(SdKeyId.Fire, "FIRE", 11, -330, 330, 210), P(SdKeyId.FireLeft, "FIRE LEFT", 11, 190, 664, 140, .65f), P(SdKeyId.Aim, "AIM", 12, -140, 590, 150), P(SdKeyId.Jump, "JUMP", 7, -110, 390, 140), P(SdKeyId.Crouch, "CROUCH", 8, -150, 200, 140), P(SdKeyId.Reload, "RELOAD", 13, -560, 210, 120), P(SdKeyId.Act, "RULE", 5, -560, 400, 170, .95f), P(SdKeyId.Map, "MAP", 16, 170, -170, 270, .9f), P(SdKeyId.View, "FPP / TPP", 4, 396, 664, 112, .8f), P(SdKeyId.Bomb, "BOMB", 8, -400, 610, 136), P(SdKeyId.PeekL, "PEEK LEFT", 9, 548, 590, 116), P(SdKeyId.PeekR, "PEEK RIGHT", 10, 682, 590, 116) };
            if (layout == 1) { Set(l, SdKeyId.Fire, -260, 420, 250); Set(l, SdKeyId.Aim, -520, 560, 150); Set(l, SdKeyId.Jump, -110, 640, 140); Set(l, SdKeyId.Crouch, -470, 200, 150); Set(l, SdKeyId.Reload, -660, 330, 120); Set(l, SdKeyId.Act, -720, 510, 170); Set(l, SdKeyId.Bomb, -320, 700, 136); }       // big fire button, everything around it
            if (layout == 2) { Set(l, SdKeyId.FireLeft, 230, 640, 190); Set(l, SdKeyId.Fire, -300, 300, 180); Set(l, SdKeyId.Aim, -110, 480, 170); Set(l, SdKeyId.Jump, -480, 460, 140); Set(l, SdKeyId.Crouch, -110, 260, 150); Set(l, SdKeyId.Reload, -310, 540, 110); Set(l, SdKeyId.Act, -640, 330, 170); Set(l, SdKeyId.Bomb, -490, 640, 136); }        // four fingers: left finger fires
            return l;
        }
        static void Set(List<SdKeyPlace> l, SdKeyId id, float x, float y, float size) { foreach (var p in l) if (p.id == id) { p.x = x; p.y = y; p.size = size; } }
        public static List<SdKeyPlace> Load(int layout)
        {
            var l = Fresh(layout); var kept = new HashSet<int>(); var s = PlayerPrefs.GetString("sd-keys-" + layout, ""); foreach (var part in s.Split(';')) { var q = part.Split(','); if (q.Length < 6 || !int.TryParse(q[0], out int id)) continue; foreach (var p in l) if ((int)p.id == id) { kept.Add(id); float N(int i, float d) => float.TryParse(q[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : d; p.x = N(1, p.x); p.y = N(2, p.y); p.size = Mathf.Clamp(N(3, p.size), 70, 460); p.alpha = Mathf.Clamp(N(4, p.alpha), .1f, 1); p.on = q[5] != "0"; } } if (kept.Count > 0) foreach (var p in l) if (!kept.Contains((int)p.id)) Fit(l, p); return l;
        }
        // a button that is new in this version, in a layout that somebody has made himself: to the nearest place where nothing stands yet
        static void Fit(List<SdKeyPlace> l, SdKeyPlace p)
        {
            const float w = 2300; float X(SdKeyPlace k) => k.x >= 0 ? k.x : w + k.x; float Y(SdKeyPlace k) => k.y >= 0 ? k.y : 1080 + k.y; float x0 = X(p), y0 = Y(p); for (int r = 0; r < 26; r++) for (int a = 0; a < (r == 0 ? 1 : 20); a++) { float x = x0 + Mathf.Cos(a * .314f) * r * 34, y = y0 + Mathf.Sin(a * .314f) * r * 34, h = p.size * .5f; if (x < h || x > w - h || y < h || y > 1080 - h || x > w * .5f != x0 > w * .5f || x > w * .32f && x < w * .68f && (y < 260 || y > 700)) continue; bool free = true; foreach (var k in l) if (k != p && k.on && new Vector2(X(k) - x, Y(k) - y).magnitude < (k.size + p.size) * .5f + 6) { free = false; break; } if (!free) continue; p.x = p.x >= 0 ? x : x - w; p.y = y; return; }
        }
        public static void Save(int layout, List<SdKeyPlace> l) { var b = new System.Text.StringBuilder(); foreach (var p in l) b.Append((int)p.id).Append(',').Append(p.x.ToString("0", CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString("0", CultureInfo.InvariantCulture)).Append(',').Append(p.size.ToString("0", CultureInfo.InvariantCulture)).Append(',').Append(p.alpha.ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append(p.on ? 1 : 0).Append(';'); PlayerPrefs.SetString("sd-keys-" + layout, b.ToString()); PlayerPrefs.Save(); }
        public static void Reset(int layout) { PlayerPrefs.DeleteKey("sd-keys-" + layout); }
    }

    public class SdPad
    {
        public List<SdKeyPlace> keys = SdKeys.Load(SdKeys.Layout); readonly int[] finger = new int[Count]; public readonly float[] press = new float[Count]; public readonly bool[] down = new bool[Count], hit = new bool[Count]; public const int Count = 13; public bool NoView; public Vector2 move, look, stickAt, stickNow; public bool sprint, stickOn, locked, aimTap; int lookFinger = -1; Vector2 lookLast; readonly Dictionary<int, Vector2> last = new Dictionary<int, Vector2>(); float gyroOn; Vector3 gyUp = Vector3.up, gyRight = Vector3.right; public bool Blocked;
        public float W, H, Side; float k;       // the canvas, its margin for the camera hole, canvas units per dot of the screen
        public SdPad() { for (int i = 0; i < finger.Length; i++) finger[i] = -1; }
        public void Reload() { keys = SdKeys.Load(SdKeys.Layout); Clear(); }
        public void CheckMove(Vector2 v) { move = v; sprint = v.y > .9f; }
        public void Clear() { for (int i = 0; i < finger.Length; i++) { finger[i] = -1; down[i] = hit[i] = false; } lookFinger = -1; move = look = Vector2.zero; sprint = stickOn = locked = false; last.Clear(); }
        public SdKeyPlace Of(SdKeyId id) { foreach (var p in keys) if (p.id == id) return p; return null; }
        public Vector2 At(SdKeyPlace p) => new Vector2(p.x >= 0 ? p.x + Side : W + p.x - Side, p.y >= 0 ? p.y : H + p.y);
        public bool Hit(SdKeyId id) => hit[(int)id]; public bool Down(SdKeyId id) => down[(int)id];

        // act: the rule button is shown now. scoped: 0 free, 1 aiming, 2 through a scope. Fills move, look (degrees) and the buttons
        public void Read(float dt, float canvasW, float canvasH, float side, bool act, int scoped)
        {
            W = canvasW; H = canvasH; Side = side; k = canvasW / Mathf.Max(1, Screen.width); look = Vector2.zero; for (int i = 0; i < hit.Length; i++) { hit[i] = false; press[i] = Mathf.MoveTowards(press[i], finger[i] >= 0 ? 1 : 0, dt * 9); }
            float speed = scoped == 2 ? SdKeys.LookScope : scoped == 1 ? SdKeys.LookAim : SdKeys.Look; float dpi = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height)) / 2.75f; bool stickSeen = false;       // (measured on the height of the screen: many phones give a wrong number for their dots, and it changes with the picture size)
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i); var c = t.position * k; bool end = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled; if (t.phase == TouchPhase.Began && !Blocked && !Weapon.OverUI(t.fingerId)) Start(t.fingerId, c, act);
                last.TryGetValue(t.fingerId, out var was); if (t.phase == TouchPhase.Began) was = t.position; var d = t.position - was; last[t.fingerId] = t.position;
                bool fire = finger[(int)SdKeyId.Fire] == t.fingerId || finger[(int)SdKeyId.FireLeft] == t.fingerId, aim = finger[(int)SdKeyId.Aim] == t.fingerId;
                if (lookFinger == t.fingerId || fire || aim || finger[(int)SdKeyId.Bomb] == t.fingerId)
                {
                    // a quick swipe turns a little further than a slow one; the thumb on FIRE has its own speed
                    float inch = d.magnitude / dpi, fast = inch / Mathf.Max(.004f, dt); float g = Mathf.Lerp(.82f, 1.4f, Mathf.Clamp01((fast - 1.5f) / 14)); look += new Vector2(d.x * 92, d.y * 70) * (g * speed * (fire ? SdKeys.LookFire : 1) / dpi);
                }
                if (finger[0] == t.fingerId) { stickSeen = true; Stick(c, end); }
                if (end) { for (int q = 0; q < finger.Length; q++) if (finger[q] == t.fingerId) finger[q] = -1; if (lookFinger == t.fingerId) lookFinger = -1; last.Remove(t.fingerId); }
            }
            if (Input.touchCount == 0) { for (int q = 0; q < finger.Length; q++) finger[q] = -1; lookFinger = -1; if (last.Count > 0) last.Clear(); } if (!stickSeen) { stickOn = false; if (locked) { move = Vector2.up; sprint = true; } else { move = Vector2.zero; sprint = false; } }
            for (int i = 0; i < down.Length; i++) down[i] = finger[i] >= 0;
            // turning the phone
            int gm = SdKeys.GyroMode; bool gy = gm == 2 || gm == 1 && scoped > 0; if (gy && SystemInfo.supportsGyroscope) { if (!Input.gyro.enabled) { Input.gyro.enabled = true; gyroOn = 0; } gyroOn += dt; if (gyroOn > .15f)
                { var r = Input.gyro.rotationRateUnbiased; float s = Mathf.Rad2Deg * dt * (scoped == 2 ? SdKeys.GyroScope : SdKeys.Gyro);
                    // up is where gravity does not pull, the axis out of the screen is the same however the phone is held: so the sensor's own axes don't matter
                    var gv = Input.gyro.gravity; if (gv.sqrMagnitude > .2f) { gyUp = -gv.normalized; var x = Vector3.Cross(gyUp, new Vector3(0, 0, 1)); if (x.sqrMagnitude > .04f) gyRight = x.normalized; } if (r.sqrMagnitude > .0004f) look += new Vector2(-Vector3.Dot(r, gyUp), Vector3.Dot(r, gyRight)) * s; } }
#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.touchCount == 0 && !Application.isBatchMode) { move = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1); sprint = Input.GetKey(KeyCode.LeftShift); look += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2.4f; down[1] = Input.GetMouseButton(0); down[3] = Input.GetMouseButton(1); hit[4] = Input.GetKeyDown(KeyCode.Space); hit[5] = Input.GetKeyDown(KeyCode.C); hit[6] = Input.GetKeyDown(KeyCode.R); hit[7] = Input.GetKeyDown(KeyCode.F); hit[9] = Input.GetKeyDown(KeyCode.V); hit[10] = Input.GetKeyDown(KeyCode.G); down[10] = Input.GetKey(KeyCode.G); hit[11] = Input.GetKeyDown(KeyCode.Q); hit[12] = Input.GetKeyDown(KeyCode.E); down[11] = Input.GetKey(KeyCode.Q); down[12] = Input.GetKey(KeyCode.E); }
#endif
        }
        void Start(int id, Vector2 c, bool act)
        {
            SdKeyPlace best = null; float bd = 1; foreach (var p in keys) { if (!p.on || p.id == SdKeyId.Stick || p.id == SdKeyId.Map || p.id == SdKeyId.Act && !act || p.id == SdKeyId.View && NoView || finger[(int)p.id] >= 0) continue; float d = (At(p) - c).magnitude / (p.size * .5f + 14); if (d < bd) { bd = d; best = p; } }
            if (best != null) { finger[(int)best.id] = id; hit[(int)best.id] = true; locked = locked && best.id != SdKeyId.Fire && best.id != SdKeyId.Aim; return; }
            var s = Of(SdKeyId.Stick); var sp = At(s); bool near = (sp - c).magnitude < s.size * .75f, zone = SdKeys.StickMode == 0 && c.x < W * .40f && c.y < H * .72f && s.x >= 0 || s.x < 0 && c.x > W * .60f && c.y < H * .72f && SdKeys.StickMode == 0; if (finger[0] < 0 && (near || zone)) { finger[0] = id; locked = false; stickOn = true; stickAt = SdKeys.StickMode == 1 ? sp : c; stickNow = c; Stick(c, false); return; }
            if (lookFinger < 0) lookFinger = id;
        }
        void Stick(Vector2 c, bool end)
        {
            var s = Of(SdKeyId.Stick); float r = s.size * .42f; var d = c - stickAt; float l = d.magnitude; bool up = l > r * 1.05f && d.y > l * .62f; sprint = up; if (end) { locked = up && d.y > r * 2.1f; stickOn = false; if (!locked) { move = Vector2.zero; sprint = false; } return; }
            if (SdKeys.StickMode == 0 && l > r * 2.4f) { stickAt = c - d * (r * 2.4f / l); d = c - stickAt; l = d.magnitude; } stickOn = true; stickNow = stickAt + Vector2.ClampMagnitude(d, r * 1.15f); float m = Mathf.Clamp01((l / r - .12f) / .70f); move = l > .01f ? d * (m / l) : Vector2.zero;
        }
    }
}
