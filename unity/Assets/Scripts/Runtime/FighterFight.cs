// The same people in a real fight (SEVEN DOORS). How they move is worked out in SdMove.cs; here it is carried to the bones, the gun and the
// magazine in the hand. Motions: real recordings (100STYLE, CC BY 4.0; CMU Graphics Lab, free) and the library by Quaternius (CC0).
using System;
using UnityEngine;

namespace TorchTag
{
    public partial class Fighter
    {
        public static Fighter MakeFor(string id, Transform parent, int layer) { var d = FighterData.Get(id, true); if (d == null) return null; var go = new GameObject("fighter-" + id); go.transform.SetParent(parent, false); var f = go.AddComponent<Fighter>(); f.faceSize = 512; f.Build(d, layer); f.Ready(); return f; }
        public SdMover Mover { get; private set; } int[] body_, small_; Transform mag; MeshRenderer magR; MeshFilter magF; bool fingersSet;
        void Ready()
        {
            if (!MoveClip.Loaded) { var a = Resources.Load<TextAsset>("Fighters/sd_moves"); var b = Resources.Load<TextAsset>("Fighters/sd_steps"); MoveClip.Load(a.bytes, b.bytes); Resources.UnloadAsset(a); Resources.UnloadAsset(b); }
            var idle = Move.Get("idle"); Mover = new SdMover(MoveRig.Get(D.id, D.bone, D.parent, D.pos, D.rot, idle.hip[0].y)); body_ = Mover.R.main; small_ = new int[30]; int n = 0; foreach (var h in Mover.R.hand) for (int i = 0; i < h.nf; i++) small_[n++] = h.fb[i]; Array.Resize(ref small_, n);
            Skin.updateWhenOffscreen = false; Skin.localBounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(2.6f, 2.4f, 2.6f)); Skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Skin.receiveShadows = false; for (int i = 0; i < bone.Length; i++) bone[i].localRotation = D.rot[i];
        }
        // a bullet pushes the shoulder; a landing bends the knees; a shot pushes back
        public void Flinch(float a, float side) => Mover?.Flinch(a, side); public void Landed(float v) => Mover?.Landed(v); public void Shot(float power) => Mover?.Shot(power);
        // the magazine as a thing of its own, for the moments when it is in the hand
        public void TakeMag(Mesh m, Material mat) { if (!mag) { var go = new GameObject("magazine"); go.layer = gameObject.layer; mag = go.transform; mag.SetParent(transform, false); magF = go.AddComponent<MeshFilter>(); magR = go.AddComponent<MeshRenderer>(); magR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; magR.receiveShadows = false; } magF.sharedMesh = m; magR.sharedMaterial = mat; magR.enabled = false; }

        // one step of a fight. near: somebody looks at him from close by (the fingers are worth the time then)
        public void Fight(float dt, in FightPose f)
        {
            var m = Mover; m.Gun = Gun?.spots; m.Fingers = f.near || !fingersSet; m.Tick(dt, f); var L = m.L; foreach (int i in body_) bone[i].localRotation = L[i]; if (m.Fingers) { foreach (int i in small_) bone[i].localRotation = L[i]; fingersSet = Gun != null; } bone[iRoot].localPosition = m.Hips;
            if (Gun != null && Gun.go) { var t = Gun.go.transform; t.localPosition = m.GunP; t.localRotation = m.GunQ; } bool held = m.Mag == 1 && magF && magF.sharedMesh; if (magR && magR.enabled != held) magR.enabled = held; if (held) { mag.localPosition = m.MagP; mag.localRotation = m.MagQ; }
        }
        // the gun leaves the hands (he has fallen): the caller lets it drop
        public HeldGun LetGo() { var g = Gun; Gun = null; if (magR) magR.enabled = false; return g; }
    }
}
