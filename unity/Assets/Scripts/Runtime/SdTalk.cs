// What is said aloud in SEVEN DOORS: Vedha's words, put together from single pieces ("Major Pandi." "Three keys." "In the tea shop."), and
// what the fighters of your team call out themselves. Each piece is a recording made by tools/voice.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public static class SdTalk
    {
        static readonly Line[] Vedha =
        {
            new Line(4, "Seven doors. The first team with four doors wins."), new Line(4, "Three to three. One golden key decides. It is on the terrace."), new Line(4, "One more door, and you win the match."), new Line(4, "One more door, and they win the match."), new Line(4, "You need one more key."), new Line(4, "They need one more key."),
            new Line(4, "Left thumb walks. Right thumb looks."), new Line(4, "There is an enemy. Shoot him."), new Line(4, "He has dropped a key. Take it."), new Line(4, "Now follow the golden arrows. Run to the door."), new Line(4, "The door is open. The first team with four doors wins."), new Line(4, "Each door needs five keys. Now the real match."), new Line(4, "New rule. Play dead."), new Line(4, "New rule. Make no sound."), new Line(4, "New rule. Ask me one question."), new Line(4, "The street is yours tonight."), new Line(4, "They were better tonight. Come back."), new Line(4, "Nobody has won. That is rare."), new Line(4, "They have asked me too."),
            new Line(4, "Yuva."), new Line(4, "Anitha."), new Line(4, "Arjun."), new Line(4, "Veera."), new Line(4, "Leo."), new Line(4, "Major Pandi."), new Line(4, "Seven."), new Line(4, "The shadow."),
            new Line(4, "On the terrace."), new Line(4, "In the tea shop."), new Line(4, "In the passage behind the tea shop."), new Line(4, "On the stairs to the terrace."), new Line(4, "At the auto stand."), new Line(4, "At the building site."), new Line(4, "In the old house."), new Line(4, "On the porch of the old house."), new Line(4, "In the provision shop."), new Line(4, "In the back lane."), new Line(4, "In the narrow lane."), new Line(4, "Beside the water lorry."), new Line(4, "At the west end."), new Line(4, "At the east end."), new Line(4, "On the road."),
            new Line(4, "Three to three. One golden key decides. It is on the roof of the ice factory."), new Line(4, "On the roof of the ice factory."), new Line(4, "On the stairs to the roof."), new Line(4, "In the ice factory."), new Line(4, "On the big boat."), new Line(4, "On the west boat."), new Line(4, "On the east boat."), new Line(4, "At the fish market."), new Line(4, "At the containers."), new Line(4, "On the dock."), new Line(4, "At the harbour office."), new Line(4, "At the cold store."), new Line(4, "At the harbour gate."), new Line(4, "On the harbour road."),
            new Line(4, "The golden key."), new Line(4, "One key."), new Line(4, "Two keys."), new Line(4, "Three keys."), new Line(4, "Four keys."), new Line(4, "Five keys."), new Line(4, "Six keys."), new Line(4, "Many keys."), new Line(4, "Two of them."), new Line(4, "Three of them."), new Line(4, "All four of them."), new Line(4, "Nobody. All of them have fallen."), new Line(4, "They carry no key now."), new Line(4, "They are all in different places."),
        };
        // all her words and your team's are fetched while the street is loaded: fetching one in a fight stopped the picture for a moment
        public static System.Collections.IEnumerator Fetch() { if (!Voice.I) yield break; int n = 0; foreach (var l in Vedha) if (Voice.I.Fetch(l.who, l.text) && ++n % 6 == 0) yield return null; foreach (var t in Team.Values) foreach (var l in t) if (Voice.I.Fetch(l.who, l.text) && ++n % 6 == 0) yield return null; }
        static readonly string[] Many = { "", "One key.", "Two keys.", "Three keys.", "Four keys.", "Five keys.", "Six keys.", "Many keys." };
        public static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // her answer in pieces. q: the question, b: whom she names (null: nobody), n: how many are together
        public static string[] Answer(int q, SdMan b, string where, int n)
        {
            if (b == null) return new[] { "Nobody. All of them have fallen." }; string who = b.nick == "SHADOW" ? "The shadow." : SdMatch.Nice(b.nick) + ".", at = Cap(where) + ".";
            if (q == 0) return b.gold ? new[] { "The golden key.", who, at } : b.keys > 0 ? new[] { who, Many[Mathf.Min(7, b.keys)], at } : new[] { "They carry no key now." };
            if (q == 3) return n <= 1 ? new[] { "They are all in different places." } : new[] { n == 2 ? "Two of them." : n == 3 ? "Three of them." : "All four of them.", at };
            return new[] { who, at };
        }

        // your own team: who says it, and what happened. (SEVEN and the shadow never speak)
        static readonly Dictionary<string, Line[]> Team = new Dictionary<string, Line[]>
        {
            { "key", new[] { new Line(0, "I have a key."), new Line(1, "Got a key!"), new Line(2, "Key is in my pocket!"), new Line(3, "One key for Veera!"), new Line(5, "I took one."), new Line(6, "Key secured.") } },
            { "door", new[] { new Line(0, "The door is open. Next one!"), new Line(1, "It opened! It opened!"), new Line(2, "Open! That is how we do it!"), new Line(3, "This door is ours!"), new Line(5, "The door is open."), new Line(6, "Door open. Well done, squad.") } },
            { "gold", new[] { new Line(0, "I have the golden key. Cover me!"), new Line(1, "I have the golden key! Cover me!"), new Line(2, "Golden key is with me! Run, run, run!"), new Line(3, "Golden key! Everybody on me!"), new Line(5, "The golden key is with me."), new Line(6, "Golden key in my hand. Move with me!") } },
            { "theirs", new[] { new Line(0, "They opened one. Stay sharp."), new Line(1, "They got a door!"), new Line(2, "Aiyo, they opened it!"), new Line(3, "That door is theirs. Not good."), new Line(5, "They opened a door."), new Line(6, "We lost a door. Wake up!") } },
            { "nice", new[] { new Line(0, "Good shot."), new Line(1, "Nice one!"), new Line(2, "What a shot!"), new Line(3, "Beautiful!"), new Line(5, "Clean."), new Line(6, "Well done, soldier.") } },
            { "start", new[] { new Line(0, "Keys first, then the door. Go!"), new Line(1, "Stay together. Go, go!"), new Line(2, "Easy match. Come!"), new Line(3, "Let us open some doors!"), new Line(5, "I go first."), new Line(6, "Squad, move out!") } },
            { "carry", new[] { new Line(0, "I bring them to the door."), new Line(1, "I have many keys. Watch my back!"), new Line(2, "My pocket is full! To the door!"), new Line(3, "Carrying keys! Cover me!"), new Line(5, "To the door. Now."), new Line(6, "Escort me to the door!") } },
        };
        static readonly Dictionary<string, float> last = new Dictionary<string, float>(); static float free;
        public static void Fresh() { last.Clear(); free = 0; }
        static int VoiceOf(SdMan m) => m.nick == "SHADOW" ? -1 : m.who == "kabir" ? 0 : m.who == "meera" ? 1 : m.who == "arjun" ? 2 : m.who == "vix" ? 3 : m.who == "ghost" ? 5 : m.who == "major" ? 6 : -1;
        // says it if nobody else speaks. gap: seconds before the same thing may be said again
        public static bool Say(string what, SdMan m, float gap)
        {
            if (!Voice.I || m == null || m.me || !m.alive && what != "nice") return false; int v = VoiceOf(m); if (v < 0) return false; float now = Time.unscaledTime; if (Voice.I.Speaking || now < free || last.TryGetValue(what, out float t) && now - t < gap) return false; foreach (var l in Team[what]) if (l.who == v) { last[what] = now; free = now + 3.5f; return Voice.I.Say(v, l.text) > 0; } return false;
        }
        // a friend who is near you and can speak
        public static SdMan Near(SdMatch M, SdMan me) { SdMan b = null; float bk = 1e9f; foreach (var m in M.men) { if (m.team != me.team || m.me || !m.alive || VoiceOf(m) < 0) continue; float d = (m.p - me.p).sqrMagnitude + (m.remote ? 1e6f : 0); if (d < bk) { bk = d; b = m; } } return b; }
    }
}
