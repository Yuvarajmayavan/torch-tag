// SEVEN DOORS as you play it: walking with a thumb stick, looking, shooting, the rules that listen to your real phone (turned face down,
// noise in the room), the camera, sounds, and what the match (SdMatch) tells about everybody.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class SevenDoors : MonoBehaviour
    {
        public SdMatch M; public SdMan Me; public SdStreet S; Game g; Camera cam; SdPad pad; SdBody[] body; SdBits bits; SdBombShow bombs; public bool Live { get; private set; } bool paused, left, over, intro = true, editing; public float Yaw { get; private set; } float pitch; public Vector3 EyeAt { get; private set; }
        public bool OnEnemy { get; private set; } public bool ActShown => M != null && Me.alive && (M.rule == SdRule.Dead || Me.lying); public SdBody BodyOf(int i) => body != null && i < body.Length ? body[i] : null; public SdPad Pad => pad; public static bool Demo;       // Demo: the computer plays for you (build check, self test)
        public SdGuide Guide { get; private set; } int Mi => Me.id; public static bool LessonInCheck; public static bool NewPlayer => PlayerPrefs.GetInt("sd-lesson", 0) == 0; public string NameOf(SdMan m) => m == Me ? Mp.MyName : m.name; public SdNet Net { get; private set; }       // Net: friends on other phones
        MonoBehaviour tpd; CameraClearFlags clear0; float far0, near0, fov0; Color back0, sunC0; float sunI0; bool sun0; Quaternion sunR0; Color amb0; int mask0; Transform root; float fov = 54, eyeY, dip, dipV, roll, rollNow, step, shakeT, shakeK, introT, overT, recP, recY, recBack, startT; bool aimOn, wasFire; int stepN; SdMan aimMan; Vector3 aimDir; float aimT; Plane[] view = new Plane[6]; SdEar ear; AudioSource air; float fightT = 99, crackT = 4; int kills, lastKills, streak; float streakT;
        class KeyGo { public int id; public Transform t, h; public Material m; public bool gold, fake; public float born; public Vector3 p; } readonly List<KeyGo> keyGo = new List<KeyGo>(); readonly Transform[] teaGo = new Transform[3]; Vector3 deadLook; float deadT; float faceT, lastUp, downT; readonly System.Random rnd = new System.Random();

        /* ---------- start and end ---------- */
        public void Begin(Game game) { if (!SpeedTest.On) now = this; g = game; cam = g.cam; pad = new SdPad(); startT = Time.unscaledTime; StartCoroutine(Run()); }
        static readonly string[] Tips = { "Hold BOMB, look where it should land, and let go. Two bombs in every life.", "PEEK leans you out of cover: only your head and a shoulder can be hit.", "Your keys count for the next door when the others were faster. Nothing is lost.", "Two keys or more: everybody sees you on the map. Bring them to the door.", "A dead man with a key next to him. Is he really dead?", "Tea makes you healthy again. There are three glasses on the map.", "Push the stick far up to run. Press CROUCH while running to slide.", "You can move, resize and fade every button: PAUSE, then CONTROLS.", "Follow the golden arrows on the ground. You can switch them off in the controls.", "Three to three? Then one golden key high up in the middle decides." };
        IEnumerator Run()
        {
            var H = g.Hud; H.DoorsMode(true); H.Show("doors"); H.DoorsLoading(0, Tips[Random.Range(0, Tips.Length)]); Sfx.I.Music("calm"); if (g.viewCam) g.viewCam.enabled = false; yield return null; yield return null;
            Net = SdParty.InMatch ? SdParty.N : null; S = SdStreet.Need(g, Net != null ? Net.Map : SdKeys.Map); S.gameObject.SetActive(true); H.DoorsMap(S.K); while (!S.Ready && S.Broken == null) { H.DoorsLoading(S.Part * .55f); yield return null; }
            if (S.Broken != null) { string why = S.Broken; g.ToMenu(); g.Hud.Message("The street could not be loaded (" + why + ")."); yield break; } S.ShutAll(); S.Mood(Color.black, 0); S.Quiet(false);
            Eye(true);
            // who plays: your own fighter is the first of the blue team
            var ids = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 }; int mine = System.Array.IndexOf(SdMatch.Who, Loadout.Fighter); if (mine < 0) mine = 0; ids.Remove(mine); for (int i = ids.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); int q = ids[i]; ids[i] = ids[j]; ids[j] = q; } ids.Insert(0, mine); int seat = Demo ? -1 : 0; var cast = ids.ToArray(); if (Net != null) { seat = Net.My; cast = Net is SdHostNet h0 ? h0.Cast : ((SdGuestNet)Net).Cast; }
            int lv = Net != null ? Net.Level : SdKeys.Level; SdBrain.BotK = lv == 0 ? .5f : lv == 1 ? .72f : 1; SdBrain.Loose = lv == 0 ? 2.7f : lv == 1 ? 2.2f : 1.5f; SdBrain.Slowly = lv == 0 ? 2.1f : lv == 1 ? 1.7f : 1.2f; SdBrain.BotBot = .7f; float sk = lv == 0 ? .3f : lv == 1 ? .5f : .75f; M = new SdMatch(S.W, System.Environment.TickCount, cast, seat, sk, Net != null ? sk : .5f); M.wait = 4.2f; Me = M.men[Mathf.Max(0, seat)]; Me.me = true; SdMatch.Us = Me.team; if (Net == null) Learned(M); else Share(); if (Demo && Net != null) Me.brain = new SdBrain(M, Me, .6f); Yaw = Me.yaw; eyeY = Me.p.y + 1.62f; EyeAt = Me.Eye;
            root = new GameObject("people").transform; bits = new SdBits(S, root); bombs = new SdBombShow(S, root, g); body = new SdBody[8]; for (int i = 0; i < 8; i++) { body[i] = new SdBody(M.men[i], S, g, root, i); if (body[i].f == null) body[i] = null; H.DoorsLoading(.55f + .055f * (i + 1)); yield return null; }
            for (int i = 0; i < 3; i++) { var t = new GameObject("tea").transform; t.SetParent(root, false); t.gameObject.AddComponent<MeshFilter>().sharedMesh = S.GlassMesh; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = S.Tea; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.position = M.TeaAt[i] + Vector3.up * .9f; t.localScale = Vector3.one * 1.5f; teaGo[i] = t; }
            ear = new SdEar(); var W = g.Weapon; Fx.Walk = true; Fx.I.Marks.Clear(); W.Direct = true; W.Arena = Bullet; W.Take(0, true); W.RefillAll(); W.ClearInput(); W.SetPreview(false); W.Hide(false); g.Hp = g.HpMax; air = gameObject.AddComponent<AudioSource>(); air.clip = Resources.Load<AudioClip>(S.Map == 1 ? "Audio/harbour_loop" : "Audio/night_loop"); air.loop = true; air.volume = 0; air.Play(); foreach (var n in new[] { "victory", "defeat", "title_hit", "door_open", "waveclear", "warp", "answer", "heal" }) Sfx.I.Warm(n); yield return Rehearsal(); yield return SdTalk.Fetch();
            Guide = new SdGuide(this, root, g.matAlpha); H.WarmText(); H.DoorsLoading(1); if (!Demo && (!SelfTest.On || AskInCheck) && ear.MustAsk) { H.AskMic(); while (H.MicAnswer == 0) yield return null; if (H.MicAnswer == 1) { SdEar.Ask(); yield return new WaitForSecondsRealtime(.5f); while (!Application.isFocused) yield return null; } else PlayerPrefs.SetInt("sd-mic", 0); } float hold = Demo ? 0 : 1.2f; while (Time.unscaledTime - startT < hold + 1) yield return null; if (Net != null) { Net.Ready(); while (M.phase == SdPhase.Ready && M.wait > 4.6f) { H.DoorsWait(Waiting()); yield return null; } } if (!SpeedTest.On) Report.Begin("seven doors"); SdSmooth.Say = s => H.Hint(s, 6); SdSmooth.Begin(); SdRest.Begin(); H.DoorsPlay(); Live = true; SdTalk.Fresh(); Sfx.I.Music("none"); if (Net != null) { if (M.phase == SdPhase.Ready) { Yaw = Me.yaw; Flight(); } else { intro = false; Fresh(); H.DoorsFilm(false); } } else if (LessonInCheck || NewPlayer && !Demo && !SelfTest.On) Lesson(); else Flight();
        }
        // the first match is the plain game; after each match one more special rule joins in
        public static readonly SdRule[] RuleOrder = { SdRule.Dead, SdRule.Shh, SdRule.Ask }; public static int Played { get => PlayerPrefs.GetInt("sd-games", 0); set => PlayerPrefs.SetInt("sd-games", value); }
        static void Learned(SdMatch m) { int n = Demo ? 3 : Mathf.Min(3, Played); m.Rules.Clear(); for (int i = 0; i < n; i++) m.Rules.Add(RuleOrder[i]); m.FirstRule = Demo ? SdRule.Dead : n > 0 && Played <= 3 ? RuleOrder[n - 1] : SdRule.None; }
        /* ---------- with friends on other phones ---------- */
        // the leading phone runs the match with the rules; on the others it only follows
        void Share()
        {
            foreach (var m in M.men) if (Net.seats[m.id].taken) m.name = Net.seats[m.id].name; if (Net is SdHostNet h) { M.Rules.Clear(); M.Rules.AddRange(h.Rules); M.FirstRule = h.First; h.Take(M); } else { M.Mirror = true; M.Net = Net; M.wait = 10; Net.M = M; ((SdGuestNet)Net).Moved = Placed; }
        }
        string Waiting() { if (Net is SdGuestNet g) return g.Off > .8f ? "THE CONNECTION IS WEAK. TRYING AGAIN" : "WAITING FOR THE OTHERS"; var s = ((SdHostNet)Net).Waiting; return s == null ? "HERE WE GO" : "WAITING FOR  " + s; }
        // the leading phone has put you somewhere else
        void Placed() { Yaw = Me.yaw; pitch = 0; eyeY = Me.p.y + 1.62f; recP = recY = 0; aimOn = false; }
        // is the way to the others still there? Returns false when this match is over for this phone
        bool Watch()
        {
            if (!(Net is SdGuestNet n)) return true; if (n.Closed || n.Off > 35) { string why = n.Closed && !string.IsNullOrEmpty(n.Note) ? n.Note : "THE CONNECTION TO THE ROOM IS GONE."; g.ToMenu(); g.Hud.Message(why); return false; } g.Hud.NetNote(over ? null : n.Off > .6f ? "NO CONNECTION  \u00b7  TRYING AGAIN" : n.Quiet > 1.1 ? "WEAK CONNECTION" : null); return true;
        }
        // the flight over the street to the place where you start
        Vector3 flyA, flyB; void Flight() { SdFly.Plan(S.W, Me.Eye, Yaw, out flyA, out flyB); var H = g.Hud; intro = true; introT = 0; H.DoorsFilm(true); Sfx.I.Play("title_hit", .7f); H.Banner("SEVEN DOORS", "THE FIRST TEAM WITH " + SdMatch.Win + " DOORS WINS", 3.6f); Say("Seven doors. The first team with four doors wins."); }
        /* ---------- the lesson before the first match ---------- */
        public bool InLesson => Guide != null && Guide.Lesson;
        void Lesson() { var W = S.W; M.Lesson(W.Spot("school"), W.SpotYaw("school"), W.Spot("foe"), Mathf.RoundToInt(W.Spot("lesson").x)); Fresh(); intro = false; g.Hud.DoorsFilm(false); Guide.Begin(); }
        // the keys of the lesson's door are in: it swings open, then the match begins
        public void Opened4() { g.Hud.Banner("THE DOOR IS OPEN", "THAT IS ALL. SO EASY", 3); }
        public void Match() { if (!InLesson) return; PlayerPrefs.SetInt("sd-lesson", 1); PlayerPrefs.Save(); Guide.Stop(); S.ShutAll(); S.Mood(Color.black, 0); Fx.I.Marks.Clear(); if (Voice.I) Voice.I.Stop(); M.Real(4.2f); Fresh(); Flight(); }
        void Fresh() { foreach (var k in keyGo) Drop(k); keyGo.Clear(); foreach (var b in body) b?.Again(); Yaw = Me.yaw; pitch = 0; eyeY = Me.p.y + 1.62f; EyeAt = Me.Eye; recP = recY = recBack = 0; aimOn = false; kills = streak = 0; ruleIn = -1; pad.Clear(); g.Weapon.RefillAll(); g.Weapon.ClearInput(); g.Hp = g.HpMax; g.Hud.DoorsFresh(); }
        // behind the loading picture everything is drawn once in front of a door: people, guns, a key, the lamps, the light behind the door
        IEnumerator Rehearsal()
        {
            var d = S.W.doors[0]; var side = Vector3.Cross(Vector3.up, d.o); var eye = d.p + d.o * 4.6f + Vector3.up * 1.6f; var back = Quaternion.LookRotation(d.o); cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(-d.o)); for (int i = 0; i < 8; i++) body[i]?.Rehearse(d.p + d.o * (1.5f + i % 2 * .7f) + side * ((i - 3.5f) * .5f), back);
            var k = new GameObject("key").transform; k.SetParent(root, false); k.gameObject.AddComponent<MeshFilter>().sharedMesh = S.KeyMesh; k.gameObject.AddComponent<MeshRenderer>().sharedMaterial = S.Gold; k.position = d.p + d.o * 3 + Vector3.up * 1.2f; S.Shine(d); S.Lamps(3, 2, 5); S.Open(d.n, 0); if (g.viewCam) g.viewCam.enabled = true;
            // everything a shot can show, once: the flash, the line of the bullet, dust from every kind of wall, sparks
            { var p = d.p + d.o * .5f; int k0 = 0; foreach (MarkKind mk in new[] { MarkKind.Plaster, MarkKind.Metal, MarkKind.Wood, MarkKind.Glass, MarkKind.Cloth, MarkKind.Stone }) { var at = p + side * (-.8f + .3f * k0++) + Vector3.up * 1.3f; Fx.I.Impact(mk, at, d.o, 4, 1); } Fx.I.Sparks(p + Vector3.up * 1.6f, d.o, 12, Color.white, 2, .04f); Fx.I.Tracer(eye + d.o * -.5f, p + Vector3.up, Color.white, .014f, .3f); Fx.I.Flash(p + Vector3.up, .1f, .2f, Color.white, .3f); g.Weapon.RehearseFlash(true); }
            for (int i = 0; i < 4; i++) { teaGo[i % 3].position = d.p + d.o * 3 + side * (.4f + i * .2f) + Vector3.up; yield return null; }
            foreach (var spot in new[] { S.W.Spot("west"), S.W.Spot("mid"), S.W.Spot("east") }) for (int j = 0; j < 4; j++) { cam.transform.SetPositionAndRotation(new Vector3(spot.x, S.W.Floor(spot + Vector3.up, 2, .2f, out _) + 1.6f, spot.z), Quaternion.Euler(j == 3 ? -25 : 6, j * 90, 0)); yield return null; }
            if (g.viewCam) g.viewCam.enabled = false; g.Weapon.RehearseFlash(false); Fx.I.Marks.Clear(); Destroy(k.gameObject); S.ShutAll(); foreach (var b in body) b?.Place();
        }
        // the phone's camera sleeps; the same eye now stands in the street
        void Eye(bool on)
        {
            if (on)
            {
                foreach (var c in cam.GetComponents<MonoBehaviour>()) if (c.GetType().Name.Contains("PoseDriver")) { tpd = c; c.enabled = false; } clear0 = cam.clearFlags; far0 = cam.farClipPlane; near0 = cam.nearClipPlane; fov0 = cam.fieldOfView; back0 = cam.backgroundColor; mask0 = cam.cullingMask; cam.ResetProjectionMatrix(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = S && !S.K.night ? new Color(.62f, .66f, .72f) : new Color(.10f, .08f, .15f); cam.farClipPlane = S && S.Map == 1 ? 270 : 170; cam.nearClipPlane = .06f; cam.fieldOfView = fov; cam.cullingMask = ~(1 << Weapon.ViewLayer);
                if (g.sun) { sun0 = g.sun.enabled; sunC0 = g.sun.color; sunI0 = g.sun.intensity; sunR0 = g.sun.transform.rotation; g.sun.enabled = true; } amb0 = RenderSettings.ambientLight; Shader.SetGlobalFloat("_RWLight", 1);
            }
            else { if (tpd) tpd.enabled = true; cam.clearFlags = clear0; cam.farClipPlane = far0; cam.nearClipPlane = near0; cam.fieldOfView = fov0; cam.backgroundColor = back0; cam.cullingMask = mask0; cam.transform.localRotation = Quaternion.identity; cam.transform.localPosition = Vector3.zero; if (g.sun) { g.sun.enabled = sun0; g.sun.color = sunC0; g.sun.intensity = sunI0; g.sun.transform.rotation = sunR0; } RenderSettings.ambientLight = amb0; }
        }
        public void Leave(bool forGood = true)
        {
            if (left) return; if (M != null && !SpeedTest.On) told = Telling(); left = true; if (Net != null) { if (Net.M == M) Net.M = null; if (Net is SdGuestNet gn) gn.Moved = null; g.Hud.NetNote(null); } Live = false; StopAllCoroutines(); Time.timeScale = 1; var W = g.Weapon; Fx.Walk = false; Fx.I.Marks.Clear(); W.Direct = false; W.Arena = null; W.RunK = W.FallK = 0; W.wantAim = W.wantFire = false; if (clear0 != 0) Eye(false); if (g.viewCam) g.viewCam.enabled = true; ear?.Stop(); if (body != null) foreach (var b in body) b?.Kill(); bits?.Kill(); bits = null; bombs?.Kill(); bombs = null; g.Weapon.Toss = -1; foreach (var k in keyGo) Drop(k); keyGo.Clear(); if (root) Destroy(root.gameObject); if (air) Destroy(air); SdSmooth.End(); if (Input.gyro.enabled) Input.gyro.enabled = false; Guide?.End(); if (forGood) { FighterData.ForgetPlain(); SdBody.Forget(); } g.Hud.DoorsMode(false); if (forGood && SdStreet.I) Destroy(SdStreet.I.gameObject); Destroy(this);
        }
        void Drop(KeyGo k) { if (k.t) Destroy(k.t.gameObject); if (k.m) Destroy(k.m); }

        public void Pause(bool on) { if (!Live || over) return; if (editing) { if (!on) g.Hud.EditDone(); return; } paused = on; Time.timeScale = on && Net == null ? 0 : 1; pad.Clear(); g.Weapon.wantFire = false; if (on) { g.Hud.Show("pause"); g.Hud.DoorsHide(true); } else { g.Hud.DoorsPlay(); if (intro) g.Hud.DoorsFilm(true); pad.Reload(); } }
        public void Back() { if (over || !Live) return; if (editing) g.Hud.EditDone(); else Pause(!paused); }
        public void Edit(bool on) { editing = on; pad.Reload(); }
        public void AskNow(int k) { M.Ask(Me.team, k); }
        // for the test report: the match that is going on, or the last one
        static SevenDoors now; static string told = "Street: not played"; public static string Told { get { if (now && now.M != null) told = now.Telling(); return told; } }
        string NetInfo => Net == null ? "" : Net is SdHostNet h ? ". Leading " + (h.People - 1) + " phones, hits taken " + h.Accepted + ", refused " + h.Refused : ". Friend's phone, round trip " + Mathf.RoundToInt(((SdGuestNet)Net).Rtt * 1000) + " ms, others shown " + Mathf.RoundToInt(((SdGuestNet)Net).DelayNow * 1000) + " ms late, " + (Net.L is SdLan l && !l.Fast ? "slow way" : "fast way");
        string Telling() => (S && S.Map == 1 ? "Harbour: " : "Street: ") + SdSmooth.Info + ". Match " + M.score[Me.team] + ":" + M.score[1 - Me.team] + " after " + Mathf.RoundToInt(M.clock) + " s, door " + (M.at + 1) + ". Shots " + M.shots + ", hits " + M.hits + ", down " + Me.kills + ", fell " + Me.deaths + ", keys brought " + Me.carried + ", TPP " + Mathf.RoundToInt(100 * third / Mathf.Max(1, seconds)) + " % of the time, bombs " + thrownN + " (brought down " + bombed + "), leaned out " + Mathf.RoundToInt(100 * leaned / Mathf.Max(1, seconds)) + " %. Enemies " + (SdKeys.Level == 0 ? "easy" : SdKeys.Level == 1 ? "normal" : "hard") + ", aim help " + (Settings.AimAssist ? "on" : "off") + ", gyro " + (SdKeys.GyroMode == 0 ? "off" : SdKeys.GyroMode == 1 ? "while aiming" : "always") + ", fire by itself " + (SdKeys.Auto ? "on" : "off") + ", microphone " + EarInfo + NetInfo;
        /* ---------- FPP and TPP ---------- */
        // TPP: the eye stands behind your right shoulder and comes closer when a wall is there; aiming goes through the sights, with your own eyes
        public static bool ThirdInCheck; public bool Third => (Net == null || !Net.FppOnly) && (Demo ? ThirdInCheck : SdKeys.View == 1); bool in3; float d3; Vector3 cam3; float third, seconds; public bool Behind => in3; public bool Blocked { get; private set; } public Vector3 BlockAt { get; private set; } int blockN;
        // where your bullet goes in TPP: what is under the crosshair is looked for from beside you on (nothing behind your back), then the shot
        // leaves from your own eyes to that place, so a wall in front of you stops it as it should
        Ray Own(Ray r, float help) { float skip = Mathf.Max(0, Vector3.Dot(EyeAt - r.origin, r.direction)); var t = M.Line(Me, r.origin + r.direction * skip, r.direction, help); var d = t.end - EyeAt; if (d.sqrMagnitude < .3f || Vector3.Dot(d.normalized, r.direction) < .4f) d = r.direction; return new Ray(EyeAt, d.normalized); }
        // how much room the eye has in this direction
        float Space(Vector3 from, Vector3 dir, float far) { if (S.W.Ray(from, dir, far, out float t, out _, out _, 3)) far = t; if (S.W.Ray(from, dir, far, out t, out _, out _)) far = t; return far; }
        float shoulder = 1; void Behind3(Vector3 eye, Quaternion rot, float dt)
        {
            float a = Mathf.Clamp01(g.Weapon.Aim * 1.35f); a = a * a * (3 - 2 * a); var head = eye + Vector3.up * .12f; Vector3 r = rot * Vector3.right, u = rot * Vector3.up, b = -(rot * Vector3.forward); shoulder = Mathf.MoveTowards(shoulder, Me.leanTo < 0 ? -1 : 1, dt * 6); float sgn = shoulder < 0 ? -1 : 1, side = sgn * Mathf.Max(0, Mathf.Min(.50f * (1 - a) * Mathf.Abs(shoulder), Space(head, r * sgn, .75f) - .24f)), want = Mathf.Lerp(2.6f, 2.1f, 1 - Me.stand) * (1 - a); var s = head + r * side; float room = want;
            // five looks backwards, a little apart: the picture never cuts into a corner
            if (want > .05f) for (int i = 0; i < 5; i++) { var o = i == 0 ? Vector3.zero : r * (i < 3 ? (i == 1 ? .17f : -.17f) : 0) + u * (i > 2 ? (i == 3 ? .13f : -.13f) : 0); var way = b * (want + .22f) + o; float l = way.magnitude; room = Mathf.Min(room, Space(s, way / l, l) - .22f); }
            room = Mathf.Max(0, room); d3 = room < d3 ? room : Mathf.MoveTowards(d3, room, dt * (a > 0 || d3 < .8f ? 11 : 5)); cam3 = s + b * d3; in3 = d3 > (in3 ? .50f : .78f);
        }
        public bool Still; static readonly string[] evName = new string[64]; public static bool AskInCheck; public bool Paused => paused; public bool EarOn => ear != null && ear.Hears; public string EarInfo => ear == null ? "none" : ear.Info;

        /* ---------- one step ---------- */
        public void Tick(float dt)
        {
            if (!Live || M == null || Still) return; var H = g.Hud; if (paused && Net == null) { return; } dt = Mathf.Min(dt, .05f); float ut = Mathf.Min(Time.unscaledDeltaTime, .05f); if (Net != null) { Net.Before(ut); if (!Watch() || left) return; TT.Step("street net"); } if (!SpeedTest.On) Report.Frame(Time.unscaledDeltaTime); SdSmooth.Tick(Time.unscaledDeltaTime, !Me.alive); SdRest.Tick(!Me.alive || shown); TT.Step("street input"); var W = g.Weapon; Me.gun = W.Stats;
            bool scope = W.Stats != null && W.Stats.scope && W.Aim > .6f; pad.Blocked = paused || over; pad.NoView = Net != null && Net.FppOnly; pad.Read(dt, H.SdSize.x, H.SdSize.y, H.SdSide, ActShown, scope ? 2 : W.Aim > .4f ? 1 : 0);
            if (forceN > 0) { forceN--; pad.CheckMove(force); } if (pressN > 0) { pad.down[(int)press] = true; pad.hit[(int)press] = !pressed; pressed = true; pressN--; } var from0 = Me.p; if (Demo) Robot(dt); else Mine(dt, scope); Walked += (Me.p - from0).magnitude; TT.Step("street me");
            if (!Demo) g.Weapon.Tick(dt, M.phase == SdPhase.Play && Me.Up && !Me.sprint); else { W.Tick(dt, M.phase == SdPhase.Play && Me.Up); } TT.Step("weapon");
            M.Tick(dt); if (Net != null) Net.After(ut); TT.Step("street match"); for (int i = 0; i < M.ev.Count; i++) try { var q = M.ev[i].k; if (q != SdEv.Shot && q != SdEv.Near && q != SdEv.Loud) Report.Note(evName[(int)q] ?? (evName[(int)q] = q.ToString().ToLowerInvariant())); On(M.ev[i]); } catch (System.Exception ex) { Debug.LogError("Room Wars: " + M.ev[i].k + ": " + ex); } M.ev.Clear(); Listen(dt); TT.Step("street events");
            View(dt, scope); S.Tick(dt, cam); Keys(dt); GeometryUtility.CalculateFrustumPlanes(cam, view); bool first = !intro && !over && Me.Up && !in3; if (in3) SdBody.Near = Mathf.Clamp01((d3 - .42f) / .40f); var eye1 = cam.transform.position; var eyeV = Vector3.ClampMagnitude((eye1 - eyeWas) / Mathf.Max(.001f, dt), 9); eyeWas = eye1; lookN++; SdBody.ShowAll = intro || over; var aim = eye1 + cam.transform.forward * 12; for (int i = 0; i < 8; i++) if (body[i] != null) { body[i].Sight(dt, eye1, eyeV, (lookN + i) % 4 == 0); body[i].Tick(dt, cam, view, aim, i == Mi && first); } bits?.Tick(dt); bombs?.Tick(dt, M, EyeAt, Mi, in3); bombs?.Line(M, Me.hold && Me.toss > .12f && M.CanThrow(Me) && !over, M.From(Me), SdMatch.Speed(Yaw, pitch, Me.vel), cam); TT.Step("street people");
            Steps(dt); Guide.Tick(dt, !intro && !over); g.Hp = Me.hp; H.Tick(dt, g); H.TickDoors(dt, this, pad); TT.Step("hud"); if (over) Ending(Time.unscaledDeltaTime);
        }

        Vector3 eyeWas; int lookN; Vector2 force; int forceN; SdKeyId press; int pressN; bool pressed; public void CheckStand(Vector3 p, float yaw, float up) { Me.p = p; Me.vel = Vector3.zero; Yaw = yaw; pitch = up; } public void CheckPress(SdKeyId k, int pictures) { press = k; pressN = pictures; pressed = false; } public float Walked { get; private set; } public void CheckWalk(Vector2 v, int pictures) { force = v; forceN = pictures; }
        // you: the stick, the buttons, your thumb and the turn sensor
        void Mine(float dt, bool scope)
        {
            var W = g.Weapon; bool can = M.phase != SdPhase.Over && Me.Up && !intro; bool fire = pad.Down(SdKeyId.Fire) || pad.Down(SdKeyId.FireLeft); FindAim(dt); if (SdKeys.Auto && aimMan != null && aimT > .10f && W.Stats != null) fire = W.Stats.auto || Mathf.Repeat(Time.time, Mathf.Max(.18f, W.Stats.rate * 1.15f)) < .07f;
            // aim help: a little slower and pulled along when the crosshair is on somebody
            var look = pad.look; if (Settings.AimAssist && aimMan != null && Me.Up) { look *= .68f; if (fire || W.Aim > .5f || pad.move.sqrMagnitude > .04f) { var d = (aimMan.Chest - (in3 ? cam3 : EyeAt)).normalized; if (aimDir != Vector3.zero) { float a = Mathf.DeltaAngle(Mathf.Atan2(aimDir.x, aimDir.z) * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); if (Mathf.Abs(a) < 4) Yaw += a * (W.Aim > .5f || fire ? .46f : .28f); } aimDir = d; } else aimDir = Vector3.zero; } else aimDir = Vector3.zero;
            if (!over) { Yaw += look.x; pitch -= look.y; } if (look.y < 0) recBack = Mathf.Max(0, recBack + look.y); float rp = recP * Mathf.Min(1, dt * 22), ry = recY * Mathf.Min(1, dt * 22); recP -= rp; recY -= ry; pitch -= rp; Yaw += ry; recBack = Mathf.Min(7, recBack + rp * .8f); if (fightT > .16f && recBack > 0) { float back = Mathf.Min(recBack, dt * (5 + recBack * 7)); recBack -= back; pitch += back; } pitch = Mathf.Clamp(pitch, -78, 74); Me.yaw = Yaw; Me.pitch = pitch;
            if (pad.Hit(SdKeyId.View) && !pad.NoView) { SdKeys.View = 1 - SdKeys.View; Sfx.I.Play("tick", .8f, SdKeys.View == 1 ? .9f : 1.2f); g.Hud.Hint(SdKeys.View == 1 ? "TPP  \u00b7  FROM BEHIND" : "FPP  \u00b7  WITH YOUR OWN EYES", 1.3f); }
            if (pad.Hit(SdKeyId.Act)) { if (Me.lying) M.Rise(Me); else M.Lie(Me); } FaceDown(dt);
            if (!can) { Me.leanTo = 0; Me.hold = false; throwSoon = false; W.wantFire = W.wantAim = false; aimOn = false; Me.sprint = Me.ads = false; M.Walk(Me, Vector3.zero, false, dt); return; }
            News(dt); Peeking(); if (Bombing()) { fire = false; aimOn = false; } if (SdKeys.AimMode == 1) { if (pad.Hit(SdKeyId.Aim) && Me.toss < 0) aimOn = !aimOn; } else aimOn = pad.Down(SdKeyId.Aim); if (W.Reloading) aimOn = aimOn && SdKeys.AimMode == 0; if (pad.Hit(SdKeyId.Reload)) W.Reload();
            if (Me.toss >= 0) aimOn = false; bool run = pad.sprint && !fire && !aimOn && Me.slide <= 0 && Me.toss < 0; if (run && pad.move.y > .6f) Me.leanTo = 0; bool jump = false; if (pad.Hit(SdKeyId.Jump)) { if (Me.crouch && !Me.air) Me.crouch = false; else jump = true; Me.leanTo = 0; } if (pad.Hit(SdKeyId.Crouch)) { if (Me.sprint && Me.vel.magnitude > 4.8f && !Me.air) { Me.leanTo = 0; Me.slide = .78f; Me.crouch = true; aimOn = false; Sfx.I.Play("cloth", .8f, .8f); } else Me.crouch = !Me.crouch; } if (run && Me.crouch && Me.slide <= 0 && pad.move.y > .8f) Me.crouch = false;
            Me.sprint = run && !Me.crouch; Me.ads = W.Aim > .35f; W.wantFire = fire && !Me.lying && W.RunK < .4f; W.wantAim = aimOn && Me.slide <= 0; float a0 = Yaw * Mathf.Deg2Rad; var f = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)); var r = new Vector3(f.z, 0, -f.x); var mv = pad.move; if (mv.y < 0) mv.y *= .82f; mv.x *= .94f; M.Walk(Me, r * mv.x + f * mv.y, jump, dt); if (jump) Sfx.I.Play("cloth", .5f, 1.1f);
            Me.reload = W.Reloading ? Mathf.Max(.05f, W.ReloadLeft) : 0; if (W.Reloading) Me.ammo = W.ReloadEmpty ? 0 : 1;       // so that friends see it
            if (Me.landed > 3) { dipV -= Me.landed * .05f; Sfx.I.Play("step1", .7f, .8f); }
        }
        // leaning out: a tap goes out, another tap back (or hold, in CONTROLS). Running, jumping and sliding end it
        float newsT; void News(float dt) { if (Demo || M.School || M.phase != SdPhase.Play || PlayerPrefs.GetInt("sd-knows-bombs", 0) != 0) return; newsT += dt; if (newsT > 9 && newsT - dt <= 9) g.Hud.Banner("NEW:  BOMBS AND PEEK", "HOLD BOMB, AIM, LET GO   \u00b7   PEEK = LEAN OUT", 5); if (newsT > 14) PlayerPrefs.SetInt("sd-knows-bombs", 1); }
        void Peeking() { if (SdKeys.PeekMode == 0) Me.leanTo = pad.Down(SdKeyId.PeekL) ? -1 : pad.Down(SdKeyId.PeekR) ? 1 : 0; else { int q = pad.Hit(SdKeyId.PeekL) ? -1 : pad.Hit(SdKeyId.PeekR) ? 1 : 0; if (q != 0) { Me.leanTo = Me.leanTo == q ? 0 : q; Sfx.I.Play("cloth", .45f, Me.leanTo == 0 ? .95f : 1.1f); } } }
        // a bomb: hold the button and see where it will lie, let go to throw it, FIRE puts it away. true: the hands are busy with it
        bool throwSoon; int thrownN, bombed; float leaned; bool Bombing()
        {
            if (pad.Hit(SdKeyId.Bomb) && Me.toss < 0) { if (M.School) g.Hud.Hint("BOMBS: IN THE MATCH", 1.6f); else if (Me.bombs <= 0) { g.Hud.Hint("NO BOMBS LEFT. TWO NEW ONES IN YOUR NEXT LIFE", 2); Sfx.I.Play("dryfire", .6f); } else if (M.CanThrow(Me)) { Me.hold = true; throwSoon = false; g.Weapon.StopReload(); Sfx.I.Play("pin", .9f); TT.Vibrate(20); } }
            if (Me.hold) { if (pad.Hit(SdKeyId.Fire) || pad.Hit(SdKeyId.FireLeft) || !M.CanThrow(Me)) { Me.hold = throwSoon = false; g.Hud.Hint("BOMB PUT AWAY", 1); return true; } if (!pad.Down(SdKeyId.Bomb)) throwSoon = true; if (throwSoon && Me.toss >= .30f) { throwSoon = false; M.Throw(Me, M.From(Me), SdMatch.Speed(Yaw, pitch, Me.vel)); thrownN++; Sfx.I.Play("cloth", .9f, 1.3f); } } return Me.toss >= 0;
        }
        // the build check and the self test: a computer player walks and aims for you, your own gun does the shooting
        void Robot(float dt) { if (Me.brain != null && Me.alive && M.phase == SdPhase.Play) Me.brain.Tick(dt); Yaw = Me.yaw; pitch = Me.pitch; var b = Me.brain; bool f = b != null && b.Wants > 0 && Me.Up; if (f) b.Wants -= dt; g.Weapon.wantFire = f; g.Weapon.wantAim = Me.ads && Me.Up; }

        void FindAim(float dt)
        {
            SdMan b = null; float bk = 1; var f = SdMatch.Dir(Yaw, pitch); var e3 = in3 ? cam3 : EyeAt; foreach (var m in M.men) { if (m.team == Me.team || !m.alive || m.lying) continue; var d = m.Chest - e3; float l = d.magnitude; if (l > 50) continue; float a = Vector3.Angle(f, d), lim = Mathf.Max(1.6f, Mathf.Atan(.62f / Mathf.Max(1, l)) * Mathf.Rad2Deg); float k = a / lim; if (k < bk && (S.W.Sees(EyeAt, m.Chest) || S.W.Sees(EyeAt, m.Eye))) { bk = k; b = m; } } OnEnemy = b != null && bk < .8f && g.Weapon.Stats != null; if (b != aimMan) { aimMan = b; aimT = 0; aimDir = Vector3.zero; } else if (b != null) aimT += dt;
        }

        /* ---------- your bullets ---------- */
        int Bullet(Ray ray, WeaponStats s, Vector3 muzzle, bool first)
        {
            if (in3) { ray = Own(ray, Settings.AimAssist && s.pellets <= 1 ? .035f : 0); var mb = body[Mi]; muzzle = mb != null ? mb.Muzzle : Me.Eye; if ((muzzle - EyeAt).sqrMagnitude > 4) muzzle = EyeAt + ray.direction * .5f; } var o = EyeAt; if (first) { recP += s.kick * Mathf.Lerp(1.0f, .68f, g.Weapon.Aim) * (Me.stand < .5f ? .75f : 1); recY += Random.Range(-1f, 1f) * s.kick * .42f; S.Flash(muzzle, new Color(1f, .62f, .28f) * (s.quiet || M.rule == SdRule.Shh ? .35f : 1.5f), 6); fightT = 0; M.shots++; }
            float help = Settings.AimAssist && s.pellets <= 1 ? .035f : 0; var t = M.Line(Me, ray.origin, ray.direction, help); if (first) { M.Shot(Me, o, t); if (in3) body[Mi]?.Shot(t.end); } Fx.I.Tracer(muzzle, t.end, new Color(1, .82f, .5f, .9f), s.cls == "sniper" ? .03f : .014f, s.cls == "sniper" ? .12f : .05f);
            if (t.man != null) { float d = (t.end - o).magnitude, dmg = s.damage * SdMatch.FarK(s, d); bool was = t.man.alive, safe = t.man.safe > 0; Blood(t.end, ray.direction, t.zone); if (safe) { g.Hud.DamageNumber(t.end, 1, false, true); return 1; } M.hits++; g.Hud.DamageNumber(t.end, dmg * SdMatch.ZoneK(t.zone), t.zone == Zone.Weak); Sfx.I.Play(t.zone == Zone.Weak ? "hm_head" : "hm_hit", .6f, Random.Range(.95f, 1.05f)); bool fell = M.Hurt(t.man, Me, dmg, t.zone, t.end); return fell ? 3 : t.zone == Zone.Weak ? 2 : 1; }
            if (t.wall && Gone(t.end)) Fx.I.Sparks(t.end, t.n, 8, new Color(.8f, .9f, 1), 2.4f, .03f); else if (t.wall) Fx.I.Impact(Kind(t.mat), t.end, t.n, (t.end - o).magnitude, s.cls == "sniper" ? 1.5f : s.pellets > 1 ? .6f : 1); return 0;
        }
        static MarkKind Kind(int m) => m == (int)SdMat.Metal ? MarkKind.Metal : m == (int)SdMat.Wood ? MarkKind.Wood : m == (int)SdMat.Cloth ? MarkKind.Cloth : m == (int)SdMat.Glass ? MarkKind.Glass : m == (int)SdMat.Dirt ? MarkKind.Stone : MarkKind.Plaster;
        // the way in behind an opened door: nothing there that could carry a mark
        bool Gone(Vector3 p) { foreach (var d in M.W.doors) { if (M.won[d.n - 1] < 0) continue; var q = p - d.p; if (Mathf.Abs(Vector3.Dot(q, Vector3.Cross(Vector3.up, d.o))) < d.w * .5f && q.y > -.05f && q.y < d.h && Mathf.Abs(Vector3.Dot(q, d.o)) < .4f) return true; } return false; }
        // no blood in this game: a puff of light dust and sparks from the vest
        void Blood(Vector3 p, Vector3 d, Zone z) { Fx.I.Sparks(p, -d, z == Zone.Weak ? 9 : 5, z == Zone.Weak ? new Color(1, .8f, .35f) : new Color(1, .9f, .75f), 2.6f, .035f); float l = (p - EyeAt).magnitude; Fx.I.Flash(p, Mathf.Min(.03f, l * .012f), Mathf.Min(.20f, l * .07f), new Color(1, .7f, .45f), .06f); }

        /* ---------- what the match tells ---------- */
        void On(SdEvent e)
        {
            var H = g.Hud; var X = Sfx.I; int me = Mi, us = Me.team; string N(int i) => i == me ? "YOU" : M.men[i].name; string C(int i) => "<color=#" + (i == me ? "ffd87a" : M.men[i].team == us ? "6fb4ff" : "ff7a5c") + ">" + N(i) + "</color>";
            switch (e.k)
            {
                case SdEv.Shot: if (e.a != me) Theirs(e); break;
                case SdEv.Hurt: if (body[e.a] != null) body[e.a].Hit(e.q, e.f); if (e.a == me) { H.Hurt(M.men[e.b].p); X.Play("hurt", .75f, Random.Range(.95f, 1.1f)); TT.Vibrate(45); shakeT = .16f; shakeK = Mathf.Clamp(e.f / 14, .5f, 2.2f); fightT = 0; } break;
                case SdEv.Toss: if (e.a != me) { X.PlayAt("pin", e.p, .5f); X.PlayAt("cloth", e.p, .6f, 1.3f); } break;
                case SdEv.Boom: { bombs?.Bang(e.p, EyeAt); float d = (e.p - EyeAt).magnitude; if (d < 17) { shakeT = Mathf.Lerp(.55f, .18f, d / 17); shakeK = Mathf.Lerp(3.2f, .4f, d / 17); TT.Vibrate(d < 8 ? 160 : 50); } break; }
                case SdEv.Kill:
                    if (body[e.a] != null) body[e.a].Fell(e.f < 6, e.s == "bomb"); H.Feed((e.a == e.b ? "" : C(e.b) + "  ") + (e.s == "bomb" ? "<color=#ff9a3c>BOMB</color>" : e.c == (int)Zone.Weak ? "<color=#ffc447>\u25c9</color>" : "\u25b8") + "  " + C(e.a)); if (e.b == me && e.a != me) { kills++; if (e.s == "bomb") bombed++; streak = streakT > 0 ? streak + 1 : 1; streakT = 9; H.Kill(e.c == (int)Zone.Weak); X.Play("hm_kill", .95f); H.Popup(streak > 1 ? "\u00d7" + streak : e.c == (int)Zone.Weak ? "HEAD" : "DOWN", M.men[e.a].name + (M.Last ? "" : "  \u00b7  TAKE THE KEY")); Missions.Add("downs"); if (e.c == (int)Zone.Weak || e.f > 24) SdTalk.Say("nice", SdTalk.Near(M, Me), 30); } else X.PlayAt("die", e.p, .55f, Random.Range(.85f, 1.1f));
                    if (e.a == me) { X.Play("die", 1); TT.Vibrate(160); g.Weapon.ClearInput(); aimOn = false; pad.locked = false; deadT = 0; deadLook = e.q; if (e.a == e.b) H.KilledBy("YOUR OWN BOMB", null, 0); else H.KilledBy(N(e.b), e.s == "bomb" ? "BOMB" : M.men[e.b].gun != null ? M.men[e.b].gun.name : "", Mathf.CeilToInt(M.men[e.b].hp)); } break;
                case SdEv.Drop: X.PlayAt("mag_drop", e.p, .8f, 1.5f); break;
                case SdEv.Take: if (e.b == me) { X.Play("pickup", 1, e.c == 1 ? .8f : 1); TT.Vibrate(25); if (tookAt != Time.frameCount) H.Popup("KEY", e.c == 1 ? "THE GOLDEN ONE!" : Me.keys + (Me.keys == 1 ? " IN YOUR HAND" : " IN YOUR HANDS")); tookAt = Time.frameCount; } else if (e.c == 1) { H.Banner(M.men[e.b].team == us ? M.men[e.b].name + " HAS THE GOLDEN KEY" : "THEY HAVE THE GOLDEN KEY", M.men[e.b].team == us ? "GUARD THE WAY TO THE SEVENTH DOOR" : "STOP " + M.men[e.b].name, 2.4f); X.Play("door_gold", .8f); if (M.men[e.b].team == us) SdTalk.Say("gold", M.men[e.b], 0); } else { X.PlayAt("pickup", e.p, .5f); var fm = M.men[e.b]; if (fm.team == us) { if (fm.keys >= 3) SdTalk.Say("carry", fm, 25); else SdTalk.Say("key", fm, 28); } } break;
                case SdEv.In: { int t = M.men[e.b].team; S.Lamps(M.locks[us], M.locks[1 - us], M.Need); X.PlayAt("mag_in", e.p, 1, 1.2f); if (e.b == me) { Missions.Add("keys"); X.Play("confirm", .9f, 1 + .05f * e.c); TT.Vibrate(30); if (!M.School) H.Popup(e.c + " / " + M.Need, "KEY IN THE DOOR"); } if (e.c == M.Need - 1 && M.Need > 1) { bool ours = t == us; H.Hint(ours ? "<color=#7fd0ff>ONE MORE KEY AND THE DOOR IS OURS</color>" : "<color=#ff7a5c>THEY NEED ONE MORE KEY</color>", 2.6f); X.Play("lockon", .6f, ours ? 1.25f : 1); if (Voice.I && !Voice.I.Speaking) Say(ours ? "You need one more key." : "They need one more key."); } break; }
                case SdEv.Open: Opened(e); break;
                case SdEv.Shine: S.Shine(M.W.doors[e.a - 1]); S.Lamps(M.locks[us], M.locks[1 - us], M.Need); if (!M.Last && !M.School) { H.Hint("DOOR " + (e.c + 1) + " SHINES " + S.W.Where(M.W.doors[e.a - 1].Front).ToUpperInvariant(), 3.2f); X.Play("door_rise", .5f, 1.2f); } break;
                case SdEv.Rule: { var r = (SdRule)e.a; ruleIn = 1.7f; ruleNext = r; break; }
                case SdEv.RuleEnd: S.Mood(Color.black, 0); S.Quiet(false); X.Play("tick", .6f, .7f); if ((SdRule)e.a == SdRule.Shh) ear.Off(); break;
                case SdEv.Gold: H.Banner("3 : 3", S.Map == 1 ? "ONE GOLDEN KEY ON THE ROOF OF THE ICE FACTORY DECIDES" : "ONE GOLDEN KEY ON THE TERRACE DECIDES THE MATCH", 4.4f); X.Play("title_hit", 1); X.Music("combat"); Say(S.Map == 1 ? "Three to three. One golden key decides. It is on the roof of the ice factory." : "Three to three. One golden key decides. It is on the terrace."); break;
                case SdEv.Answer: X.Play("answer", .9f); H.VedhaSays((e.a == us ? "" : "THEY ASKED:  ") + e.s, 7); if (Voice.I) { if (e.a == us) Voice.I.Parts(4, M.said); else { var pt = new List<string> { "They have asked me too." }; pt.AddRange(M.said); Voice.I.Parts(4, pt.ToArray()); } } break;
                case SdEv.Back: if (body[e.a] != null) body[e.a].Back(); if (e.a == me) { Yaw = Me.yaw; pitch = 0; eyeY = Me.p.y + 1.62f; recP = recY = 0; aimOn = false; g.Weapon.RefillAll(); g.Weapon.Take(g.Weapon.Slot, false); X.Play("back", .7f); } break;
                case SdEv.Lie: X.PlayAt("die", e.p, .6f); if (e.a == me) { TT.Vibrate(70); H.Hint(faceDown ? "" : "YOU LIE LIKE A DEAD MAN. STAND UP WHEN SOMEBODY COMES", 3); } else if (M.men[e.a].team != us && Random.value < .6f) H.Feed("<color=#ffffff99>?</color>  \u25b8  " + C(e.a)); break;
                case SdEv.Rise: X.PlayAt("cloth", e.p, .8f); if (M.men[e.a].team != us && (e.p - Me.p).magnitude < 12) X.PlayAt("lockon", e.p, .7f, 1.3f); break;
                case SdEv.Dust: if (e.c == 3) { Fx.I.Sparks(e.p, Vector3.up, 16, new Color(.85f, .95f, 1f), 3.4f, .06f); X.PlayAt("imp_floor1", e.p, .7f, .6f); break; } Fx.I.Sparks(e.p + Vector3.up * .4f, Vector3.up, 12, e.c == 1 ? new Color(.7f, .8f, 1f) : new Color(1, .75f, .3f), 1.6f, .04f); if (e.c == 1 && (e.p - Me.p).sqrMagnitude < 9 && e.b >= 0 && M.men[e.b].team != us) { H.Hint("A FALSE KEY!  HE IS NOT DEAD", 2); X.Play("lockon", .9f); } break;
                case SdEv.Tea: X.PlayAt("glass", e.p, .7f); if (e.a == me) { X.Play("heal", .8f); H.Popup("TEA", "HEALTHY AGAIN, FAST RELOAD"); g.Weapon.BoostLeft = 12; } break;
                case SdEv.Loud: if (e.a == me) { H.Hint("<color=#ff7a5c>THEY HEARD YOU!</color>", 1.4f); TT.Vibrate(35); } break;
                case SdEv.Near: if (e.a == me) TT.Vibrate(e.f < 3 ? 120 : 45); break;
                case SdEv.Over: if (paused) { paused = false; editing = false; H.DoorsPlay(); pad.Reload(); } over = true; overT = 0; H.DoorsFilm(true); Time.timeScale = .35f; g.Weapon.wantFire = false; X.Music("none"); X.Play(e.a == us ? "victory" : "defeat", 1); H.Banner(e.a == us ? "YOU WON" : e.a < 0 ? "NOBODY WINS" : "YOU LOST", "DOORS  " + M.score[us] + " : " + M.score[1 - us], 3); Say(e.a == us ? "The street is yours tonight." : e.a < 0 ? "Nobody has won. That is rare." : "They were better tonight. Come back."); break;
            }
        }
        float ruleIn = -1; int tookAt = -1; SdRule ruleNext; void Say(string s) { if (Voice.I) Voice.I.Say(4, s); }
        void Opened(SdEvent e)
        {
            var d = M.W.doors[e.a - 1]; int us = Me.team; bool ours = e.c == us, mine = e.b == Mi; g.Hud.Hint("", 0); S.Open(e.a, e.c); Fx.I.Marks.ClearDoor(d.p, d.o, d.w, d.h); S.Shine(null); S.Flash(d.p + d.o + Vector3.up * 1.4f, SdStreet.Team(e.c) * 3, 12); Sfx.I.PlayAt("door_open", e.p, 1); Sfx.I.Play(ours ? "waveclear" : "warp", .8f, ours ? 1 : .8f); Fx.I.Sparks(d.p + d.o * .4f + Vector3.up * 1.5f, d.o, 40, Color.Lerp(SdStreet.Team(e.c), Color.white, .3f), 5, .06f); shakeT = (d.p - Me.p).magnitude < 12 ? .35f : 0; shakeK = 1; if (M.School) return;
            int a = M.score[us], b = M.score[1 - us]; if (mine) Missions.Add("doors"); if (Mathf.Max(a, b) >= SdMatch.Win) return; g.Hud.Banner(ours ? mine ? "YOU OPENED THE DOOR" : "OUR DOOR" : "THEY OPENED IT", "WE  " + a + " : " + b + "  THEY   \u00b7   " + SdMatch.Win + " DOORS WIN", 2.4f);
            // one door before the end she says it, otherwise a friend is glad or angry
            bool last = e.a != 7 && a + b < 6 && (ours ? a : b) == SdMatch.Win - 1; if (last) Say(ours ? "One more door, and you win the match." : "One more door, and they win the match."); else SdTalk.Say(ours ? "door" : "theirs", !mine && ours ? M.men[e.b] : SdTalk.Near(M, Me), 0);
        }
        // shots of the others: sound from their place, the line of the bullet, the mark on the wall
        void Theirs(SdEvent e)
        {
            var m = M.men[e.a]; var b = body[e.a]; if (m.gun == null) m.gun = TT.Weapons[TT.WeaponIndex("rifle")]; bool quiet = M.rule == SdRule.Shh || m.gun.quiet; var from = b != null ? b.Muzzle : m.Eye; if ((from - m.p).sqrMagnitude > 6) from = m.Eye; if (b != null) b.Shot(e.p); float d = (m.p - EyeAt).magnitude; string snd = quiet ? "spectre" : m.gun.Snd; Sfx.I.PlayAt("g_" + snd + Random.Range(1, 5), from, (quiet ? .35f : 1) * Mathf.Lerp(1, .55f, d / 40), Random.Range(.94f, 1.04f)); if (d < 26 && !quiet) fightT = Mathf.Min(fightT, 1);
            var dir = (e.p - from).normalized; if (d < 45) Fx.I.Tracer(from, e.p, new Color(1, .75f, .45f, .8f), .012f, .05f); if (e.b < 0 && (e.p - EyeAt).sqrMagnitude < 300 && !Gone(e.p)) Fx.I.Impact(Kind(e.c), e.p, e.q, (e.p - EyeAt).magnitude, .8f); else if (e.b >= 0) Blood(e.p, dir, Zone.Body);
            if (m.team != Me.team) { float k = Vector3.Dot(EyeAt - from, dir); if (k > 2 && k < (e.p - from).magnitude + .5f && (from + dir * k - EyeAt).sqrMagnitude < 1.4f && Random.value < .5f) Sfx.I.PlayAt("ric" + Random.Range(1, 4), from + dir * k, .5f, 1.3f); }
        }

        /* ---------- the rules that listen to the real phone ---------- */
        bool faceDown; void Listen(float dt)
        {
            streakT -= dt; if (ruleIn > 0) { ruleIn -= dt; if (ruleIn <= 0 && M.rule == ruleNext && M.phase == SdPhase.Play) { var r = ruleNext; bool fresh = PlayerPrefs.GetInt("sd-knows-" + (int)r, 0) == 0; if (!Demo) PlayerPrefs.SetInt("sd-knows-" + (int)r, 1); g.Hud.Banner(fresh ? "NEW RULE:  " + Hud.RuleTitle(r) : Hud.RuleTitle(r), Hud.RuleHead(r), fresh ? 4.6f : 2.6f); Sfx.I.Play("title_hit", .8f, 1.1f); S.Mood(Hud.RuleColor(r), .035f); Say(r == SdRule.Dead ? "New rule. Play dead." : r == SdRule.Shh ? "New rule. Make no sound." : "New rule. Ask me one question."); if (r == SdRule.Shh) { S.Quiet(true); ear.On(); } } }
            if (M.rule == SdRule.Shh && M.phase == SdPhase.Play && !Demo) { float k = ear.Loud(dt); if (!ear.Hears) k = Me.sprint && Me.vel.magnitude > 5 ? .6f : Me.landed > 5 ? .8f : 0; if (k >= .5f) M.Loud(Me, k); }
        }
        // turned face down: the screen looks at the floor
        void FaceDown(float dt)
        {
            float z = Input.acceleration.z; if (z < .45f) lastUp = Time.unscaledTime; downT = z > .86f ? downT + Time.unscaledDeltaTime : 0; bool down = downT > .10f; if (down && !faceDown && Time.unscaledTime - lastUp < 1.6f) { faceDown = true; if (M.CanLie(Me)) M.Lie(Me); } else if (faceDown && z < .72f) { faceDown = false; if (Me.lying) M.Rise(Me); }
        }

        /* ---------- the eye ---------- */
        void View(float dt, bool scope)
        {
            var W = g.Weapon; float u = Time.unscaledDeltaTime; Vector3 p; Quaternion q; if (intro) { introT += dt; if (M.phase == SdPhase.Play || introT > 4.1f) { intro = false; g.Hud.DoorsFilm(false); SdTalk.Say("start", SdTalk.Near(M, Me), 0); } }
            float want = 54; if (W.Stats != null && Me.Up) { float z = W.Stats.scope ? Mathf.Max(1.8f, W.Stats.zoom * 1.35f) : 1.28f; want = Mathf.Lerp(Me.sprint ? 58 : 54, 2 * Mathf.Atan(Mathf.Tan(27 * Mathf.Deg2Rad) / z) * Mathf.Rad2Deg, W.Aim * W.Aim); } if (Me.slide > 0) want += 4; fov = Mathf.Lerp(fov, want, Mathf.Min(1, dt * 12));
            float ey = Me.p.y + (Me.lying ? .34f : Mathf.Lerp(1.05f, 1.62f, Me.stand)); eyeY = Mathf.Abs(ey - eyeY) > 1.6f || Me.air ? ey : Mathf.Lerp(eyeY, ey, Mathf.Min(1, dt * 16)); dipV += (-dip * 160 - dipV * 17) * dt; dip += dipV * dt; dip = Mathf.Clamp(dip, -.3f, .1f); var eye = new Vector3(Me.p.x, eyeY - Mathf.Abs(Me.lean) * .07f, Me.p.z) + SdMatch.Right(Yaw) * (Me.lean * SdMatch.LeanFar); EyeAt = eye; W.Toss = Me.Up ? Me.toss : -1;
            float sp = Me.vel.magnitude, bob = Me.air || Me.slide > 0 ? 0 : Mathf.Clamp01(sp / 6) * (1 - W.Aim * .8f); float s1 = Mathf.Sin(step * Mathf.PI), c1 = Mathf.Abs(Mathf.Cos(step * Mathf.PI)); float side = Vector3.Dot(Me.vel, Quaternion.Euler(0, Yaw, 0) * Vector3.right); rollNow = Mathf.Lerp(rollNow, -side * .32f + (Me.slide > 0 ? 4 : 0) - Me.lean * 7.5f, Mathf.Min(1, dt * 9)); shakeT -= u; var sh = shakeT > 0 ? new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * shakeK * shakeT * 6 : Vector3.zero;
            p = eye + Quaternion.Euler(0, Yaw, 0) * new Vector3(s1 * .022f * bob, dip - (1 - c1) * .030f * bob, 0); q = Quaternion.Euler(pitch + sh.x, Yaw + sh.y, rollNow + sh.z + s1 * .28f * bob); bool own = !intro && !over && Me.Up; seconds += u; if (Me.leanTo != 0) leaned += u;
            if (own && Third) { third += u; var q3 = Quaternion.Euler(pitch + sh.x * .6f, Yaw + sh.y * .6f, sh.z * .4f); Behind3(eye, q3, dt); if (in3) { p = cam3 + Vector3.up * dip * .5f; q = q3; } } else { in3 = false; d3 = 0; }
            if (in3) { if (++blockN % 3 == 0) { var c3 = Own(new Ray(cam3, q * Vector3.forward), 0); var t3 = M.Line(Me, cam3 + (q * Vector3.forward) * Mathf.Max(0, Vector3.Dot(EyeAt - cam3, q * Vector3.forward)), q * Vector3.forward, 0); float l3 = (t3.end - EyeAt).magnitude, at3 = 0; Blocked = l3 > 1 && S.W.Ray(EyeAt, c3.direction, l3 - .35f, out at3, out _, out _); if (Blocked) BlockAt = EyeAt + c3.direction * at3; } } else Blocked = false;
            if (intro) { float k = Mathf.Clamp01(introT / 3.6f); k = k * k * (3 - 2 * k); p = SdFly.At(flyA, flyB, p, k); q = Quaternion.Slerp(Quaternion.Euler(24, Me.p.x < 0 ? 78 : -102, 0), q, k * k); }
            else if (!Me.alive || Me.lying) { if (deadT <= 0) Yaw = Clear(Me.p + Vector3.up * .9f, Yaw); deadT += dt; float back = Mathf.Lerp(.6f, 3.1f, Mathf.Clamp01(deadT * 1.6f)); if (!Me.alive && deadT < 1.2f && deadLook != Vector3.zero) { var d = deadLook - Me.p; if (d.sqrMagnitude > 1) Yaw = Mathf.LerpAngle(Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Min(1, dt * 4)); } var mid = Me.p + Vector3.up * .9f; var dir = Quaternion.Euler(Mathf.Clamp(pitch + 22, 8, 60), Yaw, 0) * Vector3.back; back = Room(mid, dir, back + .3f) - .3f; p = mid + dir * back; q = Quaternion.LookRotation(mid - p); eyeY = ey; } else deadT = 0;
            if (over) { overT += u; float k = overT * .22f; var c = M.Door != null ? M.Door.p + M.Door.o * 2.6f : Me.p; var best = M.Best(); if (best.alive) c = best.p; p = c + new Vector3(Mathf.Sin(k + 2) * 3.4f, 1.9f, Mathf.Cos(k + 2) * 3.4f); var mid = c + Vector3.up * 1.1f; var dir = (p - mid).normalized; p = mid + dir * Mathf.Max(.8f, Room(mid, dir, 3.8f) - .3f); q = Quaternion.LookRotation(mid - p); fov = 50; }
            cam.transform.SetPositionAndRotation(p, q); cam.fieldOfView = fov; if (g.viewCam) { bool gun = own && !in3 && !(scope && W.Aim > .82f); if (g.viewCam.enabled != gun) g.viewCam.enabled = gun; }
            { var lv = Quaternion.Euler(0, -Yaw, 0) * Me.vel * (1 / 4.4f); W.Go = new Vector3(lv.x, Me.air ? Mathf.Clamp(Me.vy / 5.6f, -1.6f, 1) : Me.landed > 1.5f ? .9f : 0, lv.z); } W.RunK = Mathf.MoveTowards(W.RunK, Me.sprint && Me.Up && !Me.air ? 1 : 0, dt * (Me.sprint ? 5 : 9)); W.FallK = Mathf.Lerp(W.FallK, Mathf.Clamp(-dip * 6, -1, 1) + (Me.air ? Mathf.Clamp(-Me.vy * .10f, -.6f, .6f) : 0), Mathf.Min(1, dt * 12)); W.StepK = step;
            // the gun and your arms take the light of the place
            lightT -= dt; if (lightT <= 0) { lightT = .08f; var a = S.At(EyeAt); var d = a.dir; if (d.y < .25f) { d.y = .25f; d = d.normalized; } float L = SdStreet.Look; Color G(Vector4 v, float k) => new Color(Mathf.Sqrt(Mathf.Clamp(v.x * L * k, 0, 1.4f)), Mathf.Sqrt(Mathf.Clamp(v.y * L * k, 0, 1.4f)), Mathf.Sqrt(Mathf.Clamp(v.z * L * k, 0, 1.4f)), 1); gunDir = -d; gunKey = G(a.key, .9f); gunAmb = G((a.ax + a.bx + a.ay + a.by + a.az + a.bz) / 6, .55f); } if (g.sun) { g.sun.transform.rotation = Quaternion.Slerp(g.sun.transform.rotation, Quaternion.LookRotation(gunDir), Mathf.Min(1, dt * 8)); g.sun.color = Color.Lerp(g.sun.color, gunKey, Mathf.Min(1, dt * 8)); g.sun.intensity = 1; } RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, gunAmb, Mathf.Min(1, dt * 8));
            fightT += dt; if (air) air.volume = Mathf.MoveTowards(air.volume, .22f * Settings.SoundVol * (M.rule == SdRule.Shh ? .4f : 1), dt * .3f); crackT -= dt; if (crackT <= 0) { crackT = Random.Range(7f, 16f); if (M.rule != SdRule.Shh) Sfx.I.Play("crackers_far", Random.Range(.08f, .2f), Random.Range(.85f, 1.1f)); }
        }
        // how far the eye can go back before a wall or anything else that is drawn
        float Room(Vector3 from, Vector3 dir, float far) { if (S.W.Ray(from, dir, far, out float t, out _, out _, 3)) far = t; if (S.W.Ray(from, dir, far, out t, out _, out _)) far = t; return Mathf.Max(.55f, far); }
        // the direction to look at a fallen man from: room behind the eye, and nobody standing in the picture
        float Clear(Vector3 mid, float yaw)
        {
            float b = yaw, bk = -1e9f; for (int i = 0; i < 12; i++) { float y = yaw + i * 30, k = -Mathf.Abs(Mathf.DeltaAngle(yaw, y)) * .006f; var dir = Quaternion.Euler(26, y, 0) * Vector3.back; float room = Room(mid, dir, 3.4f); k += room; var eye = mid + dir * Mathf.Max(.3f, room - .3f); foreach (var m in M.men) { if (m == Me || !m.alive) continue; var q = m.Chest - eye; q.y = 0; float l = q.magnitude; if (l < 1.3f) k -= (1.3f - l) * 3; } if (k > bk) { bk = k; b = y; } } return b;
        }
        float lightT; Vector3 gunDir = Vector3.down; Color gunKey = Color.white, gunAmb = Color.grey;

        // steps you hear: your own softly, the others from where they are
        readonly float[] walked = new float[8]; void Steps(float dt)
        {
            foreach (var m in M.men) { float v = m.vel.magnitude; if (!m.Up || m.air || v < .6f) continue; float len = m.sprint ? 1.25f : m.stand < .5f ? .85f : 1.0f; walked[m.id] += v * dt / len; if (m == Me) { step += v * dt / len; } if (walked[m.id] < 1) continue; walked[m.id] -= 1; if (m.slide > 0) continue; float loud = m.sprint ? 1 : m.stand < .5f ? .16f : .55f, pit = m.ground == (int)SdMat.Dirt ? .8f : m.ground == (int)SdMat.Metal ? 1.3f : m.ground == (int)SdMat.Wood ? 1.1f : 1; string s = "step" + (++stepN % 2 + 1); if (m == Me) Sfx.I.Play(s, .22f * loud, pit * Random.Range(.94f, 1.06f)); else { float d = (m.p - EyeAt).magnitude; if (d < 20) Sfx.I.PlayAt(s, m.p, (m.team == Me.team ? .35f : .85f) * loud * (1 - d / 24), pit * Random.Range(.92f, 1.06f)); } }
        }

        /* ---------- keys and tea in the street ---------- */
        void Keys(float dt)
        {
            for (int i = keyGo.Count - 1; i >= 0; i--) { bool there = false; foreach (var k in M.keys) if (k.id == keyGo[i].id) there = true; if (!there) { Drop(keyGo[i]); keyGo.RemoveAt(i); } }
            foreach (var k in M.keys) { KeyGo o = null; foreach (var q in keyGo) if (q.id == k.id) o = q; if (o == null) { o = new KeyGo { id = k.id, gold = k.gold, fake = k.fake, p = k.p, born = Time.time }; o.t = new GameObject("key").transform; o.t.SetParent(root, false); o.t.gameObject.AddComponent<MeshFilter>().sharedMesh = S.KeyMesh; var r = o.t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = S.Gold; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var h = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(h.GetComponent<Collider>()); o.h = h.transform; o.h.SetParent(o.t, false); o.m = new Material(g.matAdd) { mainTexture = TT.Glow }; h.GetComponent<MeshRenderer>().sharedMaterial = o.m; keyGo.Add(o); }
                float a = Time.time - o.born, up = .55f + .07f * Mathf.Sin(Time.time * 2.4f + o.id), sz = (k.gold ? 2.3f : 1.45f) * Mathf.Clamp01(a * 5 + .2f), late = k.gold || k.fake ? 1 : Mathf.Clamp01(k.t / 5); if (late < 1 && Mathf.Repeat(Time.time * 4, 1) < .4f) sz *= .75f; bool mineK = k.Mine(Mi); if (mineK) sz *= 1.35f;
                o.t.position = k.p + Vector3.up * Mathf.Min(up, .15f + a * 3); o.t.rotation = Quaternion.Euler(0, (k.fake ? -1 : 1) * Time.time * 130 + o.id * 50, 14); o.t.localScale = Vector3.one * sz; o.h.rotation = cam.transform.rotation; o.h.localScale = Vector3.one * (k.gold ? 1.5f : mineK ? 1.7f : .95f); o.m.SetColor("_TintColor", TT.Lamp(SdStreet.Golden, k.gold || mineK ? .55f : .34f)); }
            for (int i = 0; i < 3; i++) if (teaGo[i]) { bool on = M.tea[i] <= 0; if (teaGo[i].gameObject.activeSelf != on) teaGo[i].gameObject.SetActive(on); if (on) { teaGo[i].position = M.TeaAt[i] + Vector3.up * (.82f + .05f * Mathf.Sin(Time.time * 2 + i)); teaGo[i].rotation = Quaternion.Euler(0, Time.time * 40, 0); } }
        }

        void Ending(float dt)
        {
            if (Time.timeScale < 1 && overT > 1.6f) Time.timeScale = 1; if (overT < 3.4f || shown) return; shown = true; bool won = M.winner == Me.team; int xp = 60 + Me.carried * 22 + Me.kills * 7 + Me.opened * 30 + (won ? 150 : 40), coins = 10 + Me.carried * 5 + Me.kills * 2 + (won ? 40 : 10); int before = Progress.Level; Progress.Add(xp, coins); Missions.Add("games"); if (!Demo) Played++; g.Hud.DoorsOver(M, Mi, xp, coins, Progress.Level > before); if (Me.carried >= 7) Celebrate();
        }
        bool shown; void Celebrate() { Sfx.I.Play("crackers_far", .5f); }
    }

    // the Shh! rule: how loud it is around the phone. Only a number is taken from the microphone; the sound is not kept and not sent.
    // In a match with friends that number (0 to 1) goes to the phone that leads
    public class SdEar
    {
        AudioClip clip; int pos; bool on; float quiet = .004f, k, t; readonly float[] buf = new float[2048], outB = new float[256]; float mine; public bool Hears => on && clip; public string Info => !May ? "not allowed" : !Hears ? "off" : "on, loudness " + k.ToString("0.00") + ", quiet is " + quiet.ToString("0.0000");
        // the reason is told first (Hud.AskMic), then Android asks, once
        public bool MustAsk
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return PlayerPrefs.GetInt("sd-mic", 1) == 1 && PlayerPrefs.GetInt("sd-mic-asked", 0) == 0 && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone);
#else
                return false;
#endif
            }
        }
        public static void Ask()
        {
            PlayerPrefs.SetInt("sd-mic-asked", 1);
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone)) UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
        }
        bool May
        {
            get
            {
                if (PlayerPrefs.GetInt("sd-mic", 1) == 0) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
                return UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone);
#else
                return false;
#endif
            }
        }
        public void On() { if (on || !May) return; try { if (Microphone.devices.Length == 0) return; clip = Microphone.Start(null, true, 1, 16000); on = clip; pos = 0; quiet = .004f; t = 0; } catch (System.Exception e) { Debug.Log("Room Wars: microphone: " + e.Message); on = false; } }
        public void Off() { if (!on) return; on = false; Microphone.End(null); if (clip) Object.Destroy(clip); clip = null; }
        public void Stop() => Off();
        // 0 silent .. 1 loud. What the phone's own speaker plays is taken off
        public float Loud(float dt)
        {
            if (!Hears) return 0; t += dt; AudioListener.GetOutputData(outB, 0); float o = 0; foreach (var x in outB) o += x * x; mine = Mathf.Max(mine * Mathf.Exp(-dt * 5), Mathf.Sqrt(o / outB.Length)); int now = Microphone.GetPosition(null); if (now < 0) return 0; int n = (now - pos + clip.samples) % clip.samples; if (n < 640) return k; if (n > buf.Length) { pos = (now - buf.Length + clip.samples) % clip.samples; n = buf.Length; }
            clip.GetData(buf, pos); pos = now; float s = 0; for (int i = 0; i < n; i++) s += buf[i] * buf[i]; s = Mathf.Sqrt(s / n); quiet = s < quiet ? Mathf.Lerp(quiet, s, .3f) : Mathf.Lerp(quiet, s, .004f); if (t < .6f) { quiet = Mathf.Max(quiet, s * .6f); return 0; } float lim = Mathf.Max(.022f, quiet * 4.5f) + mine * .5f; k = Mathf.Clamp01(s / lim * .5f); return k;
        }
    }

    // The street has its own steps: no camera, no ARCore, light worked out beforehand, so it starts with a sharper picture than a fight in
    // your room, and on a strong phone with 90 or 120 pictures a second. When the phone cannot follow, first the beat gives way (120, 90, 60),
    // then the size of the picture; another day one step better is tried. A phone that gets hot goes back to 60 before it slows down by itself
    // cleaning up memory stops the game for a moment (up to a tenth of a second). During a match nothing is cleaned; it is done before, while you
    // are down, or on the last page
    public static class SdRest
    {
        static bool on; static long from; static float t; const long MB = 1048576; static long Most => System.Math.Min(160, SystemInfo.systemMemorySize / 40) * MB;
        public static void Begin() { if (Application.isEditor) return; try { System.GC.Collect(); from = System.GC.GetTotalMemory(false); UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Disabled; on = true; t = 0; } catch (System.Exception e) { on = false; Debug.Log("Room Wars: memory: " + e.Message); } }
        public static void Tick(bool free) { if (!on || (t += Time.unscaledDeltaTime) < .5f) return; t = 0; long used = System.GC.GetTotalMemory(false) - from; if (used < Most && !(free && used > Most / 3)) return; End(); Begin(); }
        public static void End() { if (!on) return; on = false; UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Enabled; }
    }
    public static class SdSmooth
    {
        static int Step { get => PlayerPrefs.GetInt("sd-step", -1); set => PlayerPrefs.SetInt("sd-step", value); } static int Cap { get => PlayerPrefs.GetInt("sd-rate-cap", 120); set => PlayerPrefs.SetInt("sd-rate-cap", value); }
        static float t, slow, quiet; static int n, w0, h0, w1, h1; static bool on, hot; static readonly float[] Size = { 1, .84f, .72f, .62f, .54f };
        // pictures a second: chosen in the controls, or by itself (0): from what the graphics chip can do
        static int Rate()
        {
            int c = SdKeys.Rate; if (c == 0) { if (Settings.Fps < 60) return 0; int g = AutoSmooth.Guess(SystemInfo.graphicsDeviceName); c = Mathf.Min(g <= 2 ? 120 : 60, Cap); } if (hot) c = 60; while (c > 60 && !Pace.Can(c)) c = c > 90 ? 90 : 60; return c;
        }
        public static void Begin()
        {
            held = false; on = !Application.isEditor; if (!on) return; if (h0 == 0) { w0 = Mathf.Max(Display.main.systemWidth, Display.main.systemHeight); h0 = Mathf.Min(Display.main.systemWidth, Display.main.systemHeight); } hot = false;
            // starts sharp. What was too much for this phone today is not tried again before tomorrow
            int first = Mathf.Clamp(AutoSmooth.Guess(SystemInfo.graphicsDeviceName) - 2, 0, 2); bool day = PlayerPrefs.GetInt("sd-day", 0) != System.DateTime.Now.DayOfYear; if (PlayerPrefs.GetInt("sd-kind", 0) != 3) { PlayerPrefs.SetInt("sd-kind", 3); Step = first; Bad = -1; Cap = 120; } screen = 0; told = false; if (day) Bad = -1; if (Step < 0) Step = first; else if (day && Step > first) Step--; else if (day && Cap < 120) Cap = Cap < 90 ? 90 : 120; secs = good = 0; changes = ""; PlayerPrefs.SetInt("sd-day", System.DateTime.Now.DayOfYear); Pace.High = Rate(); Pace.Set(); Apply(); quiet = 5; slow = 0; t = 0; n = 0;
        }
        public static void Again() { if (!on) return; hot = false; Cap = 120; Pace.High = Rate(); Pace.Set(); quiet = 3; slow = 0; t = 0; n = 0; }        // another beat was chosen
        // the speed test sets the size itself
        static bool held; public static void Hold(int s) { held = true; if (h0 > 0) { Screen.SetResolution(Mathf.RoundToInt(w0 * Size[s]), Mathf.RoundToInt(h0 * Size[s]), true); QualitySettings.antiAliasing = s >= 3 ? 0 : 2; } }
        static void Apply() { int s = Mathf.Clamp(Step + (Settings.Quality == 2 ? -1 : 0), 0, 4); float k = Size[s]; w1 = Mathf.RoundToInt(w0 * k); h1 = Mathf.RoundToInt(h0 * k); Screen.SetResolution(w1, h1, true); QualitySettings.antiAliasing = s >= 3 ? 0 : 2; SdStreet.Plain = s >= 4; QualitySettings.shadows = ShadowQuality.Disable; }
        public static void Tick(float dt, bool free)
        {
            if (!on || held || dt > .3f) return; if (quiet > 0) { quiet -= dt; return; } t += dt; n++; if (t < 1) return; float f = n / t; t = 0; n = 0; if (Pace.High > 60 && !hot && PhoneWork.HeatNow >= 3) { hot = true; Pace.High = 60; Pace.Set(); quiet = 3; slow = 0; Debug.Log("Room Wars: the phone is hot, 60 pictures a second"); return; }
            // what the screen really gives: with the battery saver on, many phones hold it at 60 whatever is asked. That is not a slow game, the picture stays sharp
            if (secs % 3 == 0) screen = Pace.Real; float want = Pace.Want; bool bound = screen > 20 && screen < want * .95f; if (bound) want = screen; if (!told && secs == 2) { told = true; if (bound && PhoneWork.Saver) Say?.Invoke("BATTERY SAVER HOLDS THE GAME AT " + Mathf.RoundToInt(screen) + "  \u00b7  SWITCH IT OFF FOR " + Pace.Want); }
            secs++; if (f >= want * .91f) good++; slow = f < want * .62f ? slow + 1 : 0; float share = good / (float)Mathf.Max(1, secs); bool awful = slow >= 6 || secs >= 15 && share < .3f;
            if (!awful && (secs < 12 || !free)) return;
            if (SdKeys.Rate == 0 && Pace.High > 60 && !bound && share < .6f && Step < 2) { Bad = Step; To(Step + 1, f); return; }        // first a little less sharp, then fewer pictures
            if (SdKeys.Rate == 0 && Pace.High > 60 && !bound && share < .6f) { Cap = Pace.High > 90 && Pace.Can(90) ? 90 : 60; Pace.High = Rate(); Pace.Set(); Fresh(3); Debug.Log("Room Wars: street beat " + Pace.High); return; }
            // the size of the picture changes only while you are down (it takes a tenth of a second), or when it is really slow
            if ((awful || share < .5f) && Step < 4) { Bad = Step; To(Step + 1, f); } else if (share > .85f && Step > 0 && Step - 1 > Bad) To(Step - 1, f);
        }
        static float screen; static bool told; public static System.Action<string> Say; static int secs, good; static string changes = ""; static int Bad { get => PlayerPrefs.GetInt("sd-bad", -1); set => PlayerPrefs.SetInt("sd-bad", value); }
        static void Fresh(float q) { slow = 0; quiet = q; secs = good = 0; t = 0; n = 0; PlayerPrefs.Save(); }
        static void To(int s, float f) { changes += (changes.Length > 0 ? ", " : " changed: ") + Step + " to " + s + " at " + f.ToString("0"); Debug.Log("Room Wars: street step " + Step + " to " + s + " (" + f.ToString("0") + " fps)"); Step = s; Fresh(3); Apply(); }
        public static void End() { SdRest.End(); if (!on) return; on = false; Pace.High = 0; Settings.Apply(); if (AutoSmooth.I) AutoSmooth.I.Refresh(); }
        static string Tried => changes;
        public static string Info => "street step " + Step + " (" + w1 + "x" + h1 + ")" + Tried + ", " + (Pace.High > 0 ? Pace.High : Settings.Fps) + " a second" + (SdKeys.Rate == 0 ? " by itself" : " chosen") + (screen > 0 && screen < Pace.Want * .95f ? ", the screen gives " + screen.ToString("0") : "") + (hot ? ", the phone was hot" : "");
    }
}
