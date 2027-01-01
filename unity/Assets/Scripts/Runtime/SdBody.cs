// Somebody in the street as you see him: his body with the gun, the light of the place he stands in, his shadow, the flash of his gun, the
// gold around a carrier of keys, the glow of his team (red: enemy, thin blue: yours). Moved by the match (SdMatch), drawn between two steps so it always runs smoothly.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class SdBody
    {
        public readonly SdMan m; public Fighter f; readonly SdStreet S; readonly Game g; readonly List<Material> mats = new List<Material>(); Transform blob; Material blobM; Vector3 at, was; float yaw, lit, seen, hurt, fadeIn = 1; bool shown = true, dead, gone; public bool Visible { get; private set; } public float Dist { get; private set; }
        HeldGun loose; Vector3 looseV, looseP; Quaternion looseQ, looseTo; float looseY, looseT; Transform halo; Material haloM, flashM; Transform flash; float flashT; readonly float ground; float groundY; int every; float rest; bool tooClose; string gunId; public Vector3 Head => f ? f.HeadAt : m.Eye;  float stepT; Color rim, glow; float glowK = 1;
        static readonly int AX = Shader.PropertyToID("_AX"), BX = Shader.PropertyToID("_BX"), AY = Shader.PropertyToID("_AY"), BY = Shader.PropertyToID("_BY"), AZ = Shader.PropertyToID("_AZ"), BZ = Shader.PropertyToID("_BZ"), Lamp = Shader.PropertyToID("_Lamp"), LampC = Shader.PropertyToID("_LampC"), Ground = Shader.PropertyToID("_Ground"), Hurt_ = Shader.PropertyToID("_Hurt"), Rim_ = Shader.PropertyToID("_Rim"), Fade_ = Shader.PropertyToID("_Fade"), Glow_ = Shader.PropertyToID("_Glow");

        public static float Near = 1;       // your own body fades when a wall pushes the eye against it
        public SdBody(SdMan man, SdStreet s, Game game, Transform on, int number)
        {
            m = man; S = s; g = game; every = number; f = Fighter.MakeFor(m.who, on, 0); if (!f) return; var sh = Shader.Find("RoomWars/SdBody"); bool dark = m.nick == "SHADOW"; rim = m.team == SdMatch.Us ? new Color(.16f, .42f, .95f, .22f) : new Color(1f, .16f, .07f, .60f);
            foreach (var x in f.Mats) { int q = x.renderQueue; float cut = x.HasProperty("_Cut") ? x.GetFloat("_Cut") : 0, gl = x.GetFloat("_Gloss"); x.shader = sh; x.SetFloat("_Cut", cut); x.SetFloat("_Gloss", gl); x.SetFloat("_Cull", cut > 0 ? 0 : 2); x.SetFloat("_Dark", dark ? .22f : 0); { bool us = m.team == SdMatch.Us, head = x.name.EndsWith("-head") || x.name.EndsWith("-opacity"); x.SetFloat("_Calm", head ? 0 : .66f); x.SetFloat("_Wide", us ? .60f : 1); glow = us ? new Color(.10f, .45f, 1f, .85f) : new Color(1f, .10f, .06f, .95f); x.SetColor(Glow_, glow); } x.SetColor(Rim_, rim); x.renderQueue = cut > 0 ? 2460 : -1; mats.Add(x); }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(go.GetComponent<Collider>()); go.name = "blob"; blob = go.transform; blob.SetParent(on, false); blob.rotation = Quaternion.Euler(90, 0, 0); blob.localScale = Vector3.one * 1.05f; var r = go.GetComponent<MeshRenderer>(); blobM = new Material(g.matAlpha) { mainTexture = TT.Shadow, color = new Color(1, 1, 1, .8f) }; r.sharedMaterial = blobM; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Quad(ref halo, ref haloM, TT.Glow, on); Quad(ref flash, ref flashM, TT.Star, on); at = was = m.p; yaw = m.yaw; Arm();
        }
        void Quad(ref Transform t, ref Material mt, Texture2D tex, Transform on) { var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(go.GetComponent<Collider>()); t = go.transform; t.SetParent(on, false); mt = new Material(g.matAdd) { mainTexture = tex }; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mt; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; go.SetActive(false); }
        public void Kill() { foreach (var x in new Object[] { blobM, haloM, flashM, gunM }) if (x) Object.Destroy(x); if (loose != null && loose.go) Object.Destroy(loose.go); if (f) Object.Destroy(f.gameObject); }

        // the gun he carries now
        void Arm()
        {
            string id = m.me ? Loadout.Gun(g.Weapon.Slot) : m.gun != null ? m.gun.id : "rifle"; if (id == gunId && f.Gun != null) return; gunId = id; var h = One(id) ?? One("rifle"); if (h == null) return; f.Take(h); gunF = h.go.GetComponent<MeshFilter>(); whole.TryGetValue(id, out fullM); whole.TryGetValue(id + "-", out bareM); whole.TryGetValue(id + "+", out var mg); f.TakeMag(mg, gunM); magOut = false; TT.SetLayer(h.go, 0); foreach (var r in h.go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // a gun of ten or more pieces becomes one piece: one thing less to draw for every person
        static readonly Dictionary<string, Mesh> whole = new Dictionary<string, Mesh>(); Material gunM; HeldGun One(string id)
        {
            var h = g.Weapon.Copy(id, 0); if (h == null) return null; if (!whole.TryGetValue(id, out var me) || !me) { me = Join(h.go); if (me) { whole[id] = me; if (h.mag) { var b = Join(h.go, null, h.mag); var x = Join(h.go, h.mag, null); if (b && x) { whole[id + "-"] = b; whole[id + "+"] = x; } } } } if (!me) return h; if (!gunM) { gunM = new Material(Shader.Find("RoomWars/SdGun")); mats.Add(gunM); lit = 0; } Object.Destroy(h.go); h.go = new GameObject("held-" + id); h.go.AddComponent<MeshFilter>().sharedMesh = me; h.go.AddComponent<MeshRenderer>().sharedMaterial = gunM; return h;
        }
        MeshFilter gunF; Mesh fullM, bareM; bool magOut; int magWas;
        static Mesh Join(GameObject go, Transform only = null, Transform but = null)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var inv = go.transform.worldToLocalMatrix; foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (only && !mf.transform.IsChildOf(only) || but && mf.transform.IsChildOf(but)) continue; var s = mf.sharedMesh; var r = mf.GetComponent<MeshRenderer>(); if (!s || !r || !r.enabled) continue; if (!s.isReadable) return null; var x = inv * mf.transform.localToWorldMatrix; var nx = x.inverse.transpose; bool turn = x.determinant < 0; int b = v.Count; var sv = s.vertices; var sn = s.normals; if (sn.Length != sv.Length) return null; var col = new Color[sv.Length]; var mt = r.sharedMaterials;
                for (int k = 0; k < s.subMeshCount; k++) { var q = mt.Length > 0 ? mt[Mathf.Min(k, mt.Length - 1)] : null; var cl = q && q.HasProperty("_Color") ? q.color : Color.grey; cl.a = q && q.HasProperty("_Gloss") ? Mathf.Clamp01(q.GetFloat("_Gloss") * .6f + (q.HasProperty("_Metal") ? q.GetFloat("_Metal") * .5f : 0)) : .3f; var tr = s.GetTriangles(k); for (int i = 0; i < tr.Length; i += 3) { t.Add(b + tr[i]); t.Add(b + tr[turn ? i + 2 : i + 1]); t.Add(b + tr[turn ? i + 1 : i + 2]); } foreach (int i in tr) col[i] = cl; }
                for (int i = 0; i < sv.Length; i++) { v.Add(x.MultiplyPoint3x4(sv[i])); n.Add(nx.MultiplyVector(sn[i]).normalized); } c.AddRange(col);
            }
            if (v.Count == 0) return null; SdThin.Make(v, n, c, t, only ? 900 : 7000); var m = new Mesh { name = go.name }; if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); if (float.IsNaN(m.bounds.size.x)) { Debug.Log("Room Wars: " + go.name + " could not be joined"); Object.Destroy(m); return null; } m.UploadMeshData(true); return m;
        }
        // behind the loading picture everybody stands in front of the eye for a moment, with all that can shine on him: then nothing has to be
        // prepared when he is seen for the first time in the fight
        public void Rehearse(Vector3 p, Quaternion q) { if (!f) return; f.transform.SetPositionAndRotation(p, q); blob.position = p + Vector3.up * .02f; halo.SetPositionAndRotation(p + Vector3.up, q); flash.SetPositionAndRotation(p + Vector3.up * 1.4f, q); halo.gameObject.SetActive(true); flash.gameObject.SetActive(true); }
        public void Place() { if (!f) return; at = was = m.p; yaw = m.yaw; f.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); halo.gameObject.SetActive(false); flash.gameObject.SetActive(false); }
        // everybody stands up again at a new place (after the lesson)
        public void Again() { if (!f) return; dead = false; Drop(); gunId = null; Arm(); hurt = 0; fadeIn = 1; flashT = 0; Place(); }
        public static void Forget() { foreach (var m in whole.Values) if (m) Object.Destroy(m); whole.Clear(); }
        public void Shot(Vector3 to) { if (!f) return; var gs = f.Gun?.spots; f.Shot(gs == null ? 1 : gs.bolt ? 2.6f : gs.pump ? 2.8f : gs.pistol ? 1.3f : 1); if (gs != null && SdBits.I != null && Dist < 14 && !Hidden) { var gt = f.Gun.go.transform; SdBits.I.Shell(gt.TransformPoint(new Vector3(.018f, gs.handle.y, gs.pistol ? .05f : .07f)), gt.rotation, m.vel, gs.bolt ? .42f : gs.pump ? .30f : 0, gs.pump); } flashT = .05f; flash.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360)); flash.localScale = Vector3.one * Random.Range(.32f, .52f); }
        public Vector3 Muzzle => f ? f.MuzzleAt : m.Eye;
        public void Hit(Vector3 from, float dmg) { hurt = 1; if (f) { var d = f.transform.InverseTransformDirection((m.p - from).normalized); f.Flinch(-d.z * Mathf.Clamp(dmg / 12, 1, 4), Random.Range(-2f, 2f) + d.x * 4); } }
        bool blown; public void Fell(bool hard, bool bomb = false) { dead = true; blown = bomb; if (!f) return; var h = f.LetGo(); if (h != null && h.go) { Drop(); loose = h; h.go.transform.SetParent(f.transform.parent, true); looseP = h.go.transform.position; looseQ = h.go.transform.rotation; looseV = new Vector3(Random.Range(-1f, 1f), 1.6f, Random.Range(-1f, 1f)) + m.vel * .5f; looseTo = Quaternion.Euler(0, Random.Range(0, 360), 90); looseY = S.W.Floor(m.p + Vector3.up * .3f, .5f, .1f, out _) + .035f; looseT = 0; } }
        void Drop() { if (loose != null && loose.go) Object.Destroy(loose.go); loose = null; }
        public void Back() { dead = false; Drop(); gunId = null; Arm(); at = was = m.p; yaw = m.yaw; fadeIn = 0; f.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); }

        System.Func<Vector3, float> ground_; Transform bombT;
        // somebody behind a wall is not drawn and hardly moves his bones: half of the people of a match are out of sight at any moment. Looks go
        // to his head, body, shoulders and feet, also from where the eye will be soon to where he will be soon, so that nobody appears late
        public bool Hidden { get; private set; } static readonly System.Random dice = new System.Random(11); float seenT = 1; public static bool ShowAll;
        public void Sight(float dt, Vector3 eye, Vector3 eyeV, bool look)
        {
            seenT -= dt; if (ShowAll || m.me || !m.alive || m.lying || !shown) { seenT = .7f; Hidden = false; return; } if (look && Seen(eye, eyeV)) seenT = .7f; Hidden = seenT <= 0;
        }
        bool Seen(Vector3 eye, Vector3 eyeV)
        {
            var W = S.W; var to = m.p - eye; to.y = 0; float l = to.magnitude; if (l < 3) return true; if (m.lean != 0 && Open(W, eye, m.Eye)) return true; var side = new Vector3(to.z, 0, -to.x) * (.42f / l); float h = m.Tall; for (int i = 0; i < 4; i++) if (Open(W, eye, m.p + Vector3.up * (h * (float)dice.NextDouble()) + side * ((float)dice.NextDouble() * 2 - 1))) return true; for (int k = 0; k < 2; k++) { var e = k == 0 ? eye : eye + eyeV * .3f; var p = k == 0 ? m.p : m.p + m.vel * .3f; if (Open(W, e, p + Vector3.up * h * .92f) || Open(W, e, p + Vector3.up * h * .62f) || Open(W, e, p + Vector3.up * h * .66f + side) || Open(W, e, p + Vector3.up * h * .66f - side) || Open(W, e, p + Vector3.up * .18f + side * .5f) || Open(W, e, p + Vector3.up * .18f - side * .5f)) return true; } return false;
        }
        static bool Open(SdWorld W, Vector3 a, Vector3 b) { var d = b - a; float l = d.magnitude; return !W.Ray(a, d / l, l - .15f, out _, out _, out _); }
        // for the check: a gun that can be seen although its man cannot
        public string Odd { get { if (!f || !shown) return null; bool body = f.Skin && f.Skin.enabled && fadeIn > .35f; if (f.Gun != null && f.Gun.go && f.Gun.go.activeInHierarchy && !body) return m.name + " carries a gun and is not drawn, fade " + fadeIn.ToString("0.0") + (Hidden ? ", hidden" : "") + (m.alive ? "" : ", fallen"); if (loose != null && loose.go && loose.go.activeInHierarchy && !body) return m.name + " lost a gun and is not drawn, fade " + fadeIn.ToString("0.0") + (Hidden ? ", hidden" : "") + ", " + looseT.ToString("0.0") + " s"; return null; } }
        public string LooseInfo => loose != null && loose.go ? m.name + " " + looseT.ToString("0.00") + " s at " + looseP.ToString("0.0") + " man at " + m.p.ToString("0.0") + (m.alive ? " alive" : " fallen") + (shown ? "" : " not shown") : null;
        // for the check: is any part of him in sight?
        public bool Peek(Vector3 eye, System.Random r) { for (int i = 0; i < 24; i++) if (Open(S.W, eye, m.p + new Vector3((float)r.NextDouble() * .7f - .35f, .1f + (float)r.NextDouble() * (m.Tall - .1f), (float)r.NextDouble() * .7f - .35f))) return true; return false; }
        // cam: who looks. mine: this is you, seen from outside (fallen, or at the end)
        public void Tick(float dt, Camera cam, Plane[] view, Vector3 aim, bool hide)
        {
            if (!f) return; hide |= m.off; if (loose != null && loose.go) { looseT += dt; looseV.y -= 11 * dt; looseP += looseV * dt; if (looseP.y < looseY) { looseP.y = looseY; looseV = looseV.y < -1.5f ? new Vector3(looseV.x * .4f, -looseV.y * .25f, looseV.z * .4f) : Vector3.zero; } looseQ = Quaternion.Slerp(looseQ, looseTo, Mathf.Min(1, dt * 7)); loose.go.transform.SetPositionAndRotation(looseP, looseQ); }
            if (shown == hide) { shown = !hide; f.gameObject.SetActive(shown); blob.gameObject.SetActive(shown); } if (hide) { fadeIn = 1; halo.gameObject.SetActive(false); flash.gameObject.SetActive(false); at = was = m.p; yaw = m.yaw; return; }
            var eye = cam.transform.position; Dist = (m.p - eye).magnitude; bool close = !m.me && new Vector2(m.p.x - eye.x, m.p.z - eye.z).sqrMagnitude < .30f && Mathf.Abs(m.p.y + .9f - eye.y) < 1.2f; close |= Hidden; if (close != tooClose) { tooClose = close; if (f.Skin) f.Skin.enabled = !close; } if (f.Gun != null && f.Gun.go) { bool gs = !close && fadeIn > .4f; if (f.Gun.go.activeSelf != gs) f.Gun.go.SetActive(gs); }      // a gun never without the one who carries it Visible = !Hidden && GeometryUtility.TestPlanesAABB(view, new Bounds(m.p + Vector3.up * .9f, new Vector3(2.4f, 2.4f, 2.4f)));
            at = new Vector3(m.p.x, m.air || Mathf.Abs(m.p.y - at.y) > 1.5f ? m.p.y : Mathf.Lerp(at.y, m.p.y, Mathf.Min(1, dt * 22)), m.p.z); yaw = Mathf.LerpAngle(yaw, m.yaw, Mathf.Min(1, dt * 18)); f.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); every++; rest += dt; if (hurt > 0) hurt = Mathf.Max(0, hurt - dt * 6); fadeIn = Mathf.MoveTowards(fadeIn, 1, dt * 3.2f); flashT -= dt;
            if (!Visible && every % 6 != 0) { if (flash.gameObject.activeSelf) flash.gameObject.SetActive(false); return; } if (Dist > 26 ? every % 3 != 0 : Dist > 12 && every % 2 != 0) return;       // far away: every second or third picture is enough
            if (m.alive) Arm(); if (m.landed > 1.5f) f.Landed(m.landed); float sp = m.vel.magnitude, dir = sp > .2f ? Mathf.DeltaAngle(m.yaw, Mathf.Atan2(m.vel.x, m.vel.z) * Mathf.Rad2Deg) : 0; var look = f.transform.InverseTransformPoint(m.me ? aim : m.Eye + m.Look * 9);
            float rl = m.reload > 0 && m.gun != null ? 1 - m.reload / Mathf.Max(.1f, m.gun.reload * 1.15f) : -1; bool empty = m.me ? g.Weapon.ReloadEmpty : m.ammo <= 0; if (m.me) rl = g.Weapon.ReloadPhase; else if (rl >= 0 && !empty) rl *= Arms.TShort; var p = new FightPose { speed = sp, dir = dir, low = 1 - m.stand, pitch = m.pitch, reload = rl, air = m.air, sprint = m.sprint && sp > 3, slide = m.slide > 0, lying = m.lying, dead = !m.alive, gunUp = !m.sprint || m.ads, lean = m.lean, toss = m.toss, ads = m.ads, empty = empty, near = Dist < 9, yaw = yaw, at = at, aim = look, fall = dead && (blown || m.gun != null && m.id % 3 == 0) ? 1 : 0 };
            f.Mover.Ground = ground_ ?? (ground_ = x => S.W.Floor(x, .34f, .02f, out _)); f.Fight(rest, p); rest = 0;
            { bool hb = f.Mover.Bomb && SdBombShow.I != null; if (hb && !bombT) { var bo = new GameObject("bomb in hand"); bombT = bo.transform; bombT.SetParent(f.transform, false); bo.AddComponent<MeshFilter>().sharedMesh = SdBombShow.I.mesh; var br = bo.AddComponent<MeshRenderer>(); br.sharedMaterial = SdBombShow.I.mat; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; br.receiveShadows = false; } if (bombT) { hb &= !close; if (bombT.gameObject.activeSelf != hb) bombT.gameObject.SetActive(hb); if (hb) { bombT.localPosition = f.Mover.BombP; bombT.localRotation = f.Mover.BombQ; } } }
            // the magazine: gone from the gun while it is in the hand; an empty one falls to the ground
            int mg = f.Mover.Mag; if (gunF && bareM && (mg != 0) != magOut) { magOut = mg != 0; gunF.sharedMesh = magOut ? bareM : fullM; } if (mg == 2 && magWas == 0 && empty && f.Gun != null && SdBits.I != null && Dist < 14 && !Hidden) { var gs = f.Gun.spots; var gt = f.Gun.go.transform; SdBits.I.Magazine(gt.TransformPoint(new Vector3(0, gs.magLow + .07f, (gs.magFront + gs.magBack) * .5f)), gt.rotation, m.vel, new Vector3(.012f, .07f, (gs.magFront - gs.magBack) * .5f)); } magWas = mg;
            // light of this place, a little behind (it changes softly)
            lit -= dt; if (lit <= 0) { lit = .07f; var a = S.At(m.p + Vector3.up * (m.alive && !m.lying ? 1.1f : .5f)); groundY = S.W.Floor(m.p + Vector3.up * .1f, .5f, .14f, out _); var d = a.dir; if (d.y < .3f) { d.y = .3f; d = d.normalized; } foreach (var x in mats) { x.SetVector(AX, a.ax); x.SetVector(BX, a.bx); x.SetVector(AY, a.ay); x.SetVector(BY, a.by); x.SetVector(AZ, a.az); x.SetVector(BZ, a.bz); x.SetVector(Lamp, d); x.SetColor(LampC, a.key); x.SetVector(Ground, new Vector4(groundY, Mathf.Clamp01(a.key.maxColorComponent / (a.sum + .02f)) * .62f, 0, 0)); } }
            glowK = Mathf.MoveTowards(glowK, m.alive && !m.lying && !m.me ? 1 : 0, dt * 3); bool gold = m.alive && (m.gold || m.keys > 0);        // who lies on the ground has no glow, whether he is dead or only plays dead
             var rc = m.safe > 0 && m.alive ? new Color(.8f, .9f, 1, .8f) : gold ? new Color(1, .62f, .10f, .95f) : rim; foreach (var x in mats) if (x != gunM) { x.SetColor(Hurt_, new Color(1, .35f, .25f, hurt * .40f)); x.SetColor(Rim_, rc); x.SetFloat(Fade_, m.me && m.Up ? Mathf.Min(fadeIn, Near) : fadeIn); x.SetColor(Glow_, new Color(glow.r, glow.g, glow.b, glow.a * glowK)); }
            blob.position = new Vector3(at.x, groundY + .014f, at.z); blob.localScale = Vector3.one * (m.lying || !m.alive ? 1.6f : 1.05f) * Mathf.Clamp01(1.2f - (at.y - groundY) * .6f);
            if (halo.gameObject.activeSelf != gold) halo.gameObject.SetActive(gold); if (gold) { halo.position = at + Vector3.up * (.35f + m.Tall * .5f); halo.rotation = cam.transform.rotation; float k = m.gold ? 2.6f : 1.5f; halo.localScale = Vector3.one * k; haloM.SetColor("_TintColor", TT.Lamp(SdStreet.Golden, m.gold ? .5f : .26f)); }
            bool fl = flashT > 0; if (flash.gameObject.activeSelf != fl) flash.gameObject.SetActive(fl); if (fl) { flash.position = f.MuzzleAt; flash.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, every * 77); flashM.SetColor("_TintColor", new Color(.5f, .4f, .25f, .5f)); }
        }
    }
}
