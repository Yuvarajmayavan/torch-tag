// Robots: walk or fly to a firing range, sidestep, face you, charge and fire plasma bolts; wasps dive at you.
// Hit spheres (weak spot / body / legs) follow the model; bullet marks stick to the nearest bone.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class HitBox : MonoBehaviour
    {
        public Enemy enemy;
        public Zone zone;
    }

    public class Enemy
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
        Vector3 netPos; float netYaw; bool netHas;
        MeshRenderer shieldR;
        float shieldFlash;
        Renderer[] rends;
        SkinnedMeshRenderer[] skins;
        Transform[] bones;
        readonly List<Collider> cols = new List<Collider>();
        Transform shadow, eyeGlow;
        MeshRenderer eyeR;
        float fireT, ph, spawnT, flash, strafe, strafeT, dir = 1, baseY, dieT, hitAnimT;
        int shots; float shotAt;
        Vector3 lastPos, vel;
        float fl, flv;                // hit flinch spring
        Color flashC = Color.white;
        static MaterialPropertyBlock mpb;
        static readonly int EmisId = Shader.PropertyToID("emissiveFactor"), BaseId = Shader.PropertyToID("baseColorFactor"), TintId = Shader.PropertyToID("_TintColor"), ColorId = Shader.PropertyToID("_Color");
        float footY;                  // model height of the feet (models: feet at 0)
        public float Top;             // world height of the top of the model above its feet

        public Vector3 Pos => root.transform.position;
#if UNITY_EDITOR
        public Vector3 AimPoint { get { foreach (var h in root.GetComponentsInChildren<HitBox>()) if (h.zone == Zone.Weak) return h.transform.TransformPoint(h.GetComponent<SphereCollider>() ? h.GetComponent<SphereCollider>().center : Vector3.zero); return Pos + Vector3.up * (T.fly ? 0 : Top * .6f); } }
#endif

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
            foreach (var r in rends) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = false; }   // real shadows on the floor

            // hit spheres (model space, glTF x mirrored for Unity)
            foreach (var h in t.hits)
            {
                var go = new GameObject("hit"); go.transform.SetParent(model, false);
                go.transform.localPosition = new Vector3(-h[0], h[1], h[2]);
                var sc = go.AddComponent<SphereCollider>(); sc.radius = h[3]; sc.isTrigger = false;
                var hb = go.AddComponent<HitBox>(); hb.enemy = this; hb.zone = (Zone)(int)h[4];
                cols.Add(sc);
            }
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;   // moving colliders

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
            float foot = any ? Mathf.Max(bb.size.x, bb.size.z) : 1;
            shadow.localScale = Vector3.one * foot * 1.1f;

            fireT = t.fire * Random.Range(.6f, 1.4f); ph = Random.value * 9; strafeT = 1 + Random.value * 2; dir = Random.value < .5f ? -1 : 1;
            baseY = pos.y;
            lastPos = pos;
            anim.Base(t.aIdle, 0);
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
            var col = new GameObject("shieldHit"); col.transform.SetParent(shield.transform, false);
            var sc = col.AddComponent<SphereCollider>(); sc.radius = .5f;
            var hb = col.AddComponent<HitBox>(); hb.enemy = this; hb.zone = Zone.Shield;
            cols.Add(sc);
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
                    foreach (var c in shield.GetComponentsInChildren<Collider>()) { c.enabled = false; cols.Remove(c); }
                    Object.Destroy(shield); shield = null;
                }
                return 0;
            }
            hp -= dmg * TT.ZoneMul(z);
            flash = 1; flashC = z == Zone.Weak ? new Color(1, .78f, .3f) : Color.white;
            flv -= (T.big ? .6f : 1.4f) * Mathf.Clamp01(dmg / 40f);
            if (Time.time > hitAnimT && Random.value < .35f && !T.boss) { anim.Once(T.aHit); hitAnimT = Time.time + 1.2f; }
            if (hp <= 0) { Die(g); }
            return dmg;
        }

        public void GiveUp(Game g) { if (alive) { shieldHp = 0; Die(g); } }
        void Die(Game g)
        {
            alive = false; dieT = 0;
            foreach (var c in cols) if (c) c.enabled = false;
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

        // ray against the posed (skinned) surface: exact point for bullet marks; false = use the hit sphere point
        static Mesh baked;
        public bool RaySurface(Ray ray, float maxDist, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero; float best = maxDist; bool hit = false;
            baked ??= new Mesh();
            foreach (var s in skins)
            {
                if (!s || !s.sharedMesh) continue;
                try { s.BakeMesh(baked, true); } catch { return false; }
                var w2l = s.transform.worldToLocalMatrix; var l2w = s.transform.localToWorldMatrix;
                Vector3 o = w2l.MultiplyPoint3x4(ray.origin), d = w2l.MultiplyVector(ray.direction);
                float scale = d.magnitude; if (scale < 1e-6f) continue; d /= scale;
                var v = baked.vertices; var tri = baked.triangles;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                    if (Tri(o, d, a, b, c, out float t))
                    {
                        float wt = t / scale;
                        if (wt < best) { best = wt; hit = true; point = l2w.MultiplyPoint3x4(o + d * t); normal = l2w.MultiplyVector(Vector3.Cross(b - a, c - a)).normalized; }
                    }
                }
            }
            if (hit && Vector3.Dot(normal, ray.direction) > 0) normal = -normal;
            return hit;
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
                    alive = false; dieT = 9; foreach (var c in cols) if (c) c.enabled = false;
                    Fx.I.Explosion(p, .8f, false);
                    g.DamagePlayer(T.dmg, p);
                }
                Dress(dt, eye, floorY);
                return;
            }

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
            tr.position = p;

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

            if (!g.Training)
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
                foreach (var c in shield.GetComponentsInChildren<Collider>()) { c.enabled = false; cols.Remove(c); }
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
            anim.Destroy();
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
