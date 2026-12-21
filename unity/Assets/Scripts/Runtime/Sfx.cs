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
        public float sfxVol = 1, musVol = .55f;
        public bool musicOn = true, soundOn = true;

        void Awake()
        {
            I = this;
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
            musA = gameObject.AddComponent<AudioSource>(); musB = gameObject.AddComponent<AudioSource>();
            foreach (var m in new[] { musA, musB }) { m.loop = true; m.playOnAwake = false; m.volume = 0; m.priority = 0; }
            soundOn = PlayerPrefs.GetInt("tt-sound", 1) == 1; musicOn = PlayerPrefs.GetInt("tt-music", 1) == 1;
            sfxVol = Settings.SoundVol; musVol = Settings.MusicVol;
        }

        public bool Has(string n) => clips.ContainsKey(n);

        public void Play(string name, float vol = 1, float pitch = 1)
        {
            if (!soundOn || !clips.TryGetValue(name, out var c)) return;
            var s = pool2d[i2 = (i2 + 1) % pool2d.Length];
            s.pitch = pitch; s.PlayOneShot(c, vol * sfxVol);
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
            s.transform.position = pos; s.pitch = pitch; s.clip = c; s.volume = vol * sfxVol; s.Play();
        }

        public void Music(string name)
        {
            if (name == musNow) return;
            musNow = name;
            if (!musicOn) return;
            var tmp = musA; musA = musB; musB = tmp;      // musA = new track, musB fades out
            if (music.TryGetValue(name, out var c)) { musA.clip = c; musA.volume = 0; musA.Play(); }
            musFade = 0;
        }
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
            if (musFade < 1)
            {
                musFade = Mathf.Min(1, musFade + Time.unscaledDeltaTime / 1.6f);
                musA.volume = musVol * musFade; musB.volume = musVol * (1 - musFade);
                if (musFade >= 1) musB.Stop();
            }
        }
    }
}
