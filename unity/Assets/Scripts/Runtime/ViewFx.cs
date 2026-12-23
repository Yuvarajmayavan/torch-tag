// 0.6 first-person effects drawn with the gun (view layer, in the gun camera's space): brass shells flying out of
// the ejection port, a puff of smoke from the muzzle, and a second, wider flash star for big guns.
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    public class ViewFx : MonoBehaviour
    {
        class Shell { public Transform t; public Vector3 v, w; public float life; public bool ticked; }
        class Puff { public Transform t; public MeshRenderer r; public Vector3 v; public float life, max, s0; }
        readonly List<Shell> shells = new List<Shell>(); readonly List<Puff> puffs = new List<Puff>();
        int si, pi;
        Transform root;
        public void Init(Transform viewRoot, Material gunMat, Material smokeMat)
        {
            root = viewRoot;
            var brass = gunMat ? new Material(gunMat) : new Material(Shader.Find("Standard"));
            if (gunMat) { brass.SetFloat("_Skin", 2); brass.SetFloat("_Paint", 1); brass.SetColor("_C1", new Color(.95f, .68f, .3f)); brass.SetColor("_C2", new Color(.6f, .4f, .2f)); }
            else brass.color = new Color(.95f, .7f, .3f);
            for (int i = 0; i < 14; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(go.GetComponent<Collider>());
                go.name = "shell"; go.layer = Weapon.ViewLayer; go.transform.SetParent(root, false);
                go.transform.localScale = new Vector3(.0075f, .012f, .0075f);
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = brass; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                go.SetActive(false); shells.Add(new Shell { t = go.transform });
            }
            var sm = smokeMat ? new Material(smokeMat) { mainTexture = TT.Glow } : null;
            for (int i = 0; i < 10; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
                go.name = "puff"; go.layer = Weapon.ViewLayer; go.transform.SetParent(root, false);
                var r = go.GetComponent<MeshRenderer>(); if (sm) r.sharedMaterial = new Material(sm); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false); puffs.Add(new Puff { t = go.transform, r = r });
            }
        }

        // port and muzzle in view-root space; big = shotgun or sniper
        public void Shot(Vector3 port, Vector3 muzzle, bool shell, bool big, bool quiet)
        {
            if (shell)
            {
                var s = shells[si = (si + 1) % shells.Count];
                s.t.gameObject.SetActive(true); s.t.localPosition = port; s.t.localRotation = Random.rotation;
                s.v = new Vector3(Random.Range(.7f, 1.1f), Random.Range(.7f, 1.0f), Random.Range(.02f, .42f));      // (away from the eye: close to it they look as big as bottles)
                s.w = Random.insideUnitSphere * 1400; s.life = .9f; s.ticked = false;
                s.t.localScale = big ? new Vector3(.011f, .02f, .011f) : new Vector3(.0075f, .012f, .0075f);
            }
            int n = big ? 3 : 1;
            for (int k = 0; k < n; k++)
            {
                var p = puffs[pi = (pi + 1) % puffs.Count];
                p.t.gameObject.SetActive(true); p.t.localPosition = muzzle + Random.insideUnitSphere * .01f;
                p.v = new Vector3(Random.Range(-.03f, .03f), Random.Range(.05f, .12f), Random.Range(.05f, .25f));
                p.max = p.life = big ? 1.1f : .7f; p.s0 = (big ? .07f : .04f) * (quiet ? .6f : 1);
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            var cam = root ? root.parent : null;
            foreach (var s in shells)
            {
                if (!s.t.gameObject.activeSelf) continue;
                s.life -= dt; if (s.life <= 0) { s.t.gameObject.SetActive(false); continue; }
                s.v += Vector3.down * 3.2f * dt;
                s.t.localPosition += s.v * dt;
                s.t.localRotation = Quaternion.Euler(s.w * dt) * s.t.localRotation;
                if (!s.ticked && s.life < .5f) { s.ticked = true; Sfx.I?.Play("tick", .18f, Random.Range(1.6f, 2.1f)); }
            }
            foreach (var p in puffs)
            {
                if (!p.t.gameObject.activeSelf) continue;
                p.life -= dt; if (p.life <= 0) { p.t.gameObject.SetActive(false); continue; }
                float k = 1 - p.life / p.max;
                p.t.localPosition += p.v * dt; p.v *= 1 - dt * 1.5f;
                p.t.localScale = Vector3.one * p.s0 * (1 + k * 3.5f);
                p.t.rotation = cam ? cam.rotation : p.t.rotation;
                if (p.r.sharedMaterial) { var c = new Color(.42f, .42f, .42f, .3f * (1 - k) * Mathf.Clamp01(k * 8)); if (p.r.sharedMaterial.HasProperty("_TintColor")) p.r.sharedMaterial.SetColor("_TintColor", c); else p.r.sharedMaterial.color = c; }
            }
        }
    }
}
