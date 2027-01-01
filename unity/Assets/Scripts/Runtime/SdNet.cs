// SEVEN DOORS with friends: eight seats, one phone leads the match (the host) and runs the rules and the computer players, the others tell
// where they are and whom they hit, and get told what happens. The others are drawn a moment in the past, between two messages, so they move
// smoothly; you yourself move at once. A phone that is lost for a while is played by the computer until it is back.
// Plain C# without Unity's scene, so eight players over a bad network can be tried out on a computer (tools/doors/Net.cs).
using System;
using System.Collections.Generic;
using UnityEngine;
using P = TorchTag.SdProto;

namespace TorchTag
{
    public class SdSeat { public bool taken, host, away, ready; public string name = "", fighter = ""; public int peer = -1; public ulong key; public double heard; }

    // the last places of somebody, and where he was at a moment between them
    public class SdTrail
    {
        struct S { public double t; public Vector3 p, v; public float yaw, pitch; } readonly S[] b = new S[24]; int n; double late = -1, dev = .01, delay = -1; public float Delay => (float)Math.Max(0, delay); public int Count => n;
        public void Clear() { n = 0; }
        // t: when he was there (host's clock), now: when we hear it
        public void Add(double t, double now, Vector3 p, Vector3 v, float yaw, float pitch, float every)
        {
            double l = now - t; if (late < 0) { late = l; dev = every * .3; } else { double d = l - late; late += d * .06; dev += (Math.Abs(d) - dev) * .06; } double want = Math.Min(.40, Math.Max(.02, late + dev * 2.4 + every * 1.05)); if (delay < 0) delay = want; else delay += Math.Max(-every * .10, Math.Min(every * .22, want - delay));
            if (n > 0 && t <= b[n - 1].t) return; if (n > 0 && (p - b[n - 1].p).sqrMagnitude > 9) n = 0; if (n == b.Length) { Array.Copy(b, 1, b, 0, n - 1); n--; } b[n++] = new S { t = t, p = p, v = v, yaw = yaw, pitch = pitch };
        }
        public bool At(double now, out Vector3 p, out Vector3 v, out float yaw, out float pitch)
        {
            p = v = Vector3.zero; yaw = pitch = 0; if (n == 0) return false; double t = now - Math.Max(0, delay); int i = n - 1; while (i > 0 && b[i].t > t) i--; var a = b[i];
            if (i == n - 1) { float ahead = (float)Math.Max(0, Math.Min(.14, t - a.t)); p = a.p + a.v * ahead; v = t - a.t > .5 ? Vector3.zero : a.v; yaw = a.yaw; pitch = a.pitch; return true; }
            var c = b[i + 1]; float k = (float)Math.Max(0, Math.Min(1, (t - a.t) / Math.Max(1e-4, c.t - a.t))); p = a.p + (c.p - a.p) * k; v = a.v + (c.v - a.v) * k; yaw = a.yaw + Mathf.DeltaAngle(a.yaw, c.yaw) * k; pitch = a.pitch + (c.pitch - a.pitch) * k; return true;
        }
    }

    public abstract class SdNet : IDisposable
    {
        public static Func<double> Clock = () => Net.NetClock.Now; public readonly SdLink L; public readonly SdSeat[] seats = new SdSeat[8]; public int My = -1; public int Level = 1; public bool FppOnly; public int Map; public bool Playing; public SdMatch M; public abstract bool Host { get; } public string Note = ""; public Action SeatsChanged, Begins, ToLobby; public int BytesOut, SentOut; protected readonly SdPack w = new SdPack();
        protected SdNet(SdLink l) { L = l; for (int i = 0; i < 8; i++) seats[i] = new SdSeat(); }
        protected void Send(int to, bool sure) { BytesOut += w.n; SentOut++; L.Send(to, w.b, w.n, sure); }
        public static int GunNo(WeaponStats s) => s == null ? 0 : Mathf.Max(0, TT.WeaponIndex(s.Base)); protected static WeaponStats Gun(int i) => i < TT.Weapons.Length ? TT.Weapons[i] : TT.Weapons[0];
        public int People { get { int n = 0; foreach (var s in seats) if (s.taken) n++; return n; } }
        // before the match is moved on, and after it
        public abstract void Before(float dt); public abstract void After(float dt); public abstract void Shot(SdMatch.Trace t); public abstract void Hurt(SdMan m, float dmg, Zone z, Vector3 at); public abstract void Throw(Vector3 p, Vector3 v); public abstract void Lie(); public abstract void Rise(); public abstract void Ask(int q); public float Loud; public abstract void Move(int seat); public abstract void Ready();
        // somebody who is moved by messages: standing up, crouching, reloading go on by themselves
        protected void Limbs(SdMan m, float dt) { M.Lean(m, dt); SdMatch.Arm(m, dt); m.stand = Mathf.MoveTowards(m.stand, m.crouch || m.lying || m.slide > 0 ? 0 : 1, dt * 6.5f); m.slide = Mathf.Max(0, m.slide - dt); m.reload = Mathf.Max(0, m.reload - dt); }
        protected static void Pose(SdMan m, P.Man s) { bool was = m.air; m.crouch = s.crouch; m.air = s.air; m.sprint = s.sprint; m.ads = s.ads; if (s.slide) m.slide = Mathf.Max(m.slide, .25f); else m.slide = 0; if (s.reload && m.reload <= 0) { m.reload = Gun(s.gun).reload * 1.15f; m.ammo = s.empty ? 0 : 1; } else if (!s.reload) m.reload = 0; m.leanTo = s.lean; if (m.toss < .36f) m.hold = s.hold; m.gun = Gun(s.gun); m.landed = was && !s.air ? 3.2f : 0; }
        public virtual void Dispose() { L.Dispose(); }
    }

    /* ---------- the phone that leads ---------- */
    public class SdHostNet : SdNet
    {
        public override bool Host => true; class Peer { public int id, seat = -1; public double heard, hitT; public float hitK; public readonly SdTrail trail = new SdTrail(); public P.Man last; public bool any, late, back; public int life = -1; public float loud; } readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>(); float snapT, evT; int row; public float WaitFor = 25; bool counting; float waited;
        readonly List<SdEvent> show = new List<SdEvent>(); readonly SdPack ev = new SdPack(4000);
        // where everybody was in the last second, to check what the others say they hit
        readonly Vector3[,] past = new Vector3[8, 40]; readonly double[] pastT = new double[40]; int pastN;
        public SdHostNet(SdLink l, string name, string fighter) : base(l) { My = 0; seats[0] = new SdSeat { taken = true, host = true, ready = true, name = name, fighter = fighter, peer = -2 }; }

        int Free(bool a) { int na = 0, nb = 0; for (int i = 0; i < 8; i++) if (seats[i].taken) { if (i < 4) na++; else nb++; } bool first = na < nb || na == nb && a; for (int k = 0; k < 2; k++, first = !first) for (int i = first ? 0 : 4; i < (first ? 4 : 8); i++) if (!seats[i].taken) return i; return -1; }
        public void TellSeats() { w.Clear(); w.U8(P.Seats); PutSeats(); Send(-1, true); SeatsChanged?.Invoke(); }
        void PutSeats() { w.U8(Level | (FppOnly ? 4 : 0) | (Map << 3)); w.U8(Playing ? 1 : 0); for (int i = 0; i < 8; i++) { var s = seats[i]; w.U8((s.taken ? 1 : 0) | (s.host ? 2 : 0) | (s.away ? 4 : 0) | (s.ready ? 8 : 0)); if (!s.taken) continue; w.Str(s.name); w.Str(s.fighter); w.U16(s.peer < 0 ? 0 : s.peer + 1); } }
        public override void Move(int to) => Move(My, to);
        void Move(int from, int to) { if (Playing || from < 0 || to < 0 || to > 7 || seats[to].taken) return; var s = seats[from]; seats[from] = seats[to]; seats[to] = s; if (from == My) My = to; foreach (var p in peers.Values) if (p.seat == from) p.seat = to; TellSeats(); }
        public void SetLevel(int l) { Level = l; TellSeats(); } public void SetView(bool fpp) { FppOnly = fpp; TellSeats(); } public void SetMap(int m) { if (Playing) return; Map = m; TellSeats(); }

        /* ---------- a match begins ---------- */
        public readonly List<SdRule> Rules = new List<SdRule>(); public SdRule First; public int[] Cast; int match;
        // who plays: the friends in their seats, computer players in the empty ones
        public void Start(System.Random r)
        {
            match = match % 250 + 1; M = null; ev.Clear(); show.Clear(); Cast = new int[8]; var left = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 }; for (int i = 0; i < 8; i++) { Cast[i] = -1; if (!seats[i].taken) continue; int f = Mathf.Max(0, Array.IndexOf(SdMatch.Who, seats[i].fighter)); Cast[i] = f; left.Remove(f); } for (int i = 0; i < 8; i++) if (Cast[i] < 0) { int k = r.Next(left.Count); Cast[i] = left[k]; left.RemoveAt(k); if (left.Count == 0) left.AddRange(new[] { 0, 1, 2, 3 }); }
            Playing = true; L.Open = true; counting = false; waited = 0; foreach (var s in seats) s.ready = s.host; foreach (var p in peers.Values) { p.trail.Clear(); p.life = -1; p.late = false; } TellStart(-1); TellSeats(); Begins?.Invoke();
        }
        void TellStart(int to) { w.Clear(); w.U8(P.Start); w.U8(match); for (int i = 0; i < 8; i++) { w.U8(Cast[i]); w.Str(seats[i].taken ? seats[i].name : ""); } w.U8(Rules.Count); foreach (var x in Rules) w.U8((int)x); w.U8(M != null && M.phase == SdPhase.Play ? 1 : 0); Send(to, true); }
        // the match has been made: persons on other phones take their fighters over
        public void Take(SdMatch m) { M = m; pastN = 0; for (int i = 0; i < 8; i++) Give(i); M.wait = 1e9f; }
        void Give(int i) { var m = M.men[i]; var s = seats[i]; m.bot = !s.taken; m.remote = s.taken && !s.host; m.away = s.taken && (s.away || !s.ready); if (s.taken) m.name = s.name; else m.name = SdMatch.Name[Cast[i]]; }
        public override void Ready() { seats[My].ready = true; } public string Waiting { get { foreach (var s in seats) if (s.taken && !s.ready && !s.away) return s.name; return null; } }
        public void Lobby() { Playing = false; M = null; foreach (var s in seats) s.ready = s.host; w.Clear(); w.U8(P.Lobby); Send(-1, true); TellSeats(); ToLobby?.Invoke(); }

        /* ---------- every picture ---------- */
        public override void Before(float dt)
        {
            double now = Clock(); L.Pump(); while (L.In.TryDequeue(out var q)) { try { Read(q, now); } catch (Exception e) { Debug.Log("Room Wars: message: " + e.Message); } } while (L.Gone.TryDequeue(out int g)) Left(g, false);
            foreach (var p in peers.Values) { if (p.seat < 0) continue; var s = seats[p.seat]; bool away = now - p.heard > (Playing ? 3 : 12); if (away != s.away) { s.away = away; if (M != null) { M.men[p.seat].away = away || !s.ready; if (away && M.men[p.seat].brain != null) M.men[p.seat].brain.Fresh(); if (!away) { M.men[p.seat].life++; p.trail.Clear(); } } TellSeats(); } }
            if (M == null) return; if (!counting && M.phase == SdPhase.Ready) { waited += dt; if (Waiting == null || waited > WaitFor) { counting = true; M.wait = 4.2f; } }
            foreach (var p in peers.Values) { if (p.seat < 0) continue; var m = M.men[p.seat]; if (!m.Person || !m.alive) continue; if (p.trail.At(now, out var at, out var v, out float yaw, out float pitch)) { m.p = at; m.vel = v; m.yaw = yaw; m.pitch = pitch; } Limbs(m, dt); if (p.loud >= .5f) M.Loud(m, p.loud); }
            pastT[pastN % 40] = now; for (int i = 0; i < 8; i++) past[i, pastN % 40] = M.men[i].p; pastN++;
        }
        void Left(int id, bool forGood)
        {
            if (!peers.TryGetValue(id, out var p)) return; if (p.seat < 0) { peers.Remove(id); return; } var s = seats[p.seat]; peers.Remove(id);
            // in a match the seat is kept for him: he may come back
            if (Playing && !forGood) { s.away = true; s.peer = -1; s.heard = Clock(); if (M != null) { M.men[p.seat].away = true; M.men[p.seat].brain?.Fresh(); } } else { seats[p.seat] = new SdSeat(); if (M != null) Give(p.seat); } TellSeats();
        }
        void Say(int to, string s) { w.Clear(); w.U8(P.No); w.Str(s); Send(to, true); }
        void Read(SdLink.Got q, double now)
        {
            var r = new SdPack(q.data, q.len); int k = r.U8(); peers.TryGetValue(q.from, out var p); if (p != null) p.heard = now;
            if (k == P.Hello)
            {
                int ver = r.U8(); string name = r.Str(), fighter = r.Str(); ulong key = r.U64(); if (r.Bad) return; if (ver != P.Version) { Say(q.from, "YOUR FRIEND'S APP HAS ANOTHER VERSION. BOTH NEED THE NEWEST ONE."); return; } if (p != null && p.seat >= 0) return; int seat = -1; for (int i = 0; i < 8; i++) if (seats[i].taken && seats[i].key == key && !seats[i].host) seat = i; bool back = seat >= 0; if (!back) seat = Free(true); if (seat < 0) { Say(q.from, "THE ROOM IS FULL. EIGHT CAN PLAY."); return; }
                if (back) foreach (var o in new List<Peer>(peers.Values)) if (o.seat == seat) { peers.Remove(o.id); L.Close(o.id); }
                p = new Peer { id = q.from, seat = seat, heard = now }; peers[q.from] = p; seats[seat] = new SdSeat { taken = true, name = name.Length > 12 ? name.Substring(0, 12) : name, fighter = fighter, peer = q.from, key = key, heard = now }; w.Clear(); w.U8(P.Welcome); w.U16(q.from + 1); Send(q.from, true); if (Playing) { p.late = true; p.back = back && M != null; if (M != null) Give(seat); if (Cast != null) TellStart(q.from); } TellSeats(); return;
            }
            if (k == P.Ping) { uint t = r.U32(); w.Clear(); w.U8(P.Pong); w.U32(t); w.U32((uint)(now * 1000)); Send(q.from, false); return; } if (p == null || p.seat < 0) return; var m = M?.men[p.seat];
            switch (k)
            {
                case P.Seat: Move(p.seat, r.U8()); break;
                case P.Bye: Left(q.from, true); L.Close(q.from); break;
                case P.Act:
                    int a = r.U8(), b = r.U8(); if (a == 0) { seats[p.seat].ready = true; if (m != null) { m.away = false; if (M.phase == SdPhase.Play) { if (p.back && m.alive) { m.life++; p.trail.Clear(); } else if (m.alive || !p.back) M.Bring(m); } p.back = false; } TellSeats(); } else if (m != null && m.Person) { if (a == P.ActLie) M.Lie(m); else if (a == P.ActRise) M.Rise(m); else if (a == P.ActAsk) M.Ask(m.team, Mathf.Clamp(b, 0, 3)); } break;
                case P.Me:
                    {
                        double t = r.U32() * .001; int life = r.U8(); var s = P.Read(r); p.loud = r.U8() / 255f; if (r.Bad || m == null || !m.Person) return; if (life != (m.life & 255)) return; if (p.life != m.life) { p.trail.Clear(); p.life = m.life; } p.trail.Add(t, now, s.p, s.vel, s.yaw, s.pitch, L.Every); if (m.alive && !m.lying) Pose(m, s); else m.gun = Gun(s.gun); p.last = s; p.any = true; int n = r.U8(); for (int i = 0; i < n && i < 4; i++) { var end = r.At(); var nn = r.Dir(); int mat = r.U8(); if (r.Bad) return; if (m.alive && M.phase == SdPhase.Play) M.Shot(m, m.Eye, new SdMatch.Trace { end = end, n = nn, mat = mat & 15, man = (mat & 128) != 0 ? M.men[mat >> 4 & 7] : null }); } break;
                    }
                case P.Throw:
                    {
                        var hand = r.At(); var v = P.Big(r.At()); if (r.Bad || m == null || !m.Person || !m.alive) return; if ((hand - m.Eye).sqrMagnitude > 9) hand = M.From(m); if (v.magnitude > 20) v = v.normalized * 20; if (!M.Throw(m, hand, v)) Refused++; break;
                    }
                case P.Hit:
                    {
                        int id = r.U8() & 7, z = r.I8(); float dmg = r.U16() / 20f; var at = r.At(); var seen = r.At(); if (r.Bad || m == null || !m.alive || !m.Person || M.phase != SdPhase.Play) return; var o = M.men[id]; if (o.team == m.team || !o.alive) return;
                        // does it fit to where the other one was in the last second, and can this gun do that much?
                        bool near = (o.p - seen).sqrMagnitude < 6; for (int i = 0; i < 40 && !near; i++) if (now - pastT[i] < 1.0 && (past[id, i] - seen).sqrMagnitude < 4) near = true; if (!near) { Refused++; return; } var g = m.gun ?? TT.Weapons[0]; float most = g.damage * Mathf.Max(1, g.pellets) * 1.05f; p.hitK = Mathf.Max(0, p.hitK - (float)(now - p.hitT) * 900); p.hitT = now; if (p.hitK > 700) { Refused++; return; } dmg = Mathf.Min(dmg, most); p.hitK += dmg; Accepted++; M.Hurt(o, m, dmg, (Zone)Mathf.Clamp(z, -1, 1), at); break;
                    }
            }
        }
        public int Refused, Accepted;

        public override void After(float dt)
        {
            if (M == null) return; foreach (var e in M.ev) { if (e.k == SdEv.Shot) show.Add(e); else if (e.k == SdEv.Near && !M.men[e.a].remote) continue; else { if (ev.n == 0) ev.U8(P.Events); P.Put(ev, e); if (e.k == SdEv.Answer) { ev.U8(M.said.Length); foreach (var s in M.said) ev.Str(s); } if (e.k == SdEv.Over) Table(); } }
            evT -= dt; if (ev.n > 0 && evT <= 0 && peers.Count > 0) { evT = L.Every; w.Clear(); BytesOut += ev.n; SentOut++; L.Send(-1, ev.b, ev.n, true); ev.Clear(); } else if (peers.Count == 0) ev.Clear();
            snapT -= dt; if (snapT > 0 || peers.Count == 0) { if (peers.Count == 0) show.Clear(); return; } snapT = Mathf.Max(0, snapT + L.Every); Snap(); Send(-1, false);
        }
        void Table() { ev.U8(255); for (int i = 0; i < 8; i++) { var m = M.men[i]; ev.U8(m.kills); ev.U8(m.deaths); ev.U8(m.carried); ev.U8(m.opened); } }
        void Snap()
        {
            w.Clear(); w.U8(P.Snap); w.U32((uint)(Clock() * 1000)); w.U8((int)M.phase | (M.rule != SdRule.None ? 4 : 0) | (M.asked[0] ? 8 : 0) | (M.asked[1] ? 16 : 0)); w.U16((int)(M.clock * 20)); w.Unit(Mathf.Clamp(M.wait, 0, 10), 0, 10, 255); w.U8(M.at + 1); int won = 0; for (int i = 0; i < 7; i++) won |= (M.won[i] + 1) << i * 2; w.U16(won); w.U8(M.locks[0] | M.locks[1] << 4); w.U8(M.score[0] | M.score[1] << 4); w.U8((int)M.rule); w.Unit(M.ruleT, 0, 64, 255); int or = 0; for (int i = 0; i < 7; i++) or |= M.order[i] << i * 3; w.U32((uint)or); for (int i = 0; i < 3; i++) w.Unit(Mathf.Max(0, M.tea[i]), 0, 30, 255);
            for (int i = 0; i < 8; i++) { var m = M.men[i]; P.Put(w, m, GunNo(m.gun)); } row = (row + 1) % 8; { var m = M.men[row]; w.U8(row); w.U8(m.kills); w.U8(m.deaths); w.U8(m.carried); w.U8(m.opened); }
            int nk = Math.Min(24, M.keys.Count); w.U8(nk); for (int i = 0; i < nk; i++) { var x = M.keys[i]; w.U16(x.id); w.At(x.p); w.U8((x.gold ? 1 : 0) | (x.fake ? 2 : 0) | (x.by & 7) << 2 | ((x.ownT > 0 && x.own >= 0 ? x.own : x.by) & 7) << 5); w.Unit(Mathf.Clamp(x.t, 0, 40), 0, 40, 255); }
            int ns = Math.Min(12, show.Count); w.U8(ns); for (int i = show.Count - ns; i < show.Count; i++) P.Put(w, show[i]); show.Clear();
        }
        // your own deeds: here is where the match is
        public override void Shot(SdMatch.Trace t) => M.Shot(M.men[My], M.men[My].Eye, t); public override void Hurt(SdMan m, float dmg, Zone z, Vector3 at) => M.Hurt(m, M.men[My], dmg, z, at); public override void Throw(Vector3 p, Vector3 v) => M.Throw(M.men[My], p, v); public override void Lie() => M.Lie(M.men[My]); public override void Rise() => M.Rise(M.men[My]); public override void Ask(int q) => M.Ask(M.men[My].team, q);
        public override void Dispose() { w.Clear(); w.U8(P.Bye); Send(-1, true); base.Dispose(); }
    }

    /* ---------- a friend's phone ---------- */
    public class SdGuestNet : SdNet
    {
        public override bool Host => false; readonly string name, fighter; readonly ulong key; int peer; bool hello; double off, best = 9, pingT, bestAt, heard, helloT; bool synced; float meT; readonly List<SdMatch.Trace> shots = new List<SdMatch.Trace>(); readonly SdTrail[] trail = new SdTrail[8]; readonly P.Man[] last = new P.Man[8]; readonly bool[] any = new bool[8]; double snapAt; public int[] Cast; public string[] Names; public readonly List<SdRule> Rules = new List<SdRule>(); public bool LateStart; public bool Closed; public float Rtt => (float)best; public float DelayNow { get { float d = 0; int n = 0; foreach (var t in trail) if (t.Count > 0) { d += t.Delay; n++; } return n > 0 ? d / n : 0; } } public double Quiet => Clock() - heard; readonly List<SdEvent> wait = new List<SdEvent>();
        public SdGuestNet(SdLink l, string name, string fighter, ulong key) : base(l) { this.name = name; this.fighter = fighter; this.key = key; heard = Clock(); for (int i = 0; i < 8; i++) trail[i] = new SdTrail(); }
        double HostNow => Clock() + off;
        void Greet() { w.Clear(); w.U8(P.Hello); w.U8(P.Version); w.Str(name); w.Str(fighter); w.U64(key); Send(0, true); }
        // the connection is back: the host knows the key and gives the same seat again
        public void Again() { hello = false; peer = 0; best = 9; synced = false; heard = Clock(); }
        // how long this phone has been cut off (0: all is well). It tries again by itself
        double lostAt = -1, againT; public float Off => lostAt < 0 ? 0 : (float)(Clock() - lostAt); public bool Seated => peer != 0 && My >= 0;
        bool Line(double now)
        {
            if (Closed) return L.Up; bool dead = L.Lost || L.Up && hello && now - heard > (Playing ? 3.5 : 7); if (dead && lostAt < 0) { lostAt = now; againT = now + .2; } if (!dead && lostAt >= 0 && L.Up && peer != 0) lostAt = -1; if (dead && now >= againT) { againT = now + 4.5; Again(); L.Again(); } return L.Up;
        }

        public override void Before(float dt)
        {
            double now = Clock(); L.Pump(); while (L.In.TryDequeue(out var q)) { try { Read(q, now); } catch (Exception e) { Debug.Log("Room Wars: message: " + e.Message); } } if (!Line(now)) return; if (!hello) { hello = true; helloT = now; Greet(); } else if (peer == 0 && now - helloT > 2) { helloT = now; Greet(); }
            if (now >= pingT) { pingT = now + (synced && now - bestAt < 20 ? 1 : .2); w.Clear(); w.U8(P.Ping); w.U32((uint)(now * 1000)); Send(0, false); }
            if (M == null) return; double h = HostNow;
            foreach (var m in M.men) { if (m.id == My) continue; var s = last[m.id]; if (any[m.id] && trail[m.id].At(h, out var p, out var v, out float yaw, out float pitch)) { m.p = p; m.vel = m.alive ? v : Vector3.zero; m.yaw = yaw; m.pitch = pitch; } Limbs(m, dt); }
        }
        void Read(SdLink.Got q, double now)
        {
            var r = new SdPack(q.data, q.len); int k = r.U8(); heard = now;
            switch (k)
            {
                case P.Pong: { double sent = r.U32() * .001, host = r.U32() * .001, rtt = now - sent; if (rtt < 0 || rtt > 2) return; if (rtt < best + .002 || now - bestAt > 20) { best = rtt; bestAt = now; double o = host + rtt * .5 - now; off = synced && Math.Abs(o - off) < .05 ? off + (o - off) * .5 : o; synced = true; } break; }
                case P.Welcome: peer = r.U16(); break;
                case P.No: Note = r.Str(); Closed = true; break;
                case P.Bye: Note = "THE HOST HAS CLOSED THE ROOM."; Closed = true; break;
                case P.Seats:
                    { int b0 = r.U8(); Level = b0 & 3; FppOnly = (b0 & 4) != 0; Map = b0 >> 3 & 3; } r.U8(); int mine = -1; for (int i = 0; i < 8; i++) { int f = r.U8(); var s = new SdSeat { taken = (f & 1) != 0, host = (f & 2) != 0, away = (f & 4) != 0, ready = (f & 8) != 0 }; if (s.taken) { s.name = r.Str(); s.fighter = r.Str(); s.peer = r.U16(); if (s.peer == peer && peer != 0) mine = i; } seats[i] = s; if (M != null) { M.men[i].name = s.taken ? s.name : SdMatch.Name[Cast[i]]; M.men[i].away = s.away; } } if (mine >= 0) My = mine; SeatsChanged?.Invoke(); break;
                case P.Start: { int no = r.U8(); if (M != null && no == match && M.phase != SdPhase.Over) { Ready(); break; } match = no; } M = null; Cast = new int[8]; Names = new string[8]; for (int i = 0; i < 8; i++) { Cast[i] = r.U8() & 7; Names[i] = r.Str(); } Rules.Clear(); int nr = r.U8(); for (int i = 0; i < nr; i++) Rules.Add((SdRule)r.U8()); LateStart = r.U8() == 1; begun = false; startT = now; Playing = true; break;
                case P.Lobby: Playing = false; M = null; ToLobby?.Invoke(); break;
                case P.Events:
                    while (r.n < r.end && !r.Bad) { if (r.b[r.n] == 255) { r.n++; for (int i = 0; i < 8; i++) { int a = r.U8(), b = r.U8(), c = r.U8(), d = r.U8(); if (M != null) { var m = M.men[i]; m.kills = a; m.deaths = b; m.carried = c; m.opened = d; } } continue; } var e = P.Event(r); string[] said = null; if (e.k == SdEv.Answer) { said = new string[r.U8()]; for (int i = 0; i < said.Length; i++) said[i] = r.Str(); } if (r.Bad || M == null) continue; if (said != null) { M.said = said; M.answer = e.s; M.answerT = 7; M.answerAt = e.p; } Came(e); } break;
                case P.Snap: if (M != null && My >= 0) Apply(r, now); break;
            }
            if (Playing && !begun && My >= 0 && Cast != null) { begun = true; Begins?.Invoke(); }
        }
        bool begun; double startT; int match = -1;
        // things that change you at once, before the next picture of the street comes
        void Came(SdEvent e)
        {
            var me = M.men[My]; if (e.k == SdEv.Back && e.a == My) { me.p = e.p; me.yaw = e.f; me.alive = true; me.life = e.c & 127; me.hp = SdMatch.Hp; me.vel = Vector3.zero; me.vy = 0; me.air = false; me.keys = 0; } else if (e.k == SdEv.Back) { trail[e.a].Clear(); any[e.a] = false; M.men[e.a].alive = true; M.men[e.a].p = e.p; } else if (e.k == SdEv.Kill) { var m = M.men[e.a]; m.alive = false; m.back = SdMatch.BackIn; m.keys = 0; m.gold = false; m.lying = false; } else if (e.k == SdEv.Over) { M.phase = SdPhase.Over; M.winner = e.a; } else if (e.k == SdEv.Hurt && e.a == My) me.hurtT = 0; else if (e.k == SdEv.Open) { M.won[e.a - 1] = e.c; } else if (e.k == SdEv.Shine && e.c >= 0 && e.c < 7) { M.at = e.c; M.order[e.c] = e.a; } else if (e.k == SdEv.Rule) { M.rule = (SdRule)e.a; } else if (e.k == SdEv.RuleEnd) M.rule = SdRule.None; else if (e.k == SdEv.Lie) M.men[e.a].lying = true; else if (e.k == SdEv.Rise) M.men[e.a].lying = false;
            // a bomb: it flies here too, for the eye. My own has left my hand already, now it gets its number and the time of the leading phone
            else if (e.k == SdEv.Toss) { SdBomb b = null; if (e.a == My) foreach (var x in M.bombs) if (x.id < 0) { b = x; break; } if (b == null) M.bombs.Add(b = new SdBomb { by = e.a, team = M.men[e.a].team, p = e.p, v = e.q, born = M.clock }); b.id = e.c; b.t = SdMatch.Fuse; if (e.a != My) { M.men[e.a].hold = false; M.men[e.a].toss = .36f; } } else if (e.k == SdEv.Boom) { for (int i = M.bombs.Count - 1; i >= 0; i--) if (M.bombs[i].id == e.c || e.a == My && M.bombs[i].id < 0) { BombSeen++; BombOff += (M.bombs[i].p - e.p).magnitude; M.bombs.RemoveAt(i); } }
            M.ev.Add(e);
        }
        void Apply(SdPack r, double now)
        {
            double t = r.U32() * .001; if (t <= snapAt && snapAt - t < 5) return; snapAt = t; int f = r.U8(); var ph = (SdPhase)(f & 3); if (M.phase != SdPhase.Over) M.phase = ph; M.asked[0] = (f & 8) != 0; M.asked[1] = (f & 16) != 0; float ck = r.U16() / 20f; if (Mathf.Abs(ck - M.clock) > .4f) M.clock = ck; M.wait = r.Unit(0, 10, 255); M.at = r.U8() - 1; int won = r.U16(); for (int i = 0; i < 7; i++) M.won[i] = (won >> i * 2 & 3) - 1; int l = r.U8(); M.locks[0] = l & 15; M.locks[1] = l >> 4; l = r.U8(); M.score[0] = l & 15; M.score[1] = l >> 4; M.rule = (SdRule)r.U8(); float rt = r.Unit(0, 64, 255); if (Mathf.Abs(rt - M.ruleT) > .5f) M.ruleT = rt; int or = (int)r.U32(); for (int i = 0; i < 7; i++) M.order[i] = Mathf.Clamp(or >> i * 3 & 7, 1, 7); for (int i = 0; i < 3; i++) M.tea[i] = r.Unit(0, 30, 255); double hn = HostNow;
            for (int i = 0; i < 8; i++)
            {
                var s = P.Read(r); if (r.Bad) return; var m = M.men[i]; bool mine = i == My; m.away = s.away; m.hp = s.hp; m.keys = s.keys; m.gold = s.gold; m.lying = s.lying; if (s.shown) m.shown = Mathf.Max(m.shown, .3f); m.safe = s.safe ? Mathf.Max(m.safe, .15f) : 0; if (!s.alive) m.back = s.back; last[i] = s;
                if (mine) { if (s.life != (m.life & 255)) { m.life = s.life; m.p = s.p; m.yaw = s.yaw; m.vel = Vector3.zero; m.vy = 0; m.bombs = s.bombs; Moved?.Invoke(); } if (Clock() - threwAt > 1.2) m.bombs = s.bombs; m.alive = s.alive; continue; }
                if (s.life != (m.life & 255)) { m.life = s.life; trail[i].Clear(); } m.alive = s.alive; Pose(m, s); m.bombs = s.bombs; any[i] = true; trail[i].Add(t, hn, s.p, s.vel, s.yaw, s.pitch, L.Every);
            }
            { var m = M.men[r.U8() & 7]; m.kills = r.U8(); m.deaths = r.U8(); m.carried = r.U8(); m.opened = r.U8(); } int nk = r.U8(); for (int i = 0; i < nk; i++) { var x = i < M.keys.Count ? M.keys[i] : null; if (x == null) M.keys.Add(x = new SdKey()); x.id = r.U16(); x.p = r.At(); int kf = r.U8(); x.gold = (kf & 1) != 0; x.fake = (kf & 2) != 0; x.by = kf >> 2 & 7; { int ow = kf >> 5; bool has = ow != x.by; x.own = has ? ow : -1; x.ownT = has ? 1 : 0; } x.t = r.Unit(0, 40, 255); if (x.gold) x.t = 1e9f; } if (M.keys.Count > nk) M.keys.RemoveRange(nk, M.keys.Count - nk);
            int ns = r.U8(); for (int i = 0; i < ns && !r.Bad; i++) { var e = P.Event(r); if (!r.Bad && e.a != My && e.a >= 0 && e.a < 8) M.ev.Add(e); }
        }
        public Action Moved;       // the host has put me somewhere else

        public override void After(float dt)
        {
            if (M == null || My < 0 || !L.Up || !synced) { blows.Clear(); return; } Blows(); meT -= dt; if (meT > 0) return; meT = Mathf.Max(0, meT + L.Every); var m = M.men[My]; w.Clear(); w.U8(P.Me); w.U32((uint)(HostNow * 1000)); w.U8(m.life & 255); P.Put(w, m, GunNo(m.gun)); w.Unit(Loud, 0, 1, 255); Loud = 0; int n = Math.Min(4, shots.Count); w.U8(n); for (int i = shots.Count - n; i < shots.Count; i++) { var s = shots[i]; w.At(s.end); w.Dir(s.n); w.U8((s.mat & 15) | (s.man != null ? 128 | s.man.id << 4 : 0)); } shots.Clear(); Send(0, false);
        }
        void Do(int a, int b = 0) { w.Clear(); w.U8(P.Act); w.U8(a); w.U8(b); Send(0, true); }
        public override void Shot(SdMatch.Trace t) => shots.Add(t);
        // all pellets of one shot go in one message
        class Blow { public SdMan m; public float sum; public Zone z; public Vector3 at, seen; } readonly List<Blow> blows = new List<Blow>();
        public override void Hurt(SdMan m, float dmg, Zone z, Vector3 at) { Blow b = null; foreach (var x in blows) if (x.m == m) b = x; if (b == null) blows.Add(b = new Blow { m = m, z = z, at = at, seen = m.p }); b.sum += dmg * SdMatch.ZoneK(z); if (z == Zone.Weak) b.z = z; }
        void Blows() { foreach (var b in blows) { w.Clear(); w.U8(P.Hit); w.U8(b.m.id); w.I8((int)b.z); w.U16(Mathf.Clamp((int)(b.sum / SdMatch.ZoneK(b.z) * 20), 0, 65000)); w.At(b.at); w.At(b.seen); Send(0, true); } blows.Clear(); }
        public int BombSeen; public float BombOff;      // how far my picture of the bombs was from the truth
        double threwAt = -9; public override void Throw(Vector3 p, Vector3 v) { threwAt = Clock(); var m = M.men[My]; M.bombs.Add(new SdBomb { id = -1, by = My, team = m.team, p = p, v = v, born = M.clock }); w.Clear(); w.U8(P.Throw); w.At(p); w.At(P.Small(v)); Send(0, true); }
        public override void Lie() => Do(P.ActLie); public override void Rise() => Do(P.ActRise); public override void Ask(int q) => Do(P.ActAsk, q); public override void Move(int seat) { w.Clear(); w.U8(P.Seat); w.U8(seat); Send(0, true); } public override void Ready() => Do(0);
        public override void Dispose() { if (L.Up) { w.Clear(); w.U8(P.Bye); Send(0, true); } base.Dispose(); }
    }
}
