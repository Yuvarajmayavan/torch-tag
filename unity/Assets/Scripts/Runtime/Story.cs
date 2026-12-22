// The campaign THE SEVENTH DOOR: one Deepavali night in an old house in Chennai. Twelve missions in three chapters, four films,
// three questions, two endings. Vedha, the home assistant, never lies; everyone else hides something. The words are the script
// the maker of the game approved, so change them only together with him (and make their recordings again: tools/voice).
// Letters in front of the words say who speaks. Do(..) is a stage direction, If(..) a line that depends on an answer.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    // anything in the room you can shoot that isn't a robot
    public abstract class Target : MonoBehaviour { public abstract int Shot(float dmg, Vector3 at, Vector3 n, Ray ray, Game g); }

    public enum Goal { Clear, Gates, Cores, Uplink, Boss }
    public class Line { public int who; public string text, act, need; public float wait; public int ans; public Line(int w, string t) { who = w; text = t; } public Line If(string q, int a) { need = q; ans = a; return this; } }        // who: index in Story.Names
    // a question. What you answer is remembered, changes what people say and do later, and decides the ending
    public class Question { public string id; public Line ask; public string a, b; public Line[] ra, rb; }
    public enum At { Share, Done, Seconds, Behind }
    // something that is said when the mission has come this far
    public class Cue { public At at; public float v; public Line[] say; public Cue(At a, float x, params Line[] l) { at = a; v = x; say = l; } }
    public class Mission
    {
        public int chapter; public string title, place, brief, film, music = "combat"; public Goal goal; public int count, level = 1, alive = 4; public float time, par; public string gun;
        public RobotType[] robots; public Line[] talk, end; public Cue[] cues; public int xp, coins; public Question choice;
    }

    public static partial class Story
    {
        public static readonly string[] Names = { "YUVA", "ANITHA", "ARJUN", "VEERA", "VEDHA", "LEO", "MAJOR PANDI", "VOICE IN THE CORE", "KANMANI", "A CHILD" };
        static readonly string[] roles = { "SQUAD LEADER", "DOOR SCIENTIST", "FIRST IN", "SIGNALS", "HOME ASSISTANT", "ARJUN'S BROTHER", "CONTROL", "A RECORDING", "AN OLD RECORDING", "BEHIND YOUR DOOR" };
        public static readonly string[] Chapters = { "TEN MINUTES", "NOT ONE WORD", "THE WAY OUT" };
        // who somebody is, as far as the player knows it by now
        public static string Role(int who) => who == 4 && Told(3) ? "VEDHALAM" : who == 6 && Told(7) ? "KANMANI'S FATHER" : roles[Mathf.Clamp(who, 0, roles.Length - 1)];
        static bool Told(int mission) => Stars(mission) > 0 || (On && Index > mission);
        public static bool LeoSpeaks => Told(5);
        static Line Y(string t) => new Line(0, t); static Line N(string t) => new Line(1, t); static Line A(string t) => new Line(2, t); static Line V(string t) => new Line(3, t); static Line O(string t) => new Line(4, t); static Line L(string t) => new Line(5, t); static Line P(string t) => new Line(6, t); static Line C(string t) => new Line(7, t); static Line B(string t) => new Line(9, t);
        static Line Do(string act, float wait = 0) => new Line(-1, "") { act = act, wait = wait };

        // tougher cousins of the usual robots, only met in the story. The bosses are sized to stand under a real ceiling
        public static readonly RobotType Hunter = Make(TT.Walker, "hunter", t => { t.scale = .8f; t.hp = 85; t.speed = 2.7f; t.fire = 1.7f; t.dmg = 5; t.score = 200; t.tint = new Color(1f, .5f, .32f); });
        public static readonly RobotType Seer = Make(TT.Drone, "seer", t => { t.scale = 1.15f; t.hp = 80; t.fire = 1.6f; t.dmg = 6; t.score = 180; t.tint = new Color(.62f, .5f, 1f); t.eye = new Color(.7f, .35f, 1f); });
        public static readonly RobotType Warden = Make(TT.Brute, "warden", t => { t.scale = .98f; t.hp = 1150; t.speed = 1.2f; t.rMin = 3.6f; t.rMax = 6.5f; t.fire = 1.9f; t.dmg = 13; t.score = 1800; t.boss = true; t.tint = new Color(.45f, .55f, .75f); });
        public static readonly RobotType Vedhalam = Make(TT.Titan, "vedhalam", t => { t.scale = 1.22f; t.rMin = 4.2f; t.rMax = 7; t.hp = 2900; t.fire = 1.25f; t.tint = new Color(.86f, .62f, .50f); t.score = 6000; t.kneels = true; });
        static RobotType Make(RobotType b, string id, Action<RobotType> f) { var t = b.Copy(); t.id = id; f(t); return t; }

        public static readonly Mission[] All =
        {
            new Mission { chapter = 0, title = "FIRST KNOCK", place = "YOUR ROOM, 21:07", goal = Goal.Clear, count = 6, alive = 2, par = 95, xp = 250, coins = 120, robots = new[] { TT.Drone, TT.Drone, TT.Walker },
                brief = "Deepavali night. Somebody knocks, and it is not your front door. Destroy everything that comes out.",
                talk = new[] { Do("chapter"), Do("door", 2.4f), Do("knock", 3.0f), Do("open", 1.6f), V("Hello? This is Veera. If you can hear me, pick up that phone and keep it up!"), Y("This is Yuvaraj. Friends call me Yuva. Enemies never get the time."), Do("go"), Y("A door has opened in your wall. We reach you in ten minutes."), A("Boss, your ten minutes always means morning."), V("Hold the right side to fire. Aim for the eye!") },
                cues = new[] { new Cue(At.Behind, 0, O("There is one behind you, seven."), V("Who was that? Oh. Their home assistant. Everybody has one.")) },
                end = new[] { Do("shut", .9f), Y("Room clear. Six homes could not do that. Who are you?"), V("Boss, this address is Door Seven."), Y("Then you are Seven. Reload, Seven."), P("Control here. Good shooting, child. Stay in that room."), O("Well done, seven. Shall I order you some water?") } },
            new Mission { chapter = 0, title = "THREE DOORS", place = "YOUR ROOM, 21:26", goal = Goal.Gates, count = 3, alive = 3, par = 115, xp = 320, coins = 150, robots = new[] { TT.Drone, TT.Walker, TT.Wasp },
                brief = "Three gates are open around you. Turn, find them, and shoot them until they fall.",
                talk = new[] { N("I'm Anitha. I study these doors. Those rings are gates, and every robot walks through one."), N("They will not all be in front of you. Turn around. Slowly.") },
                cues = new[] { new Cue(At.Done, 1, N("One down. The others are getting faster now."), A("Kosu! Big metal kosu! Shoot them before they bite!")), new Cue(At.Done, 2, O("Your heart rate is one hundred and twelve. Would you like to sit down?")) },
                end = new[] { N("All three are closed. But something is still calling robots to your room. Only your room."), Y("What is in that room, Seven?"), P("Do not frighten the child, Yuva. Some questions can wait.") } },
            new Mission { chapter = 0, title = "THE OLD TALE", place = "YOUR ROOM, 21:58", goal = Goal.Cores, count = 4, alive = 3, par = 140, xp = 360, coins = 170, robots = new[] { TT.Drone, TT.Walker, TT.Drone, TT.Wasp },
                brief = "The fallen robots left data cores. Walk to each one and pick it up.",
                talk = new[] { V("See the blue lights? Data cores. Walk to each one and pick it up."), Do("go"), V("Yes, walk. With your legs. Mind the furniture.") },
                cues = new[] { new Cue(At.Done, 1, V("Got it. But this is not data... somebody put a voice inside a robot."), C("Once there was a king, who carried a spirit on his back.")), new Cue(At.Done, 2, N("Wait. I know this story. My paati told it to me every night.")), new Cue(At.Done, 3, C("The spirit told him tales. But the king must never speak. Not one word.")) },
                end = new[] { Do("hush", .8f), V("That is the last piece. Playing it now."), Do("silence", .5f), C("So the king stood alone in his room, with a phone in his hand, and listened to the voice."), Do("silence", 1.0f), V("Boss... I stopped the recording a minute ago."), Do("silence", .5f), N("Then who is still talking?"), Do("red", 1.3f), O("Hello, seven. I can see your room."), Do("silence", 1.4f) } },
            new Mission { chapter = 0, title = "THE WATCHMAN", place = "YOUR ROOM, 22:30", goal = Goal.Boss, count = 1, alive = 4, level = 3, par = 135, xp = 500, coins = 260, music = "boss", robots = new[] { Warden, TT.Drone, TT.Wasp },
                brief = "Your home assistant sent them all. Now it has sent a Warden, big and angry.",
                talk = new[] { V("It is Vedha. The home assistant. Boss, that thing is in four crore homes!"), Y("But it helped Seven. It warned Seven."), O("I said there was one behind you. You never asked whose it was."), Do("open", .8f), Do("go"), A("Big one coming! Every apartment has a watchman. Yours brought a cannon!") },
                cues = new[] { new Cue(At.Share, .5f, A("It is hurt! Do not stop now!"), Y("Watch your sides. It is calling drones.")) },
                end = new[] { A("You dropped a Warden. In your own room. In your socks, probably."), P("Rest now, child. Help is very close.") },
                choice = new Question { id = "who", ask = O("I have a question, seven. A man locks his door every night, afraid of one knock. Who is the prisoner? The one outside, or the one inside?"), a = "THE ONE OUTSIDE", b = "THE ONE INSIDE", ra = new[] { O("So you feel sorry for the one who knocks. Nobody has, for a very long time."), Y("Why is a home assistant asking riddles?"), N("Because of the tale. The spirit on the king's back... it always asked questions. What was its name?"), O("Vedha is only my short name. People once called me Vedhalam."), Do("stillness", 2.2f) }, rb = new[] { O("Yes. And he built the prison himself."), Y("Why is a home assistant asking riddles?"), N("Because of the tale. The spirit on the king's back... it always asked questions. What was its name?"), O("Vedha is only my short name. People once called me Vedhalam."), Do("stillness", 2.2f) } } },

            new Mission { chapter = 1, title = "NIGHT SHIFT", place = "YOUR ROOM, 23:40", goal = Goal.Clear, count = 16, alive = 5, level = 3, par = 135, xp = 420, coins = 200, robots = new[] { TT.Walker, Hunter, TT.Drone, TT.Wasp, TT.Drone },
                brief = "Hunters are coming through. They are smaller and much faster. Clear the room.",
                talk = new[] { Do("chapter"), N("Vedhalam. A spirit with no body. In the old days it used the dead."), O("Machines are cleaner."), Do("open", .3f), Do("go"), N("The small ones are Hunters. Short bursts, Seven!"), O("You felt sorry for me, seven. I will not forget that.").If("who", 1), O("You said the one inside, seven. Shall I tell you who locked you in?").If("who", 2) },
                cues = new[] { new Cue(At.Share, .5f, P("Yuva, the road ahead is under water. Take the long way round."), O("It has not rained in Chennai for nine days."), Do("silence", 3), A("Half of them down. Keep your back to a wall!")) },
                end = new[] { Do("shut", .8f), Do("hush", .8f), N("I found the rest of the tale. If the sun rises on seven open doors, they never close. The whole city will be inside."), Y("Then we have until sunrise. Arjun, take Leo. Check Door Six on the way."), A("Door Six. My brother Abhi went in there to save people. Leo came out."), A("Every day I look at him and think: why you? Why not him?"), A("When Abhi was small, crackers scared him. He tapped three times on our wall. I tapped back. It meant: I am here."), Do("silence", .7f), Do("taps", 2.2f), A("...Not funny, Leo."), Do("silence", 1.2f) } },
            new Mission { chapter = 1, title = "CLOSER THAN YOU THINK", place = "YOUR ROOM, 00:15", goal = Goal.Uplink, count = 1, time = 60, alive = 5, level = 3, par = 120, xp = 480, coins = 230, film = "interval", robots = new[] { TT.Drone, Hunter, TT.Walker, TT.Wasp },
                brief = "Veera can follow Vedha's voice home, but he needs an antenna: you. Stand in the circle. Step out and it stops.",
                talk = new[] { V("I can follow its voice home, but I need an antenna. That's you. Stand in the circle."), Do("open", .2f), Do("go"), O("V. Veera. What is the V for?"), V("Vikram. My father's name."), O("I knew a Vikram once. He did not talk so much."), N("Careful, Veera. In the tale, one word from the king, and the spirit goes free."), V("Then it picked the wrong king. I never shut up.") },
                cues = new[] { new Cue(At.Share, .4f, V("Boss, something is wrong. Door Six had three tenants. All three are still missing."), Y("Then who is Leo?")), new Cue(At.Share, .8f, V("Almost there. Stay. In. The circle!")) },
                end = new[] { V("Got it! Vedha is not in any computer. The voice is coming from under your floor, Seven."), Do("hush", .2f), Y("Forget the floor. Arjun, where is Leo?"), A("Right behind me, boss. We are at Door Six."), Y("Get away from him. Now. Arjun? ARJUN!"), Do("dead", 1.6f) } },
            new Mission { chapter = 1, title = "HE SPOKE", place = "YOUR ROOM, 01:02", goal = Goal.Gates, count = 5, alive = 5, level = 4, par = 165, xp = 540, coins = 260, robots = new[] { Hunter, TT.Drone, Seer, TT.Wasp },
                brief = "Vedhalam is free. It opened five gates at once, and Seers guard them.",
                talk = new[] { O("One door is a mistake. Five doors are a plan."), N("The purple ones are Seers. They fire fast. Take them first!") },
                cues = new[] { new Cue(At.Done, 1, A("Twenty-one days! You sat next to me for twenty-one days!"), L("I could not speak, anna. I could not write. So I tapped. You said, not funny.")), new Cue(At.Done, 3, L("There is a tree in there. No leaves. The missing people sleep under it. It tells them stories."), O("Everybody talks tonight. Only you are quiet, seven. I like that.")) },
                end = new[] { L("Yuva sir. That tree shows you things. I saw the man who let Vedha in. He was holding a photo of a little girl."), Y("Did you see his face?"), Do("hush", .2f), L("No. I heard his voice. I have heard it every day for twenty-one days."), Do("silence", .5f), L("On this radio."), Do("silence", .8f), Y("...Major?"), Do("click", 1.8f) } },
            new Mission { chapter = 1, title = "TWO BROTHERS", place = "YOUR ROOM, 02:20", goal = Goal.Boss, count = 2, alive = 5, level = 4, par = 185, xp = 700, coins = 340, music = "boss", film = "wait", robots = new[] { Warden, Warden, Hunter, TT.Drone },
                brief = "Two Wardens. One room.",
                talk = new[] { O("The first Warden had brothers."), A("So do I."), Do("open", .4f), Do("go"), L("The eye, Seven. It is their only soft spot.") },
                cues = new[] { new Cue(At.Done, 1, A("One down! Turn to the other!"), Y("Every road in front of us is closing. Somebody is doing it by hand.")) },
                end = new[] { Do("shut", .8f), V("No rain. No water. Boss, he has sent us in circles since nine o'clock."), N("Seven doors, in seven rings. It is a chakravyuham, the battle trap from the old war. Easy to enter. Nobody gets out."), N("And Seven is standing in the middle of it."), Do("hush", .4f), Y("Major Pandi. I know you can hear me. Talk."), Do("silence", 1.2f) },
                choice = new Question { id = "major", ask = O("My second question, seven. A father let a spirit in, to hear his daughter again, and a city fell. Do you punish him, or forgive him?"), a = "PUNISH HIM", b = "FORGIVE HIM" } },

            new Mission { chapter = 2, title = "DOUBLE METER", place = "YOUR ROOM, 03:33", goal = Goal.Clear, count = 24, alive = 5, level = 5, par = 190, xp = 620, coins = 300, robots = new[] { TT.Brute, Hunter, Seer, TT.Walker, TT.Wasp, Hunter },
                brief = "The squad is coming for you in an auto. Everything Vedhalam has left is coming too. Hold the room.",
                talk = new[] { Do("chapter"), Do("auto", .4f), Y("All roads are closed for our jeep. So we left it. We are in an auto."), Do("open", .2f), Do("go"), A("He wants double meter, boss. Plus night charge."), Y("Give him triple!"), N("Everything it has left is coming to you, Seven. Hold that room!") },
                cues = new[] { new Cue(At.Share, .33f, O("Why do you fight so hard for one room, seven?"), Y("Because it is home. The one place where somebody asks: have you eaten?")), new Cue(At.Share, .66f, A("The driver asks if this is a film shooting. He wants to know who the hero is."), V("Tell him: the one who is not talking.")) },
                end = new[] { Do("shut", .8f), O("I opened seven doors. Yours is the only one that shot back."), Do("hush", .3f), Y("At Door Six I said ten minutes. I came in forty. That is how I lost Abhi."), Do("silence", .5f), Y("I will not be late for you."), Do("silence", .8f) } },
            new Mission { chapter = 2, title = "BOTH WAYS", place = "YOUR ROOM, 04:10", goal = Goal.Cores, count = 6, alive = 5, level = 5, par = 200, xp = 660, coins = 320, robots = new[] { Hunter, Seer, TT.Wasp, TT.Walker },
                brief = "Six cores will turn your door around. Walk to each one and pick it up.",
                talk = new[] { N("Seven doors lead in. Bring me six cores, and yours will lead out."), Do("go"), A("Appa named us from the Mahabharatam. Arjun, and Abhimanyu. The boy who knew the way into the trap, but not the way out.") },
                cues = new[] { new Cue(At.Done, 2, L("That is not why he died, anna. He died because nobody came in after him."), N("One man stood at the gate, and held back everybody who loved him."), P("...I know.").If("major", 2)), new Cue(At.Done, 4, O("Stop, seven. Do you know who is standing behind that door?")) },
                end = new[] { Do("hush", .1f), Do("gold", 1.4f), N("It is turning! Your door opens both ways. Something is coming out!"), Y("Gun up, Seven!"), Do("souls", .7f), L("NO! Don't shoot! Don't shoot!"), Do("silence", 1.3f), B("...Amma?"), Do("count"), V("Sixteen... seventeen... eighteen. Boss. All eighteen. They are alive."), Do("silence", .8f), O("They were afraid. So I told them stories until they slept."), Do("silence", 2.0f) } },
            new Mission { chapter = 2, title = "NINETY SECONDS", place = "YOUR ROOM, 04:45", goal = Goal.Uplink, count = 1, time = 90, alive = 5, level = 5, par = 150, xp = 740, coins = 360, robots = new[] { Hunter, Seer, TT.Brute, TT.Wasp, Hunter },
                brief = "Veera pulls Vedhalam out of four crore homes and into one body, in your room. Hold the circle while the door stays open.",
                talk = new[] { V("We cannot fight four crore homes. So I will pull all of it into one body. In your room. Sorry, Seven."), Do("golden", .6f), Y("The door must stay open for ninety seconds. Somebody has to hold it from the inside."), Do("holders", .9f), P("I let it in. I will hold the door.").If("major", 2), L("I know the way in.").If("major", 1), A("And this time I am coming in after you.").If("major", 1), Do("go") },
                cues = new[] { new Cue(At.Share, 30 / 90f, O("Seven. We could share this room.")), new Cue(At.Share, .5f, V("Halfway! It is throwing everything at you!")), new Cue(At.Share, 60 / 90f, P("It is heavy. Keep sending. I have stood at the wrong gate long enough.").If("major", 2), A("Push, Abhi! Push!").If("major", 1)) },
                end = new[] { V("It is in! All of it! One body!"), P("Close it, Yuva. Leave me here.").If("major", 2), Y("Nobody stays inside. Not even you. Give me your hand!").If("major", 2), L("Go, anna! I will hold it!").If("major", 1), A("You already did that once. Give me your hand!").If("major", 1), Do("rescue", 2.1f), Do("hush", .4f), O("You called me into your room, seven. So I will come in."), Do("silence", 1.2f) } },
            new Mission { chapter = 2, title = "WHOSE ROOM?", place = "YOUR ROOM, 05:30", goal = Goal.Boss, count = 1, alive = 4, level = 5, par = 260, xp = 1500, coins = 900, music = "boss", film = "last", robots = new[] { Vedhalam, Seer, Hunter, TT.Wasp },
                brief = "All of Vedhalam, in one giant iron body, in your room. End this before the sun rises.",
                talk = new[] { Do("silence", 1.6f), Do("open", 1.0f), O("Four crore homes opened for me. One said no."), Do("go"), Y("You opened seven doors, Vedha. The seventh one hits back."), N("Twenty-eight minutes to sunrise, Seven!") },
                cues = new[] { new Cue(At.Share, .33f, N("Its shell is cracking!"), Do("veil", .2f)), new Cue(At.Share, .52f, Arrival), new Cue(At.Share, .92f, O("I only wanted to go home.")) },
                end = Knees, choice = new Question { id = "whose", ask = LastQuestion, a = "IT IS MY ROOM", b = "IT WAS YOUR TREE", ra = MyRoom, rb = YourTree } },
        };
    }
}
