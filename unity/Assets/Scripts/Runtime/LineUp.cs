// How a friend's phone learns where it is in the host's room: it looks at the crest on the host's screen many times and compares
// each look with where the host's phone says that crest is. The first looks are the least exact, ARCore corrects itself while it
// looks, so the later ones count, and of those the middle.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class LineUp
    {
        public const int Need = 45; readonly List<Vector3> theirs = new List<Vector3>(), mine = new List<Vector3>(); readonly List<float> turn = new List<float>(), tmp = new List<float>();
        public int Count => turn.Count; public float Progress => Mathf.Clamp01(turn.Count / (float)Need); public bool Full => turn.Count >= Need;
        public void Clear() { theirs.Clear(); mine.Clear(); turn.Clear(); }
        // the crest's place in the host's room and in mine, and how far my room is turned against the host's (degrees)
        public void Add(Vector3 host, Vector3 here, float yaw) { theirs.Add(host); mine.Add(here); turn.Add(yaw); }
        // host = Q * mine + T
        public void Solve(out Quaternion Q, out Vector3 T)
        {
            int n = turn.Count, from = n / 3; float at = turn[n - 1]; tmp.Clear(); for (int i = from; i < n; i++) tmp.Add(Mathf.DeltaAngle(at, turn[i])); Q = Quaternion.Euler(0, at + Middle(), 0); var t = Vector3.zero;
            for (int a = 0; a < 3; a++) { tmp.Clear(); for (int i = from; i < n; i++) tmp.Add((theirs[i] - Q * mine[i])[a]); t[a] = Middle(); } T = t;
        }
        // the mean of the middle half: a few wild looks change nothing
        float Middle() { tmp.Sort(); int n = tmp.Count, a = n / 4, b = Mathf.Max(a + 1, n - n / 4); float s = 0; for (int i = a; i < b; i++) s += tmp[i]; return s / (b - a); }
    }
}
