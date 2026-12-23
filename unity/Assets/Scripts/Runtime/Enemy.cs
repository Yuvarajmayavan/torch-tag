// Robots: walk or fly to a firing range, sidestep, face you, charge and fire plasma bolts; wasps dive at you.
// Hit spheres (weak spot / body / legs) follow the model; bullet marks stick to the nearest bone.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public partial class Enemy
    {
        public RobotType T;
        public GameObject root;
        public Transform model;
        public ClipPlayer anim;
        public float hp, max;
        public bool alive = true, gone;
        public float shieldHp;
        public float rangeK = 1;      // < 1 in a small room: robots keep their distance inside it
        public GameObject shield;
        // co-op multiplayer: the host runs the robots; other phones show "puppets" that follow the host's snapshots
        public ushort netId; public bool puppet, deadSent, lastWeak; public byte lastHitBy;
        Vector3 netPos; float netYaw; bool netHas; public float netHp = 1; public float Health => puppet ? netHp : Mathf.Clamp01(hp / Mathf.Max(1, max));
        public readonly Dictionary<byte, float> struck = new Dictionary<byte, float>(); public float barT;      // who hit it, and when
        MeshRenderer shieldR;
        float shieldFlash;
        Renderer[] rends;
        SkinnedMeshRenderer[] skins;
        Transform[] bones;
        // the shape shots are tested against: a box around every bone's own piece of the body (measured from the model itself),
        // and the balls that mark the weak spot
        class Box { public Transform t; public Vector3 c, h; } class Ball { public Transform t; public float r; public Zone zone; }
        readonly List<Box> boxes = new List<Box>(); readonly List<Ball> balls = new List<Ball>(); float reach = 1, wide = .5f;
        Transform shadow, eyeGlow;
        MeshRenderer eyeR;
        float fireT, ph, spawnT, flash, strafe, strafeT, dir = 1, baseY, dieT, hitAnimT;
        int shots, hidden; float shotAt, lookT = 1.5f;
        Vector3 lastPos, vel;
        float fl, flv;                // hit flinch spring
        Color flashC = Color.white;
        static MaterialPropertyBlock mpb;
        static readonly int EmisId = Shader.PropertyToID("emissiveFactor"), BaseId = Shader.PropertyToID("baseColorFactor"), TintId = Shader.PropertyToID("_TintColor"), ColorId = Shader.PropertyToID("_Color");
        float footY;                  // model height of the feet (models: feet at 0)
        public float Top;             // world height of the top of the model above its feet

        public Vector3 Pos => root.transform.position;
#if UNITY_EDITOR
        // the middle of the biggest piece of its body
        public Vector3 CheckMid { get { float best = 0; var at = Middle; foreach (var b in boxes) { if (!b.t) continue; var k = b.t.lossyScale; float v = Mathf.Abs(b.h.x * k.x * b.h.y * k.y * b.h.z * k.z); if (v > best) { best = v; at = b.t.TransformPoint(b.c); } } return at; } }
        public static Material CheckPaint(Material m, bool old) { if (!old) return Paint(m); foreach (var p in paints) if (p.Value == m) return p.Key; return m; }
        public Vector3 AimPoint { get { foreach (var b in balls) if (b.zone == Zone.Weak) return b.t.position; return Middle; } }
#endif

        // the model's own textures in our own, much lighter paint (RWRobot.shader)
        static readonly Dictionary<Material, Material> paints = new Dictionary<Material, Material>(); static Shader paint;
        static Material Paint(Material m)
        {
            if (!m || !m.HasProperty("baseColorTexture") || m.shader == paint) return m; if (paints.TryGetValue(m, out var x) && x) return x; if (!paint) paint = Shader.Find("RoomWars/Robot"); if (!paint || !paint.isSupported) return m;
            x = new Material(paint) { name = m.name + " light" }; foreach (var n in new[] { "baseColorTexture", "normalTexture", "metallicRoughnessTexture" }) if (m.HasProperty(n) && m.GetTexture(n)) x.SetTexture(n, m.GetTexture(n)); if (m.HasProperty("baseColorFactor")) x.SetColor("baseColorFactor", m.GetColor("baseColorFactor")); x.SetTextureScale("baseColorTexture", m.GetTextureScale("baseColorTexture")); x.SetTextureOffset("baseColorTexture", m.GetTextureOffset("baseColorTexture")); paints[m] = x; return x;
        }

        public Enemy(RobotType t, GameObject prefab, AnimationClip[] clips, Vector3 pos, float yaw, int wave, Game g)
        {
            mpb ??= new MaterialPropertyBlock();
            T = t;
            hp = max = t.hp * (1 + (wave - 1) * .06f);
            root = new GameObject("robot-" + t.id);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var inst = Object.Instantiate(prefab, root.transform, false);
            model = inst.transform; model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity; model.localScale = Vector3.one * t.scale;
            anim = new ClipPlayer(inst, clips);
            rends = inst.GetComponentsInChildren<Renderer>();
            skins = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
            var bl = new List<Transform>();
            foreach (var s in skins) { s.updateWhenOffscreen = false; if (s.bones != null) foreach (var b in s.bones) if (b && !bl.Contains(b)) bl.Add(b); }
            bones = bl.Count > 0 ? bl.ToArray() : new[] { model };
            foreach (var r in rends) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; r.sharedMaterial = Paint(r.sharedMaterial); }   // real shadows on the floor

            // hit spheres (model space, glTF x mirrored for Unity)
            foreach (var h in t.hits)
            {
                var go = new GameObject("hit"); go.transform.SetParent(model, false);
                go.transform.localPosition = new Vector3(-h[0], h[1], h[2]);
                balls.Add(new Ball { t = go.transform, r = h[3], zone = (Zone)(int)h[4] });
            }
            MeasureBody();

            // contact shadow on the floor
            var sh = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(sh.GetComponent<Collider>());
            sh.transform.SetParent(root.transform, false); sh.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var shr = sh.GetComponent<MeshRenderer>(); shr.sharedMaterial = g.ShadowMat; shr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadow = sh.transform;

            // glowing eye on the weak spot (drones, wasps)
            if (t.fly)
            {
                var e = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(e.GetComponent<Collider>());
                e.transform.SetParent(model, false); e.transform.localPosition = new Vector3(0, t.hits[0][1], t.hits[0][2] + .05f);
                e.transform.localScale = Vector3.one * .35f;
                eyeR = e.GetComponent<MeshRenderer>(); eyeR.sharedMaterial = g.GlowMat; eyeR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                eyeGlow = e.transform;
            }

            // tint (wasp orange, titan dark red)
            if (t.tint != Color.white) foreach (var r in rends) { r.GetPropertyBlock(mpb); mpb.SetColor(BaseId, t.tint); r.SetPropertyBlock(mpb); }

            // size of the model (feet at y = 0 by design; measure anyway)
            var bb = new Bounds(root.transform.position, Vector3.zero); bool any = false;
            foreach (var r in rends) { if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds); }
            footY = any ? bb.min.y - pos.y : 0; Top = any ? bb.max.y - bb.min.y : 1;
            shadow.localPosition = new Vector3(0, .01f - (t.fly ? 0 : footY), 0);
            float foot = any ? Mathf.Max(bb.size.x, bb.size.z) : 1; reach = any ? bb.extents.magnitude + .25f : 1.5f; wide = any ? Mathf.Max(bb.extents.x, bb.extents.z) : .5f;
            shadow.localScale = Vector3.one * foot * 1.1f;

            fireT = t.fire * Random.Range(.6f, 1.4f); ph = Random.value * 9; strafeT = 1 + Random.value * 2; dir = Random.value < .5f ? -1 : 1;
            baseY = pos.y;
            lastPos = pos;
            anim.Base(t.aIdle, 0);
            if (t.kneels) Grow(g);
            model.localScale = Vector3.one * .001f;     // warp-in grows it

            if (wave >= 3 && !t.kamikaze && !t.boss && Random.value < .25f + wave * .02f) AddShield(g);
        }

        void AddShield(Game g)
        {
            shieldHp = max * .6f;
            shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shield.name = "shield";
            Object.Destroy(shield.GetComponent<Collider>());
            shield.transform.SetParent(root.transform, false);
            float r = Mathf.Max(Top * .6f, .6f) * (T.fly ? 1.2f : 1);
            shield.transform.localPosition = new Vector3(0, T.fly ? 0 : Top * .5f, 0);
            shield.transform.localScale = Vector3.one * r * 2;
            shieldR = shield.GetComponent<MeshRenderer>(); shieldR.sharedMaterial = g.ShieldMat; shieldR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public bool InWarp => spawnT < 1;

        // returns damage actually done to hp (0 for shield)
        public float Damage(float dmg, Zone z, Vector3 at, Game g)
        {
            if (!alive) return 0;
            if (z == Zone.Shield)
            {
                if (!shield) return 0;                            // broken by an earlier pellet of the same shot
                if (puppet) { shieldFlash = 1; return 0; }       // the host decides when a puppet's shield breaks
                shieldHp -= dmg; shieldFlash = 1;
                if (shieldHp <= 0)
                {
                    Sfx.I.PlayAt("shield", at, 1, .8f);
                    Fx.I.Sparks(at, Vector3.up, 30, new Color(.4f, .8f, 1f), 5);
                    Object.Destroy(shield); shield = null;
                }
                return 0;
            }
            if (Kneeling) { if (Story.Wanted(this)) Story.LastShot(); return 0; } if (veil && z != Zone.Weak) { dmg *= .5f; veilHit = 1; }
            hp -= dmg * TT.ZoneMul(z);
            flash = 1; flashC = z == Zone.Weak ? new Color(1, .78f, .3f) : Color.white;
            flv -= (T.big ? .6f : 1.4f) * Mathf.Clamp01(dmg / 40f);
            if (Time.time > hitAnimT && Random.value < .35f && !T.boss) { anim.Once(T.aHit); hitAnimT = Time.time + 1.2f; }
            if (hp <= 0) { if (T.kneels) Kneel(g); else Die(g); }
            return dmg;
        }

        public void GiveUp(Game g) { if (alive && !Kneeling) { shieldHp = 0; Die(g); } }
        void Die(Game g)
        {
            alive = false; dieT = 0;
            if (shield) Object.Destroy(shield);
            if (T.kamikaze) { dieT = 9; Fx.I.Explosion(Pos + Vector3.up * .1f, .7f, false); return; }
            anim.Final(T.aDie);
            Sfx.I.PlayAt("powerdown", Pos, 1);
            if (eyeGlow) eyeGlow.gameObject.SetActive(false);
        }

        // closest bone to a world point (marks stick to it and move with the body)
        public Transform BoneNear(Vector3 p)
        {
            Transform best = model; float bd = float.MaxValue;
            foreach (var b in bones) { if (!b) continue; float d = (b.position - p).sqrMagnitude; if (d < bd) { bd = d; best = b; } }
            return best;
        }

        /* ---------- shots: what you see is what you hit ---------- */
        static readonly Dictionary<Mesh, KeyValuePair<int, Bounds>[]> measured = new Dictionary<Mesh, KeyValuePair<int, Bounds>[]>();
        // middle of the body and a rough size, for names, bars and helpers
        public Vector3 Middle => root.transform.position + Vector3.up * (T.fly ? 0 : Top * .5f); public Vector3 HeadTop => root.transform.position + Vector3.up * (T.fly ? Top * .62f : Top + footY); public float Half => reach * .6f;
        void MeasureBody()
        {
            foreach (var s in skins)
            {
                var m = s.sharedMesh; if (!m || s.bones == null) continue; if (!measured.TryGetValue(m, out var list)) measured[m] = list = Measure(s, m); foreach (var q in list) { var b = s.bones[q.Key]; if (b) boxes.Add(new Box { t = b, c = q.Value.center, h = q.Value.extents }); }
            }
            foreach (var r in rends) { if (r is SkinnedMeshRenderer) continue; var f = r.GetComponent<MeshFilter>(); if (f && f.sharedMesh) boxes.Add(new Box { t = r.transform, c = f.sharedMesh.bounds.center, h = f.sharedMesh.bounds.extents }); }
        }
        static KeyValuePair<int, Bounds>[] Measure(SkinnedMeshRenderer s, Mesh m)
        {
            int n = s.bones.Length; var lo = new Vector3[n]; var hi = new Vector3[n]; var c = new int[n]; for (int i = 0; i < n; i++) { lo[i] = Vector3.one * 1e9f; hi[i] = -lo[i]; } void Add(int b, Vector3 p) { lo[b] = Vector3.Min(lo[b], p); hi[b] = Vector3.Max(hi[b], p); c[b]++; }
            if (m.isReadable && m.boneWeights.Length == m.vertexCount && m.bindposes.Length == n) { var v = m.vertices; var w = m.boneWeights; var bp = m.bindposes; for (int i = 0; i < v.Length; i++) { Add(w[i].boneIndex0, bp[w[i].boneIndex0].MultiplyPoint3x4(v[i])); if (w[i].weight1 > .4f) Add(w[i].boneIndex1, bp[w[i].boneIndex1].MultiplyPoint3x4(v[i])); } }
            else
            {
                // the file can't be read back: take the posed surface and give every point to its nearest bone
                var bm = new Mesh(); s.BakeMesh(bm, true); var v = bm.vertices; var l2w = s.transform.localToWorldMatrix; var at = new Vector3[n]; for (int i = 0; i < n; i++) at[i] = s.bones[i] ? s.bones[i].position : Vector3.one * 1e6f; foreach (var x in v) { var p = l2w.MultiplyPoint3x4(x); int best = 0; float d = 1e18f; for (int i = 0; i < n; i++) { float q = (at[i] - p).sqrMagnitude; if (q < d) { d = q; best = i; } } if (s.bones[best]) Add(best, s.bones[best].InverseTransformPoint(p)); } Object.Destroy(bm);
            }
            var l = new List<KeyValuePair<int, Bounds>>(); for (int i = 0; i < n; i++) if (c[i] > 3) { var b = new Bounds(); b.SetMinMax(lo[i], hi[i]); l.Add(new KeyValuePair<int, Bounds>(i, b)); } return l.ToArray();
        }
        static bool BallHit(Ray ray, Vector3 c, float r, out float t, out bool inside) { var oc = ray.origin - c; float b = Vector3.Dot(oc, ray.direction), q = oc.sqrMagnitude - r * r, dd = b * b - q; inside = q <= 0; t = 0; if (inside) return true; if (dd < 0 || b > 0) return false; t = -b - Mathf.Sqrt(dd); return t >= 0; }
        // the shot against this robot's body. slack: how far beside the body still counts (metres), more = a little extra per metre
        public bool RayHit(Ray ray, float slack, float more, out float dist, out Zone zone)
        {
            dist = 1e9f; zone = Zone.Body; if (!alive) return false; if (Kneeling) { zone = Zone.Weak; return Story.Wanted(this) && BossHit(ray, slack, out dist); } var mid = Middle; float along = Vector3.Dot(mid - ray.origin, ray.direction); if (along < -reach) return false; float add = slack + more * Mathf.Max(0, along) + .035f * Mathf.Clamp01(1 - along / 1.4f);        // very close: a hand's shake is a big angle, so a little more room
            // behind your back: its arm may reach around the lens, but nobody sees that
            if (ray.direction.x * ray.direction.x + ray.direction.z * ray.direction.z > .06f && (mid.x - ray.origin.x) * ray.direction.x + (mid.z - ray.origin.z) * ray.direction.z < -.05f) return false;
            var off = mid - (ray.origin + ray.direction * Mathf.Max(0, along)); if (off.sqrMagnitude > (reach + add) * (reach + add)) return false;
            if (shield && BallHit(ray, shield.transform.position, shield.transform.lossyScale.x * .5f, out float st, out bool within) && !within) { dist = st; zone = Zone.Shield; return true; }
            float body = 1e9f, weak = 1e9f; foreach (var b in boxes)
            {
                if (!b.t) continue; var w = b.t.worldToLocalMatrix; Vector3 o = w.MultiplyPoint3x4(ray.origin) - b.c, d = w.MultiplyVector(ray.direction); float k = d.magnitude; if (k < 1e-7f) continue; float a = add * k, t0 = 0, t1 = 1e9f;
                for (int i = 0; i < 3; i++) { float h = b.h[i] + a; if (Mathf.Abs(d[i]) < 1e-9f) { if (Mathf.Abs(o[i]) > h) { t1 = -1; break; } continue; } float inv = 1 / d[i], x = (-h - o[i]) * inv, y = (h - o[i]) * inv; if (x > y) { float z = x; x = y; y = z; } if (x > t0) t0 = x; if (y < t1) t1 = y; if (t0 > t1) break; }
                if (t0 <= t1 && t0 < body) body = t0;
            }
            foreach (var b in balls) { if (!BallHit(ray, b.t.position, b.r * b.t.lossyScale.x + add * .7f, out float t, out _)) continue; if (b.zone == Zone.Weak) weak = Mathf.Min(weak, t); else if (body > 1e8f) body = t; }
            if (weak > 1e8f && body > 1e8f) return false; if (weak <= body + .4f * T.scale) { zone = Zone.Weak; dist = Mathf.Min(weak, body); } else dist = body; return true;
        }

        // the exact spot on the posed surface, for the mark. The pose is read once per picture, and nothing is thrown away
        class Pose { public Mesh mesh = new Mesh(); public readonly List<Vector3> v = new List<Vector3>(); public int at = -1; } Pose[] posed; static readonly Dictionary<Mesh, int[]> tris = new Dictionary<Mesh, int[]>();
        public bool RaySurface(Ray ray, float maxDist, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero; float best = maxDist; bool hit = false; posed ??= new Pose[skins.Length];
            for (int k = 0; k < skins.Length; k++)
            {
                var s = skins[k]; if (!s || !s.sharedMesh) continue; var ps = posed[k] ??= new Pose(); if (ps.at != Time.frameCount) { try { s.BakeMesh(ps.mesh, true); } catch { return false; } ps.mesh.GetVertices(ps.v); ps.at = Time.frameCount; } if (!tris.TryGetValue(s.sharedMesh, out var tri)) tris[s.sharedMesh] = tri = ps.mesh.triangles;
                var w2l = s.transform.worldToLocalMatrix; var l2w = s.transform.localToWorldMatrix; Vector3 o = w2l.MultiplyPoint3x4(ray.origin), d = w2l.MultiplyVector(ray.direction); float scale = d.magnitude; if (scale < 1e-6f) continue; d /= scale; var v = ps.v;
                for (int i = 0; i < tri.Length; i += 3) { Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]]; if (Tri(o, d, a, b, c, out float t)) { float wt = t / scale; if (wt < best) { best = wt; hit = true; point = l2w.MultiplyPoint3x4(o + d * t); normal = l2w.MultiplyVector(Vector3.Cross(b - a, c - a)).normalized; } } }
            }
            if (hit && Vector3.Dot(normal, ray.direction) > 0) normal = -normal; return hit;
        }
        static bool Tri(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0; Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, p);
            if (det > -1e-7f && det < 1e-7f) return false;
            float inv = 1 / det; Vector3 s = o - a; float u = Vector3.Dot(s, p) * inv; if (u < 0 || u > 1) return false;
            Vector3 q = Vector3.Cross(s, e1); float v = Vector3.Dot(d, q) * inv; if (v < 0 || u + v > 1) return false;
            t = Vector3.Dot(e2, q) * inv; return t > 1e-4f;
        }

        public void Tick(float dt, Vector3 eye, float floorY, Game g)
        {
            ph += dt;
            anim.Tick(dt);
            var tr = root.transform; var p = tr.position;
            if (!alive) { TickDying(dt, floorY, g); return; }
            if (T.kneels && TickBoss(dt, floorY, g)) return;

            // warp-in: grows from a point with a cyan glow
            if (spawnT < 1)
            {
                spawnT = Mathf.Min(1, spawnT + dt * 2.2f);
                float k = 1 - Mathf.Pow(1 - spawnT, 3);
                model.localScale = Vector3.one * T.scale * Mathf.Max(.001f, k);
            }

            Vector3 to = eye - p; to.y = 0; float d = to.magnitude; Vector3 fwd = d > .01f ? to / d : tr.forward;

            if (T.kamikaze)
            {
                Vector3 aim = (eye - p).normalized;
                p += aim * T.speed * dt; p.x += Mathf.Sin(ph * 7) * dt * 1.2f;
                tr.position = p;
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(new Vector3(aim.x, 0, aim.z).normalized + Vector3.forward * 1e-4f), dt * 8);
                bool on = Mathf.Sin(ph * (d < 8 ? 30 : 12)) > 0;
                if (eyeGlow) eyeGlow.localScale = Vector3.one * (on ? .55f : .3f);
                if (d < 8 && Mathf.Sin(ph * 20) > .95f) Sfx.I.PlayAt("tick", p, .7f, 1.4f);
                if ((eye - p).magnitude < 1.4f)
                {
                    alive = false; dieT = 9;
                    Fx.I.Explosion(p, .8f, false);
                    g.DamagePlayer(T.dmg, p);
                }
                Dress(dt, eye, floorY);
                return;
            }

            // behind a real sofa or wall it can't be seen or hit: it comes closer until it is in the open
            lookT -= dt; if (lookT <= 0 && !puppet) { lookT = .6f; bool hid = g.floor.Covered(new Ray(eye, (Middle - eye).normalized), (Middle - eye).magnitude, out _); hidden = hid ? hidden + 1 : 0; if (hidden >= 2 && !T.boss) rangeK = Mathf.Max(.2f, rangeK * .82f); }
            float rMax = T.rMax * rangeK, rMin = Mathf.Min(T.rMin * rangeK, Mathf.Max(1.2f, rMax - 1));
            float move = d > rMax ? 1 : d < rMin ? -.6f : 0;
            bool running = !T.fly && T.run > 0 && d > rMax + 5 && shots == 0;
            p += fwd * move * T.speed * (running ? 1.9f : 1) * dt;
            strafeT -= dt;
            if (strafeT <= 0) { strafe = strafe > 0 ? 0 : 1; strafeT = strafe > 0 ? .8f + Random.value * 1.4f : .6f + Random.value * 1.6f; if (Random.value < .5f) dir *= -1; }
            float lat = T.fly ? (move != 0 ? .15f : .35f) : (shots > 0 ? 0 : strafe * (move != 0 ? .2f : .5f));
            Vector3 side = new Vector3(fwd.z, 0, -fwd.x);
            p += side * dir * T.speed * lat * dt;
            if (T.fly)
            {
                if (Random.value < dt * .25f) dir *= -1;
                p.y = baseY + Mathf.Sin(ph * 1.7f) * .3f;
            }
            else p.y = floorY;
            p = Apart(p, eye, dt); tr.position = p;

            Vector3 iv = (p - lastPos) / Mathf.Max(dt, .001f); lastPos = p; iv.y = 0;
            vel = Vector3.Lerp(vel, iv, Mathf.Min(1, dt * 8));
            float spd = vel.magnitude;

            // flinch spring
            flv += (-fl * 170 - flv * 15) * dt; fl += flv * dt;

            float yaw = Mathf.Atan2(eye.x - p.x, eye.z - p.z) * Mathf.Rad2Deg;
            if (!T.fly)
            {
                string want = spd > .18f ? (running ? T.aRun : T.aMove) : T.aIdle;
                if (string.IsNullOrEmpty(want)) want = T.aMove;
                anim.Base(want);
                if (want != T.aIdle) anim.SetSpeed(Mathf.Clamp(spd / (T.scale * (running ? T.run : T.walk)), .3f, 1.8f)); else anim.SetSpeed(1);
                if (spd > .3f && shots == 0)
                {
                    float vy = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg; float dy = Mathf.DeltaAngle(yaw, vy);
                    if (Mathf.Abs(dy) > 137) dy -= Mathf.Sign(dy) * 180;
                    yaw += Mathf.Clamp(dy, -37, 37) * .8f;
                }
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.Euler(0, yaw, 0), Mathf.Min(1, dt * (T.big ? 2.2f : 3.5f)));
                model.localRotation = Quaternion.Euler(-fl * 30, 0, 0);
            }
            else
            {
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.Euler(0, yaw, 0), Mathf.Min(1, dt * 3.5f));
                model.localRotation = Quaternion.Euler(move * 10 - fl * 57, 0, -lat * dir * 7 + Mathf.Sin(ph * 2.3f) * 3);
            }

            if (!g.Training && !RoomKeep.Blind)
            {
                fireT -= dt;
                if (fireT <= 0 && shots == 0 && d < rMax + 3 && spawnT >= 1)
                {
                    fireT = T.fire * Random.Range(.75f, 1.25f); shots = T.boss ? 2 : 1; shotAt = ph + .45f;
                    Sfx.I.PlayAt("lockon", p, .5f, T.big ? .8f : 1.2f);
                }
                if (shots > 0 && ph >= shotAt) { Fire(eye, g); shots--; shotAt = ph + .3f; }
            }
            if (T.boss && Random.value < dt * .08f && g.EnemyCount < 14) g.SpawnNear(TT.Wasp, p);
            Dress(dt, eye, floorY);
        }

        void Fire(Vector3 eye, Game g)
        {
            anim.Once(T.aAttack);
            Vector3 from = model.TransformPoint(new Vector3(-T.muzzle.x, T.muzzle.y, T.muzzle.z));
            bool big = T.big || T.boss;
            // aim at the player with a little error, so moving the phone dodges
            Vector3 aim = eye + Random.insideUnitSphere * .25f;
            g.FireBolt(from, aim, T.boss ? 11 : big ? 9 : 13, T.dmg, big);
            flv -= big ? .6f : 1.2f;
        }

        void Dress(float dt, Vector3 eye, float floorY)
        {
            // hit flash (gold on a weak-spot hit)
            if (flash > 0 || spawnT < 1)
            {
                flash = Mathf.Max(0, flash - dt * 8);
                Color em = Color.Lerp(Color.black, new Color(.3f, .9f, 1f), 1 - spawnT) + flashC * flash * .9f;
                foreach (var r in rends) { if (!r || r == eyeR || r == shieldR) continue; r.GetPropertyBlock(mpb); mpb.SetColor(EmisId, em); r.SetPropertyBlock(mpb); }
            }
            if (eyeGlow && !T.kamikaze)
            {
                eyeGlow.rotation = Camera.main ? Camera.main.transform.rotation : eyeGlow.rotation;
                float s = shots > 0 ? .55f + .15f * Mathf.Sin(ph * 40) : .35f + .03f * Mathf.Sin(ph * 3);
                eyeGlow.localScale = Vector3.one * s;
                mpb.Clear(); mpb.SetColor(TintId, T.eye * .5f); mpb.SetColor(ColorId, T.eye); eyeR.SetPropertyBlock(mpb);
            }
            else if (eyeGlow && Camera.main) eyeGlow.rotation = Camera.main.transform.rotation;
            if (shield && shieldR)
            {
                shieldFlash = Mathf.Max(0, shieldFlash - dt * 4);
                mpb.Clear(); var c = new Color(.35f, .75f, 1f, .12f + .05f * Mathf.Sin(ph * 3) + shieldFlash * .35f);
                mpb.SetColor(TintId, c); mpb.SetColor(ColorId, c); shieldR.SetPropertyBlock(mpb);
                shield.transform.Rotate(0, dt * 25, 0, Space.Self);
            }
            // shadow stays on the floor; drones' shadows soften with height
            var sp = shadow.position; sp.y = floorY + .01f; shadow.position = sp;
            shadow.rotation = Quaternion.Euler(90, 0, 0);
        }

        // never inside the player: a body around the lens can't be seen, but it would catch every shot. If you walk into a robot it
        // gives way as fast as you come
        Vector3 Apart(Vector3 p, Vector3 eye, float dt)
        {
            float room = Mathf.Min(wide, 1.3f) + .5f; var d = p - eye; d.y = 0; float m = d.magnitude; if (m >= room) return p; d = m > .05f ? d / m : -root.transform.forward; d.y = 0; float to = Mathf.MoveTowards(m, room, dt * 4.5f); return new Vector3(eye.x + d.x * to, p.y, eye.z + d.z * to);
        }

        /* ---------- co-op puppets ---------- */
        public void SetNet(Vector3 p, float yaw) { if (!netHas) { root.transform.position = p; root.transform.rotation = Quaternion.Euler(0, yaw, 0); lastPos = p; } netPos = p; netYaw = yaw; netHas = true; }
        public void NetDie(Game g) { if (alive) Die(g); }
        public void NetAttack() { if (alive) { anim.Once(T.aAttack); flv -= T.big ? .6f : 1.2f; } }
        public void SyncShield(bool on, Game g)
        {
            if (!alive) return;
            if (on && !shield) AddShield(g);
            else if (!on && shield)
            {
                Object.Destroy(shield); shield = null;
            }
        }
        // a puppet: glide to the host's position and turn, animate by its own speed, flinch when hit
        public void TickPuppet(float dt, Vector3 eye, float floorY, Game g)
        {
            ph += dt;
            anim.Tick(dt);
            var tr = root.transform;
            if (!alive) { TickDying(dt, floorY, g); return; }
            if (spawnT < 1)
            {
                spawnT = Mathf.Min(1, spawnT + dt * 2.2f);
                float k = 1 - Mathf.Pow(1 - spawnT, 3);
                model.localScale = Vector3.one * T.scale * Mathf.Max(.001f, k);
            }
            var p = netHas ? Vector3.Lerp(tr.position, netPos, 1 - Mathf.Exp(-dt * 15)) : tr.position;
            tr.position = p;
            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.Euler(0, netYaw, 0), 1 - Mathf.Exp(-dt * 8));
            Vector3 iv = (p - lastPos) / Mathf.Max(dt, .001f); lastPos = p; iv.y = 0;
            vel = Vector3.Lerp(vel, iv, Mathf.Min(1, dt * 8));
            float spd = vel.magnitude;
            flv += (-fl * 170 - flv * 15) * dt; fl += flv * dt;
            if (!T.fly && !T.kamikaze)
            {
                bool running = T.run > 0 && spd > T.speed * 1.4f;
                string want = spd > .18f ? (running ? T.aRun : T.aMove) : T.aIdle;
                if (string.IsNullOrEmpty(want)) want = T.aMove;
                anim.Base(want);
                anim.SetSpeed(want != T.aIdle ? Mathf.Clamp(spd / (T.scale * (running ? T.run : T.walk)), .3f, 1.8f) : 1);
                model.localRotation = Quaternion.Euler(-fl * 30, 0, 0);
            }
            else model.localRotation = Quaternion.Euler(-fl * 57, 0, Mathf.Sin(ph * 2.3f) * 3);
            Dress(dt, eye, floorY);
        }

        void TickDying(float dt, float floorY, Game g)
        {
            dieT += dt;
            var tr = root.transform; var p = tr.position;
            if (T.fly && !T.kamikaze)
            {
                vel.y -= 9.8f * dt; p.y = Mathf.Max(floorY + .25f, p.y + vel.y * dt); tr.position = p;
                model.Rotate(dt * 300, 0, 0, Space.Self);
                if (p.y <= floorY + .26f && dieT < 1.3f) dieT = 1.3f;
            }
            if (!T.kamikaze && Random.value < dt * 10)
                Fx.I.Sparks(p + Vector3.up * Top * Random.Range(.3f, .8f) + Random.insideUnitSphere * .3f * T.scale, Vector3.up, 5, Random.value < .3f ? new Color(.6f, .85f, 1f) : new Color(1, .75f, .4f), 3);
            if (dieT >= 1.4f && !gone)
            {
                gone = true;
                if (!T.kamikaze) { var c = p + Vector3.up * (T.fly ? 0 : Top * .4f); Fx.I.Explosion(c, T.big ? 1.4f * (T.boss ? 2 : 1) : .8f, T.big); Fx.I.Wreck(c, T.boss ? 22 : T.big ? 14 : 7, T.big ? 4.2f : 3, Color.Lerp(new Color(.36f, .38f, .42f), T.tint, .45f)); }
            }
        }

        public void Destroy()
        {
            Fx.I.Detach(root.transform);
            EndBoss(); anim.Destroy(); if (posed != null) foreach (var q in posed) if (q != null && q.mesh) Object.Destroy(q.mesh);
            Object.Destroy(root);
        }
    }

    // Enemy plasma bolts: glowing heads with a trail; dodge by moving the phone.
    public class Bolt
    {
        public Transform t; public TrailRenderer trail; public MeshRenderer head;
        public Vector3 v; public float life, dmg; public bool on, big, whoosh;
    }
}
