#if UNITY_EDITOR
// The build's own check of a duel, through the real code of Mp.cs: somebody walks about who isn't there. His phone's map is turned and
// moved, it jumps, then my own map jumps, then he is out of sight. Do shots at him count, do shots at the empty place where his phone
// has him count, and is the circle at his feet?
using System.Collections.Generic;
using TorchTag.Net;
using UnityEngine;

namespace TorchTag
{
    public partial class Mp
    {
        public string CheckDuel(out bool fine)
        {
            var cam = g.Cam.transform; var p0 = cam.position; var r0 = cam.rotation; bool wanted = eyes.Wanted; var log = new List<string>(); var err = new List<float>(); fine = true;
            role = Role.Host; phase = Phase.Fight; mode = 0; myId = 0; Aligned = true; Q = Qi = Quaternion.identity; T = Vector3.zero; foreach (var x in remotes.Values) if (x.root) Destroy(x.root); remotes.Clear(); players.Clear(); late.Clear(); judged.Clear(); matcher.Clear(); mine.Clear(); loneMiss = 0; Dark = mineLost = false; darkT = 0;
            players[0] = new Player { id = 0, name = "ME", hp = 100, alive = true, aligned = true, fighter = "seven", gun = "rifle", level = 1 }; players[1] = new Player { id = 1, name = "HIM", hp = 100, alive = true, aligned = true, fighter = "seven", gun = "rifle", level = 1 };
            float fy = g.floor.Ready && !g.floor.Fallback ? g.floor.Y : 0; double t0 = NetClock.Now + 1; var past = new Dictionary<int, Vector3[]>(); int at = 0, atHit = 0, off = 0, offHit = 0, drawn = 0, frames = 0, hidden = 0, blind = 0, blindHit = 0, frame2 = 0; float worst = 0; int worstAt = 0; string where = "";
            for (int i = 0; i < 1120; i++)
            {
                double t = t0 + i / 30.0; float s = i / 30f;
                // the real room: he walks to and fro, I stand and look at him
                var feet = new Vector3(1.3f * Mathf.Sin(s * 1.1f), 0, 3.1f + .5f * Mathf.Sin(s * .6f)); var me = new Vector3(.2f * Mathf.Sin(s * .4f), 1.5f, 0); var look = Quaternion.LookRotation(feet + Vector3.up * 1.1f - me); var face = Quaternion.LookRotation(new Vector3(me.x - feet.x, 0, me.z - feet.z)) * Quaternion.Euler(0, 12 * Mathf.Sin(s * 1.7f), 0);
                // my map: the room itself until second 20, then ARCore corrects it
                bool mineOff = i >= 600; var mr = Quaternion.Euler(0, mineOff ? 5 : 0, 0); var mt = mineOff ? new Vector3(.4f, 0, -.3f) : Vector3.zero; System.Func<Vector3, Vector3> My = v => mr * v + mt + Vector3.up * fy; cam.SetPositionAndRotation(My(me), mr * look); clock.CheckSet(t, cam.position, cam.rotation); OwnMap();
                // his phone: 40 cm in front of him. His map is turned by 3 degrees and 35 cm off, from second 10 on by 9 degrees and a metre
                bool jumped = i >= 300; var hr = Quaternion.Euler(0, jumped ? 9 : 3, 0); var ht = jumped ? new Vector3(-.6f, 0, .7f) : new Vector3(.3f, 0, -.18f); var phone = hr * (feet + face * Vector3.forward * .4f + Vector3.up * 1.45f) + ht + Vector3.up * fy; var pq = hr * face;
                TakePose(new PoseData { id = 1, t = t, px = phone.x, py = phone.y, pz = phone.z, qx = pq.x, qy = pq.y, qz = pq.z, qw = pq.w, fy = fy, flags = 6 }); past[i] = new[] { My(feet), My(me) }; bool gone = i >= 850;
                // every second picture is looked at, and the answer comes two pictures later
                if (i % 2 == 0 && i > 4)
                {
                    int k = i - 2; double pt = t0 + k / 30.0; if (!clock.PoseAt(pt, out var pp, out var pr)) { fine = false; return "duel: no picture"; } if (mineOff && k < 600) { pp = cam.position; pr = cam.rotation; pt = t; k = i; }
                    eyes.CheckPut(pt, pp, pr, x =>
                    {
                        if (gone) return; var inv = Quaternion.Inverse(pr); var f = inv * (past[k][0] - pp); var h = inv * (past[k][0] + Vector3.up * 1.75f - pp); float w = .24f / f.z, u = (f.x / f.z + h.x / h.z) * .5f; x.n = 1; x.box[0] = new SeenBox { u0 = u - w, u1 = u + w, v0 = f.y / f.z, v1 = h.y / h.z, score = .9f, player = -1, guess = -1 };
                        var m = x.shape; m.box = 0; m.sure = .97f; m.sureHead = m.sureHips = m.sureMid = false; float size = 2.4f / f.z, u0 = u - size * .5f, v1 = (x.box[0].v0 + x.box[0].v1) * .5f + size * .5f; m.au = BodyMask.N / size; m.bu = -u0 * m.au; m.av = -m.au; m.bv = v1 * m.au; for (int b = 0; b < BodyMask.N; b++) for (int a = 0; a < BodyMask.N; a++) { float uu = (a + .5f - m.bu) / m.au, vv = (b + .5f - m.bv) / m.av; m.m[b * BodyMask.N + a] = (byte)(uu > u - w && uu < u + w && vv > x.box[0].v0 && vv < x.box[0].v1 ? 255 : 0); }
                    });
                }
                UpdateRemotes(); if (i < 60 || !remotes.TryGetValue(1, out var rm)) continue;
                var real = My(feet); var word = phone - pq * Vector3.forward * .24f; word.y = fy; var eye = cam.position; float side = Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up, (real - eye).normalized), word - real));
                if (gone) { if (i < 850 + 60) continue; frame2++; if (!rm.root.activeSelf) hidden++; if (i < 850 + 170) continue; blind++; if (RayPlayers(new Ray(eye, (word + Vector3.up * 1.2f - eye).normalized), AimHelp, out _, out _, out _, out _) || RayPlayers(new Ray(eye, (rm.HeadPos - Vector3.up * .4f - eye).normalized), AimHelp, out _, out _, out _, out _)) blindHit++; continue; }
                at++; if (RayPlayers(new Ray(eye, (real + Vector3.up * 1.2f - eye).normalized), AimHelp, out _, out _, out _, out _)) atHit++;
                if (side > .5f) { off++; if (RayPlayers(new Ray(eye, (word + Vector3.up * 1.2f - eye).normalized), AimHelp, out _, out _, out _, out _)) offHit++; }
                frames++; if (rm.root.activeSelf) { drawn++; var d = rm.ring.position - real; d.y = 0; err.Add(d.magnitude); if (d.magnitude > worst) { worst = d.magnitude; worstAt = i; } }
            }
            err.Sort(); float mid = err.Count > 0 ? err[err.Count / 2] : 9, bad = err.Count > 0 ? err[err.Count * 9 / 10] : 9; fine = atHit >= at * .97f && offHit <= off * .02f && mid < .12f && bad < .25f && drawn > frames * .95f && blindHit == 0 && hidden == frame2;
            // he scans the square again, and stands somewhere else in a map that is right now: what was learned about the old one must be forgotten
            float again = 9; { double t1 = t0 + 1120 / 30.0; var stand = new Vector3(1, fy, 2.5f); var face = Quaternion.LookRotation(Vector3.back); for (int i = 0; i < 40; i++) { var p = stand + face * Vector3.forward * Body.Back + Vector3.up * 1.45f; TakePose(new PoseData { id = 1, t = t1 + i / 30.0, px = p.x, py = p.y, pz = p.z, qx = face.x, qy = face.y, qz = face.z, qw = face.w, fy = fy, flags = (byte)(i < 20 ? 4 : 6) }); } if (BodyAt(remotes[1], t1 + 39 / 30.0, out var nb, out _, out _)) { var d = nb.head - stand; d.y = 0; again = d.magnitude; } } if (again > .05f) fine = false;
            foreach (var x in remotes.Values) if (x.root) Destroy(x.root); remotes.Clear(); players.Clear(); late.Clear(); judged.Clear(); matcher.Clear(); mine.Clear(); role = Role.None; phase = Phase.Off; eyes.Wanted = wanted; OnTarget = Dark = false; cam.SetPositionAndRotation(p0, r0);
            return "duel" + (fine ? "" : " NOT GOOD") + ": shots at him " + atHit + " of " + at + " count, at the empty place " + offHit + " of " + off + "; circle off by " + (mid * 100).ToString("0") + " cm (worst tenth " + (bad * 100).ToString("0") + ", worst " + (worst * 100).ToString("0") + " at " + (worstAt / 30f).ToString("0.0") + " s), drawn in " + drawn + " of " + frames + "; out of sight: hit " + blindHit + " of " + blind + ", circle hidden " + hidden + " of " + frame2 + "; after a new scan off by " + (again * 100).ToString("0") + " cm";
        }
    }
}
#endif
