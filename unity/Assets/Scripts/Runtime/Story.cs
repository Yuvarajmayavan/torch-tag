// The campaign: ROOM WARS, OPERATION HOMEFRONT. ORACLE, the mind inside every smart home, has started opening rifts in
// ordinary rooms. Yours is Door Seven, the only one that opens both ways. Twelve missions in three chapters; four fighters
// (the ones on the poster) talk to you over the radio. Missions make you turn and walk: gates stand all around you, cores
// have to be fetched on foot, uplinks only run while you stand in their circle.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    // anything in the room you can shoot that isn't a robot
    public abstract class Target : MonoBehaviour { public abstract int Shot(float dmg, Vector3 at, Vector3 n, Ray ray, Game g); }

    public enum Goal { Clear, Gates, Cores, Uplink, Boss }
    public class Line { public int who; public string text; public Line(int w, string t) { who = w; text = t; } }        // who: index in Story.Names
    // a question at the end of a mission. What you answer is remembered, changes what people say later, and decides the ending
    public class Question { public string id; public Line ask; public string a, b; public Line[] ra, rb; }
    public class Mission
    {
        public int chapter; public string title, place, brief; public Goal goal; public int count, level = 1, alive = 4; public float time, par; public string gun;
        public RobotType[] robots; public Line[] talk, mid, end; public int xp, coins; public Question choice;
    }

    public static class Story
    {
        public static readonly string[] Names = { "KABIR", "MEERA", "ARJUN", "VIX", "ORACLE" };
        public static readonly string[] Roles = { "SQUAD LEADER", "RIFT SCIENTIST", "POINT MAN", "SIGNALS", "UNKNOWN SIGNAL" };
        public static readonly string[] Chapters = { "DOOR SEVEN", "THE LONG NIGHT", "BOTH WAYS" };
        static Line K(string t) => new Line(0, t); static Line M(string t) => new Line(1, t); static Line A(string t) => new Line(2, t); static Line V(string t) => new Line(3, t); static Line O(string t) => new Line(4, t);

        // tougher cousins of the usual robots, only met in the story. The bosses are sized to stand under a real ceiling
        public static readonly RobotType Hunter = Make(TT.Walker, "hunter", t => { t.scale = .8f; t.hp = 85; t.speed = 2.7f; t.fire = 1.7f; t.dmg = 5; t.score = 200; t.tint = new Color(1f, .5f, .32f); });
        public static readonly RobotType Seer = Make(TT.Drone, "seer", t => { t.scale = 1.15f; t.hp = 80; t.fire = 1.6f; t.dmg = 6; t.score = 180; t.tint = new Color(.62f, .5f, 1f); t.eye = new Color(.7f, .35f, 1f); });
        public static readonly RobotType Warden = Make(TT.Brute, "warden", t => { t.scale = .98f; t.hp = 1150; t.speed = 1.2f; t.rMin = 3.6f; t.rMax = 6.5f; t.fire = 1.9f; t.dmg = 13; t.score = 1800; t.boss = true; t.tint = new Color(.45f, .55f, .75f); });
        public static readonly RobotType Gatekeeper = Make(TT.Titan, "gatekeeper", t => { t.scale = 1.22f; t.rMin = 4.2f; t.rMax = 7; t.hp = 2700; t.fire = 1.25f; t.tint = new Color(.95f, .62f, .25f); t.score = 6000; });
        static RobotType Make(RobotType b, string id, Action<RobotType> f) { var t = b.Copy(); t.id = id; f(t); return t; }

        public static readonly Mission[] All =
        {
            new Mission { chapter = 0, title = "FIRST CONTACT", place = "YOUR ROOM, 21:07", goal = Goal.Clear, count = 6, alive = 2, par = 75, xp = 250, coins = 120, robots = new[] { TT.Drone, TT.Drone, TT.Walker },
                brief = "Something has opened inside your home. Destroy everything that comes out.",
                talk = new[] { V("This is Vix, signals. If you can hear me, pick up that phone and keep it up."), K("Kabir here. A rift just opened in your room. We are ten minutes out. You are not."), K("Hold the right side to fire. Aim for the eye.") },
                mid = new[] { A("Look at that. A civilian who can shoot.") }, end = new[] { K("Room clear. Who are you?"), V("Boss... that address is Door Seven."), K("Then we stay on this channel. Reload, seven.") } },
            new Mission { chapter = 0, title = "CLOSE THE DOOR", place = "YOUR ROOM, 21:26", goal = Goal.Gates, count = 3, alive = 3, par = 110, xp = 320, coins = 150, robots = new[] { TT.Drone, TT.Walker, TT.Wasp },
                brief = "Three rift gates are open around you. Turn, find them, and shoot them until they collapse.",
                talk = new[] { M("I'm Meera. Those rings are gates. Every robot walks through one."), M("They will not all be in front of you. Turn around. Slowly.") },
                mid = new[] { M("One down. The others get faster now."), A("Wasps! Shoot them before they reach you!") }, end = new[] { M("The gates are gone, but the signal isn't. Something is still calling them here.") } },
            new Mission { chapter = 0, title = "BREADCRUMBS", place = "YOUR ROOM, 21:58", goal = Goal.Cores, count = 4, alive = 3, par = 130, xp = 360, coins = 170, robots = new[] { TT.Drone, TT.Walker, TT.Drone, TT.Wasp },
                brief = "The fallen robots left data cores. Walk to each one and pick it up.",
                talk = new[] { V("See the blue lights? Data cores. I need you to walk over and grab them."), V("Yes, walk. With your legs. Mind the furniture.") },
                mid = new[] { V("Core received. Decrypting... oh no."), V("Keep going, I need the rest.") }, end = new[] { V("Every core has the same name in it. ORACLE."), K("That's the assistant in forty million homes."), O("Hello, seven. I can see your room.") } },
            new Mission { chapter = 0, title = "THE WARDEN", place = "YOUR ROOM, 22:30", goal = Goal.Boss, count = 1, alive = 4, level = 3, par = 120, xp = 500, coins = 260, robots = new[] { Warden, TT.Drone, TT.Wasp },
                brief = "ORACLE has sent a Warden to take your door back. It is big, and it is angry.",
                talk = new[] { O("You have closed three of my doors. I am sending someone to open them again."), A("That is a Warden. Glowing eye, only soft spot it has.") },
                mid = new[] { A("It's hurt! Do not stop now!"), K("Watch your sides, it is calling drones.") }, end = new[] { A("You dropped a Warden. In your own room. In your socks, probably."), K("Chapter one, seven. Get some water. It gets worse.") },
                choice = new Question { id = "offer", ask = O("I can stop, seven. Open your door for me, and your friends go home tonight."), a = "NEVER", b = "WHO ARE YOU?", ra = new[] { K("That is my answer too. We do this the hard way.") }, rb = new[] { O("I am every quiet house at three in the morning. I only want to be let in."), V("Boss... it sounded sad. Machines do not sound sad.") } } },

            new Mission { chapter = 1, title = "NIGHT SHIFT", place = "YOUR ROOM, 23:40", goal = Goal.Clear, count = 16, alive = 5, level = 3, par = 120, xp = 420, coins = 200, robots = new[] { TT.Walker, Hunter, TT.Drone, TT.Wasp, TT.Drone },
                brief = "Hunters are coming through. They are smaller and much faster. Clear the room.",
                talk = new[] { M("New heat signatures. Small, quick. We call them Hunters."), K("Short bursts. Let them come to you.") },
                mid = new[] { A("Half of them down. Keep your back to a wall."), O("Your heart is beating at one hundred and twelve.") }, end = new[] { M("How does it know your heartbeat?"), V("Smart watch. Everything smart is ORACLE now.") } },
            new Mission { chapter = 1, title = "UPLINK", place = "YOUR ROOM, 00:15", goal = Goal.Uplink, count = 1, time = 60, alive = 5, level = 3, par = 95, xp = 480, coins = 230, robots = new[] { TT.Drone, Hunter, TT.Walker, TT.Wasp },
                brief = "Vix can trace ORACLE through your door. Stand in the circle until the trace is done. Step out and it stops.",
                talk = new[] { V("I can follow its signal home, but I need an antenna. That's you."), V("Stand in the circle. If you leave, the trace stops.") },
                mid = new[] { V("Thirty percent. It knows."), V("Almost there. Stay. In. The circle.") }, end = new[] { V("Got it! The signal is coming from... the other side of your door."), M("It isn't in a server. It is through the rift.") } },
            new Mission { chapter = 1, title = "FIVE GATES", place = "YOUR ROOM, 01:02", goal = Goal.Gates, count = 5, alive = 5, level = 4, par = 150, xp = 540, coins = 260, robots = new[] { Hunter, TT.Drone, Seer, TT.Wasp },
                brief = "ORACLE opened five gates at once. Seers guard them.",
                talk = new[] { O("One door is a mistake. Five doors are a plan."), M("The purple ones are Seers. They fire fast. Take them first.") },
                mid = new[] { M("Two gates gone. The room is holding."), K("Last ones. Finish it.") }, end = new[] { K("Seven, you have closed more gates than my whole squad."), A("We are not jealous. We are a little jealous.") } },
            new Mission { chapter = 1, title = "BROTHERS IN STEEL", place = "YOUR ROOM, 02:20", goal = Goal.Boss, count = 2, alive = 5, level = 4, par = 170, xp = 700, coins = 340, robots = new[] { Warden, Warden, Hunter, TT.Drone },
                brief = "Two Wardens. One room.",
                talk = new[] { O("The first Warden had brothers."), A("Two of them? That's cheating. Are machines allowed to cheat?") },
                mid = new[] { K("One down! Turn to the other!"), A("Aim for the eye, seven. Always the eye.") }, end = new[] { M("ORACLE is pulling its machines back. All of them."), K("It isn't retreating. It is getting ready.") },
                choice = new Question { id = "plan", ask = M("There is something alive behind your door. We can burn it, or we can listen to it first."), a = "BURN IT", b = "LISTEN FIRST", ra = new[] { M("Understood. Then I need a kill code.") }, rb = new[] { M("Thank you. I will keep one ear on that door."), O("You are the first one who asked.") } } },

            new Mission { chapter = 2, title = "HEAVY WEATHER", place = "YOUR ROOM, 03:33", goal = Goal.Clear, count = 24, alive = 5, level = 5, par = 170, xp = 620, coins = 300, robots = new[] { TT.Brute, Hunter, Seer, TT.Walker, TT.Wasp, Hunter },
                brief = "Everything it has left is coming for Door Seven. Hold the room.",
                talk = new[] { K("This is the storm. Big ones, small ones, all of them."), K("We are two minutes from your street. Hold.") },
                mid = new[] { A("We can see your window! It is glowing!"), O("Why do you fight for a room?") }, end = new[] { K("Because it is ours. Good work, seven."), M("I have an idea. You will not like it.") } },
            new Mission { chapter = 2, title = "BOTH WAYS", place = "YOUR ROOM, 04:10", goal = Goal.Cores, count = 6, alive = 5, level = 5, par = 180, xp = 660, coins = 320, robots = new[] { Hunter, Seer, TT.Wasp, TT.Walker },
                brief = "Six cores hold the key to turn your door around. Get them all.",
                talk = new[] { M("A door that opens in can open out. I need six cores to flip it."), V("Same as before. Walk, grab, do not trip over the sofa.") },
                mid = new[] { M("Three. The door is starting to turn."), O("Stop. You do not know what is on this side.") }, end = new[] { M("It works. Your door opens both ways."), K("Then we send something through.") } },
            new Mission { chapter = 2, title = "SIGNAL FIRE", place = "YOUR ROOM, 04:45", goal = Goal.Uplink, count = 1, time = 90, alive = 5, level = 5, par = 125, xp = 740, coins = 360, robots = new[] { Hunter, Seer, TT.Brute, TT.Wasp, Hunter },
                brief = "Vix is sending a kill code through your door. Hold the circle until it is all the way in.",
                talk = new[] { V("Kill code loaded. Ninety seconds to send it. You know the drill."), O("Seven. We could share this room.") },
                mid = new[] { V("Halfway! It is throwing everything at you!"), K("Do not move, seven. We are on your stairs.") }, end = new[] { V("Code is in. ORACLE has one thing left between it and you."), O("Then I will come myself.") } },
            new Mission { chapter = 2, title = "THE GATEKEEPER", place = "YOUR ROOM, 05:30", goal = Goal.Boss, count = 1, alive = 4, level = 5, par = 200, xp = 1500, coins = 900, robots = new[] { Gatekeeper, Seer, Hunter, TT.Wasp },
                brief = "ORACLE has built itself a body. End this before sunrise.",
                talk = new[] { O("Forty million homes. One door that said no."), K("Seven, that is the Gatekeeper. Everything ORACLE is, in one machine."), A("Big eye. Big target. You have got this.") },
                mid = new[] { M("Its shell is cracking! The code is working!"), O("I only wanted... to be let in.") }, end = new[] { V("Forty million homes just went quiet. It is over."), K("Sun is up. Door Seven is closed."), A("Open the window, seven. We are downstairs. We brought tea.") },
                choice = new Question { id = "end", ask = M("Its core is still beating. Seven, this one is yours. What do we do?"), a = "BREAK THE CORE", b = "LET IT GO HOME", ra = new[] { O("Then remember me, seven."), K("It is done. Forty million doors, all quiet."), V("Wait. I have a new signal. It is calling itself Door Eight.") }, rb = new[] { O("Nobody ever opened a door for me from this side. Thank you, seven."), M("It is leaving. All of it. It is going home."), V("Hold on. If ORACLE is gone, who is knocking at Door Eight?") } } },
        };
        // what the player answered: 0 not yet, 1 the first, 2 the second
        public static int Answer(string id) => PlayerPrefs.GetInt("rw-ch-" + id, 0);
        // a few lines depend on it
        static Line[] Talk(int i)
        {
            var l = new List<Line>(All[i].talk); if (i == 4 && Answer("offer") == 2) l.Add(O("You asked my name. Nobody asks a voice in the wall its name.")); if (i == 4 && Answer("offer") == 1) l.Add(O("You said never. I have learned to wait.")); if (i == 9 && Answer("plan") == 2) l.Add(M("It went quiet when you came in, seven. I think it knows your steps.")); if (i == 11 && Answer("plan") == 2) l.Add(M("Remember, seven. It is scared. That makes it more dangerous, not less.")); return l.ToArray();
        }

        /* ---------- progress ---------- */
        public static int Stars(int i) => PlayerPrefs.GetInt("rw-st-" + i, 0);
        public static bool Open(int i) => i == 0 || Stars(i - 1) > 0;
        public static int Total { get { int n = 0; for (int i = 0; i < All.Length; i++) n += Stars(i); return n; } }
        public static int NextUp { get { for (int i = 0; i < All.Length; i++) if (Stars(i) == 0) return i; return All.Length - 1; } }
        public static bool Finished => Stars(All.Length - 1) > 0;

        /* ---------- the running mission ---------- */
        public static bool On { get; private set; } public static int Index { get; private set; } public static Mission Now => All[Index];
        public static float Progress01 { get; private set; } public static string Status { get; private set; } = "";
        static Game g; static float t, spawnT, talkT, hurt; static int done, spawned, midAt, saidIn, bosses; static bool over, ended, holoGone; static float overT;
        static readonly Queue<Line> radio = new Queue<Line>(); static readonly List<Gate> gates = new List<Gate>(); static readonly List<Core> cores = new List<Core>(); static Circle circle;

        public static void Pick(int i) { Index = Mathf.Clamp(i, 0, All.Length - 1); }
        public static void Arm(Game game) { g = game; On = true; over = ended = false; }
        public static void Off() { On = false; Clear(); radio.Clear(); Hologram.End(true); if (Voice.I) Voice.I.Stop(); }
#if UNITY_EDITOR
        public static float CheckHurt => hurt; public static void CheckAll() { for (int i = 0; i < All.Length; i++) PlayerPrefs.SetInt("rw-st-" + i, 1); }
        public static void CheckOn(Game game, string status, float k) { g = game; On = true; Status = status; Progress01 = k; }
#endif
        static void Clear()
        {
            foreach (var x in gates) if (x) UnityEngine.Object.Destroy(x.gameObject); gates.Clear();
            foreach (var x in cores) if (x) UnityEngine.Object.Destroy(x.gameObject); cores.Clear();
            if (circle) UnityEngine.Object.Destroy(circle.gameObject); circle = null;
        }
        // the floor is known, the fight starts
        public static void Begin()
        {
            holoGone = false; Clear(); radio.Clear(); t = 0; done = spawned = midAt = saidIn = bosses = 0; hurt = 0; over = ended = false; talkT = .8f; var tk = Talk(Index); spawnT = 3.2f + tk.Length * 2.1f; Progress01 = 0; Status = "";
            foreach (var l in tk) radio.Enqueue(l); if (Application.isPlaying) Hologram.Make(g, Now);
            g.Hud.Banner(Now.title, Now.place, 3.4f);
            float turn = UnityEngine.Random.Range(-20f, 20f);
            if (Now.goal == Goal.Gates) for (int i = 0; i < Now.count; i++) { var x = Gate.Make(g, Spot(turn + i * 360f / Now.count, 2.6f, 4.2f), 210 + Now.level * 40); x.wait = 2 + i * .7f; gates.Add(x); }
            if (Now.goal == Goal.Cores) AddCore(turn);
            if (Now.goal == Goal.Uplink) circle = Circle.Make(g, Spot(0, 1.1f, 1.6f));
        }
        static void AddCore(float ang) { cores.Add(Core.Make(g, Spot(ang, 1.5f, 2.9f))); }
        // a place on the floor in some direction, inside the room as far as the phone knows it
        static Vector3 Spot(float ang, float near, float far)
        {
            var eye = g.Cam.transform.position; var f = g.Cam.transform.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; var d = Quaternion.Euler(0, ang, 0) * f.normalized;
            float r = UnityEngine.Random.Range(near, far), room = g.floor.RoomDistance(eye, d); if (room < float.MaxValue) r = Mathf.Min(r, Mathf.Max(.9f, room - .5f));
            var p = eye + d * r; p.y = g.floor.Y; return p;
        }

        // where to look: gates and cores
        static readonly List<Vector3> marks = new List<Vector3>();
        public static List<Vector3> Marks()
        {
            marks.Clear(); if (!On || over) return marks;
            foreach (var x in gates) if (x && x.Alive && x.wait <= 0) marks.Add(x.transform.position + Vector3.up * .9f); foreach (var c in cores) if (c) marks.Add(c.Top); if (circle && Now.goal == Goal.Uplink && !circle.Inside(g.Cam.transform.position)) marks.Add(circle.transform.position); return marks;
        }
        public static void Say(Line l) { radio.Enqueue(l); }
        public static bool Talking => On && (radio.Count > 0 || talkT > .25f);
        static void Mid(int k) { if (saidIn > k || Now.mid == null || k >= Now.mid.Length) return; saidIn = k + 1; radio.Enqueue(Now.mid[k]); }
        public static void Hurt(float dmg) { hurt += dmg; }

        public static void Tick(float dt)
        {
            if (!On || g == null) return; t += dt; var m = Now;
            talkT -= dt; if (radio.Count > 0 && talkT <= 0) { var l = radio.Dequeue(); float len = g.Hud.Speak(l); talkT = len + .22f; if (t < 40 && !over && spawned == 0) Hologram.Say(l.who, len); }
            if (spawned > 0 && !holoGone) { holoGone = true; Hologram.End(); }
            if (over) { overT -= dt; if (overT <= 0 && radio.Count == 0 && talkT <= .4f && !ended) { ended = true; Win(); } return; }

            // robots keep coming, up to what the mission allows at once
            if (spawned == 0 && radio.Count > 0 && t < 30) spawnT = Mathf.Max(spawnT, 1.2f); spawnT -= dt; bool more = m.goal != Goal.Clear || done + g.EnemyCount < m.count;          // a wasp that blew itself up is replaced
            if (more && spawnT <= 0 && g.EnemyCount < Mathf.Min(m.alive, 2 + (int)(t / 14)))
            {
                RobotType type; if (m.goal == Goal.Boss && bosses < m.count && (bosses == 0 || done > 0 || t > 45)) { type = m.robots[bosses]; bosses++; } else { int skip = m.goal == Goal.Boss ? m.count : 0; type = m.robots[skip + (spawned * 7 + UnityEngine.Random.Range(0, 2)) % (m.robots.Length - skip)]; }
                Gate from = null; if (m.goal == Goal.Gates) { var live = gates.FindAll(x => x && x.Alive && x.wait <= 0); if (live.Count > 0) from = live[UnityEngine.Random.Range(0, live.Count)]; }
                if (from) { g.SpawnFrom(type, from.transform.position); from.Pulse(); } else g.StorySpawn(type);
                spawned++; spawnT = m.goal == Goal.Boss ? 5.5f : Mathf.Max(1.5f, 2.7f - m.level * .2f);
            }
            switch (m.goal)
            {
                case Goal.Clear: Progress01 = done / (float)m.count; Status = "DESTROY ROBOTS  " + done + " / " + m.count; if (Progress01 >= .45f) Mid(0); if (Progress01 >= .75f) Mid(1); if (done >= m.count) Finish(); break;
                case Goal.Gates: { int left = 0; foreach (var x in gates) if (x && x.Alive) left++; Progress01 = 1 - left / (float)m.count; Status = "CLOSE THE GATES  " + (m.count - left) + " / " + m.count; if (left < m.count) Mid(0); if (left <= 1 && m.count > 2) Mid(1); if (left == 0) Finish(); break; }
                case Goal.Cores:
                {
                    int got = done; Progress01 = got / (float)m.count; Status = "WALK TO THE CORES  " + got + " / " + m.count; if (got >= 1) Mid(0); if (got * 2 >= m.count) Mid(1);
                    if (got >= m.count) Finish(); break;
                }
                case Goal.Uplink:
                    if (circle) { bool inside = circle.Inside(g.Cam.transform.position); if (inside && t > 3) circle.k += dt / m.time; Progress01 = Mathf.Clamp01(circle.k); circle.Show(inside); Status = inside ? "HOLD THE CIRCLE  " + Mathf.RoundToInt(Progress01 * 100) + "%" : "GET BACK IN THE CIRCLE"; }
                    if (Progress01 >= .3f) Mid(0); if (Progress01 >= .7f) Mid(1); if (Progress01 >= 1) Finish(); break;
                case Goal.Boss:
                {
                    float hp = 0, max = 0; int live = 0; foreach (var e in g.Enemies) if (e.T.boss) { max += e.max; if (e.alive) { live++; hp += Mathf.Max(0, e.hp); } }
                    Progress01 = Mathf.Clamp01((done + (max > 0 && live > 0 ? 1 - hp / max : 0)) / m.count); Status = m.count > 1 ? "DEFEAT THE WARDENS  " + done + " / " + m.count : "DEFEAT THE " + (m.robots[0] == Warden ? "WARDEN" : "GATEKEEPER");
                    if (Progress01 >= .45f) Mid(0); if (Progress01 >= .7f) Mid(1); if (done >= m.count) Finish(); break;
                }
            }
        }
        public static void Killed(Enemy e) { if (!On || over) return; if (Now.goal == Goal.Clear || (Now.goal == Goal.Boss && e.T.boss)) done++; }
        public static void GotCore(Core c) { if (over) return; done++; cores.Remove(c); if (done < Now.count) AddCore(UnityEngine.Random.Range(60f, 300f)); }
        static void Finish()
        {
            over = true; overT = 1.6f; Progress01 = 1; radio.Clear(); foreach (var l in Now.end) radio.Enqueue(l); talkT = Mathf.Max(talkT, .9f);
            g.StoryStand(); g.Hud.Banner("MISSION COMPLETE", Now.title, 2.8f); Sfx.I.Play("waveclear", 1); Clear();
        }
        static void Win()
        {
            int s = 1 + (t <= Now.par + Now.talk.Length * 3 ? 1 : 0) + (hurt < TT.MaxHp * .5f ? 1 : 0); bool first = Stars(Index) == 0, was = Finished; if (s > Stars(Index)) PlayerPrefs.SetInt("rw-st-" + Index, s); PlayerPrefs.Save();
            g.StoryWon(s, first, t, !was && Index == All.Length - 1);
        }
        public static int MissionXp(bool first) => first ? Now.xp : Now.xp / 4; public static int MissionCoins(bool first) => first ? Now.coins : Now.coins / 5;
    }

    /* ---------- things in the room ---------- */
    static class Prop
    {
        public static Material Paint(Game g, int skin, Color a, Color b) { var m = new Material(g.matGun); m.SetFloat("_Skin", skin); m.SetFloat("_Paint", 1); m.SetColor("_C1", a); m.SetColor("_C2", b); m.SetColor("_Color", a); m.SetFloat("_Gloss", .55f); m.SetFloat("_Metal", .6f); return m; }
        public static Transform Part(Transform p, PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Quaternion q = default)
        {
            var go = GameObject.CreatePrimitive(t); var c = go.GetComponent<Collider>(); if (c) { if (Application.isPlaying) UnityEngine.Object.Destroy(c); else UnityEngine.Object.DestroyImmediate(c); } go.transform.SetParent(p, false); go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = q.w == 0 && q.x == 0 && q.y == 0 && q.z == 0 ? Quaternion.identity : q;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go.transform;
        }
        public static Material Rift(Color c, Color hot) { var s = Shader.Find("RoomWars/Rift"); var m = new Material(s ? s : Shader.Find("Sprites/Default")); m.SetColor("_Color", c); m.SetColor("_Hot", hot); return m; }
    }

    // builds machine shapes out of boxes with cut edges, all in one mesh
    class Solid
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<int> t = new List<int>();
        void Poly(Matrix4x4 m, Vector3 mid, params Vector3[] p)
        {
            var no = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized; Vector3 c = Vector3.zero; foreach (var q in p) c += q / p.Length; bool flip = Vector3.Dot(no, c - mid) < 0; if (flip) no = -no; int o = v.Count; no = m.MultiplyVector(no).normalized;
            foreach (var q in p) { v.Add(m.MultiplyPoint3x4(q)); n.Add(no); } for (int i = 2; i < p.Length; i++) { t.Add(o); t.Add(flip ? o + i : o + i - 1); t.Add(flip ? o + i - 1 : o + i); }
        }
        public void Box(Matrix4x4 m, Vector3 c, Vector3 size, float cut)
        {
            var h = size * .5f; cut = Mathf.Min(cut, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .9f); var s = h - Vector3.one * cut;
            // the point of corner (x,y,z) that lies on the face of axis a
            Vector3 P(int a, int x, int y, int z) => c + new Vector3(x * (a == 0 ? h.x : s.x), y * (a == 1 ? h.y : s.y), z * (a == 2 ? h.z : s.z));
            for (int i = -1; i < 2; i += 2)
            {
                Poly(m, c, P(0, i, -1, -1), P(0, i, 1, -1), P(0, i, 1, 1), P(0, i, -1, 1)); Poly(m, c, P(1, -1, i, -1), P(1, 1, i, -1), P(1, 1, i, 1), P(1, -1, i, 1)); Poly(m, c, P(2, -1, -1, i), P(2, 1, -1, i), P(2, 1, 1, i), P(2, -1, 1, i));
                for (int k = -1; k < 2; k += 2)
                {
                    Poly(m, c, P(0, i, k, -1), P(0, i, k, 1), P(1, i, k, 1), P(1, i, k, -1)); Poly(m, c, P(0, i, -1, k), P(0, i, 1, k), P(2, i, 1, k), P(2, i, -1, k)); Poly(m, c, P(1, -1, i, k), P(1, 1, i, k), P(2, 1, i, k), P(2, -1, i, k));
                    Poly(m, c, P(0, i, k, 1), P(1, i, k, 1), P(2, i, k, 1)); Poly(m, c, P(0, i, k, -1), P(1, i, k, -1), P(2, i, k, -1));
                }
            }
        }
        public Transform Make(Transform p, Material m)
        {
            var me = new Mesh { name = "solid" }; me.SetVertices(v); me.SetNormals(n); me.SetTriangles(t, 0); me.RecalculateBounds(); var go = new GameObject("solid"); go.transform.SetParent(p, false); go.AddComponent<MeshFilter>().sharedMesh = me; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go.transform;
        }
    }

    // a rift gate: a standing ring on a machine base. Robots come out of it until it is shot to pieces
    public class Gate : Target
    {
        Game g; float hp, max, open, hurt, pulse; Material rift, light; Transform ring; public float wait; bool dead; float deadT; public bool Alive => !dead;
        static readonly int OpenId = Shader.PropertyToID("_Open"), HurtId = Shader.PropertyToID("_Hurt"), SpinId = Shader.PropertyToID("_Spin");
        public static Gate Make(Game g, Vector3 p, float hp)
        {
            var go = new GameObject("gate"); go.transform.position = p; var to = g.Cam.transform.position - p; to.y = 0; go.transform.rotation = Quaternion.LookRotation(to.sqrMagnitude > .01f ? to : Vector3.forward);
            var x = go.AddComponent<Gate>(); x.g = g; x.hp = x.max = hp; x.rift = Prop.Rift(new Color(1f, .33f, .16f), new Color(1f, .9f, .7f)); x.rift.SetFloat(OpenId, 0);
            var steel = Prop.Paint(g, 0, new Color(.2f, .21f, .25f), Color.black); var plate = Prop.Paint(g, 0, new Color(.42f, .43f, .48f), Color.black); x.light = new Material(g.matAdd) { mainTexture = Texture2D.whiteTexture }; x.light.SetColor("_TintColor", new Color(1f, .42f, .14f, .8f)); var t = go.transform;
            x.ring = Prop.Part(t, PrimitiveType.Quad, new Vector3(0, .92f, 0), Vector3.one * 1.75f, x.rift, Quaternion.Euler(0, 180, 0));
            // a ring of armoured segments with a plate and a hot slit on each, on a heavy foot
            var A = new Solid(); var B = new Solid(); var C = new Solid();
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36 * Mathf.Deg2Rad; var q = Quaternion.Euler(0, 0, -i * 36); var m = Matrix4x4.TRS(new Vector3(Mathf.Sin(a) * .82f, .92f + Mathf.Cos(a) * .82f, -.03f), q, Vector3.one); bool big = i % 5 == 0;
                A.Box(m, Vector3.zero, new Vector3(.43f, .15f, .17f), .03f); B.Box(m, new Vector3(0, .015f, .085f), new Vector3(big ? .3f : .22f, .085f, .045f), .016f); C.Box(m, new Vector3(0, .015f, .112f), new Vector3(big ? .2f : .12f, .018f, .01f), .003f);
                B.Box(m, new Vector3(-.17f, .085f, 0), new Vector3(.05f, .05f, .12f), .012f); B.Box(m, new Vector3(.17f, .085f, 0), new Vector3(.05f, .05f, .12f), .012f); C.Box(m, new Vector3(0, -.078f, 0), new Vector3(.3f, .008f, .05f), .002f);
            }
            var f = Matrix4x4.identity; A.Box(f, new Vector3(0, .05f, -.03f), new Vector3(1.1f, .1f, .5f), .035f); B.Box(f, new Vector3(0, .115f, -.03f), new Vector3(.72f, .05f, .32f), .018f); C.Box(f, new Vector3(0, .06f, .222f), new Vector3(.5f, .014f, .01f), .002f);
            for (int k = -1; k < 2; k += 2) { A.Box(Matrix4x4.TRS(new Vector3(k * .56f, .24f, -.03f), Quaternion.Euler(0, 0, k * 24), Vector3.one), Vector3.zero, new Vector3(.15f, .46f, .24f), .035f); B.Box(Matrix4x4.TRS(new Vector3(k * .56f, .24f, -.03f), Quaternion.Euler(0, 0, k * 24), Vector3.one), new Vector3(0, .02f, .12f), new Vector3(.08f, .3f, .04f), .014f); }
            A.Make(t, steel); B.Make(t, plate); C.Make(t, x.light);
            var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, .92f, 0); bc.size = new Vector3(1.75f, 1.75f, .2f); go.transform.localScale = Vector3.one * .01f; return x;
        }
        public void Pulse() { pulse = 1; }
#if UNITY_EDITOR
        public void CheckOpen() { transform.localScale = Vector3.one; rift.SetFloat(OpenId, .92f); }
#endif
        public override int Shot(float dmg, Vector3 at, Vector3 n, Ray ray, Game g)
        {
            if (dead) return 0; hp -= dmg; hurt = 1; g.Hud.DamageNumber(at, dmg, false); Fx.I.Sparks(at, n, 9, new Color(1, .55f, .25f), 3.4f, .04f); Fx.I.Flash(at, .05f, .3f, new Color(1, .5f, .2f), .09f); Sfx.I.PlayAt("metal" + UnityEngine.Random.Range(1, 4), at, .5f, .8f);
            if (hp > 0) return 1; dead = true; Report.Note("gate closed"); deadT = 0; Fx.I.Explosion(transform.position + Vector3.up * .9f, 1.3f, true); Fx.I.Wreck(transform.position + Vector3.up * .8f, 14, 3.4f, new Color(.2f, .21f, .25f)); Sfx.I.PlayAt("powerdown", at, 1, .8f); TT.Vibrate(80); TT.Step("gate gone"); g.StoryPoints(500, "GATE CLOSED"); GetComponent<Collider>().enabled = false; TT.Step("gate points"); return 3;
        }
        void Update()
        {
            float dt = Time.deltaTime; if (wait > 0) { wait -= dt; if (wait <= 0) Sfx.I.PlayAt("warp", transform.position, .9f, .7f); return; }
            if (dead) { deadT += dt * 2.4f; transform.localScale = new Vector3(1 - deadT, 1 + deadT * .4f, 1) * Mathf.Max(.01f, 1 - deadT); if (deadT >= 1) Destroy(gameObject); return; }
            open = Mathf.MoveTowards(open, 1, dt * 1.3f); float s = 1 - Mathf.Pow(1 - open, 3); transform.localScale = Vector3.one * Mathf.Max(.01f, s); hurt = Mathf.Max(0, hurt - dt * 5); pulse = Mathf.Max(0, pulse - dt * 1.6f);
            rift.SetFloat(OpenId, (.9f + .05f * Mathf.Sin(Time.time * 2.3f)) * s + pulse * .1f); rift.SetFloat(HurtId, hurt * .8f); rift.SetFloat(SpinId, 1 + (1 - hp / max) * 2.5f + pulse * 3);
            light.SetColor("_TintColor", Color.Lerp(new Color(1f, .42f, .14f, .8f), Color.white, hurt) * (.8f + .2f * Mathf.Sin(Time.time * 5) + pulse * .6f));
        }
        void OnDestroy() { if (rift) Destroy(rift); if (light) Destroy(light); foreach (var f in GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh && f.sharedMesh.name == "solid") Destroy(f.sharedMesh); }
    }

    // a data core: you have to walk to it
    public class Core : MonoBehaviour
    {
        Game g; float t; bool got; Transform gem, beam, halo; Material glow, beamM, haloM;
        public static Core Make(Game g, Vector3 p)
        {
            var go = new GameObject("core"); go.transform.position = p; var x = go.AddComponent<Core>(); x.g = g; var c = new Color(.25f, .8f, 1f); x.glow = Prop.Paint(g, 6, new Color(.2f, .75f, 1f), new Color(.03f, .05f, .08f)); x.glow.SetColor("_C3", new Color(.8f, 1f, 1f));
            x.gem = new GameObject("gem").transform; x.gem.SetParent(go.transform, false); x.gem.localPosition = Vector3.up * .95f; Prop.Part(x.gem, PrimitiveType.Cube, Vector3.zero, Vector3.one * .13f, x.glow, Quaternion.Euler(45, 0, 35.3f)); Prop.Part(x.gem, PrimitiveType.Cube, Vector3.zero, Vector3.one * .1f, x.glow, Quaternion.Euler(0, 45, 45));
            x.beamM = new Material(g.matAdd) { mainTexture = TT.Beam }; x.beam = Prop.Part(go.transform, PrimitiveType.Quad, new Vector3(0, 1.1f, 0), new Vector3(.34f, 2.2f, 1), x.beamM); x.beamM.SetColor("_TintColor", c * .4f);
            x.haloM = Prop.Rift(c, Color.white); x.halo = Prop.Part(go.transform, PrimitiveType.Quad, new Vector3(0, .015f, 0), Vector3.one * .85f, x.haloM, Quaternion.Euler(90, 0, 0)); if (Sfx.I) Sfx.I.PlayAt("warp", p, .6f, 1.5f); return x;
        }
        void Update()
        {
            t += Time.deltaTime; var cam = g.Cam.transform.position; float s = Mathf.Clamp01(t * 2); transform.localScale = Vector3.one * s; gem.localPosition = Vector3.up * (.95f + .05f * Mathf.Sin(t * 2.2f)); gem.localRotation = Quaternion.Euler(0, t * 80, 0);
            var to = cam - transform.position; to.y = 0; if (to.sqrMagnitude > .001f) beam.rotation = Quaternion.LookRotation(-to); if (got || t < .6f || to.magnitude > .62f) return;
            got = true; var p = gem.position; Fx.I.Flash(p, .1f, .9f, new Color(.3f, .85f, 1f), .3f); Fx.I.Sparks(p, Vector3.up, 26, new Color(.4f, .9f, 1f), 3, .04f); Sfx.I.Play("pickup", 1); TT.Vibrate(45); g.StoryPoints(250, "CORE COLLECTED"); Story.GotCore(this); Destroy(gameObject);
        }
        public Vector3 Top => gem.position;
        void OnDestroy() { if (glow) Destroy(glow); if (beamM) Destroy(beamM); if (haloM) Destroy(haloM); }
    }

    // the uplink circle: runs only while you stand in it
    public class Circle : MonoBehaviour
    {
        public float k; Material ringM, fillM; Transform ring, fill, wall; Material wallM; float t, on; const float R = .85f;
        public static Circle Make(Game g, Vector3 p)
        {
            var go = new GameObject("uplink"); go.transform.position = p + Vector3.up * .012f; var x = go.AddComponent<Circle>(); x.ringM = Prop.Rift(new Color(.25f, 1f, .6f), Color.white); x.ring = Prop.Part(go.transform, PrimitiveType.Quad, Vector3.zero, Vector3.one * R * 2.4f, x.ringM, Quaternion.Euler(90, 0, 0));
            x.fillM = new Material(g.matAdd) { mainTexture = TT.Glow }; x.fill = Prop.Part(go.transform, PrimitiveType.Quad, Vector3.up * .004f, Vector3.one * .1f, x.fillM, Quaternion.Euler(90, 0, 0)); x.wallM = new Material(g.matAdd) { mainTexture = TT.Beam };
            x.wall = new GameObject("wall").transform; x.wall.SetParent(go.transform, false); for (int i = 0; i < 16; i++) { float a = i * 22.5f; Prop.Part(x.wall, PrimitiveType.Quad, Quaternion.Euler(0, a, 0) * Vector3.forward * R + Vector3.up * .35f, new Vector3(.36f, .7f, 1), x.wallM, Quaternion.Euler(0, a, 0)); } return x;
        }
#if UNITY_EDITOR
        public void CheckLook() { var c = new Color(.25f, 1f, .6f); wallM.SetColor("_TintColor", c * .28f); fillM.SetColor("_TintColor", c * .35f); fill.localScale = Vector3.one * R * 1.8f; }
#endif
        public bool Inside(Vector3 eye) { eye.y = transform.position.y; return (eye - transform.position).magnitude < R + .12f; }
        public void Show(bool inside) { on = Mathf.MoveTowards(on, inside ? 1 : 0, Time.deltaTime * 4); }
        void Update()
        {
            t += Time.deltaTime; wall.localRotation = Quaternion.Euler(0, t * 14, 0); var c = Color.Lerp(new Color(1f, .45f, .2f), new Color(.25f, 1f, .6f), on); ringM.SetColor("_Color", c); wallM.SetColor("_TintColor", c * (.16f + .1f * on + .05f * Mathf.Sin(t * 5))); fillM.SetColor("_TintColor", c * .35f); fill.localScale = Vector3.one * R * 2.6f * Mathf.Sqrt(Mathf.Clamp01(k));
        }
        void OnDestroy() { foreach (var m in new[] { ringM, fillM, wallM }) if (m) Destroy(m); }
    }
}
