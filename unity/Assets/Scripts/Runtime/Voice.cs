// Spoken words. Every line of the story and every battle call has its own recording (made by tools/voice), found by the words
// themselves: Resources/Voice/v_<speaker and text as a number>. One person speaks at a time; calls never talk over the story.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Voice : MonoBehaviour
    {
        public static Voice I; AudioSource src; float callFree; readonly Dictionary<string, float> last = new Dictionary<string, float>(); readonly Dictionary<uint, AudioClip> kept = new Dictionary<uint, AudioClip>(); bool story;
        // where a voice comes from in the room (null: straight into the ear, like a radio)
        public System.Func<int, Vector3?> Place; bool placed; readonly float[] ear = new float[256]; float loud; int loudAt = -1; public float Loud { get { if (loudAt == Time.frameCount) return loud; loudAt = Time.frameCount; float e = 0; if (Speaking) { src.GetOutputData(ear, 0); foreach (var x in ear) e += x * x; e = Mathf.Clamp01(Mathf.Sqrt(e / ear.Length) / Mathf.Max(.05f, src.volume) * 5); } return loud = Mathf.Lerp(loud, e, e > loud ? .6f : .22f); } }
        void Stand() { var p = Place != null && Who >= 0 ? Place(Who) : null; if (p.HasValue != placed) { placed = p.HasValue; src.spatialBlend = placed ? .92f : 0; } if (placed) transform.position = p.Value; }
        public AudioSource Source => src; public bool Speaking => src && src.isPlaying; public int Who { get; private set; } = -1;
        void Awake() { I = this; src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0; src.priority = 8; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 5; src.maxDistance = 60; src.dopplerLevel = 0; src.spread = 40; }
        public static uint Key(int who, string text) { uint h = 2166136261; unchecked { foreach (byte b in System.Text.Encoding.UTF8.GetBytes(who + "|" + text)) { h ^= b; h *= 16777619; } } return h; }
        AudioClip Clip(int who, string text) { uint k = Key(who, text); if (kept.TryGetValue(k, out var c)) return c; c = Resources.Load<AudioClip>("Voice/v_" + k.ToString("x8")); kept[k] = c; return c; }
        // true: it had to be fetched
        public bool Fetch(int who, string text) { if (kept.ContainsKey(Key(who, text))) return false; var c = Clip(who, text); if (c && c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData(); return true; }
        // a story line: speaks at once, returns how long it takes (0 = no recording)
        public float Say(int who, string text) { after.Clear(); return Speak(who, text); }
        // one sentence out of several pieces, one after the other
        public void Parts(int who, string[] t) { after.Clear(); if (t.Length == 0) return; Speak(who, t[0]); for (int i = 1; i < t.Length; i++) after.Enqueue(new KeyValuePair<int, string>(who, t[i])); }
        readonly Queue<KeyValuePair<int, string>> after = new Queue<KeyValuePair<int, string>>();
        float Speak(int who, string text) { TT.Step("before voice"); var c = Clip(who, text); TT.Step("voice loaded"); if (!c) return 0; hush = false; Who = who; story = true; src.Stop(); Stand(); src.clip = c; src.volume = Vol; src.Play(); TT.Step("voice started"); return c.length; }
        // a short call in the fight, one of several. gap: seconds before the same kind may come again
        public Line Call(string kind, float gap)
        {
            if (!Calls.All.TryGetValue(kind, out var l) || l.Length == 0) return null; float now = Time.unscaledTime; if (Speaking || now < callFree || (last.TryGetValue(kind, out float t) && now - t < gap)) return null; last[kind] = now; callFree = now + 6; var x = l[Random.Range(0, l.Length)]; if (x.who == 5 && !Story.LeoSpeaks) x = l[0]; float len = Say(x.who, x.text); story = false; return len > 0 ? x : null;
        }
        public void Stop() { after.Clear(); if (src) src.Stop(); story = false; }
        // one line without sound, so the first real one starts at once (see Warm)
        public void Once() { foreach (var l in Calls.All["start"]) { var c = Clip(l.who, l.text); if (!c) continue; hush = true; src.clip = c; src.volume = 0; src.Play(); return; } }
        public void OnceEnd() { if (!hush) return; hush = false; src.Stop(); src.clip = null; } bool hush;
        float Vol => Sfx.I ? Sfx.I.voiVol : 1;
        void Update() { if (!src || hush) return; if (after.Count > 0 && Time.timeScale > 0 && !paused && (!src.isPlaying || src.clip && src.time > src.clip.length - .22f)) { var a = after.Dequeue(); Speak(a.Key, a.Value); } src.volume = Vol; if (placed || Place != null) Stand(); if (Sfx.I) Sfx.I.talk = src.isPlaying ? 1 : 0; if (Time.timeScale == 0 && src.isPlaying && !paused) { src.Pause(); paused = true; } else if (Time.timeScale > 0 && paused) { src.UnPause(); paused = false; } }
        bool paused;
        public bool Busy => Speaking && story;
    }

    // what your crew shouts during a fight
    public static class Calls
    {
        static Line[] L(int who, params string[] t) { var a = new Line[t.Length]; for (int i = 0; i < t.Length; i++) a[i] = new Line(who, t[i]); return a; }
        static Line[] Mix(params Line[][] p) { var l = new List<Line>(); foreach (var a in p) l.AddRange(a); return l.ToArray(); }
        public static readonly Dictionary<string, Line[]> All = new Dictionary<string, Line[]>
        {
            { "wave", Mix(L(0, "Here they come. Eyes up."), L(3, "More doors. More than last time.")) },
            { "clear", Mix(L(0, "Clear. Breathe.", "Good. Reload while you can."), L(2, "Is that all? Send your big brother!")) },
            { "streak", Mix(L(2, "Mass! Pure mass!", "Somebody stop this one. No, do not."), L(3, "Okay, that was beautiful.")) },
            { "head", Mix(L(2, "Right in the eye!"), L(0, "Clean shot.")) },
            { "low", Mix(L(1, "You are hurt! Move, move!", "Your health is dropping. Get out of the line!"), L(0, "Do not stand still, Seven!")) },
            { "behind", Mix(L(3, "Behind you!", "Contact at your back!"), L(1, "Turn around!"), L(5, "Behind you. Now.")) },
            { "boss", Mix(L(0, "Big one coming. Aim for the eye."), L(2, "Aiyo. That is a large robot.")) },
            { "last", Mix(L(0, "One left. Finish it."), L(3, "Last one! Do not let it hide.")) },
            { "drink", L(2, "Free drink! Shoot it, fast hands for twenty seconds.") },
            { "person", L(1, "Careful, that is a person!", "Watch the people in the room.") },
            { "start", Mix(L(0, "Weapons free."), L(3, "Channel open. Good luck.")) },
            { "down", L(0, "Seven is down! Get up. Get up!") },
            { "core", L(1, "They are hitting the core! Protect it!") },
            { "win", L(0, "That is how a squad fights.") },
        };
    }
}
