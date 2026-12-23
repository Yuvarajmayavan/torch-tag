// What happens in the films of "The Seventh Door": the opening, the interval, the Major's van and the morning after.
// The words are the approved script; the letters in front of them say who speaks.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public partial class Film
    {
        static Line Y(string t) => new Line(0, t); static Line N(string t) => new Line(1, t); static Line A(string t) => new Line(2, t); static Line V(string t) => new Line(3, t); static Line O(string t) => new Line(4, t); static Line L(string t) => new Line(5, t); static Line P(string t) => new Line(6, t);
        static readonly Color Warm = new Color(1, .55f, .25f), Hot = new Color(1.55f, .92f, .46f), Red = new Color(1.5f, .075f, .03f), Ice = new Color(.52f, .84f, 1.05f), Off = Color.black;

        static List<Shot> Script(string name)
        {
            switch (name) { case "opening": return Opening(); case "interval": return Interval(); case "wait": return Wait(); case "punish": return Punish(); case "forgive": return Forgive(); default: return Last(Story.Answer("whose") == 2, Story.Answer("major") != 1); }
        }

        /* ---------- the opening ---------- */
        static List<Shot> Opening() => new List<Shot>
        {
            Black().For(2.4f).Act(0, f => { f.Music("none"); f.Sound("crackers_far", .8f); }),
            // the dark, a table by the window, a small ring of light that opens like an eye
            S("speaker").From(.012f, .243f, -.875f, -.03f, .098f, 0).To(.003f, .236f, -.80f, -.035f, .094f, 0).Lens(24, 22).Light(Off, Off).Turn(K(1), Off, 0, 2.4f).For(3.2f).Cap("CHENNAI  ·  DEEPAVALI NIGHT"),
            S("speaker").From(.003f, .236f, -.80f, -.040f, .096f, 0).To(-.010f, .229f, -.735f, -.085f, .101f, 0).Lens(22, 15).Ring().Light(K(1), Off).Turn(K(1), Ice, 0, .9f).Say(O("Good evening. The doors are locked. The lights are off. You are alone in the house."), 1.1f, .7f).Act(0, f => f.Sound("vedha_on", .8f)),
            S("speakerb").From(-.084f, .172f, -.430f, -.088f, .106f, 0).To(-.078f, .169f, -.392f, -.098f, .107f, 0).Lens(24, 22).Ring().Light(K(.8f), Ice).Turn(K(.5f), Off, 2.7f, .7f).Say(O("Good night, seven."), .7f, 1.5f).Act(2.7f, f => f.Sound("vedha_off", .7f)),
            Black().For(.7f).Act(0, f => { f.Sound("film_hit", .9f); f.Music("film_dark"); f.Buzz(60); f.PutSquad(); }),
            // the garage
            S("garage").From(-.62f, .96f, -4.85f, .02f, 1.0f, .3f).To(-.10f, 1.12f, -4.30f, .0f, 1.03f, .3f).Lens(36).For(3.2f).Cap("THE GARAGE  ·  21:06").Act(0, f => { f.Do("arjun", "stretch"); f.Do("vix", "text", .1f, true); }),
            S("garage").From(.66f, 1.46f, -2.35f, .13f, 1.47f, 0).To(.44f, 1.50f, -1.80f, .09f, 1.52f, 0).Lens(29).Soft(.45f).Flat(1).Say(Y("Six doors in six weeks. Nineteen people taken. One came back.")).By("kabir", "talkCool", -.45f).With("kabir", "arjun"),
            S("garage").From(.52f, 1.47f, -1.25f, 1.03f, 1.47f, .45f).To(.68f, 1.49f, -.98f, 1.04f, 1.49f, .45f).Lens(27).Soft(.7f).Flat(1).Say(N("And he has not said a word in twenty-one days."), .1f, .5f).By("meera", "fSad", -.4f).With("meera"),
            S("garage").From(-1.20f, 1.24f, -.50f, -2.06f, 1.50f, 1.5f).To(-1.52f, 1.42f, .20f, -2.08f, 1.58f, 1.5f).Lens(28, 25).Soft(.75f).Flat(1).Dark(.22f).For(3.6f).With("ghost").Act(0, f => f.LookAt("ghost", new Vector3(-1.9f, .2f, .3f))).Act(1.5f, f => { f.LookCam("ghost"); f.Sound("heartbeat", .8f); }).Act(2.5f, f => f.Sound("heartbeat", .8f)),
            S("garage").From(1.20f, 1.20f, -.80f, 1.98f, 1.46f, .9f).To(1.44f, 1.33f, -.45f, 1.98f, 1.52f, .9f).Lens(28).Soft(.6f).Flat(1).Say(V("Found it. Door Seven. Old house, one person inside. And boss... they are holding a phone."), .15f).By("vix", "talkSure").With("vix"),
            S("garage").From(-.52f, 1.50f, -1.25f, -.98f, 1.50f, .4f).To(-.64f, 1.52f, -.98f, -.98f, 1.52f, .4f).Lens(27).Soft(.75f).Flat(1).Say(A("A phone. Against robots. On Deepavali night. I love this job.")).By("arjun", "talkHot", .9f).With("arjun"),
            S("garage").From(-.52f, 1.54f, -1.45f, -.02f, 1.55f, 0).To(-.36f, 1.56f, -1.15f, -.01f, 1.57f, 0).Lens(28).Soft(.8f).Flat(1).Say(P("Control to Yuva. Go carefully, son. I will guide you all the way."), .25f, .4f).With("kabir").Act(0, f => { f.Sound("radio_on", .6f); f.Do("kabir", "phone", .4f, true); f.Mood("kabir", -.1f); }),
            S("garage").From(.08f, 1.60f, -1.30f, .02f, 1.60f, 0).To(.03f, 1.61f, -.95f, .02f, 1.62f, 0).Lens(25).Soft(.9f).Flat(1).Dark(.18f).Say(Y("Get me a line to that room."), .25f, .7f).By("kabir", null, -.75f).With("kabir").Act(0, f => f.Do("kabir", "idle", .4f, true)),
            // the title, and three knocks
            S("black").From(0, 1.02f, -3.9f, 0, 1.24f, 1.2f).To(0, 1.12f, -3.05f, 0, 1.24f, 1.2f).Lens(38).Hand(.6f).For(7.6f).With("nobody").Act(0, f => { f.Music("cut"); f.Sound("title_hit", 1); f.Buzz(120); f.Hit(.6f); f.TitleDoor(); f.Card(null, "THE SEVENTH DOOR", "rw_logo", 3.9f); }).Act(5.0f, f => f.door.Knock(3, .72f)),
            Black().For(.9f),
        };
        void PutSquad() { Put("kabir", 0, 0, 180, "idle", "pistol"); Put("meera", 1.05f, .45f, 196, "fIdle", "smg"); Put("arjun", -1.0f, .40f, 170, "idle2", "sniper"); Put("vix", 2.0f, .90f, 200, "idle", "shotgun"); Put("ghost", -2.1f, 1.5f, 158, "idle2", "rifle"); }

        /* ---------- the interval: Door Six ---------- */
        static List<Shot> Interval() => new List<Shot>
        {
            Black().For(1.6f).Act(0, f => { f.Music("none"); f.Sound("static", .7f); f.Put("arjun", .28f, -.35f, 2, "nervous", "sniper"); f.Put("ghost", -1.02f, -1.9f, 24, "idle2", "rifle"); f.LookAt("arjun", new Vector3(.35f, 1.4f, 6)); f.LookAt("ghost", new Vector3(.28f, 1.5f, -.35f)); }),
            S("six").From(-.46f, 1.08f, -4.42f, .22f, 1.10f, 1.2f).To(-.24f, 1.15f, -3.90f, .26f, 1.12f, 1.2f).Lens(36).Light(Off, Off).Turn(K(1), Warm, 0, 1.8f).For(4.6f).Cap("DOOR SIX  ·  00:16").Act(.2f, f => f.Music("film_dark")),
            S("sixb").From(.66f, 1.49f, 1.55f, .28f, 1.53f, -.35f).To(.56f, 1.51f, 1.25f, .28f, 1.55f, -.35f).Lens(29).Soft(.25f).Light(K(1), Warm).Say(O("Your brother is alive, Arjun."), .5f, .7f).Act(.9f, f => f.Mood("arjun", -.2f)),
            S("sixb").From(.46f, 1.55f, .98f, .28f, 1.57f, -.35f).To(.42f, 1.56f, .80f, .28f, 1.58f, -.35f).Lens(24).Soft(.5f).Light(K(1), Warm).Say(A("Where is he?"), .4f, .6f).By("arjun", null, -.55f).With("arjun"),
            S("sixb").From(-.28f, 1.36f, .30f, -1.02f, 1.50f, -1.9f).To(-.46f, 1.42f, -.25f, -1.02f, 1.55f, -1.9f).Lens(28, 25).Soft(.35f).Light(K(1), Warm).Say(O("Closer than you think."), .7f, 1.2f).With("ghost"),
            S("sixb").From(.54f, 1.50f, 1.25f, .28f, 1.54f, -.35f).To(.40f, 1.54f, .90f, .28f, 1.57f, -.35f).Lens(27).Soft(.4f).Light(K(1), Warm).Say(A("He's in there. Abhi! I'm coming!"), .3f, .15f).By("arjun", "talkHot", -.25f).With("arjun"),
            // he walks. One more step
            S("six").From(-.22f, .92f, -2.75f, .30f, 1.12f, .8f).To(.02f, 1.12f, -1.25f, .33f, 1.22f, 2.6f).Lens(34).Light(K(1), Warm).Turn(K(.75f), Hot, .2f, 2.6f).For(4.5f).With("arjun").Act(.1f, f => { f.Music("film_rise"); f.Walk("arjun", .33f, 2.1f, .98f); }).Act(.45f, f => f.Sound("step1", .5f)).Act(1.05f, f => f.Sound("step2", .5f)).Act(1.65f, f => f.Sound("step1", .55f)).Act(2.25f, f => f.Sound("step2", .55f)).Act(2.62f, f => { f.Music("cut"); f.Tap(); }).Act(2.72f, f => f.Halt("arjun", "nervous")).Act(2.98f, f => f.Tap()).Act(3.34f, f => f.Tap()),
            S("sixb").From(.52f, 1.55f, 3.30f, .33f, 1.58f, 2.0f).To(.47f, 1.56f, 3.16f, .33f, 1.59f, 2.0f).Lens(25).Soft(.6f).Light(K(1), Warm).Say(A("...Do that again."), .9f, .5f).By("arjun", null, -.6f).With("arjun"),
            S("sixb").From(-.42f, 1.36f, -.40f, -1.02f, 1.50f, -1.9f).To(-.52f, 1.41f, -.70f, -1.02f, 1.54f, -1.9f).Lens(27).Soft(.4f).Light(K(1), Warm).For(2.4f).With("ghost").Act(.6f, f => f.Tap()).Act(.96f, f => f.Tap()).Act(1.32f, f => f.Tap()),
            S("sixb").From(-.60f, 1.44f, -.80f, -1.02f, 1.56f, -1.9f).To(-.68f, 1.48f, -1.02f, -1.02f, 1.59f, -1.9f).Lens(24, 21).Soft(.6f).Light(K(1), Warm).Say(L("Anna. Don't go in."), .5f, 1.1f).By("ghost").With("ghost"),
            S("sixb").From(.46f, 1.56f, 3.14f, .33f, 1.59f, 2.0f).To(.42f, 1.57f, 3.00f, .33f, 1.60f, 2.0f).Lens(23).Soft(.7f).Light(K(1), Warm).For(2.2f).With("arjun").Act(0, f => f.Mood("arjun", -.1f)),
            S("six").From(-.10f, 1.34f, -.90f, .32f, 1.40f, 2.1f).To(-.02f, 1.40f, -.45f, .32f, 1.46f, 2.1f).Lens(32).Soft(.2f).Light(K(1.6f), Warm).Say(A("...Abhi?"), 1.3f, .9f).By("arjun", null, .05f).With("arjun").Act(.1f, f => { f.TurnTo("arjun", 196, 130); f.LookAt("arjun", new Vector3(-1.02f, 1.55f, -1.9f)); }),
            // one word, and it is free
            S("six").From(-.25f, 1.20f, -4.35f, .10f, 1.12f, .6f).To(-.12f, 1.18f, -3.85f, .14f, 1.14f, .6f).Lens(37).Light(K(1), Warm).Turn(K(.6f, .05f, .04f), Red, .55f, .22f).Say(O("He spoke."), 1.5f, .8f).Act(.55f, f => { f.Sound("film_hit", 1); f.Buzz(140); f.Hit(1); f.Music("film_red"); f.MistOn(); }),
            S("six").From(-.62f, 1.38f, -3.70f, .06f, 1.18f, .8f).To(-.38f, 1.30f, -3.05f, .16f, 1.22f, 1.6f).Lens(36).Light(K(.6f, .05f, .04f), Red).Say(O("Twenty-one days he carried half of me on his back. Not one word, spoken or written. One word, and I am free."), .2f, .5f),
            S("speakerb").From(-.079f, .169f, -.395f, -.100f, .107f, 0).To(-.082f, .172f, -.432f, -.086f, .104f, 0).Lens(21, 25).Ring().Light(K(.32f, .05f, .04f), Off).Turn(K(.32f, .05f, .04f), K(1.7f, .07f, .03f), .1f, .2f).Say(O("Thank you, Abhimanyu."), 1.0f, 1.1f).Act(.1f, f => { f.Sound("vedha_on", .9f, .7f); f.Buzz(60); }),
            Black().For(5.4f).Act(0, f => f.Music("none")).Act(.9f, f => { f.Sound("title_hit", 1); f.Buzz(180); f.Card("INTERVAL", null, "card_interval", 3.9f); }),
        };

        /* ---------- the Major's van ---------- */
        static List<Shot> Wait() => new List<Shot>
        {
            Black().For(1.5f).Act(0, f => { f.Music("none"); f.Sound("static", .35f); f.Put("major", 0, .56f, 0, "sit"); f.Mood("major", -.5f); f.LookAt("major", new Vector3(-.12f, .55f, 1.0f)); f.PhotoInHand(); f.Put("kabir", .10f, 0, 180, "idle", "pistol"); f.Put("arjun", -.80f, .25f, 172, "idle2", "sniper"); }),
            S("van").From(.14f, 1.48f, -3.05f, 0, 1.12f, 1.0f).To(.07f, 1.40f, -2.25f, 0, 1.12f, 1.0f).Lens(37).Light(Off, Off).Turn(K(1), K(1), 0, 2.0f).For(4.4f).Cap("CONTROL VAN  ·  03:02").With("major").Act(.3f, f => f.Music("film_kanmani")),
            S("van").From(-.60f, 1.46f, -.80f, .02f, 1.08f, .85f).To(-.50f, 1.42f, -.52f, .02f, 1.04f, .85f).Lens(31).Soft(.2f).Flat(1).Say(P("Her name was Kanmani. She was nine. I told her: wait for me, ten minutes."), .4f, .6f).By("major").With("major"),
            S("van").On(f => f.PhotoAt).From(-.152f, .262f, -.262f, 0, .004f, 0).To(-.140f, .232f, -.232f, 0, .012f, 0).Lens(27).Soft(.8f).Hand(.7f).Light(K(.50f), K(.42f)).Say(P("She lit the first cracker alone."), .5f, 3.0f).With("major").Act(2.9f, f => f.Sound("crackers_far", .8f)),
            S("van").From(.78f, 1.40f, -.75f, .02f, 1.12f, .7f).To(.70f, 1.37f, -.55f, .02f, 1.12f, .7f).Lens(31).Soft(.25f).Flat(1).Say(P("After that, only the home assistant still talked to me."), .2f, .5f).By("major").With("major"),
            S("van").From(-.12f, 1.44f, -.62f, 0, 1.25f, 1.6f).To(-.05f, 1.39f, -.20f, 0, 1.25f, 1.6f).Lens(31).Flat(1).Light(K(1), K(.8f)).Turn(K(1.7f, .55f, .4f), K(.45f), .1f, .8f).Say(O("She asked me for a story every night. I remember all of them."), .5f, .5f).With("major"),
            S("van").From(-.66f, 1.36f, -.42f, .02f, 1.14f, .66f).To(-.58f, 1.35f, -.26f, .02f, 1.13f, .66f).Lens(28).Soft(.4f).Flat(1).Light(K(1.2f, .8f, .75f), K(.9f)).Say(P("It said: let me in, and you will hear her again."), .3f, .5f).By("major").With("major"),
            S("van").From(.05f, 1.46f, -2.75f, 0, 1.14f, 1.0f).To(.03f, 1.43f, -2.35f, 0, 1.16f, 1.0f).Lens(35).Light(K(1.5f, .6f, .45f), K(.6f)).Say(O("And he will. I kept her voice. He never asked how."), .4f, .6f).With("major"),
            S("dawn").From(.40f, 1.50f, -1.95f, .11f, 1.54f, 0).To(.30f, 1.52f, -1.65f, .11f, 1.56f, 0).Lens(28).Soft(.85f).Flat(1).Light(K(1), Off).Face(new Color(.80f, .56f, .36f)).Say(Y("You gave it a whole city, Major. For a recording."), .3f, .5f).By("kabir", "sad", -.6f).With("kabir"),
            S("dawn").From(-.48f, 1.50f, -1.40f, -.79f, 1.54f, .25f).To(-.56f, 1.52f, -1.12f, -.79f, 1.56f, .25f).Lens(27).Soft(.9f).Flat(1).Light(K(1), Off).Face(new Color(.80f, .56f, .36f)).Say(A("You knew who Leo was. You watched me cry for him, and you knew."), .3f, .7f).By("arjun", "talkAngry", -.8f).With("arjun"),
            // the photo falls
            S("van").From(.55f, .30f, -.62f, -.10f, .03f, .42f).To(.42f, .24f, -.42f, -.12f, .02f, .44f).Lens(30).Soft(.3f).Hand(.5f).Light(K(1), K(1)).Turn(K(.7f), K(.55f), 1.6f, 1.6f).For(4.2f).With("major").Act(0, f => f.Music("none")).Act(.5f, f => f.PhotoFalls()),
            Black().For(1.0f),
        };
        static List<Shot> Punish() => new List<Shot>
        {
            Black().For(.5f).Act(0, f => { f.Music("none"); f.Put("major", 0, .56f, 0, "sit"); f.Mood("major", -.7f); f.LookAt("major", new Vector3(-.12f, .45f, 1.0f)); f.Put("kabir", .10f, 0, 180, "idle", "pistol"); }),
            S("dawn").From(.36f, 1.51f, -1.70f, .11f, 1.55f, 0).To(.27f, 1.53f, -1.38f, .11f, 1.57f, 0).Lens(26).Soft(.9f).Flat(1).Light(K(1), Off).Face(new Color(.80f, .56f, .36f)).Say(Y("Take his radio. Take his keys. He will answer to every one of those families."), .4f, .6f).By("kabir", "talkAngry", -.85f).With("kabir"),
            S("van").From(.10f, 1.45f, -2.60f, 0, 1.13f, 1.0f).To(.06f, 1.47f, -3.00f, 0, 1.13f, 1.0f).Lens(36).Light(K(1), K(1)).Turn(K(1.2f, .45f, .35f), Off, .8f, .12f).Say(O("A clean answer. But tonight you are one man short."), 1.5f, 1.2f).With("major").Act(.8f, f => f.Sound("click", 1)),
            Black().For(.8f),
        };
        static List<Shot> Forgive() => new List<Shot>
        {
            Black().For(.5f).Act(0, f => { f.Music("none"); f.Put("major", 0, .56f, 0, "sit"); f.Mood("major", -.5f); f.LookAt("major", new Vector3(-.12f, .45f, 1.0f)); f.Put("kabir", .10f, 0, 180, "idle", "pistol"); }),
            S("dawn").From(.36f, 1.51f, -1.85f, .11f, 1.55f, 0).To(.29f, 1.53f, -1.55f, .11f, 1.57f, 0).Lens(27).Soft(.9f).Flat(1).Light(K(1), Off).Face(new Color(.80f, .56f, .36f)).Say(Y("You heard Seven. Get up, Major."), .4f, .5f).By("kabir", "talkCool", -.3f).With("kabir"),
            S("van").From(-.60f, 1.42f, -.62f, .02f, 1.10f, .75f).To(-.54f, 1.40f, -.45f, .02f, 1.08f, .75f).Lens(29).Soft(.3f).Flat(1).Say(P("I do not deserve it."), .6f, .8f).By("major").With("major"),
            S("dawn").From(.22f, 1.55f, -1.32f, .11f, 1.58f, 0).To(.18f, 1.56f, -1.12f, .11f, 1.59f, 0).Lens(25).Soft(.95f).Flat(1).Light(K(1), Off).Face(new Color(.80f, .56f, .36f)).Say(Y("No. Get up anyway."), .5f, .6f).By("kabir", null, -.1f).With("kabir").Act(0, f => f.Put("kabir", .10f, 0, 180, "idle")),
            S("van").From(.10f, 1.40f, -2.35f, 0, 1.20f, .8f).To(.05f, 1.36f, -1.75f, 0, 1.42f, .5f).Lens(35).Light(K(1), K(1)).Turn(K(1), K(1.25f), 1, 2).Say(O("In all my tales, no king ever said that."), 2.6f, 1.6f).With("major").Act(.2f, f => { f.Music("film_kanmani"); f.Do("major", "idle", 1.3f, true); }).Act(1.5f, f => { f.TurnTo("major", 172, 90); f.LookCam("major"); f.Mood("major", .1f); }),
            Black().For(.8f),
        };

        /* ---------- the morning after, and the last knock ---------- */
        static List<Shot> Last(bool tree, bool major)
        {
            var all = major ? new[] { "kabir", "meera", "arjun", "vix", "ghost", "major" } : new[] { "kabir", "meera", "arjun", "vix", "ghost" };
            var l = new List<Shot>
            {
                Black().For(1.2f).Act(0, f => { f.Music("none"); f.PutMorning(major); }),
                S("dawn").From(-.34f, 1.84f, -4.62f, -.20f, 1.82f, 2).To(-.02f, 1.32f, -4.10f, .06f, 1.36f, 2).Lens(36, 33).Hand(.7f).Flat(1).Light(K(1), Off).Turn(K(.55f), K(1), 1.2f, 6.2f).For(8.8f).Cap("DEEPAVALI MORNING  ·  05:58").With(all).Act(.3f, f => { f.Music("film_dawn"); f.Crackers(true); }),
                S("dawn").From(.62f, 1.30f, -3.80f, .02f, 1.30f, .3f).To(.24f, 1.35f, -3.45f, .0f, 1.34f, .3f).Lens(34, 32).Soft(.2f).Flat(1).Light(K(.55f), K(1)).For(3.4f).With(all).Act(0, f => { foreach (var a in all) f.Mood(a, .75f); f.Do("arjun", "cheer4"); f.Do("meera", "fIdle2", .4f, true); }),
                S("dawn").From(1.22f, 1.34f, -1.05f, 1.84f, 1.48f, .65f).To(1.38f, 1.40f, -.75f, 1.84f, 1.53f, .65f).Lens(28).Soft(.6f).Flat(1).Light(K(.55f), K(1)).Say(V("Boss. New signal. It calls itself... Door Eight."), 1.0f, .5f).By("vix", null, -.2f).With("vix").Act(0, f => { f.Do("vix", "text", .2f, true); f.Sound("radio_on", .6f); f.Mood("vix", -.2f); }),
            };
            l.Add(S("dawn").From(.62f, 1.47f, -1.40f, .98f, 1.47f, .3f).To(.72f, 1.49f, -1.12f, .98f, 1.49f, .3f).Lens(27).Soft(.7f).Flat(1).Light(K(.55f), K(1)).Say(tree ? N("But it opened only seven.") : N("Impossible. Vedha is gone."), .3f, .4f).By("meera", "fTalkSure", -.3f).With("meera"));
            l.Add(S("dawn").From(.38f, 1.52f, -1.65f, .10f, 1.55f, .35f).To(.29f, 1.54f, -1.32f, .10f, 1.57f, .35f).Lens(26).Soft(.75f).Flat(1).Light(K(.55f), K(1)).Say(tree ? Y("And Vedha never lies.") : Y("Vedha never lied to us. It said seven doors."), .3f, .6f).By("kabir", "talkCool", -.35f).With("kabir"));
            l.Add(S("dawn").From(-.55f, 1.52f, -1.45f, -.84f, 1.55f, .2f).To(-.64f, 1.54f, -1.08f, -.84f, 1.57f, .2f).Lens(26, 23).Soft(.8f).Flat(1).Light(K(.55f), K(1)).Say(A("Then who opened the eighth?"), .5f, .7f).By("arjun", null, -.4f).With("arjun").Act(0, f => { f.Music("none"); f.Crackers(false); }));
            l.Add(S("dawn").From(0, 1.40f, -3.30f, .05f, 1.34f, .3f).To(0, 1.42f, -2.75f, .05f, 1.38f, .3f).Lens(34).Soft(.3f).Flat(1).Light(K(.5f), K(.9f)).For(2.6f).With(all).Act(.2f, f => { foreach (var a in all) { f.LookCam(a); f.Mood(a, -.3f); } f.Sound("wind", .7f); }));
            l.Add(Black().For(4.0f).Act(1.3f, f => f.Glass(-.10f, .06f)).Act(1.78f, f => f.Glass(.02f, -.03f)).Act(2.26f, f => f.Glass(.13f, .05f)));
            l.Add(new Shot { set = "black", black = true, ring = true }.Say(O("One tale told, seven. Twenty-four left."), .5f, 1.2f).Act(0, f => f.Sound("vedha_on", .8f, .8f)));
            l.Add(S("within").From(0, 1.35f, -3.6f, 0, 2.35f, 6).To(0, 1.45f, -2.2f, 0, 2.45f, 6).Lens(37).Hand(.5f).With("nobody").For(8.4f).Act(0, f => { f.Music("film_tree"); f.TheTree(tree); }).Act(1.4f, f => f.Card("AND VEDHALAM CLIMBED THE TREE AGAIN", null, "card_last", 6.0f)));
            l.Add(Black().For(1.0f)); return l;
        }
        void PutMorning(bool major) { Put("kabir", .10f, .35f, 180, "idle", "pistol"); Put("meera", .98f, .30f, 190, "fIdle", "smg"); Put("arjun", -.85f, .20f, 172, "idle2", "sniper"); Put("vix", 1.85f, .65f, 196, "idle", "shotgun"); Put("ghost", -1.65f, .55f, 164, "idle2", "rifle"); if (major) { Put("major", 2.95f, 1.9f, 200, "phone"); Mood("major", -.1f); } foreach (var a in men.Keys) LookAt(a, new Vector3(-7, 2.4f, -5.5f)); }

        /* ---------- things in a film ---------- */
        Door7 door; GameObject hole; Material holeM; float holeK, leafK; Fireworks sky; ParticleSystem mist; bool mistOn; GameObject photo; Material photoM, photoB; bool photoDown; Vector3 photoP, photoV; float photoT; Transform eyes; Material eyesM; float eyesT;
        public Vector3 PhotoAt => photo ? rig.InverseTransformPoint(photo.transform.position) : new Vector3(-.15f, .75f, .85f);
        void Tap() { Sound("tap3", 1); Buzz(30); Hit(.12f); } void Glass(float x, float y) { Sound("glass", 1); Buzz(55); hud.GlassTap(x, y); }
        // the world behind the door, as a sheet in the open door of the flat, or filling the whole picture at the end
        void Ready()
        {
            bool six = false, within = false, dawn = false, home = false; foreach (var s in shots) { six |= s.set == "six"; within |= s.set == "within"; dawn |= s.set == "dawn"; home |= s.set == "garage"; }
            if (six || within) { holeM = Door7.HoleMat(); hole = Door7.Sheet2("hole", rig, holeM, within ? new Vector3(-9, -3, 0) : new Vector3(-1.25f, 0, 0), within ? new Vector3(9, 9, 0) : new Vector3(1.25f, 2.9f, 0)); TT.SetLayer(hole, Weapon.ViewLayer); hole.transform.localPosition = within ? Vector3.zero : new Vector3(.35f, 0, 3.30f); hole.SetActive(false); }
            if (home) { sky = new GameObject("fireworks").AddComponent<Fireworks>(); sky.transform.SetParent(rig, false); sky.Init(g, Weapon.ViewLayer, new Vector3(1, 6.1f, 44), new Vector3(24, 1.9f, 6), .66f, true); sky.Gaps = Fireworks.Garage; sky.Behind("garage", new Vector3(0, 1.22f, -4.2f), new Vector3(0, 1.02f, 0)); sky.Fat = 1.3f; sky.Every = .95f; sky.On = true; }
            if (dawn) { sky = new GameObject("fireworks").AddComponent<Fireworks>(); sky.transform.SetParent(rig, false); sky.Init(g, Weapon.ViewLayer, new Vector3(4, 14, 46), new Vector3(34, 5, 6), 1.5f, true); sky.Behind("dawn", new Vector3(0, 1.22f, -4.2f), new Vector3(0, 1.44f, 0)); }
        }
        void Placed(string n) { if (sky) sky.gameObject.SetActive(n == "garage" || n == "dawn"); if (hole) hole.SetActive(n == "six" || n == "within"); if (door) door.gameObject.SetActive(n == "black"); }
        void TitleDoor() { door = Door7.Make(rig, Weapon.ViewLayer, g.matAdd, false); if (!door) return; door.transform.localPosition = new Vector3(0, 0, 1.2f); door.There(); door.Dark(.45f); door.Snap(0, Door7.Ember, 1.6f); }
        void TheTree(bool leaves) { if (!hole) return; leafK = leaves ? 1 : 0; eyes = new GameObject("eyes").transform; eyes.SetParent(rig, false); eyesM = new Material(g.matAdd) { mainTexture = TT.Glow }; for (int i = -1; i < 2; i += 2) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.layer = Weapon.ViewLayer; q.transform.SetParent(eyes, false); q.transform.localPosition = new Vector3(i * .055f, 0, 0); q.transform.localScale = new Vector3(.085f, .05f, 1); var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = eyesM; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } eyes.localPosition = new Vector3(-.19f, 1.92f, -.05f); eyesT = 0; }
        void Crackers(bool on) { if (sky) sky.On = on; }

        void MistOn()
        {
            var go = new GameObject("mist"); go.layer = Weapon.ViewLayer; go.transform.SetParent(rig, false); mist = go.AddComponent<ParticleSystem>(); mist.Stop(); var m = mist.main; m.loop = true; m.startLifetime = 2.6f; m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(.16f, .42f); m.startColor = new Color(1, .10f, .05f, .30f); m.maxParticles = 260; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); var e = mist.emission; e.enabled = false; var c = mist.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(.8f, .7f), new GradientAlphaKey(0, 1) }); c.color = gr; var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = new Material(g.matParticle) { mainTexture = TT.Glow }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mist.Play(); mistOn = true;
        }
        float mistN;
        void MistTick(float dt)
        {
            if (!mistOn || !mist) return; mistN += dt * 62; while (mistN > 1) { mistN--; var a = new Vector3(-1.02f, 1.25f, -1.98f) + UnityEngine.Random.insideUnitSphere * .22f; mist.Emit(new ParticleSystem.EmitParams { position = a, velocity = new Vector3(0, .25f, -.12f) }, 1); }
            // it leaves his back, rises, and is drawn into the door
            int n = mist.GetParticles(buf ??= new ParticleSystem.Particle[300]); var end = new Vector3(.35f, 1.25f, 3.2f); for (int i = 0; i < n; i++) { float k = 1 - buf[i].remainingLifetime / buf[i].startLifetime; var to = end - buf[i].position; buf[i].velocity = Vector3.Lerp(buf[i].velocity, to.normalized * (1.2f + 4.2f * k) + new Vector3(Mathf.Sin(k * 9 + i) * .35f, Mathf.Cos(k * 7 + i) * .3f, 0), dt * 3.2f); if (to.sqrMagnitude < .12f) buf[i].remainingLifetime = 0; } mist.SetParticles(buf, n);
        }
        ParticleSystem.Particle[] buf;

        void PhotoInHand()
        {
            var a = Man("major"); if (!a.f) return; photo = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(photo.GetComponent<Collider>()); photo.name = "photo"; photo.layer = Weapon.ViewLayer; var s = Shader.Find("RoomWars/Paper"); photoM = new Material(s ? s : g.matAlpha.shader) { mainTexture = Resources.Load<Texture2D>("Stage/photo") }; var r = photo.GetComponent<MeshRenderer>(); r.sharedMaterial = photoM; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; var back = Instantiate(photo, photo.transform, false); back.transform.localRotation = Quaternion.Euler(0, 180, 0); back.GetComponent<MeshRenderer>().sharedMaterial = photoB = new Material(photoM) { mainTexture = Texture2D.whiteTexture }; photoDown = false;
        }
        void PhotoFalls() { if (!photo) return; photoDown = true; photoT = 0; photoP = new Vector3(-.10f, .78f, .46f); photoV = new Vector3(.02f, 0, -.05f); Sound("paper", .8f); }
        void PhotoTick(float dt)
        {
            if (!photo) return; var t = photo.transform; if (t.parent != rig) t.SetParent(rig, false); t.localScale = new Vector3(.105f, .15f, 1); if (!photoDown) { var a = Man("major"); bool on = a.f && a.f.gameObject.activeSelf; if (photo.activeSelf != on) photo.SetActive(on); if (!on) return; var h = a.f.Bone("LHand"); var p = rig.InverseTransformPoint(h.position); t.localPosition = p + new Vector3(.051f, .082f, .041f); t.localRotation = Quaternion.LookRotation(new Vector3(.25f, -.45f, .85f), new Vector3(.12f, 1, .25f)); return; }
            // it swings from side to side as paper does, and lies still, face up
            if (!photo.activeSelf) photo.SetActive(true); photoT += dt; if (photoP.y > .012f) { float sw = Mathf.Sin(photoT * 6.2f); photoP += new Vector3(sw * .34f, -(.42f + .28f * Mathf.Abs(Mathf.Cos(photoT * 6.2f))), 0) * dt + photoV * dt; if (photoP.y <= .012f) { photoP.y = .012f; Sound("paper", 1); } t.localRotation = Quaternion.Euler(90 - 34 * Mathf.Cos(photoT * 6.2f) * Mathf.Clamp01(photoP.y * 3), 160, 30 * sw * Mathf.Clamp01(photoP.y * 3)); } else t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(90, 160, 0), dt * 12); t.localPosition = photoP;
        }

        void Extra(float dt, Color ka, Color kb)
        {
            if (door) door.Tick(dt); if (sky && sky.gameObject.activeInHierarchy) { sky.Blur = now.soft; sky.Tick(dt); } MistTick(dt); PhotoTick(dt); if (photoM) { float pl = Mathf.Clamp(.56f + .28f * ka.maxColorComponent + .21f * kb.maxColorComponent, 0, 1.05f); photoM.color = new Color(pl, pl * .94f, pl * .85f); photoB.color = photoM.color * .62f; }
            if (holeM) { bool w = place == "within"; holeK = Mathf.MoveTowards(holeK, 1, dt); var gc = w ? new Color(1, .60f, .24f) : new Color(kb.r, kb.g, kb.b) * .92f; float m = Mathf.Max(.001f, gc.maxColorComponent); holeM.SetColor("_Glow", new Color(gc.r / m, gc.g / m, gc.b / m)); holeM.SetColor("_Deep", new Color(gc.r / m * .08f, gc.g / m * .045f, gc.b / m * .05f)); holeM.SetFloat("_Level", w ? Mathf.Clamp01(t * .45f) * 1.05f : m * 1.35f); holeM.SetFloat("_White", w ? 0 : Mathf.Clamp01((m - 1.05f) * .9f) * (kb.g > .3f ? 1 : .15f)); holeM.SetFloat("_Souls", w ? 0 : 1); holeM.SetFloat("_Leaf", leafK); }
            if (eyes) { eyesT += dt; float o = Mathf.Clamp01((eyesT - 4.0f) / .5f); if (Mathf.Repeat(eyesT, 2.6f) > 2.45f) o *= .1f; eyes.localScale = new Vector3(1, Mathf.Max(.02f, o), 1); eyesM.SetColor("_TintColor", TT.Lamp(new Color(1, .74f, .36f), o, 1.4f)); }
        }
        void Clean() { foreach (var x in new[] { holeM, eyesM, photoM, photoB }) if (x) Destroy(x); }
    }
}
