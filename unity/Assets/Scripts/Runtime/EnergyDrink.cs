// Flying energy drink (solo and training): a glowing can with little wings that drifts through the room for a few
// seconds. Shoot it and your reloads are 2.2x faster for 20 seconds.
using UnityEngine;

namespace TorchTag
{
    public class EnergyDrink : MonoBehaviour
    {
        const float Life = 14;
        static readonly Color Lime = new Color(.5f, 1f, .25f);
        Game g; Vector3 c0, drift; float t; bool done;
        Transform can, halo, wingL, wingR;
        Material haloMat;

        public static EnergyDrink Make(Game game, Vector3 at)
        {
            var go = new GameObject("energyDrink");
            go.transform.position = at;
            var d = go.AddComponent<EnergyDrink>();
            d.g = game; d.c0 = at;
            var side = Random.insideUnitCircle.normalized * .18f; d.drift = new Vector3(side.x, 0, side.y);
            d.Build();
            return d;
        }

        void Build()
        {
            // body: neon-green can (gun paint, neon mode) with a chrome lid; a big easy-to-hit sphere around it
            can = MakePart(PrimitiveType.Cylinder, "can", new Vector3(.068f, .068f, .068f), Vector3.zero, Paint(3, Lime, new Color(.04f, .05f, .05f)));
            MakePart(PrimitiveType.Cylinder, "lid", new Vector3(.062f, .006f, .062f), new Vector3(0, .07f, 0), Paint(2, new Color(.85f, .87f, .9f), new Color(.5f, .5f, .52f))).SetParent(can, true);
            var col = gameObject.AddComponent<SphereCollider>(); col.radius = .16f;
            // soft glow behind it and two flapping wings
            haloMat = new Material(g.matAdd) { mainTexture = TT.Glow, color = new Color(Lime.r, Lime.g, Lime.b, .55f) };
            halo = MakePart(PrimitiveType.Quad, "halo", Vector3.one * .42f, Vector3.zero, haloMat);
            var wingMat = new Material(g.matAdd) { mainTexture = TT.Glow, color = new Color(.85f, 1f, .9f, .7f) };
            wingL = MakePart(PrimitiveType.Quad, "wingL", new Vector3(.16f, .07f, 1), new Vector3(-.08f, .03f, 0), wingMat);
            wingR = MakePart(PrimitiveType.Quad, "wingR", new Vector3(.16f, .07f, 1), new Vector3(.08f, .03f, 0), wingMat);
            transform.localScale = Vector3.one * .01f;
        }
        Material Paint(int skin, Color c1, Color c2)
        {
            var m = new Material(g.matGun);
            m.SetFloat("_Skin", skin); m.SetFloat("_Paint", 1); m.SetColor("_C1", c1); m.SetColor("_C2", c2); m.SetColor("_Color", c1);
            return m;
        }
        Transform MakePart(PrimitiveType type, string n, Vector3 scale, Vector3 pos, Material m)
        {
            var go = GameObject.CreatePrimitive(type); go.name = n;
            var c = go.GetComponent<Collider>(); if (c) Destroy(c);
            go.transform.SetParent(transform, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }

        void Update()
        {
            if (done) return;
            float dt = Time.deltaTime; t += dt;
            if (t > Life) { Destroy(gameObject); return; }
            // drift on a lazy figure-eight, bobbing; pops in, blinks in its last 3 seconds
            c0 += drift * dt;
            transform.position = c0 + new Vector3(Mathf.Sin(t * .8f) * .25f, Mathf.Sin(t * 2.2f) * .07f, Mathf.Sin(t * 1.6f) * .12f);
            float s = Mathf.Min(1, t * 3); s = s * s * (3 - 2 * s);
            bool blink = t > Life - 3 && Mathf.Repeat(t * 6, 1) > .5f;
            transform.localScale = Vector3.one * (blink ? s * .85f : s);
            can.localRotation = Quaternion.Euler(12, t * 140, 0);
            var camT = g.Cam ? g.Cam.transform : null;
            if (camT)
            {
                halo.rotation = Quaternion.LookRotation(halo.position - camT.position, camT.up);
                var face = Quaternion.LookRotation(transform.position - camT.position, Vector3.up);
                float flap = Mathf.Sin(t * 28) * 35;
                wingL.rotation = face * Quaternion.Euler(0, 0, flap); wingR.rotation = face * Quaternion.Euler(0, 0, -flap);
            }
            haloMat.color = new Color(Lime.r, Lime.g, Lime.b, .4f + .2f * Mathf.Sin(t * 5));
        }

        public void Collect()
        {
            if (done) return;
            done = true;
            g.Weapon.BoostLeft = Weapon.BoostTime;
            var p = transform.position;
            Fx.I.Flash(p, .1f, .6f, Lime, .25f);
            Fx.I.Sparks(p, Vector3.up, 18, Lime, 3, .04f);
            Sfx.I.PlayAt("heal", p, .9f, 1.25f);
            TT.Vibrate(35);
            g.Hud.Banner("FAST RELOAD", "ENERGY DRINK · RELOAD x" + Weapon.BoostRate.ToString("0.#") + " FOR " + Mathf.RoundToInt(Weapon.BoostTime) + " S", 1.6f);
            Destroy(gameObject);
        }
    }
}
