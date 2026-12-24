// Sounds and music: clips from Resources/Audio and Resources/Music (the web game's own files), pooled sources.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> music = new Dictionary<string, AudioClip>();
        AudioSource[] pool2d, pool3d;
        int i2, i3;
        AudioSource musA, musB;
        string musNow = "";
        float musFade = 1;
        public float sfxVol = 1, musVol = .55f, voiVol = 1; public float talk;          // talk: 1 while somebody speaks
        public bool musicOn = true, soundOn = true;

        void Awake()
        {
            I = this;
            // quicker sound: a shot is heard with its flash, not 80 ms after it
            var ac = AudioSettings.GetConfiguration(); if (ac.dspBufferSize > 512) { ac.dspBufferSize = 512; AudioSettings.Reset(ac); }
            foreach (var c in Resources.LoadAll<AudioClip>("Audio")) clips[c.name] = c;
            foreach (var c in Resources.LoadAll<AudioClip>("Music")) music[c.name] = c;
            pool2d = new AudioSource[14];
            for (int i = 0; i < pool2d.Length; i++) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; pool2d[i] = s; }
            pool3d = new AudioSource[16];
            for (int i = 0; i < pool3d.Length; i++)
            {
                var g = new GameObject("sfx3d"); g.transform.SetParent(transform);
                var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = .85f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2; s.maxDistance = 40; s.dopplerLevel = 0;
                pool3d[i] = s;
            }
            tailA = gameObject.AddComponent<AudioSource>(); tailB = gameObject.AddComponent<AudioSource>(); tailA.playOnAwake = tailB.playOnAwake = false;
            var ear = FindObjectOfType<AudioListener>(); if (ear && !ear.GetComponent<Punch>()) ear.gameObject.AddComponent<Punch>();
            musA = gameObject.AddComponent<AudioSource>(); musB = gameObject.AddComponent<AudioSource>();
            foreach (var m in new[] { musA, musB }) { m.loop = true; m.playOnAwake = false; m.volume = 0; m.priority = 0; }
            soundOn = PlayerPrefs.GetInt("tt-sound", 1) == 1; musicOn = PlayerPrefs.GetInt("tt-music", 1) == 1;
            sfxVol = Settings.SoundVol; musVol = Settings.MusicVol; voiVol = Settings.VoiceVol; vol3 = new float[pool3d.Length];
            // voices have a place of their own: while somebody speaks, everything else is heard as through ear protection
            var vo = new GameObject("voice"); vo.transform.SetParent(transform, false); vo.AddComponent<Voice>(); muffle = gameObject.AddComponent<AudioLowPassFilter>(); muffle.lowpassResonanceQ = 1; muffle.cutoffFrequency = 22000; muffle.enabled = false;
        }

        public bool Has(string n) => clips.ContainsKey(n);
        public void Warm(string n) { if (clips.TryGetValue(n, out var c) && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData(); }

        public void Play(string name, float vol = 1, float pitch = 1)
        {
            if (!soundOn || !clips.TryGetValue(name, out var c)) return;
            var s = pool2d[i2 = (i2 + 1) % pool2d.Length];
            TT.Step("before sound"); s.pitch = pitch; s.PlayOneShot(c, vol * sfxVol); TT.Step("sound");
        }
        // a shot: one of four takes, and the room's answer. Only one answer rings at a time (the newest), so full auto stays clear
        AudioSource tailA, tailB; int lastTake; float duck, talkK; AudioLowPassFilter muffle; float[] vol3; float Under => 1 - .3f * talkK;
        public void Gun(string snd, bool quiet)
        {
            int k = Random.Range(1, 5); if (k == lastTake) k = k % 4 + 1; lastTake = k;
            Play("g_" + snd + k, quiet ? .7f : 1, 1 + Random.Range(-.035f, .035f));
            if (!soundOn) return;
            string t = quiet ? "tail_quiet" : snd == "sniper" || snd == "goliath" || snd == "shotgun" || snd == "magnum" ? "tail_big" : snd == "pistol" || snd == "smg" ? "tail_light" : "tail_mid";
            if (clips.TryGetValue(t, out var c))
            {
                var x = tailA; tailA = tailB; tailB = x; tailA.clip = c; tailA.pitch = Random.Range(.94f, 1.04f); tailA.volume = (quiet ? .25f : .55f) * sfxVol * Under; tailA.Play();
            }
            duck = quiet ? .2f : 1;
        }
        // one of name1..nameN
        public void PlayVar(string name, int n, float vol = 1, float pitchJitter = .04f)
        {
            Play(name + Random.Range(1, n + 1), vol, 1 + Random.Range(-pitchJitter, pitchJitter));
        }
        public void PlayAt(string name, Vector3 pos, float vol = 1, float pitch = 1)
        {
            if (!soundOn || !clips.TryGetValue(name, out var c)) return;
            var s = pool3d[i3 = (i3 + 1) % pool3d.Length];
            TT.Step("before sound"); s.transform.position = pos; s.pitch = pitch; s.clip = c; vol3[i3] = vol * sfxVol; s.volume = vol3[i3] * (1 - .55f * talkK); s.Play(); TT.Step("sound");
        }

        // a sound from somewhere in the room that takes a moment to arrive
        public void Later(string name, Vector3 pos, float vol, float pitch, float delay)
        {
            if (!soundOn || !clips.TryGetValue(name, out var c)) return;
            var s = pool3d[i3 = (i3 + 1) % pool3d.Length]; s.transform.position = pos; s.pitch = pitch; s.clip = c; vol3[i3] = vol * sfxVol; s.volume = vol3[i3] * (1 - .55f * talkK); if (delay > .01f) s.PlayDelayed(delay); else s.Play();
        }

        // one quiet sound that goes on: crackers far away, the night outside
        AudioSource amb; float ambWant; string ambNow; public void Ambient(string name, float vol) { ambWant = name != null && clips.ContainsKey(name) ? vol : 0; if (ambWant <= 0) return; if (!amb) { amb = gameObject.AddComponent<AudioSource>(); amb.loop = true; amb.playOnAwake = false; amb.volume = 0; amb.priority = 40; } if (ambNow != name) { ambNow = name; amb.clip = clips[name]; amb.Play(); } else if (!amb.isPlaying) amb.Play(); }
        void TickAmbient() { if (!amb) return; float v = soundOn ? ambWant * sfxVol * (1 - .45f * talkK) : 0; amb.volume = Mathf.MoveTowards(amb.volume, v, Time.unscaledDeltaTime * (ambWant <= 0 ? .9f : .3f)); if (amb.volume <= .001f && ambWant <= 0 && amb.isPlaying) { amb.Stop(); ambNow = null; } }
        // music: a name, "none" (fades out) or "cut" (silence at once)
        public void Music(string name)
        {
            if (name == "cut") { musNow = "none"; if (musA) musA.Stop(); if (musB) musB.Stop(); musFade = 1; return; }
            if (name == musNow) return;
            musNow = name;
            if (!musicOn) return;
            var tmp = musA; musA = musB; musB = tmp;      // musA = new track, musB fades out
            if (music.TryGetValue(name, out var c)) { musA.clip = c; musA.volume = 0; musA.Play(); }
            musFade = 0;
        }
        // after the opening film: its last chord rings out first (unless something else has begun by then)
        public void MusicLater(string name, float s) { Music("cut"); StartCoroutine(Later(name, s)); }
        System.Collections.IEnumerator Later(string name, float s) { yield return new WaitForSecondsRealtime(s); if (musNow == "none") Music(name); }
        public void SetMusic(bool on)
        {
            musicOn = on; PlayerPrefs.SetInt("tt-music", on ? 1 : 0);
            if (!on) { musA.Stop(); musB.Stop(); } else { var n = musNow; musNow = ""; Music(n); }
        }
        public void ApplyVolumes()
        {
            soundOn = sfxVol > .01f;
            if (musA && musFade >= 1) musA.volume = musVol;
            if (musVol <= .01f && musicOn) SetMusic(false); else if (musVol > .01f && !musicOn) SetMusic(true);
        }
        public void SetSound(bool on) { soundOn = on; PlayerPrefs.SetInt("tt-sound", on ? 1 : 0); }

        void Update()
        {
            TickAmbient();
            if (tailB && tailB.isPlaying) { tailB.volume = Mathf.MoveTowards(tailB.volume, 0, Time.unscaledDeltaTime * 5); if (tailB.volume <= 0) tailB.Stop(); }
            // somebody speaks: guns and music lose their bright part (where words live) and step back, the deep part stays
            float was = talkK; talkK = Mathf.MoveTowards(talkK, talk, Time.unscaledDeltaTime * (talk > talkK ? 9 : 2.6f));
            if (talkK != was) { bool on = talkK > .01f; if (muffle.enabled != on) muffle.enabled = on; if (on) muffle.cutoffFrequency = 22000 * Mathf.Pow(900f / 22000, talkK); foreach (var s in pool2d) s.volume = Under; for (int i = 0; i < pool3d.Length; i++) if (pool3d[i].isPlaying) pool3d[i].volume = vol3[i] * (1 - .55f * talkK); }
            // the music steps back while you shoot
            duck = Mathf.MoveTowards(duck, 0, Time.unscaledDeltaTime * .9f);
            if (musFade >= 1 && musA && musicOn) musA.volume = musVol * (1 - .45f * Mathf.Clamp01(duck)) * (1 - .5f * talkK);
            if (musFade < 1)
            {
                musFade = Mathf.Min(1, musFade + Time.unscaledDeltaTime / 1.6f);
                musA.volume = musVol * musFade; musB.volume = musVol * (1 - musFade);
                if (musFade >= 1) musB.Stop();
            }
        }
    }

    // last stop before the speaker: a little louder, and loud moments are rounded off instead of crackling
    public class Punch : MonoBehaviour
    {
        float g = 1;
        void OnAudioFilterRead(float[] d, int ch)
        {
            float peak = 0; for (int i = 0; i < d.Length; i++) { float a = d[i] < 0 ? -d[i] : d[i]; if (a > peak) peak = a; }
            float want = peak * 1.3f > 1.25f ? 1.25f / peak : 1.3f; float step = (want - g) / d.Length * (want < g ? 4 : .15f);
            for (int i = 0; i < d.Length; i++)
            {
                if ((want < g && step < 0) || (want > g && step > 0)) g += step;
                float x = d[i] * g; d[i] = x > 1.5f ? 1 : x < -1.5f ? -1 : x - x * x * x * .148f;     // smooth knee, flat at 1
            }
        }
    }
}
