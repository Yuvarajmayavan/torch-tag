// Runs a mission: words and stage directions one after another, robots, goals, what is said when, and what comes after the
// last shot: a question in the room, a film, the result.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public static partial class Story
    {
        /* ---------- progress ---------- */
        public static int Stars(int i) => PlayerPrefs.GetInt("rw-st-" + i, 0);
        public static bool Open(int i) => i == 0 || Stars(i - 1) > 0;
        public static int Total { get { int n = 0; for (int i = 0; i < All.Length; i++) n += Stars(i); return n; } }
        public static int NextUp { get { for (int i = 0; i < All.Length; i++) if (Stars(i) == 0) return i; return All.Length - 1; } }
        public static bool Finished => Stars(All.Length - 1) > 0;
        // what the player answered: 0 not yet, 1 the first, 2 the second
        public static int Answer(string id) => PlayerPrefs.GetInt("rw-ch-" + id, 0);
        static bool Fits(Line l) { if (l.need == null) return true; int a = Answer(l.need); return (a == 0 ? 1 : a) == l.ans; }
        // the new story starts at its beginning, once. Levels, coins, guns and best scores stay
        public static void Fresh() { if (PlayerPrefs.GetInt("rw-story-v", 0) >= 2) return; for (int i = 0; i < All.Length; i++) PlayerPrefs.DeleteKey("rw-st-" + i); foreach (var k in new[] { "offer", "plan", "end", "who", "major", "whose" }) PlayerPrefs.DeleteKey("rw-ch-" + k); PlayerPrefs.DeleteKey("rw-intro"); PlayerPrefs.SetInt("rw-story-v", 2); PlayerPrefs.Save(); }
        public static readonly string[] Films = { "opening", "interval", "wait", "last" }, FilmNames = { "THE OPENING", "INTERVAL", "WAIT FOR ME", "THE MORNING" }; static readonly int[] filmAfter = { -1, 5, 7, 11 };
        public static bool FilmOpen(int i) => filmAfter[i] < 0 || Stars(filmAfter[i]) > 0;

        /* ---------- the running mission ---------- */
        public static bool On { get; private set; } public static int Index { get; private set; } public static Mission Now => All[Index];
        public static float Progress01 { get; private set; } public static string Status { get; private set; } = "";
        public static bool Scene { get; private set; } public static bool HoldFire { get; private set; }        // Scene: words and bars instead of the fight's display
        static Game g; static float t, tDone, spawnT, talkT, hurt, held, coreT; static int done, spawned, bosses, extra; static bool over, holoGone, going, waiting, still; static bool[] cued; static List<Action> steps; static int step;
        static readonly List<Line> radio = new List<Line>(); static readonly List<Gate> gates = new List<Gate>(); static readonly List<Core> cores = new List<Core>(); static Circle circle; static Enemy behind, boss; class Soon { public float t; public Action a; } static readonly List<Soon> soon = new List<Soon>();
        static void Later(float after, Action a) => soon.Add(new Soon { t = after, a = a });

        public static void Pick(int i) { Index = Mathf.Clamp(i, 0, All.Length - 1); }
        public static void Arm(Game game) { g = game; On = true; over = false; }
        public static void Off()
        {
            bool was = On; On = false; Clear(); radio.Clear(); soon.Clear(); Scene = HoldFire = waiting = false; steps = null; Hologram.End(true); Door7.End(); Squad.End(); Souls.End(); Vedha3D.End(); Leaf.End(); RoomShade.Off(); if (Voice.I) { Voice.I.Stop(); Voice.I.Place = null; } if (Sfx.I) Sfx.I.Ambient(null, 0); if (was && g) { g.Hud.AllRed(0); g.Hud.FilmCardOff(); g.Hud.FilmEnd(); g.WarmLight(0); }
        }
        // the face beside a mission's briefing, and the last words of a mission for the result screen
        public static int FaceOf(int i) { foreach (var l in All[i].talk) if (l.act == null && l.who != 4) return l.who; return 0; }
        public static Line Quote() { if (Index == 11) return new Line(2, "Filter coffee. Hot sweets. Happy Deepavali, Seven. Have you eaten?"); Line q = null; foreach (var l in Now.end) if (l.act == null && Fits(l)) q = l; return q ?? new Line(0, ""); }
        // who speaks in this mission, so their faces are ready
        public static IEnumerable<int> Cast(int i) { var m = All[i]; foreach (var l in m.talk) if (l.act == null) yield return l.who; if (m.cues != null) foreach (var c in m.cues) foreach (var l in c.say) if (l.act == null) yield return l.who; foreach (var l in m.end) if (l.act == null) yield return l.who; }
#if UNITY_EDITOR
        public static float CheckHurt => hurt; public static void CheckAll() { for (int i = 0; i < All.Length; i++) PlayerPrefs.SetInt("rw-st-" + i, 1); }
        public static void CheckOn(Game game, string status, float k) { g = game; On = true; Status = status; Progress01 = k; }
        public static string CheckLine = "", CheckAct = ""; public static bool CheckShotWanted => waiting; public static Enemy CheckBoss => boss; public static bool CheckOver => over; public static int CheckLeft => radio.Count; public static List<Line> CheckRadio => radio; public static Circle CheckCircle => circle; public static List<Core> CheckCores => cores;
#endif
        static void Clear()
        {
            foreach (var x in gates) if (x) UnityEngine.Object.Destroy(x.gameObject); gates.Clear();
            foreach (var x in cores) if (x) UnityEngine.Object.Destroy(x.gameObject); cores.Clear();
            if (circle) UnityEngine.Object.Destroy(circle.gameObject); circle = null;
        }
        // the floor is known, the mission starts
        public static void Begin()
        {
            holoGone = false; Clear(); radio.Clear(); soon.Clear(); t = tDone = 0; done = spawned = bosses = extra = 0; hurt = 0; over = Scene = HoldFire = waiting = still = red = false; behind = boss = null; steps = null; step = 0; talkT = .8f; spawnT = 1; held = 0; coreT = -1; Progress01 = 0; Status = ""; var m = Now; cued = new bool[m.cues != null ? m.cues.Length : 0]; radio.AddRange(m.talk); going = true; foreach (var l in m.talk) if (l.act == "go") going = false;
            // the first mission of a chapter, and the last one, begin like a film: bars and words, no gun, no display, until robots come
            Hologram.Make(g, m); if (Voice.I) Voice.I.Place = VoiceAt; bool slow = m.talk[0].act == "chapter" || m.goal == Goal.Boss || Index == 10; look = 0; RoomShade.Off(); if (!slow) g.Hud.Banner(m.title, m.place, 3.4f); else SceneOn(); if (Index == 0) RoomShade.Party(true);
            if (Index > 0) { Door7.Stand(g, true, slow ? 0 : 12); if (Index == 11 || Index == 10) { Door7.I?.Paints(Door7.Gold, 9); Door7.I?.Sleepers(0); } else if (Index >= 4) Door7.I?.Paints(new Color(1, .32f, .10f), 9); }
            if (Sfx.I) { Sfx.I.Ambient(Index < 4 ? "crackers_loop" : Index == 11 ? "night_loop" : "night_loop", Index < 4 ? .30f : .22f); Sfx.I.Music(slow ? "none" : m.music); }
            float turn = UnityEngine.Random.Range(-20f, 20f); if (m.goal == Goal.Gates && Door7.I) turn = 60;          // the first gate does not stand in the door
            if (m.goal == Goal.Gates) for (int i = 0; i < m.count; i++) { var x = Gate.Make(g, Spot(turn + i * 360f / m.count, 2.6f, 4.2f), 210 + m.level * 40); x.wait = 2 + i * .7f; gates.Add(x); }
            if (m.goal == Goal.Cores) AddCore(UnityEngine.Random.Range(-60f, -25f));
            if (m.goal == Goal.Uplink) circle = Circle.Make(g, Spot(0, 1.1f, 1.6f));
        }
        static void AddCore(float ang) { cores.Add(Core.Make(g, Spot(ang, 1.5f, 2.9f))); }
        // a place on the floor in some direction, inside the room as far as the phone knows it
        static Vector3 Spot(float ang, float near, float far)
        {
            var eye = g.Cam.transform.position; var f = g.Cam.transform.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; Vector3 d = f, p = eye; for (int i = 0; i < 6; i++)
            {
                d = Quaternion.Euler(0, ang + i * 24, 0) * f.normalized; float r = UnityEngine.Random.Range(near, far), room = g.floor.RoomDistance(eye, d); if (room < float.MaxValue) r = Mathf.Min(r, Mathf.Max(.9f, room - .5f)); p = eye + d * r; p.y = g.floor.Y; if (!Door7.I) break; var q = p - Door7.I.Foot; q.y = 0; if (q.magnitude > 1.15f && !Door7.Hides(eye, d, r)) break;
            }
            return p;
        }

        // where to look: gates and cores
        // the place where the story happens now: a golden arrow points there while the player looks somewhere else
        static float look; public static Vector3? LookAt
        {
            get
            {
                if (!On || !g || g.Hud.Asking && Index == 11) return null; if (boss != null && over && boss.Kneeling && !boss.gone) return Leaf.On ? Leaf.At : boss.Pos + Vector3.up; if (Leaf.On) return Leaf.At; if (Vedha3D.On) return Vedha3D.At; if (Souls.First is Vector3 p) return p; return Door7.I && Door7.I.Here && (look > 0 || Scene) ? Door7.I.Mid : (Vector3?)null;
            }
        }
        static readonly List<Vector3> marks = new List<Vector3>();
        public static List<Vector3> Marks()
        {
            marks.Clear(); if (!On || over && !waiting) return marks; if (waiting) { if (boss != null) marks.Add(boss.CoreAt); return marks; }
            foreach (var x in gates) if (x && x.Alive && x.wait <= 0) marks.Add(x.transform.position + Vector3.up * .9f); foreach (var c in cores) if (c) marks.Add(c.Top); if (circle && Now.goal == Goal.Uplink && !circle.Inside(g.Cam.transform.position)) marks.Add(circle.transform.position); return marks;
        }
        public static bool Talking => On && (radio.Count > 0 || talkT > .25f);
        // robots behind the player are announced by the crew, but the first time somebody else does it
        public static bool Hush(string kind) => On && kind == "behind" && Index == 0 && cued.Length > 0 && !cued[0]; public static void Hurt(float dmg) { hurt += dmg; }
        public static bool VedhaRed => Film.On && Film.I.Name == "opening" ? false : Told(3) || Film.On || On && (Index == 3 || Index == 2 && red); static bool red;
        // a scene the player already knows: a tap goes on to the next words
        public static void NextLine() { if (!On || !Scene || waiting || Stars(Index) == 0 || radio.Count == 0 || talkT < .3f) return; talkT = .05f; if (Voice.I) Voice.I.Stop(); }

        // where a voice comes from: robots, people who stand in the room, or somewhere around the player (Vedha has no body)
        static Vector3? VoiceAt(int who)
        {
            if (!On || !g) return null; if (Squad.Mouth(who, out var p)) return p; if (who == 9) return Souls.First; if (who != 4) return null; if (boss != null && over && boss.Kneeling && !boss.gone) return boss.CoreAt; if (behind != null && behind.alive) return behind.HeadTop; var c = g.Cam.transform; float a = Time.time * 34; return c.position + Quaternion.Euler(0, a, 0) * Vector3.forward * 1.3f + Vector3.up * .15f;
        }

        public static void Tick(float dt)
        {
            if (!On || g == null) return; t += dt; look -= dt; var m = Now; for (int i = soon.Count - 1; i >= 0; i--) { soon[i].t -= dt; if (soon[i].t <= 0) { var a = soon[i].a; soon.RemoveAt(i); a(); if (!On) return; } }
            if (Scene) g.Hud.FilmFrame(dt, still ? Mathf.Clamp01(stillT += dt * .9f) : 0, 0); talkT -= dt; if (waiting) { if (boss == null || !boss.Kneeling || (waitT -= dt) <= 0) ShotDone(); return; }
            while (radio.Count > 0 && talkT <= 0) { var l = radio[0]; radio.RemoveAt(0); if (!Fits(l)) continue; if (l.act != null) { float w = Act(l); if (!On) return; talkT = l.wait > 0 ? l.wait : w; if (waiting) return; } else { float len = Speak(l); talkT = len + (Scene ? .38f : .22f); } }
            if (spawned > 0 && !holoGone) { holoGone = true; Hologram.End(); } if (over) { if (radio.Count == 0 && talkT <= .1f && steps != null) Advance(); return; }

            // robots keep coming, up to what the mission allows at once
            if (!going) spawnT = Mathf.Max(spawnT, .5f); else if (spawned == 0 && radio.Count > 0 && t < 90 && m.talk[m.talk.Length - 1].act == "go") spawnT = Mathf.Max(spawnT, .5f); spawnT -= dt; bool more = held <= 0 && (m.goal != Goal.Clear || done + g.EnemyCount < m.count);          // a wasp that blew itself up is replaced
            if (more && spawnT <= 0 && g.EnemyCount < Mathf.Min(m.alive, 2 + (int)(t / 14)) + extra) Send(m);
            switch (m.goal)
            {
                case Goal.Clear: Progress01 = done / (float)m.count; Status = "DESTROY ROBOTS  " + done + " / " + m.count; if (done >= m.count) Won(dt); break;
                case Goal.Gates: { int left = 0; foreach (var x in gates) if (x && x.Alive) left++; done = m.count - left; Progress01 = 1 - left / (float)m.count; Status = "CLOSE THE GATES  " + done + " / " + m.count; if (left == 0) Won(dt); break; }
                case Goal.Cores: Progress01 = done / (float)m.count; Status = "WALK TO THE CORES  " + done + " / " + m.count; if (coreT > 0) { coreT -= dt; if (radio.Count == 0 && talkT < .5f) coreT = Mathf.Min(coreT, .3f); if (coreT <= 0) AddCore(UnityEngine.Random.Range(60f, 300f)); } if (done >= m.count) Won(dt); break;
                case Goal.Uplink:
                    if (circle) { bool inside = circle.Inside(g.Cam.transform.position); if (inside && t > 3 && going) circle.k += dt / m.time; Progress01 = Mathf.Clamp01(circle.k); circle.Show(inside); Status = inside ? "HOLD THE CIRCLE  " + Mathf.RoundToInt(Progress01 * 100) + "%" : "GET BACK IN THE CIRCLE"; }
                    if (Progress01 >= 1) Won(dt); break;
                case Goal.Boss:
                {
                    float hp = 0, max = 0; int live = 0; foreach (var e in g.Enemies) if (e.T.boss) { max += e.max; if (e.alive) { live++; hp += Mathf.Max(0, e.hp); if (e.T.kneels) boss = e; } }
                    Progress01 = Mathf.Clamp01((done + (max > 0 && live > 0 ? 1 - hp / max : 0)) / m.count); Status = m.count > 1 ? "DEFEAT THE WARDENS  " + done + " / " + m.count : "DEFEAT " + (m.robots[0] == Warden ? "THE WARDEN" : "VEDHALAM"); if (done >= m.count) { if (Index == 11) Finish(); else Won(dt); } break;
                }
            }
            if (!over) Cues();
        }
        static void Send(Mission m)
        {
            RobotType type; bool big = m.goal == Goal.Boss && bosses < m.count && (bosses == 0 || done > 0 || t > 60); if (big) { type = m.robots[bosses]; bosses++; } else { int skip = m.goal == Goal.Boss ? m.count : 0; type = m.robots[skip + (spawned * 7 + UnityEngine.Random.Range(0, 2)) % (m.robots.Length - skip)]; } if (extra > 0 && !big && UnityEngine.Random.value < .6f) type = Hunter;
            Gate from = null; if (m.goal == Goal.Gates) { var live = gates.FindAll(x => x && x.Alive && x.wait <= 0); if (live.Count > 0) from = live[UnityEngine.Random.Range(0, live.Count)]; } var door = Door7.I; bool out_ = door && door.Open && door.OpenK > .5f && !from && (spawned == 0 || big || UnityEngine.Random.value < .42f);
            // the third robot of the first night comes from behind, and somebody warns you
            if (Index == 0 && done >= 2 && behind == null && cued.Length > 0 && !cued[0]) { behind = g.SpawnTurn(TT.Walker, UnityEngine.Random.Range(150f, 210f)); spawned++; spawnT = 3.4f; return; }
            if (from) { g.SpawnFrom(type, from.transform.position); from.Pulse(); } else if (out_) g.SpawnFrom(type, door.Foot - door.In * .25f); else g.StorySpawn(type); spawned++; spawnT = m.goal == Goal.Boss ? 5.5f : Mathf.Max(1.5f, 2.7f - m.level * .2f);
        }
        static void Cues()
        {
            var m = Now; if (m.cues == null) return; for (int i = 0; i < m.cues.Length; i++)
            {
                if (cued[i]) continue; var c = m.cues[i]; bool now = false; switch (c.at)
                {
                    case At.Share: now = Progress01 >= c.v; break; case At.Done: now = done >= c.v; break; case At.Seconds: now = t >= c.v; break;
                    // only true words: it is said while the robot really stands behind the player
                    case At.Behind: if (behind != null && !behind.alive && done >= 5) { cued[i] = true; behind = null; break; } if (behind != null && behind.alive && !behind.InWarp && !Talking) { var f = g.Cam.transform.forward; f.y = 0; var d = behind.Pos - g.Cam.transform.position; d.y = 0; now = Vector3.Angle(f, d) > 105; } break;
                }
                if (!now) continue; cued[i] = true; if (radio.Count > 0 && c.at != At.Behind) radio.RemoveAll(l => l.act == "silence"); radio.AddRange(c.say); if (c.at == At.Behind) talkT = 0;
            }
        }
        static float Speak(Line l)
        {
#if UNITY_EDITOR
            CheckLine = Names[l.who] + ": " + l.text;
#endif
            float len; if (Scene) { float v = Voice.I ? Voice.I.Say(l.who, l.text) : 0; len = v > 0 ? v + .1f : 1.5f + l.text.Length * .047f; g.Hud.FilmWords(Names[l.who], l.text, l.who); } else len = g.Hud.Speak(l); Squad.Speaks(l.who, len); if (!over && spawned == 0 && !Squad.Has(l.who)) Hologram.Say(l.who, len); return len;
        }
        public static void Killed(Enemy e) { if (!On || over) return; if (Now.goal == Goal.Clear || (Now.goal == Goal.Boss && e.T.boss)) done++; }
        public static void Knelt(Enemy e) { if (!On || over) return; boss = e; done++; }
        public static void GotCore(Core c) { if (over) return; done++; cores.Remove(c); if (done < Now.count) coreT = 12; }

        /* ---------- the fight is won: what follows ---------- */
        // the goal is reached, but whoever speaks may finish first
        static void Won(float dt) { if ((radio.Count > 0 || talkT > .2f) && held < 14) { held += Mathf.Max(dt, .001f); return; } Finish(); }
        static void Finish()
        {
            var m = Now; over = true; tDone = t - held; Progress01 = 1; radio.Clear(); radio.AddRange(m.end); talkT = Mathf.Max(talkT, 1.2f); step = 0; steps = new List<Action>(); g.StoryStand(); if (Index != 11) { g.Hud.Banner("ROOM CLEAR", m.title, 2.6f); Sfx.I.Play("waveclear", 1); if (Sfx.I && Index != 2) Sfx.I.Music("calm"); RoomShade.Want(.42f, 3); } Clear();
            if (m.film == "wait") { steps.Add(() => Play("wait")); steps.Add(() => Ask(false)); steps.Add(() => Play(Answer("major") == 2 ? "forgive" : "punish")); }
            else { if (m.choice != null) { steps.Add(() => Ask(true)); steps.Add(() => { radio.AddRange(Answer(m.choice.id) == 2 ? m.choice.rb : m.choice.ra); talkT = .4f; }); } if (m.film != null) steps.Add(() => Play(m.film)); }
            steps.Add(Win);
        }
        static void Advance() { if (steps == null || step >= steps.Count) return; var a = steps[step++]; talkT = .2f; a(); }
        static void Play(string film) { var s = steps; steps = null; SceneOff(); RoomShade.Off(); g.WarmLight(0); Squad.End(); Souls.End(); Leaf.End(); Vedha3D.End(); Door7.End(); boss = behind = null; Hologram.End(true); if (Voice.I) Voice.I.Place = null; if (Sfx.I) Sfx.I.Ambient(null, 0); Film.Play(g, film, () => { if (!On) return; steps = s; Advance(); }); }
        static void Ask(bool room) { var s = steps; steps = null; var q = Now.choice; if (room) { SceneOn(); RoomShade.Want(.80f, 1.4f); if (Door7.I) Door7.I.Hush(Index == 11 ? .45f : 1); if (Index != 11) Vedha3D.Make(g); } g.Hud.Ask(q, room, k => { if (!On) return; Vedha3D.End(); if (Door7.I) Door7.I.Hush(0); if (room) { Scene = false; SceneOn(); } steps = s; Advance(); }); }
        // the player went down: nobody goes on talking, and the room is empty again
        public static void Fallen() { radio.Clear(); soon.Clear(); steps = null; over = true; waiting = false; Hologram.End(true); Door7.End(); Squad.End(); Souls.End(); Leaf.End(); RoomShade.Want(0, .6f); Clear(); g.Hud.AllRed(0); if (Sfx.I) Sfx.I.Ambient(null, 0); if (Voice.I) Voice.I.Place = null; }
        public static void SceneOn() { if (Scene) return; Scene = true; g.NoDrink(); g.Hud.Show("film"); g.Hud.FilmStart(); RoomShade.Want(.64f); } static void SceneOff() { if (!Scene) return; Scene = false; g.Hud.FilmEnd(); RoomShade.Party(false); RoomShade.Want(0, 1.2f); }
        static void Win()
        {
            SceneOff(); int talk = 0; foreach (var l in Now.talk) if (l.act == null) talk++; int s = 1 + (tDone <= Now.par + talk * 3 ? 1 : 0) + (hurt < TT.MaxHp * .5f ? 1 : 0); bool first = Stars(Index) == 0, was = Finished; if (s > Stars(Index)) PlayerPrefs.SetInt("rw-st-" + Index, s); PlayerPrefs.Save(); steps = null; Door7.End(); Squad.End(); Souls.End(); Leaf.End(); RoomShade.Off(); g.WarmLight(0); if (Sfx.I) Sfx.I.Ambient(null, 0); if (Voice.I) Voice.I.Place = null;
            g.StoryWon(s, first, tDone, !was && Index == All.Length - 1);
        }
        public static int MissionXp(bool first) => first ? Now.xp : Now.xp / 4; public static int MissionCoins(bool first) => first ? Now.coins : Now.coins / 5;

        /* ---------- stage directions ---------- */
        static float waitT, stillT; static string Clock => Now.place.Substring(Now.place.Length - 5);
        static void Wait(float seconds) { waiting = true; waitT = seconds; }
        // the giant falls on its knees, and behind it the seventh door grows out of the floor again
        static void BeforeTheDoor()
        {
            if (boss == null) return; var eye = g.Cam.transform.position; var d = boss.Pos - eye; d.y = 0; float dist = d.magnitude; if (dist < .1f) { d = g.Cam.transform.forward; d.y = 0; } d.Normalize(); float room = g.floor.RoomDistance(eye, d), r = Mathf.Clamp(dist, 2.5f, 3.2f), back = Mathf.Min(r + 1.75f, room < 1e6f ? Mathf.Max(room - .14f, 3.4f) : 9); r = Mathf.Min(r, back - 1.45f);
            var at = eye + d * r; at.y = g.floor.Y; var foot = eye + d * back; foot.y = g.floor.Y; boss.KneelAt(at); if (Door7.I) Door7.I.Leave(.5f); Later(.8f, () => { if (!Door7.I) Door7.Stand(g, false); Door7.Move(foot, d); Door7.I?.Sleepers(0); Door7.I?.Arrive(2.6f); });
        }
        static void ShotDone() { waiting = false; HoldFire = true; if (boss != null) boss.LightsOut(g); if (Sfx.I) Sfx.I.Ambient(null, 0); SceneOn(); talkT = .3f; }
        // the last shot: only the small lamp in its chest counts
        public static bool Wanted(Enemy e) => waiting && e == boss; public static void LastShot() { if (waiting) ShotDone(); }
        static float Act(Line l)
        {
#if UNITY_EDITOR
            CheckAct = l.act + (l.act == "open" || l.act == "silence" ? " " + radio.Count : "");
#endif
            var d = Door7.I; var s = Sfx.I; switch (l.act)
            {
                case "chapter": RoomShade.Want(.84f, .22f); Later(2.5f, () => { if (Scene) RoomShade.Want(.64f, 1.2f); }); g.Hud.FilmCard(Chapters[Now.chapter], "CHAPTER " + (Now.chapter == 0 ? "ONE" : Now.chapter == 1 ? "TWO" : "THREE") + "   ·   " + (Now.chapter == 2 ? "SUNRISE IN 2 H 25 MIN" : Clock), null, 3.2f); s.Play("chapter", .9f); return 2.6f;
                case "go": if (!going) { going = true; spawnT = .4f; s.Music(Now.music); if (Index == 11) { Later(7.5f, () => { if (Door7.I && !over) Door7.I.Swing(false, true); }); Later(9f, () => { if (Door7.I && !over) Door7.I.Leave(2); }); } if (Scene) { SceneOff(); g.Hud.Show("play"); g.Hud.Banner(Now.title, Now.place, 3.4f); s.Play("start", .8f); } } return 0;
                case "door": look = 6; Door7.Stand(g, false)?.Arrive(l.wait); return 2.4f;
                case "knock": look = 5; if (d) d.Knock(3, .85f); return 3;
                case "open": look = 4; if (d) { d.Bright(1.15f); d.Swing(true); } return .4f;
                case "shut": if (d) d.Swing(false, true); return .8f;
                case "hush": s.Music("none"); if (over && !Scene) RoomShade.Want(.60f, 1.6f); return .5f;
                case "silence": return .5f;
                case "red": red = true; look = 6; RoomShade.Want(.90f, .16f, RoomShade.Red); g.Hud.AllRed(6.5f); if (d) { d.Paints(Door7.RedLight, 6); d.Bright(2.2f); d.Swing(true); } s.Play("film_hit", 1); TT.Vibrate(160); s.Ambient(null, 0); return 1.2f;
                case "stillness": still = true; stillT = 0; s.Ambient(null, 0); s.Play("power_out", .9f); s.Music("none"); if (d) d.Bright(0); return 2.2f;
                case "taps": look = 0; for (int i = 0; i < 3; i++) Later(.25f + i * .40f, () => { s.Play("tap3", .95f); TT.Vibrate(28); }); g.Hud.RadioNoise(1.8f); return 2.2f;
                case "dead": RoomShade.Want(.78f, .25f); s.Play("static", .9f); g.Hud.RadioNoise(1.4f); g.Hud.RadioOff(); return 1.6f;
                case "click": RoomShade.Want(.78f, .25f); s.Play("click", 1); g.Hud.RadioOff(); s.Music("none"); return 1.8f;
                case "auto": s.Play("auto_ride", .55f); return .4f;
                case "gold": look = 8; RoomShade.Want(.62f, 1.2f); if (d) { d.Paints(Door7.Gold, 1.1f); d.Bright(1.5f, .35f); d.Swing(true); s.PlayAt("door_gold", d.Mid, 1); } TT.Vibrate(90); return 1.4f;
                case "golden": look = 8; if (d) { d.Paints(Door7.Gold, 9); d.Sleepers(0); d.Bright(1.35f); d.Swing(true); s.PlayAt("door_gold", d.Mid, .7f); } return .6f;
                case "souls": look = 12; HoldFire = true; RoomShade.Want(.76f, 2.2f); Souls.Begin(g, d, 18); if (d) d.Bright(1.35f, 0); return .7f;
                case "count": if (Souls.Passed < 15 && Souls.Age < 26) { radio.Insert(0, l); return .15f; } return .05f;
                case "holders": look = 7; if (Answer("major") == 2) Squad.Hold(g, d, "major"); else Squad.Hold(g, d, "arjun", "ghost"); return .9f;
                case "rescue": look = 6; RoomShade.Want(.62f, .8f); Squad.Rescue(d); Later(1.2f, () => { if (d) { d.Bright(1); d.Swing(false, true); } }); return 2.1f;
                case "veil": if (boss != null) boss.Veil(g); return .2f;
                case "squad": s.PlayAt("door_burst", g.Cam.transform.position - g.Cam.transform.forward * 3, 1); for (int i = 0; i < 6; i++) { int k = i; Later(i * .19f, () => s.PlayAt("step" + (k % 2 + 1), g.Cam.transform.position - g.Cam.transform.forward * 2.4f, .9f)); } Squad.Arrive(g, boss, Answer("major") == 2); return 1.5f;
                case "volley": Squad.Volley(); return .8f;
                case "unveil": Squad.Volley(); if (boss != null) boss.Unveil(g); TT.Vibrate(120); return 1.2f;
                case "hunters": extra = 2; spawnT = 0; return .3f;
                case "kneel": SceneOn(); RoomShade.Want(.72f, 1.8f); HoldFire = true; BeforeTheDoor(); Squad.AtEase(); s.Music("film_kneel"); Later(1.4f, () => s.Play("robot_kneel", 1)); return 3;
                case "cover": Squad.Do("major", Answer("major") == 2 ? "face" : "phone"); return 2.2f;
                case "lastshot": SceneOff(); g.Hud.Show("play"); g.Hud.Banner("FINISH THE TALE", "ONE SHOT", 3.2f); Status = "THE SMALL LAMP IN ITS CHEST"; HoldFire = false; RoomShade.Want(.62f, .5f); Wait(24); return 0;
                case "sunrise": g.WarmLight(1); RoomShade.Want(0, 6); s.Music("film_dawn"); s.Ambient("crackers_loop", .42f); Squad.Smile(); return 2;
                case "leaf": Leaf.Grow(g); s.Play("leaf", .8f); return 6.5f;
                case "goldopen": if (d) { d.Paints(Door7.Gold, 1.6f); d.Bright(1.5f, .2f); d.Leaves(1); d.Sleepers(0); d.Swing(true); s.PlayAt("door_gold", d.Mid, 1); } return 1.8f;
                case "stand": if (boss != null) boss.Rise(); s.Play("robot_kneel", .8f, 1.15f); return 2.6f;
                case "gohome": if (boss != null && d && !boss.gone && boss.GoHome(g, d)) { radio.Insert(0, l); return .1f; } if (d) d.Swing(false); return .5f;
            }
            return .1f;
        }
    }
}
