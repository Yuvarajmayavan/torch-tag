// Plays a robot's animation clips by name: legacy Animation when the clips were imported as legacy,
// otherwise an Animator driven by a small playable graph (two-input cross-fade). Works with either import setting.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TorchTag
{
    public class ClipPlayer
    {
        readonly Animation leg;
        readonly Dictionary<string, AnimationClip> map = new Dictionary<string, AnimationClip>();
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable cur, prev;
        float fade = 1, fadeLen = .2f;
        bool usesGraph;
        string baseName = "", onceName = "";
        float onceEnd;
        public float Speed = 1;

        public ClipPlayer(GameObject root, AnimationClip[] clips)
        {
            leg = root.GetComponentInChildren<Animation>();
            if (clips != null) foreach (var c in clips) if (c) map[c.name] = c;
            if (leg != null) { foreach (AnimationState s in leg) if (s.clip && !map.ContainsKey(s.name)) map[s.name] = s.clip; }
            bool legacy = true;
            foreach (var c in map.Values) { legacy = c.legacy; break; }
            if (legacy)
            {
                var a = leg != null ? leg : root.AddComponent<Animation>();
                foreach (var kv in map) if (a.GetClip(kv.Key) == null) a.AddClip(kv.Value, kv.Key);
                a.playAutomatically = false;
                leg = a;
            }
            else
            {
                if (leg != null) leg.enabled = false;
                var animator = root.GetComponentInChildren<Animator>();
                if (!animator) animator = root.AddComponent<Animator>();
                animator.applyRootMotion = false;
                graph = PlayableGraph.Create("robot");
                graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                mixer = AnimationMixerPlayable.Create(graph, 2);
                var output = AnimationPlayableOutput.Create(graph, "anim", animator);
                output.SetSourcePlayable(mixer);
                graph.Play();
                usesGraph = true;
                leg = null;
            }
        }

        public bool Has(string n) => !string.IsNullOrEmpty(n) && map.ContainsKey(n);
        public float Length(string n) => Has(n) ? map[n].length : 0;

        void Start(string n, bool loop, float fadeTime)
        {
            if (!Has(n)) return;
            if (!usesGraph)
            {
                var st = leg[n]; if (st == null) return;
                st.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
                st.speed = Speed;
                if (!loop) st.time = 0;
                leg.CrossFade(n, fadeTime);
                return;
            }
            if (prev.IsValid()) { graph.Disconnect(mixer, 1); prev.Destroy(); }
            if (cur.IsValid()) { graph.Disconnect(mixer, 0); prev = cur; graph.Connect(prev, 0, mixer, 1); }
            var clip = map[n];
            cur = AnimationClipPlayable.Create(graph, clip);
            cur.SetApplyFootIK(false);
            cur.SetSpeed(Speed);
            if (!loop) cur.SetDuration(clip.length);
            graph.Connect(cur, 0, mixer, 0);
            fade = fadeTime <= 0 ? 1 : 0; fadeLen = Mathf.Max(.01f, fadeTime);
            Weights();
        }
        void Weights()
        {
            mixer.SetInputWeight(0, fade);
            if (prev.IsValid()) mixer.SetInputWeight(1, 1 - fade);
        }

        // looping base clip (idle / walk / run)
        public void Base(string n, float fadeTime = .25f)
        {
            if (n == baseName || !Has(n)) return;
            baseName = n;
            if (Time.time < onceEnd) return;     // a one-shot is playing: the base starts when it ends
            Start(n, true, fadeTime);
        }
        // one-shot (attack / hit), back to the base clip afterwards
        public void Once(string n, float fadeTime = .1f)
        {
            if (!Has(n)) return;
            onceName = n; onceEnd = Time.time + map[n].length / Mathf.Max(.1f, Speed) * .95f;
            Start(n, false, fadeTime);
        }
        // final clip (death): stays on its last frames
        public void Final(string n)
        {
            onceEnd = float.MaxValue; baseName = "";
            if (Has(n)) Start(n, false, .1f);
        }
        // up again after the final clip
        public void Again(string n, float fadeTime) { onceEnd = 0; baseName = ""; Speed = 1; Base(n, fadeTime); }
        public void SetSpeed(float s)
        {
            Speed = s;
            if (!usesGraph) { if (leg && Has(baseName) && leg[baseName] != null && Time.time >= onceEnd) leg[baseName].speed = s; }
            else if (cur.IsValid() && Time.time >= onceEnd) cur.SetSpeed(s);
        }

        public void Tick(float dt)
        {
            if (onceEnd != float.MaxValue && onceEnd > 0 && Time.time >= onceEnd)
            {
                onceEnd = 0; var b = baseName; baseName = ""; Base(b, .2f);
            }
            if (usesGraph && fade < 1) { fade = Mathf.Min(1, fade + dt / fadeLen); Weights(); }
        }

        public void Destroy()
        {
            if (usesGraph && graph.IsValid()) graph.Destroy();
        }
    }
}
