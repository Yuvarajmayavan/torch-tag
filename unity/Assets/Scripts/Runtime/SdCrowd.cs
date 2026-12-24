// For the check only: friends' phones that live inside this app and come through the real network code. So one phone (or one computer) can
// try out a match with friends, once as the leading phone and once as a friend's. They walk and shoot like computer players, but know only
// what a phone would know. Never used in a normal game.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class SdCrowd : MonoBehaviour
    {
        class Ph { public SdNet N; public SdMatch M; public SdMan me; public float cool, load = -1; public System.Random r; public bool in_; } readonly List<Ph> all = new List<Ph>(); public static int Port = SdLan.Port + 7; static readonly string[] who = { "vix", "meera", "arjun", "ghost", "major", "seven", "kabir" }; static readonly string[] names = { "KARTHIK", "PRIYA", "RAVI", "DEEPA", "SURESH", "MALAR", "VIJAY" };
        public float Moved, Frames, Jerks; Vector3[] was = new Vector3[8]; public string Tell => "others: " + Jerks.ToString("0") + " jerks in " + Frames.ToString("0") + " steps"; public int Count => all.Count; public bool AllIn { get { foreach (var p in all) if (p.N.My < 0 || p.N is SdGuestNet g && !g.Seated) return false; return true; } }
        // n friends come into the room of this app
        public static SdCrowd Come(Game g, int n) { var c = g.gameObject.AddComponent<SdCrowd>(); for (int i = 0; i < n; i++) c.Add(new SdGuestNet(SdLan.Join("127.0.0.1"), names[i], who[i], (ulong)(5000 + i))); return c; }
#if WARDOOR_PHOTON
        // (the last one comes the way web pages do, as in an office that lets nothing else through)
        public static SdCrowd ComeOnline(Game g, string number, int n) { var c = g.gameObject.AddComponent<SdCrowd>(); var way = SdCloud.Way; for (int i = 0; i < n; i++) { SdCloud.Way = i == n - 1 ? Photon.Client.ConnectionProtocol.WebSocketSecure : way; c.Add(new SdGuestNet(SdCloud.Join(number), names[i], who[i], (ulong)(6000 + i))); } SdCloud.Way = way; return c; }
        public int Webs { get { int n = 0; foreach (var p in all) if (p.N.L is SdCloud k && k.Web && k.Up) n++; return n; } }
#else
        public static SdCrowd ComeOnline(Game g, string number, int n) => null; public int Webs => 0;
#endif
        // somebody else leads, on a second door of this computer; n - 1 others are there, too
        public static SdCrowd Lead(Game g, int n) { var c = g.gameObject.AddComponent<SdCrowd>(); var l = SdLan.Lead(names[0], Port); var h = new SdHostNet(l, names[0], who[0]); l.Call = () => h.People + "|" + (h.Playing ? 1 : 0) + "|" + h.Level; h.Rules.Add(SdRule.Dead); h.Rules.Add(SdRule.Shh); c.Add(h); for (int i = 1; i < n; i++) c.Add(new SdGuestNet(SdLan.Join("127.0.0.1", Port), names[i], who[i], (ulong)(5000 + i))); return c; }
        void Add(SdNet n) => all.Add(new Ph { N = n, r = new System.Random(all.Count + 3) }); public SdHostNet Leader => all.Count > 0 ? all[0].N as SdHostNet : null;
        public void Go() { foreach (var p in all) p.N.Dispose(); all.Clear(); Destroy(this); }
        void OnDestroy() { foreach (var p in all) p.N.Dispose(); all.Clear(); }

        void Update()
        {
            float dt = Mathf.Min(.05f, Time.unscaledDeltaTime); foreach (var p in all) { var N = p.N; if (p.M != null && N.M != p.M) { p.M = null; p.load = -1; } N.Before(dt); if (p.M == null) { if (N.Playing && N.M == null && N.My >= 0 && SdStreet.I && SdStreet.I.Ready) { if (p.load < 0) p.load = 1; p.load -= dt; if (p.load <= 0) { Make(p); p.load = -1; } } N.After(dt); continue; } if (N.Host) { Play(p, dt); p.M.Tick(dt); } else { p.M.Tick(dt); Play(p, dt); } N.After(dt); if (p == all[all.Count - 1] && !N.Host) Look(p, dt); p.M.ev.Clear(); }
        }
        void Make(Ph p)
        {
            var N = p.N; var cast = N is SdHostNet h ? h.Cast : ((SdGuestNet)N).Cast; if (cast == null) return; int us = SdMatch.Us; var m = new SdMatch(SdStreet.I.W, 77, cast, N.My, .5f, .5f); foreach (var x in m.men) if (N.seats[x.id].taken) x.name = N.seats[x.id].name; p.M = m; p.me = m.men[N.My]; p.me.me = true; m.Net = N; m.Mirror = !N.Host; if (N is SdHostNet hh) { m.Rules.Clear(); m.Rules.AddRange(hh.Rules); m.FirstRule = SdRule.None; hh.Take(m); } else N.M = m; p.me.brain = new SdBrain(m, p.me, .5f); N.Ready(); for (int i = 0; i < 8; i++) was[i] = m.men[i].p; SdMatch.Us = us;
        }
        void Play(Ph p, float dt)
        {
            var m = p.me; var M = p.M; var b = m.brain; if (!m.alive || M.phase != SdPhase.Play) return; b.Tick(dt); if (m.lying) return; p.cool -= dt; if (b.Wants <= 0) return; b.Wants -= dt; if (p.cool > 0 || m.reload > 0 || m.gun == null) return; var s = m.gun; p.cool = s.rate; float sp = s.spread * 57.3f; var d = SdMatch.Dir(m.yaw + (float)(p.r.NextDouble() * 2 - 1) * sp, m.pitch + (float)(p.r.NextDouble() * 2 - 1) * sp); var t = M.Line(m, m.Eye, d, .02f); M.Shot(m, m.Eye, t); if (t.man != null) M.Hurt(t.man, m, s.damage * SdMatch.FarK(s, (t.end - m.Eye).magnitude), t.zone, t.end);
        }
        // do the others run smoothly on the last phone?
        void Look(Ph p, float dt) { for (int i = 0; i < 8; i++) { var m = p.M.men[i]; float d = (m.p - was[i]).magnitude; if (m != p.me && m.alive && !m.lying && d < 3 && p.M.phase == SdPhase.Play) { Frames++; Moved += d; if (d > .06f + m.vel.magnitude * dt * 2.4f) Jerks++; } was[i] = m.p; } }
    }
}
