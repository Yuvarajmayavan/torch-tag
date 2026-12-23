// The people in front of the camera, in every mode. Eyes finds them about ten times a second; here each one becomes a
// person with a place in the room, a speed and an exact outline, so a shot can be tested against the real body at the very
// moment of the picture you aimed at. Moving things the finder knows (cars, balls, pets...) are followed the same way, so
// bullet marks can stay on them.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    // something that moves: a person (kind 0) or a thing
    public class Track
    {
        public int id, kind, seen; public Vector3 pos, vel; public double t; public float dist, half, tall, hp = 100, downT, aimT, sure;     // sure: how often the outline model agreed that this is a person
        public Seen pic; public int box;                       // where it was in the newest picture
        public Seen shapePic; public Vector3 shapePos; public double shapeT = -99;
        public bool Person => kind == 0; public bool Known => sure >= 2;
        public Vector3 At(double when) => pos + vel * Mathf.Clamp((float)(when - t), -.25f, .35f);
        public float Speed => new Vector2(vel.x, vel.z).magnitude;
        public bool Moving => Speed > .35f;
    }

    public class People : MonoBehaviour
    {
        public static People I;
        Game g; public Eyes Eyes { get; private set; } public FrameClock Clock { get; private set; }
        public readonly List<Track> All = new List<Track>();
        public bool Playing;                                   // the game wants people in this mode (not player-against-player: Mp does its own)
        public bool MpWants;
        public Track Aimed { get; private set; } public Zone AimZone { get; private set; }
        public Action<Track, Zone, float, Vector3, Late> OnLate;
        int nextId;

        public void Init(Game game)
        {
            I = this; g = game;
            Clock = gameObject.AddComponent<FrameClock>(); Clock.Init(g.floor.camMgr, g.cam);
            Eyes = gameObject.AddComponent<Eyes>(); Eyes.Init(g.floor.camMgr); Eyes.OnSeen += Take;
        }
        public bool Working => Eyes && Eyes.Wanted && !Eyes.Broken;
        public void Clear() { All.Clear(); late.Clear(); Aimed = null; }
        double Now => Clock.T;

        void Update()
        {
            TT.Step("before People");
            Eyes.Wanted = (Playing && Settings.CameraLock && Time.timeScale > 0) || MpWants;
            if (!Eyes.Wanted) { if (All.Count > 0) Clear(); return; }
            float dt = Time.deltaTime;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var p = All[i]; double age = Now - p.t;
                if (age > (p.seen < 3 ? .5 : 1.1) || age < -5) { All.RemoveAt(i); if (Aimed == p) Aimed = null; continue; }
                if (p.downT > 0) { p.downT -= dt; if (p.downT <= 0) p.hp = 100; }
            }
            Aimed = null;
            if (Playing && Hit(g.Weapon.CenterRay, Now, .02f, 9, out var who, out var z, out _)) { Aimed = who; AimZone = z; who.aimT = .4f; }
            Later();
        }

        /* ---------- from pictures to people ---------- */
        static Vector3 Dir(Seen s, float u, float v) => (s.rot * new Vector3(u, v, 1)).normalized;
        // how far away: feet on the known floor, the phone's depth picture, or how big a person looks
        float Distance(Seen s, SeenBox b, int i, Vector3 dir)
        {
            float uc = (b.u0 + b.u1) * .5f, vc = (b.v0 + b.v1) * .5f, len = new Vector3(uc, vc, 1).magnitude, floor = 0, size = 0;
            if (b.kind == 0)
            {
                if (!b.cutBottom && g.floor.Ready && !g.floor.Fallback)
                {
                    var f = s.rot * new Vector3(uc, b.v0, 1); if (f.y < -.08f) { float k = (g.floor.Y - s.pos.y) / f.y; if (k > .5f && k < 12) floor = k * len; }
                }
                if (s.shape.box == i && s.shape.sureHips && s.shape.sureHead && s.shape.shoulderV - s.shape.hipV > .02f) size = .5f / (s.shape.shoulderV - s.shape.hipV) * len;
                else if (!b.cutTop && !b.cutBottom) size = 1.65f / Mathf.Max(.05f, b.v1 - b.v0) * len;
            }
            float guess = floor > 0 ? floor : size, depth = g.floor.DepthAt(s.pos, dir);
            if (depth > .4f && depth < 7.5f && (guess <= 0 || Mathf.Abs(depth - guess) < guess * .4f)) return depth;
            return guess > 0 ? Mathf.Clamp(guess, .5f, 14) : depth > 0 ? depth : 2.5f;
        }

        readonly HashSet<Track> used = new HashSet<Track>();
        void Take(Seen s)
        {
            if (!Playing) return;
            used.Clear();
            for (int i = 0; i < s.n; i++) Put(s, s.box[i], i);
            for (int i = 0; i < s.things; i++) if (Follows(s.thing[i].kind)) Put(s, s.thing[i], i);
        }
        // things that move or get moved: vehicles, animals, balls, bottles, chairs, bags, toys
        static bool Follows(int k) => (k >= 1 && k <= 7) || (k >= 15 && k <= 22) || k == 26 || k == 30 || k == 32 || k == 36 || k == 43 || k == 46 || k == 61 || k == 87;

        void Put(Seen s, SeenBox b, int i)
        {
            float uc = (b.u0 + b.u1) * .5f, vc = (b.v0 + b.v1) * .5f; var dir = Dir(s, uc, vc);
            Track best = null; float bc = 1;
            foreach (var p in All)
            {
                if (p.kind != b.kind || used.Contains(p)) continue;
                var to = p.At(s.t) - s.pos; float d = to.magnitude; if (d < .2f) continue;
                float c = Vector3.Cross(dir, to / d).magnitude * d / (.45f + p.half * .6f); if (Vector3.Dot(dir, to) < 0) continue;
                if (c < bc) { bc = c; best = p; }
            }
            float dist = Distance(s, b, i, dir); var at = s.pos + dir * dist;
            if (best == null)
            {
                if (All.Count > 14) return;
                best = new Track { id = ++nextId, kind = b.kind, pos = at, t = s.t, dist = dist }; All.Add(best);
            }
            else
            {
                float el = (float)(s.t - best.t); if (el <= 0) return; el = Mathf.Min(el, .6f);
                var pre = best.At(s.t); var e = at - pre; float along = Vector3.Dot(e, dir); var side = e - dir * along;
                // sideways the picture is exact, distance is a guess: trust them differently
                var fix = side * .75f + dir * Mathf.Clamp(along, -.6f, .6f) * .25f; best.pos = pre + fix;
                best.vel += (side * .38f + dir * Mathf.Clamp(along, -.4f, .4f) * .05f) / Mathf.Max(.06f, el); best.vel *= .94f; best.vel = Vector3.ClampMagnitude(best.vel, b.kind == 0 ? 5 : 16);
                best.t = s.t; best.dist = Mathf.Lerp(best.dist, dist, .3f);
            }
            used.Add(best); best.seen++; best.pic = s; best.box = i; best.half = (b.u1 - b.u0) * .5f * dist; best.tall = (b.v1 - b.v0) * dist;
            if (b.kind != 0) return; if (s.shape.box == i) { best.shapePic = s; best.shapePos = best.pos; best.shapeT = s.t; best.sure = Mathf.Min(8, best.sure + 1); } else if (s.denied == i) best.sure = Mathf.Max(-4, best.sure - 2);
            if (!Eyes.Outlines && best.seen > 6 && b.score > .6f) best.sure = 2;          // no second opinion on this phone
        }

        /* ---------- shots ---------- */
        // the nearest person this shot hits, tested against the picture of moment t. A coat on a hook is no person: both models must agree
        public bool Hit(Ray ray, double t, float extra, float max, out Track who, out Zone zone, out float dist)
        {
            who = null; zone = Zone.Body; dist = max;
            foreach (var p in All) if (p.Person && p.Known && p.seen >= 2 && One(p, ray, t, extra, out var z, out var d) && d < dist) { who = p; zone = z; dist = d; }
            return who != null;
        }
        bool One(Track p, Ray ray, double t, float extra, out Zone zone, out float dist)
        {
            zone = Zone.Body; dist = 0;
            var now = p.At(t); dist = Vector3.Dot(now - ray.origin, ray.direction); if (dist < .3f) return false;
            var at = ray.origin + ray.direction * dist; if ((at - now).sqrMagnitude > 4) return false;
            // carried back to where the person was in the picture we know
            bool fresh = t - p.shapeT < .45 && p.shapePic != null; var pic = fresh ? p.shapePic : p.pic; var then = fresh ? p.shapePos : p.pos;
            var l = Quaternion.Inverse(pic.rot) * (at + then - now - pic.pos); if (l.z < .15f) return false; float u = l.x / l.z, v = l.y / l.z;
            if (fresh)
            {
                if (pic.shape.At(u, v, extra / Mathf.Max(.4f, dist)) < .45f) return false;
                zone = pic.shape.ZoneAt(u, v); return true;
            }
            return Box(pic.box[Mathf.Clamp(p.box, 0, pic.box.Length - 1)], u, v, out zone);
        }
        public static bool Box(SeenBox b, float u, float v, out Zone zone)
        {
            zone = Zone.Body; float w = b.u1 - b.u0, h = b.v1 - b.v0;
            if (u < b.u0 + w * .16f || u > b.u1 - w * .16f || v < b.v0 || v > b.v1 - h * .02f) return false;
            float down = (b.v1 - v) / h; zone = !b.cutTop && down < .13f && Mathf.Abs(u - (b.u0 + b.u1) * .5f) < w * .3f ? Zone.Weak : !b.cutTop && !b.cutBottom && down > .56f ? Zone.Legs : Zone.Body;
            return !b.cutTop && down < .13f ? zone == Zone.Weak : true;
        }
        // a thing under the shot (its box), for the kind of mark and to stay on it if it moves
        public Track Thing(Ray ray, out int kind)
        {
            kind = -1; Track best = null; if (!Working) return null;
            Seen s = Eyes.Near(Now, .5); if (s == null) return null;
            var l = Quaternion.Inverse(s.rot) * ray.direction; if (l.z < .15f) return null; float u = l.x / l.z, v = l.y / l.z, small = 99;
            for (int i = 0; i < s.things; i++) { var b = s.thing[i]; if (u < b.u0 || u > b.u1 || v < b.v0 || v > b.v1) continue; float a = (b.u1 - b.u0) * (b.v1 - b.v0); if (a < small) { small = a; kind = b.kind; } }
            foreach (var p in All) if (!p.Person && p.kind == kind && p.seen >= 2) { var to = p.At(Now) - ray.origin; if (Vector3.Cross(ray.direction, to).magnitude < p.half + .2f) best = p; }
            return best;
        }

        // a shot that hit nobody is tested again when the exact picture of that moment has been looked at (about 0.1 s later)
        public class Late { public Ray ray; public double t; public float dmg, until, max; public int mark; }
        readonly List<Late> late = new List<Late>();
        public void Missed(Ray ray, float dmg, float max, int mark) { if (Working && Playing && late.Count < 30 && All.Count > 0) late.Add(new Late { ray = ray, t = Now, dmg = dmg, until = Time.unscaledTime + .35f, max = max, mark = mark }); }
        void Later()
        {
            for (int i = late.Count - 1; i >= 0; i--)
            {
                var s = late[i]; if (Eyes.Newest < s.t - .004 && Time.unscaledTime < s.until) continue;
                late.RemoveAt(i);
                if (Hit(s.ray, s.t, .015f, s.max, out var who, out var z, out var d)) OnLate?.Invoke(who, z, s.dmg, s.ray.origin + s.ray.direction * d, s);
            }
        }
    }
}
