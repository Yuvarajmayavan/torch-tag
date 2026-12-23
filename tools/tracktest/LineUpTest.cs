// Two phones line up over the crest: how far apart are the same spots of the room afterwards, with the way it was done until
// 0.9.34 and with the new one? (bash lineup.sh)
using System; using System.Collections.Generic; using UnityEngine; using TorchTag;
static class LineUpTest
{
    static Random R = new Random(11); static float G() { double u = 1 - R.NextDouble(), v = R.NextDouble(); return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(6.28318530718 * v)); } static float U(float a, float b) => a + (float)R.NextDouble() * (b - a); static Vector3 G3(float s) => new Vector3(G() * s, G() * s, G() * s);
    static void Main()
    {
        var oldE = new List<float>(); var newE = new List<float>(); var noOff = new List<float>();
        for (int run = 0; run < 3000; run++)
        {
            // the host holds the phone upright or tilted back. Its camera sits a little elsewhere on every model
            var hq = Quaternion.Euler(U(-15, 55), U(0, 360), G() * 6); var hp = new Vector3(U(-2, 2), U(1.0f, 1.5f), U(-2, 2)); float len = U(.150f, .168f), high = U(.066f, .073f); var cam = new Vector3(-(len * .5f - U(.016f, .032f)), high * .5f - U(.012f, .030f), 0); var truth = new Vector3(len * .245f, 0, -.008f) - cam; var told = new Vector3((len - .006f) * .25f + ((len - .006f) * .5f + .003f - .023f), -((high - .004f) * .5f + .002f - .019f), -.008f); var crest = hp + hq * truth;
            // the friend's own map: turned and moved
            float yaw = U(0, 360); var Qt = Quaternion.Euler(0, yaw, 0); var Tt = new Vector3(U(-4, 4), U(-.4f, .4f), U(-4, 4)); var Qi = Quaternion.Inverse(Qt); Vector3 Mine(Vector3 p) => Qi * (p - Tt); 
            float bias0 = G() * 3.0f, bias = G() * .7f; var pb = G3(.004f); var line = new LineUp(); var bare = new LineUp(); var ts = new List<Vector3>(); float cs = 0, sn = 0;
            for (int i = 0; i < LineUp.Need; i++)
            {
                float y = yaw + bias + bias0 * Mathf.Exp(-i / 13f) + G() * .5f; if (R.NextDouble() < .03) y += G() * 8; var at = Mine(crest) + pb * (1 + 2 * Mathf.Exp(-i / 10f)) + G3(.002f); var hj = hp + G3(.0015f); line.Add(hj + hq * told, at, y); bare.Add(hj, at, y); if (i < 36) { ts.Add(hj - Quaternion.Euler(0, y, 0) * at); cs += Mathf.Cos(y * Mathf.Deg2Rad); sn += Mathf.Sin(y * Mathf.Deg2Rad); }
            }
            ts.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude)); var sum = Vector3.zero; int k = 0; for (int i = ts.Count / 4; i < ts.Count * 3 / 4; i++) { sum += ts[i]; k++; } var Qo = Quaternion.Euler(0, Mathf.Atan2(sn, cs) * Mathf.Rad2Deg, 0); var To = sum / k; line.Solve(out var Qn, out var Tn); bare.Solve(out var Qb, out var Tb);
            // a person somewhere in the room, 1 to 4 m from the host
            var who = hp + Quaternion.Euler(0, U(0, 360), 0) * Vector3.forward * U(1, 4); var m = Mine(who); oldE.Add((Qo * m + To - who).magnitude); newE.Add((Qn * m + Tn - who).magnitude); noOff.Add((Qb * m + Tb - who).magnitude);
        }
        string S(List<float> l) { l.Sort(); return (l[l.Count / 2] * 100).ToString("0.0") + " cm half of the time, " + (l[l.Count * 9 / 10] * 100).ToString("0.0") + " cm in 9 of 10, " + (l[l.Count - 30] * 100).ToString("0.0") + " cm at worst (1 in 100)"; }
        Console.WriteLine("people are off by, until 0.9.34:          " + S(oldE)); Console.WriteLine("better sums, camera taken for the crest:  " + S(noOff)); Console.WriteLine("new:                                      " + S(newE)); Console.WriteLine(newE[newE.Count / 2] < oldE[oldE.Count / 2] * .5f ? "ALL OK" : "NOT BETTER");
    }
}
