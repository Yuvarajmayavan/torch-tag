// The last boss, Vedhalam in an iron body: a dead murungai tree grows out of its back, a small lamp beats where its eye is,
// a red veil protects it. When it has no strength left it does not explode: it goes down on its knees and waits for an answer.
using System.IO;
using UnityEngine;

namespace TorchTag
{
    public partial class Enemy
    {
        public bool Kneeling { get; private set; } int act; float actT, lampK = 1, wantLamp = 1, leafK, wantLeaf, veilHit, veilShow, goldK, wantGold; Transform tree, leaves, lamp; Material treeM, leafM, lampM, veilM; GameObject veil; Transform body;
        public Vector3 CoreAt { get { if (lamp) return lamp.position; foreach (var b in balls) if (b.zone == Zone.Weak) return b.t.position; return Middle; } } public bool Veiled => veil;
        static Mesh[] branch;
        static bool LoadBranch()
        {
            if (branch != null) return true; var ta = Resources.Load<TextAsset>("Door/branch"); if (!ta) return false; using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
            {
                r.ReadBytes(4); var l = new Mesh[2]; for (int k = 0; k < 2; k++) { r.ReadSingle(); r.ReadSingle(); r.ReadSingle(); int n = r.ReadInt32(), t = r.ReadInt32(); var v = new Vector3[n]; var no = new Vector3[n]; var c = new Color32[n]; for (int i = 0; i < n; i++) { v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * .0001f; no[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized; byte m = r.ReadByte(), ao = r.ReadByte(); r.ReadByte(); c[i] = new Color32((byte)(m * 85), ao, 0, 255); } var ix = new int[t]; for (int i = 0; i < t; i++) ix[i] = r.ReadUInt16(); l[k] = new Mesh { name = "branch-" + k, vertices = v, normals = no, colors32 = c, triangles = ix }; l[k].RecalculateBounds(); } branch = l;
            }
            return true;
        }
        // called while the model still has its full size
        void Grow(Game g)
        {
            foreach (var b in bones) if (b && b.name == "Body") body = b; if (!body) body = model; if (!LoadBranch()) return; var sh = Shader.Find("RoomWars/Door"); if (!sh) return; var wood = Resources.Load<Texture2D>("Door/wood");
            treeM = new Material(sh) { mainTexture = wood }; treeM.SetFloat("_Show", 1); treeM.SetFloat("_Dim", .25f); leafM = Prop.Paint(g, 0, new Color(.34f, .72f, .16f), new Color(.2f, .5f, .1f)); leafM.SetFloat("_Metal", 0); leafM.SetFloat("_Gloss", .25f);
            Transform Part(int k, Material m) { var go = new GameObject("tree" + k); go.transform.SetParent(model, false); go.transform.localPosition = new Vector3(0, 2.10f, .26f); go.transform.localRotation = Quaternion.Euler(0, 40, 0); go.transform.localScale = Vector3.one * .98f; go.AddComponent<MeshFilter>().sharedMesh = branch[k]; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = false; go.transform.SetParent(body, true); return go.transform; }
            tree = Part(0, treeM); leaves = Part(1, leafM); leafSize = leaves.localScale; leaves.gameObject.SetActive(false);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>()); q.name = "lamp"; q.transform.SetParent(model, false); Vector3 at = new Vector3(0, 2, .9f); foreach (var b in balls) if (b.zone == Zone.Weak) at = b.t.localPosition; q.transform.localPosition = at + new Vector3(0, 0, .10f); q.transform.localScale = Vector3.one * .62f; q.transform.SetParent(body, true); lampSize = q.transform.localScale; lampM = new Material(g.matAdd) { mainTexture = TT.Glow }; var lr = q.GetComponent<MeshRenderer>(); lr.sharedMaterial = lampM; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lamp = q.transform;
        }
        Vector3 leafSize, lampSize;

        /* ---------- the veil ---------- */
        public void Veil(Game g)
        {
            if (veil || !alive || Kneeling) return; var sh = Shader.Find("RoomWars/Veil"); if (!sh) return; veilM = new Material(sh); veil = GameObject.CreatePrimitive(PrimitiveType.Sphere); veil.name = "veil"; Object.Destroy(veil.GetComponent<Collider>()); veil.transform.SetParent(root.transform, false); veil.transform.localPosition = new Vector3(0, 1.55f * T.scale, 0); veil.transform.localScale = Vector3.one * 3.5f * T.scale; var r = veil.GetComponent<MeshRenderer>(); r.sharedMaterial = veilM; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; veilShow = 0; if (Sfx.I) Sfx.I.PlayAt("veil_up", Pos + Vector3.up, 1);
        }
        public void Unveil(Game g)
        {
            if (!veil) return; var c = veil.transform.position; Object.Destroy(veil); veil = null; Fx.I.Flash(c, .4f, 5.5f, new Color(1f, .74f, .34f), .55f); Fx.I.Sparks(c, Vector3.up, 60, new Color(1f, .4f, .2f), 8, .06f); Fx.I.Sparks(c + Vector3.up * .6f, Vector3.up, 40, new Color(1f, .8f, .4f), 6, .05f); Fx.I.Wreck(c, 16, 5.5f, new Color(.5f, .08f, .04f)); if (Sfx.I) { Sfx.I.PlayAt("shield", c, 1, .55f); Sfx.I.PlayAt("glass_break", c, 1); }
        }

        /* ---------- on its knees ---------- */
        void Kneel(Game g)
        {
            if (Kneeling) return; hp = 1; Kneeling = true; act = 1; actT = 0; shots = 0; if (veil) Unveil(g); anim.Final(T.aDie); wantLamp = .85f; var p = Pos + Vector3.up * Top * .6f; Fx.I.Flash(p, .3f, 4, new Color(1f, .5f, .2f), .5f); Fx.I.Sparks(p, Vector3.up, 40, new Color(1f, .7f, .35f), 5); for (int i = 0; i < 4; i++) Fx.I.Smoke(p + Random.insideUnitSphere * .7f, 2, .5f, new Color(.35f, .32f, .30f, .4f)); if (Sfx.I) Sfx.I.PlayAt("powerdown", Pos, 1, .7f); TT.Vibrate(200); g.Knelt(this); Story.Knelt(this);
        }
        public void LightsOut(Game g) { wantLamp = 0; if (Sfx.I) Sfx.I.PlayAt("lamp_out", CoreAt, 1); Fx.I.Flash(CoreAt, .1f, 1.6f, new Color(1f, .72f, .35f), .35f); Fx.I.Sparks(CoreAt, Vector3.up, 18, new Color(1f, .75f, .4f), 2.2f); Fx.I.Smoke(CoreAt, 5, .18f, new Color(.6f, .56f, .52f, .4f)); TT.Vibrate(60); }
        // where it goes down: it staggers there on its last steps
        public void KneelAt(Vector3 p) { fallTo = p; fallFrom = Pos; falls = true; } Vector3 fallTo, fallFrom; bool falls; const float Sunk = .84f;
        public void Rise() { if (act != 1) return; act = 2; actT = 0; wantLamp = 1; wantGold = 1; wantLeaf = 1; anim.Again(T.aIdle, 2.4f); }
        // walks to the open door and into its light. True while it is on its way
        public bool GoHome(Game g, Door7 d) { if (act == 2) { act = 3; actT = 0; home = d; } return act == 3 && !gone; } Door7 home;

        // returns true while the usual fighting must rest
        bool TickBoss(float dt, float floorY, Game g)
        {
            if (treeM) { lampK = Mathf.MoveTowards(lampK, wantLamp, dt * (wantLamp < .1f ? .9f : .5f)); goldK = Mathf.MoveTowards(goldK, wantGold, dt * .4f); leafK = Mathf.MoveTowards(leafK, wantLeaf, dt * .42f); float beat = Kneeling && act == 1 ? .62f + .38f * Mathf.Pow(Mathf.Abs(Mathf.Sin(ph * 1.9f)), 3) : .85f + .15f * Mathf.Sin(ph * 3.3f); var c = Color.Lerp(Kneeling ? new Color(1f, .55f, .20f) : new Color(1f, .20f, .07f), Door7.Gold, goldK);
                treeM.SetVector("_Gap", CoreAt); treeM.SetVector("_In", Vector3.zero); treeM.SetColor("_Inner", c); treeM.SetFloat("_InnerK", lampK * beat * 1.7f); treeM.SetFloat("_Base", 999); lamp.rotation = g.Cam.transform.rotation; lamp.localScale = lampSize * (.75f + .5f * beat) * Mathf.Max(.01f, lampK); lampM.SetColor("_TintColor", TT.Lamp(c, 1.15f * lampK * beat, 1.5f)); if (Kneeling && alive) RoomShade.Lamp(CoreAt, c, .75f * lampK * beat); bool lf = leafK > .01f; if (leaves.gameObject.activeSelf != lf) leaves.gameObject.SetActive(lf); if (lf) leaves.localScale = leafSize * (.25f + .75f * leafK); }
            if (veil) { veilShow = Mathf.MoveTowards(veilShow, 1, dt * 1.3f); veilHit = Mathf.Max(0, veilHit - dt * 5); veilM.SetFloat("_Show", veilShow); veilM.SetFloat("_Hit", veilHit); veil.transform.Rotate(0, dt * 9, 0, Space.Self); }
            if (!Kneeling) return false; actT += dt; var tr = root.transform; if (falls) { float q = Mathf.Clamp01(actT / 1.1f); q = q * q * (3 - 2 * q); tr.position = Vector3.Lerp(fallFrom, fallTo, q); model.localScale = Vector3.one * T.scale * Mathf.Lerp(1, Sunk, q); if (q >= 1) falls = false; } if (act == 1 && actT < 2.5f && Random.value < dt * 9) Fx.I.Sparks(CoreAt + Random.insideUnitSphere * .6f, Vector3.up, 4, new Color(1, .75f, .4f), 2.6f);
            // it turns to the player, slowly
            var to = g.Cam.transform.position - tr.position; to.y = 0; if (act != 3 && to.sqrMagnitude > .1f) tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(to), dt * .8f);
            if (act == 3 && home)
            {
                var goal = home.Foot + home.In * 1.1f; goal.y = floorY; var d = goal - tr.position; d.y = 0; float m = d.magnitude; anim.Base(T.aMove); anim.SetSpeed(.9f); if (d.sqrMagnitude > .001f) tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(d), dt * 2.2f); if (Quaternion.Angle(tr.rotation, Quaternion.LookRotation(d + Vector3.forward * 1e-4f)) < 50) tr.position += d.normalized * Mathf.Min(m, dt * 1.05f); float near = Mathf.InverseLerp(2.6f, .9f, m); model.localScale = Vector3.one * T.scale * Mathf.Lerp(Sunk, .36f, near * near * (3 - 2 * near)); if (Random.value < dt * 14) Fx.I.Sparks(CoreAt, Vector3.up, 3, new Color(1, .82f, .45f), 1.2f, .03f);
                if (m < .12f || actT > 14) { gone = true; Fx.I.Flash(home.Mid, .4f, 3.4f, new Color(1f, .82f, .45f), .7f); if (Sfx.I) Sfx.I.PlayAt("door_gold", home.Mid, .8f, 1.2f); }
            }
            Dress(dt, g.Cam.transform.position, floorY); return true;
        }
        bool BossHit(Ray ray, float add, out float dist) { dist = 1e9f; return BallHit(ray, CoreAt, .30f + add, out dist, out _); }
        void EndBoss() { foreach (var m in new[] { treeM, leafM, lampM, veilM }) if (m) Object.Destroy(m); }
    }
}
