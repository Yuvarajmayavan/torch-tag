// The squad in the player's own room: first somebody who holds the door from the inside, and in the last fight all of them,
// behind the player, shooting past him. Real people with real shadows; whoever speaks moves his lips.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Squad : MonoBehaviour
    {
        class One { public string id; public int who; public Fighter f; public Vector3 pos, goal; public float yaw, wantYaw, speed, fire, burst; public bool walks, holder, talks; public string idle; public float talk; }
        static Squad I; Game g; readonly List<One> men = new List<One>(); Enemy boss; bool ease; int volley; static readonly Color Gold = new Color(1f, .78f, .32f);
        static readonly Dictionary<string, Fighter> ready = new Dictionary<string, Fighter>(); static Transform shelf;
        static int WhoOf(string id) { for (int i = 0; i < Hud.CastOf.Length; i++) if (Hud.CastOf[i] == id) return i; return -1; }
        static readonly Dictionary<string, string> guns = new Dictionary<string, string> { { "kabir", "rifle" }, { "arjun", "smg" }, { "vix", "shotgun" }, { "meera", "smg" }, { "ghost", "rifle" }, { "major", "rifle" } };

        // made while the floor is scanned, so nobody's arrival makes the game wait
        public static void Prepare(Game game, params string[] ids)
        {
            if (!shelf) { shelf = new GameObject("squad shelf").transform; shelf.position = new Vector3(0, -60, 0); } foreach (var id in ids) { if (ready.TryGetValue(id, out var old) && old) continue; var f = Fighter.Make(id, shelf, 0, 1024); if (!f) continue; f.SetFace(FacePic.Get(Hud.SlotOf(id))); f.Skin.receiveShadows = false; f.Tick(.02f); f.gameObject.SetActive(false); ready[id] = f; }
        }
        static Fighter Get(string id) { if (ready.TryGetValue(id, out var f) && f) { ready.Remove(id); f.transform.SetParent(null, false); f.gameObject.SetActive(true); return f; } f = Fighter.Make(id, null, 0, 1024); if (f) { f.SetFace(FacePic.Get(Hud.SlotOf(id))); f.Skin.receiveShadows = false; } return f; }
        static Squad Make(Game game) { if (!I) { I = new GameObject("squad").AddComponent<Squad>(); I.g = game; } return I; }
        public static void End() { if (I) { foreach (var m in I.men) if (m.f) Destroy(m.f.gameObject); Destroy(I.gameObject); I = null; } foreach (var f in ready.Values) if (f) Destroy(f.gameObject); ready.Clear(); if (shelf) Destroy(shelf.gameObject); shelf = null; }
        One Add(string id) { var f = Get(id); if (!f) return null; var m = new One { id = id, who = WhoOf(id), f = f, idle = FighterData.Female(id) ? "fIdle" : "idle2" }; men.Add(m); f.LookAt = g.Cam.transform; f.LookK = .7f; return m; }

        public static bool Has(int who) { if (!I) return false; foreach (var m in I.men) if (m.who == who && m.f) return true; return false; }
        public static bool Mouth(int who, out Vector3 p) { p = Vector3.zero; if (!I) return false; foreach (var m in I.men) if (m.who == who && m.f && m.f.gameObject.activeSelf) { p = m.f.HeadAt; return true; } return false; }
        public static void Speaks(int who, float len) { if (!I) return; foreach (var m in I.men) { m.talks = m.who == who; if (!m.f) continue; m.f.Speak(m.talks && Voice.I ? Voice.I.Source : null); if (!m.talks) continue; m.talk = len; if (I.ease && !m.holder) m.f.Play(FighterData.Female(m.id) ? "fTalk" : who == 2 ? "talkSure" : who == 6 ? "sad" : "talkCool", .35f); } }

        /* ---------- the door is held from the inside ---------- */
        public static void Hold(Game game, Door7 d, params string[] ids)
        {
            if (!d) return; var s = Make(game); for (int i = 0; i < ids.Length; i++)
            {
                var m = s.Add(ids[i]); if (m == null) continue; m.holder = true; float x = ids.Length == 1 ? 0 : i == 0 ? -.27f : .27f; m.pos = m.goal = d.transform.TransformPoint(x, 0, .02f); m.yaw = m.wantYaw = d.transform.eulerAngles.y + 180 + x * 26; m.f.Play("nervous", 0); m.f.Mood = -.6f;
                // facing us, his right hand is on our left
                if (ids.Length == 1 || i == 0) m.f.BraceR = d.transform.TransformPoint(-.53f, 1.42f, .0f); if (ids.Length == 1 || i == 1) m.f.BraceL = d.transform.TransformPoint(.53f, 1.42f, .0f); s.Place(m);
            }
        }
        // somebody on the other side takes their hand: they go in, towards the light, and are gone
        public static void Rescue(Door7 d) { if (!I || !d) return; foreach (var m in I.men) if (m.holder) { m.f.BraceL = m.f.BraceR = null; m.goal = m.pos + d.In * 3.2f; m.speed = 2.2f; m.walks = true; m.f.Play("run", .2f); m.wantYaw = d.transform.eulerAngles.y; } I.gone = Away; d.Deep(true); d.Bright(1.5f, .30f); }
        float gone = -1; const float Away = 1.35f;

        /* ---------- they are here ---------- */
        static readonly (string id, float ang, float r)[] Behind = { ("kabir", -138, 1.5f), ("arjun", 140, 1.4f), ("vix", 106, 1.8f), ("meera", -104, 1.9f), ("ghost", 170, 2.0f), ("major", -168, 2.3f) };
        // when it is quiet they come to where the player can see them
        static readonly Dictionary<string, (float ang, float r)> Front = new Dictionary<string, (float, float)> { { "kabir", (-34, 2.0f) }, { "arjun", (32, 2.0f) }, { "vix", (47, 2.4f) }, { "meera", (-49, 2.4f) }, { "ghost", (27, 3.2f) }, { "major", (-26, 3.0f) } };
        public static void Arrive(Game game, Enemy boss, bool major)
        {
            var s = Make(game); s.boss = boss; s.ease = false; var eye = game.Cam.transform.position; var f = s.Ahead(eye); foreach (var (id, ang, r0) in Behind)
            {
                if (id == "major" && !major) continue; var m = s.Add(id); if (m == null) continue; var d = Quaternion.Euler(0, ang, 0) * f; float r = s.Fit(eye, d, r0); m.goal = eye + d * r; m.goal.y = game.floor.Y; m.pos = m.goal + d * 1.8f; m.speed = 2.6f; m.walks = true; m.yaw = m.wantYaw = Quaternion.LookRotation(-d).eulerAngles.y; if (game.Weapon) m.f.Take(game.Weapon.Copy(guns[id], Skins.Story(id))); m.f.Play("run", 0); m.fire = 1.6f + Random.value; m.f.Mood = -.2f; s.Place(m);
            }
        }
        Vector3 Ahead(Vector3 eye) { var f = boss != null ? boss.Pos - eye : g.Cam.transform.forward; f.y = 0; return f.sqrMagnitude < .01f ? Vector3.forward : f.normalized; }
        float Fit(Vector3 eye, Vector3 d, float r) { float room = g.floor.RoomDistance(eye, d); return room < 1e6f ? Mathf.Clamp(r, .75f, Mathf.Max(.75f, room - .35f)) : r; }
        public static void Volley() { if (I) I.volley = 14; }
        public static void AtEase()
        {
            if (!I) return; I.ease = true; var eye = I.g.Cam.transform.position; var f = I.Ahead(eye); foreach (var m in I.men) { if (m.holder || !Front.TryGetValue(m.id, out var w)) continue; m.f.Aiming = false; var d = Quaternion.Euler(0, w.ang, 0) * f; float r = I.Fit(eye, d, w.r); m.goal = eye + d * r; m.goal.y = I.g.floor.Y; m.speed = 1.05f; m.walks = true; m.f.Play("walk", .4f); m.f.Mood = -.15f; }
        }
        public static void Do(string id, string move) { if (I) foreach (var m in I.men) if (m.id == id && m.f) { m.idle = move == "phone" || move == "face" ? move : m.idle; m.f.Play(move, .5f); m.f.Mood = -.4f; } }
        public static void Smile() { if (I) foreach (var m in I.men) { if (!m.f) continue; m.f.Mood = .7f; if (m.id == "major") m.idle = "idle"; if (m.id == "arjun") m.f.Emote("cheer4"); } }

        void Place(One m) { m.f.transform.SetPositionAndRotation(m.pos, Quaternion.Euler(0, m.yaw, 0)); }
        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0 || !g) return; if (gone > 0) { gone -= dt; if (gone <= 0) { for (int i = men.Count - 1; i >= 0; i--) if (men[i].holder) { if (men[i].f) Destroy(men[i].f.gameObject); men.RemoveAt(i); } if (Door7.I) Door7.I.Deep(false); } }
            var cam = g.Cam.transform; var sun = g.sun; Vector3 key = sun ? -sun.transform.forward : new Vector3(-.4f, .8f, -.4f); float k = Mathf.Clamp(Shader.GetGlobalFloat("_RWLight"), .5f, 1.1f); if (k < .51f) k = .8f; k *= 1 - .55f * RoomShade.Night; float w = g.WarmK; var kc = Color.Lerp(new Color(1f, .95f, .88f), new Color(1.15f, .72f, .42f), w) * k;
            foreach (var m in men)
            {
                if (!m.f) continue; m.talk -= dt; bool live = boss != null && boss.alive && !boss.Kneeling && !ease && !m.holder;
                if (m.walks) { var d = m.goal - m.pos; d.y = 0; float l = d.magnitude, s = m.speed * dt; if (l <= s) { m.pos = m.goal; m.walks = false; m.f.Play(m.idle, .3f); } else { m.pos += d / l * s; m.wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; } }
                else if (live) { var to = boss.Pos - m.pos; m.wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; }
                else if (!m.holder) { var to = (ease && boss != null && !boss.gone && m.talk <= 0 ? Vector3.Lerp(boss.Pos, cam.position, .45f) : cam.position) - m.pos; m.wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; if (m.talk <= 0 && ease && m.f.Now != null && m.f.Now != m.idle && !m.f.Emoting) m.f.Play(m.idle, .5f); }
                m.yaw = Mathf.LerpAngle(m.yaw, m.wantYaw, 1 - Mathf.Exp(-dt * 5)); Place(m); m.f.Aiming = live && !m.walks; if (live) { m.f.AimAt = boss.CoreAt; Shoot(m, dt); } m.f.Tick(dt);
                // the person who holds the door stands against the light
                if (m.holder && Door7.I) { var c = Door7.I.Tint; var In = Door7.I.In; float q = gone > 0 ? 1 - gone / Away : 0; q *= q; m.f.Light(key, kc * .38f, In, c * (1.5f + 2 * q), (In + cam.right * .8f).normalized, c * (.7f + 2 * q), Color.Lerp(new Color(.20f, .17f, .15f), c * 1.9f, q), Color.Lerp(new Color(.22f, .16f, .10f), c * 1.7f, q)); }
                else { var rim = Door7.I && Door7.I.Open ? Door7.I.Tint * .55f : new Color(.2f, .2f, .24f); var back = Door7.I ? (Door7.I.Mid - m.pos).normalized : -cam.forward; m.f.Light(key, kc, back, rim, cam.right, new Color(.10f, .12f, .16f) * k, new Color(.42f, .41f, .43f) * k, new Color(.30f, .27f, .24f) * k); }
            }
            if (volley > 0) volleyT -= dt; 
        }
        float volleyT;
        void Shoot(One m, float dt)
        {
            m.fire -= dt; bool now = volley > 0; if (now) m.fire = Mathf.Min(m.fire, .12f); if (m.fire > 0 || m.walks || m.f.Gun == null) return; m.burst--; m.fire = now ? .10f : m.burst > 0 ? .12f : Random.Range(.9f, 2.1f); if (m.burst <= 0) m.burst = Random.Range(2, 5); if (volley > 0) volley--;
            var a = m.f.MuzzleAt; var b = boss.CoreAt + Random.insideUnitSphere * .55f; m.f.Kick(); Fx.I.Tracer(a, b, Gold, .034f, .13f); Fx.I.Flash(a, .08f, .34f, new Color(1f, .8f, .4f), .07f); Fx.I.Sparks(b, (a - b).normalized, 7, Gold, 3.4f, .04f); Sfx.I.PlayAt("g_rifle" + Random.Range(1, 5), a, .38f, Random.Range(.94f, 1.06f)); if (boss.hp > boss.max * .10f) boss.Damage(7, Zone.Body, b, g);
        }
    }

    // eighteen people who slept behind the door come home: small golden lights with bare feet
    public class Souls : MonoBehaviour
    {
        class One { public Transform t, foot, fl; public float at, k = -1, side, high, step; public Vector3 a, m, m2, b; public bool passed; }
        static Souls I; Game g; readonly List<One> all = new List<One>(); Material light, spot, flame; Door7 door; float t; public static int Passed { get { int n = 0; if (I) foreach (var o in I.all) if (o.passed) n++; return I ? n : 99; } } public static float Age => I ? I.t : 99;
        public static Vector3? First { get { if (!I || I.all.Count == 0 || !I.all[0].t) return null; return I.all[0].t.position; } }
        public static void Begin(Game game, Door7 d, int n)
        {
            End(); I = new GameObject("souls").AddComponent<Souls>(); I.g = game; I.door = d; I.light = new Material(game.matAdd) { mainTexture = TT.Glow }; I.light.SetColor("_TintColor", TT.Lamp(new Color(1f, .50f, .17f), .46f)); I.flame = new Material(game.matAdd) { mainTexture = Door7.FlameTex }; I.flame.SetColor("_TintColor", new Color(.60f, .60f, .60f, .5f));      // each one is a small flame, like the ones in the clay lamps at the door
            I.spot = new Material(game.matAdd) { mainTexture = TT.Glow }; I.spot.SetColor("_TintColor", TT.Lamp(new Color(1f, .62f, .24f), .30f)); var eye = game.Cam.transform.position; var from = d ? d.transform.TransformPoint(0, 0, .25f) : eye + game.Cam.transform.forward * 3; from.y = game.floor.Y; var f = eye - from; f.y = 0; f.Normalize(); var r = Vector3.Cross(Vector3.up, f);
            for (int i = 0; i < n; i++)
            {
                var o = new One { at = i == 0 ? 0 : 3.4f + i * .62f + Random.value * .3f, side = i == 0 ? -.10f : (i % 2 == 0 ? 1 : -1) * Random.Range(.55f, 1.15f), high = i % 3 == 0 ? Random.Range(.62f, .82f) : Random.Range(.95f, 1.35f), step = Random.value }; o.a = from + r * Random.Range(-.25f, .25f); o.m = Vector3.Lerp(from, eye, .45f) + r * o.side * .8f; o.m2 = eye + r * o.side - f * .1f; o.b = eye + f * 3.4f + r * o.side * 1.7f; o.t = I.Sheet(I.light, .26f); o.fl = I.Sheet(I.flame, 1); o.fl.SetParent(o.t, false); o.fl.localPosition = new Vector3(0, .03f, -.02f); o.foot = I.Sheet(I.spot, .9f); o.foot.rotation = Quaternion.Euler(90, 0, 0); o.t.gameObject.SetActive(false); o.foot.gameObject.SetActive(false); I.all.Add(o);
            }
        }
        Transform Sheet(Material m, float s) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(transform, false); q.transform.localScale = Vector3.one * s; var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return q.transform; }
        public static bool Any => I; public static void End() { if (!I) return; Destroy(I.light); Destroy(I.spot); Destroy(I.flame); Destroy(I.gameObject); I = null; }
        void Update()
        {
            float dt = Time.deltaTime; t += dt; var cq = g.Cam.transform.rotation; float y0 = g.floor.Y; int left = 0; for (int i = 0; i < all.Count; i++)
            {
                var o = all[i]; if (o.k >= 1) continue; left++; if (t < o.at) continue; if (o.k > 0) RoomShade.Lamp(o.t.position, new Color(1f, .70f, .30f), i == 0 ? .60f : .46f * Mathf.Clamp01(1.2f - Mathf.Abs(o.k - .4f) * 2)); if (o.k < 0) { o.k = 0; o.t.gameObject.SetActive(true); o.foot.gameObject.SetActive(true); }
                // the first one is small and slow, and stops in front of you for a moment
                float sp = i == 0 ? (o.k < .42f ? .15f : t < 4.6f ? .006f : .17f) : .17f; o.k += dt * sp; float k = o.k; Vector3 p = k < .5f ? Curve(o.a, o.m, o.m2, k * 2) : Vector3.Lerp(o.m2, o.b, (k - .5f) * 2); float run = t * (i == 0 ? 7 : 9.5f) + o.step * 6; p.y = y0 + (i == 0 ? .78f : o.high) + Mathf.Abs(Mathf.Sin(run * .5f)) * .055f; p += Vector3.Cross(Vector3.up, (o.m2 - o.a).normalized) * Mathf.Sin(run * .31f) * .05f; o.t.position = p; o.t.rotation = cq; float a = Mathf.Clamp01(k * 9) * Mathf.Clamp01((1 - k) * 5); o.t.localScale = Vector3.one * (.32f + .02f * Mathf.Sin(t * 6 + i)) * a; var see = p - g.Cam.transform.position; if (see.x * see.x + see.z * see.z > .0004f) o.fl.rotation = Quaternion.LookRotation(see, cq * Vector3.up) * Quaternion.Euler(0, 0, 7 * Mathf.Sin(t * 2.3f + i * 2)); o.fl.localScale = new Vector3(.150f, .335f * (1 + .10f * Mathf.Sin(t * 9.7f + i) * Mathf.Sin(t * 4.1f + i * 3)), 1); o.foot.position = new Vector3(p.x, y0 + .014f, p.z); o.foot.localScale = Vector3.one * .95f * a;
                float was = o.step; o.step += dt * (sp < .01f ? 0 : i == 0 ? .42f : .55f); if (Mathf.Floor(was * 5) != Mathf.Floor(o.step * 5) && sp > .01f && (i == 0 || i % 3 == 1)) Sfx.I.PlayAt("bare" + (1 + (int)(o.step * 5) % 3), o.foot.position, i == 0 ? .9f : .5f, Random.Range(.95f, 1.1f)); if (Random.value < dt * 5) Fx.I.Sparks(p, Vector3.up, 1, new Color(1f, .78f, .4f), .5f, .02f); if (!o.passed && k > .5f) { o.passed = true; if (i % 2 == 0) Sfx.I.PlayAt("soul", p, .5f, .9f + i * .025f); if (i % 4 == 0) TT.Vibrate(12); } if (o.k >= 1) { o.t.gameObject.SetActive(false); o.foot.gameObject.SetActive(false); }
            }
            if (door) door.Sleepers(Mathf.Clamp01(1 - Passed / 14f)); if (left == 0 && t > 5) End();
        }
        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, float k) => Vector3.Lerp(Vector3.Lerp(a, b, k), Vector3.Lerp(b, c, k), k);
    }

    // the voice without a body, when it asks a question in the player's room: a ring of light that moves with its words
    public class Vedha3D : MonoBehaviour
    {
        static Vedha3D I; public static bool On => I; public static Vector3 At => I.at; Game g; Transform[] ring = new Transform[3]; Material[] mat = new Material[3]; Vector3 at; float t, loud; bool leave;
        public static void Make(Game game) { End(); I = new GameObject("vedha").AddComponent<Vedha3D>(); I.g = game; var c = game.Cam.transform; var f = c.forward; f.y = 0; f = f.sqrMagnitude < .01f ? Vector3.forward : f.normalized; if (Door7.I) { var d = Door7.I.Mid - c.position; d.y = 0; if (Vector3.Angle(d, f) < 60) f = d.normalized; } float r = 1.7f; if (Door7.I) r = Mathf.Min(r, (Door7.I.Mid - c.position).magnitude - .5f); I.at = c.position + f * Mathf.Max(1.1f, r) + Vector3.up * .05f; for (int i = 0; i < 3; i++) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(I.transform, false); var m = I.mat[i] = new Material(game.matAdd) { mainTexture = i == 2 ? TT.Glow : TT.Ring }; var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; I.ring[i] = q.transform; } if (Sfx.I) Sfx.I.PlayAt("vedha_on", I.at, 1, .9f); }
        public static void End() { if (I) { foreach (var m in I.mat) Destroy(m); Destroy(I.gameObject); I = null; } }
        void Update()
        {
            t += Time.deltaTime; loud = Mathf.Lerp(loud, Voice.I ? Voice.I.Loud : 0, Mathf.Min(1, Time.deltaTime * 14)); float o = Mathf.Clamp01(t / .7f); o = o * o * (3 - 2 * o); var q = Quaternion.LookRotation(at - g.Cam.transform.position); var p = at + Vector3.up * Mathf.Sin(t * 1.1f) * .018f; var c = Color.Lerp(new Color(.52f, .84f, 1f), new Color(1f, .30f, .16f), Mathf.Clamp01((t - 1) / 4));
            RoomShade.Lamp(p, c, (.45f + loud * .9f) * o);
            for (int i = 0; i < 3; i++) { ring[i].SetPositionAndRotation(p, q * Quaternion.Euler(0, 0, t * (i == 0 ? 24 : -40))); float s = i == 2 ? .62f : i == 1 ? .34f + loud * .16f : .30f; ring[i].localScale = new Vector3(s, s * Mathf.Lerp(.03f, 1, o), 1); mat[i].SetColor("_TintColor", TT.Lamp(c, (i == 2 ? .22f + loud * .45f : i == 1 ? .36f + loud : 1) * o, i == 2 ? 1 : 1.25f + loud * .5f)); }
        }
    }

    // one small green leaf, through a crack in the player's own floor
    public class Leaf : MonoBehaviour
    {
        static Leaf I; public static bool On => I; public static Vector3 At => I.transform.position; float t; Transform stem; readonly List<Transform> leaf = new List<Transform>(); Material green, crack, glow; Transform crackT, glowT; static Texture2D line;
        public static void End() { if (I) { foreach (var m in new[] { I.green, I.crack, I.glow }) if (m) Destroy(m); Destroy(I.gameObject); I = null; } }
        public static void Grow(Game g)
        {
            End(); I = new GameObject("leaf").AddComponent<Leaf>(); var c = g.Cam.transform; var f = c.forward; f.y = 0; f = f.sqrMagnitude < .01f ? Vector3.forward : f.normalized; var p = c.position + f * 1.15f; p.y = g.floor.Y + .004f; I.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f)); I.green = Prop.Paint(g, 0, new Color(.42f, .82f, .20f), new Color(.2f, .5f, .1f)); I.green.SetFloat("_Metal", 0); I.green.SetFloat("_Gloss", .35f);
            I.crack = new Material(g.matAlpha) { mainTexture = Line() }; I.crackT = I.Flat(I.crack, .62f); I.glow = new Material(g.matAdd) { mainTexture = TT.Glow }; I.glowT = I.Flat(I.glow, 1.1f);
            I.stem = I.Shape(Stem(), I.transform); for (int i = 0; i < 6; i++) { float y = .055f + .026f * (i / 2) + (i > 3 ? .012f : 0); var l = I.Shape(Blade(), I.transform); l.localPosition = new Vector3(Bend(y), y, 0); l.localRotation = Quaternion.Euler(i > 3 ? -48 : -22, i % 2 == 0 ? 80 + i * 9 : -84 - i * 11, 0); I.leaf.Add(l); } I.Update();
        }
        static float Bend(float y) => .10f * y * y / .13f; Transform Flat(Material m, float s) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(transform, false); q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = Vector3.one * s; var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return q.transform; }
        Transform Shape(Mesh m, Transform p) { var o = new GameObject("p"); o.transform.SetParent(p, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = green; r.receiveShadows = false; return o.transform; }
        static Mesh Stem() { const int S = 6, N = 9; var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); for (int i = 0; i < N; i++) { float y = .125f * i / (N - 1), r = .0042f * (1 - .55f * i / (N - 1)); for (int j = 0; j < S; j++) { float a = j * 6.2832f / S; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(new Vector3(Bend(y), y, 0) + d * r); n.Add(d); if (i > 0) { int k = (j + 1) % S; t.AddRange(new[] { (i - 1) * S + j, i * S + j, (i - 1) * S + k, (i - 1) * S + k, i * S + j, i * S + k }); } } } var m = new Mesh { name = "stem" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); return m; }
        // a small oval leaf, a little folded along its middle, seen from both sides
        static Mesh Blade() { const int N = 8; var v = new List<Vector3>(); var t = new List<int>(); for (int s = 0; s < 2; s++) for (int i = 0; i <= N; i++) { float k = i / (float)N, w = .0165f * Mathf.Sin(Mathf.PI * Mathf.Pow(k, .8f)), z = .056f * k, y = .010f * Mathf.Sin(k * 2.2f); v.Add(new Vector3(-w, y + w * .35f, z)); v.Add(new Vector3(0, y, z)); v.Add(new Vector3(w, y + w * .35f, z)); if (i > 0) { int a = v.Count - 6; int[] q = { a, a + 3, a + 1, a + 1, a + 3, a + 4, a + 1, a + 4, a + 2, a + 2, a + 4, a + 5 }; if (s == 1) System.Array.Reverse(q); t.AddRange(q); } } var m = new Mesh { name = "blade" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m; }
        static Texture2D Line()
        {
            if (line) return line; const int N = 256; var px = new Color32[N * N]; var rnd = new System.Random(5); void Crack(float x, float y, float a, float w, int n) { for (int i = 0; i < n; i++) { a += ((float)rnd.NextDouble() - .5f) * .9f; x += Mathf.Cos(a) * 1.6f; y += Mathf.Sin(a) * 1.6f; w *= .982f; int r = Mathf.CeilToInt(w + 1); for (int v = -r; v <= r; v++) for (int u = -r; u <= r; u++) { int X = (int)x + u, Y = (int)y + v; if (X < 0 || Y < 0 || X >= N || Y >= N) continue; float d = new Vector2(X + .5f - x, Y + .5f - y).magnitude; byte b = (byte)(Mathf.Clamp01(w + .6f - d) * 235); int at = Y * N + X; if (px[at].a < b) px[at] = new Color32(16, 11, 8, b); } if (w > .9f && rnd.NextDouble() < .045) Crack(x, y, a + (rnd.NextDouble() < .5 ? 1 : -1) * .9f, w * .6f, n / 3); } }
            for (int i = 0; i < 5; i++) Crack(N / 2, N / 2, i * 1.26f + .3f, i < 2 ? 3.2f : 2.2f, i < 2 ? 74 : 46); line = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; line.SetPixels32(px); line.Apply(true, true); return line;
        }
        void Update()
        {
            t += Time.deltaTime; float c = Mathf.Clamp01(t / .5f), s = Mathf.Clamp01((t - .7f) / 1.7f); s = s * s * (3 - 2 * s); crackT.localScale = Vector3.one * .62f * (.35f + .65f * c); crack.color = new Color(1, 1, 1, c * .85f); stem.localScale = new Vector3(Mathf.Max(.01f, Mathf.Min(1, s * 1.6f)), Mathf.Max(.01f, s), Mathf.Max(.01f, Mathf.Min(1, s * 1.6f))); float sway = Mathf.Sin(t * 1.7f) * 2.2f; stem.localRotation = Quaternion.Euler(0, 0, sway); for (int i = 0; i < leaf.Count; i++) { float k = Mathf.Clamp01((t - 1.5f - i * .42f) / 1.1f); k = 1 - Mathf.Pow(1 - k, 3); leaf[i].gameObject.SetActive(k > 0 && s > .55f); leaf[i].localScale = Vector3.one * k * (i > 3 ? .75f : 1); } glow.SetColor("_TintColor", TT.Lamp(new Color(1f, .72f, .30f), .34f * Mathf.Clamp01(t) * Mathf.Clamp01(1.2f - t * .12f)));
        }
    }
}
