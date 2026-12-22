// What the hands and the reload need to know about a gun: where its magazine, charging handle and pump are.
// The 12 built-in guns come from Resources/arsenal.json (tools/arsenal builds them); the player's own guns are measured.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TorchTag
{
    [Serializable]
    public class GunCard
    {
        public string id, pose = "rifle", design = "kestrel", sightFit;
        public Vector3 muzzle, mag, handle, pump;
        public float sight, magLow, magFront, magBack, magHalf, magTilt, low, back;
        public bool scope, magIn, drum;
        public bool Pistol => pose == "pistol";
        public bool Bolt => design == "longbow";
        // which left-hand hold fits (ArmHolds)
        public string Hands => Pistol ? "pistol" : pose == "shotgun" ? "my_shotgun" : design == "hornet" ? "my_smg" : design == "longbow" ? "my_dmr" : "my_rifle";
    }

    public static class Arsenal
    {
        [Serializable] class All { public GunCard[] guns; }
        static Dictionary<string, GunCard> cards;
        public static GunCard Get(string id)
        {
            if (cards == null)
            {
                cards = new Dictionary<string, GunCard>();
                var t = Resources.Load<TextAsset>("arsenal");
                if (t) foreach (var c in JsonUtility.FromJson<All>(t.text).guns) cards[c.id] = c;
            }
            return cards.TryGetValue(id, out var x) ? x : null;
        }
        // a gun from Gun Studio: measured from its own magazine and handle
        public static GunCard Measure(string pose, string basedOn, Transform holder, Transform mag, Transform slide, float sight)
        {
            var c = new GunCard { pose = pose, sight = sight, design = pose == "pistol" ? "adder" : pose == "shotgun" ? "mastiff" : basedOn == "smg" ? "hornet" : basedOn == "dmr" || basedOn == "sniper" ? "longbow" : "kestrel" };
            var like = Get(pose == "pistol" ? "pistol" : pose == "shotgun" ? "shotgun" : c.design == "hornet" ? "smg" : c.design == "longbow" ? "sniper" : "rifle");
            if (like != null) { c.mag = like.mag; c.handle = like.handle; c.pump = like.pump; c.magLow = like.magLow; c.magFront = like.magFront; c.magBack = like.magBack; c.magHalf = like.magHalf; c.magTilt = like.magTilt; c.magIn = like.magIn; }
            if (mag && Box(mag, holder, out var b)) { c.mag = holder.InverseTransformPoint(mag.position); c.magLow = b.min.y; c.magFront = b.max.z; c.magBack = b.min.z; c.magHalf = b.extents.x; c.drum = !c.magIn && b.extents.x > .024f; }
            if (slide && Box(slide, holder, out var s) && !c.Pistol) c.handle = c.Bolt ? new Vector3(s.max.x - .012f, s.min.y + .012f, s.center.z) : new Vector3(s.min.x + .008f, s.center.y, s.center.z);
            return c;
        }
        static bool Box(Transform t, Transform space, out Bounds b)
        {
            b = new Bounds(); bool any = false;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue; var lb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = space.InverseTransformPoint(mf.transform.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any;
        }
    }
}
