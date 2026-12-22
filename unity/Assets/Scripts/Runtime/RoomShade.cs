// Night falls in the player's real room while a scene of the story plays: the camera picture gets dark, and the light of the
// door, of the voice, of the golden lights falls on the real floor and walls. In a fight it is off: there you have to see
// your furniture, and it costs nothing.
using UnityEngine;

namespace TorchTag
{
    public class RoomShade : MonoBehaviour
    {
        static RoomShade I; Game g; Material m; MeshRenderer r; float night, want, speed = 1, warm, flashT = 2, flash, side, lampK; Color tone = Blue, wantTone = Blue, flashC, lampC; Vector3 lampP; bool party;
        public static readonly Color Blue = new Color(.25f, .28f, .40f), Red = new Color(.62f, .07f, .05f), Dawn = new Color(1.13f, .90f, .66f);
        // how much of the light in the room is gone: virtual people, robots and the door get darker with it
        public static float Night => I ? I.night * (1 - I.warm) : 0;

        static Mesh sheet; public static Mesh Sheet { get { if (sheet) return sheet; sheet = new Mesh { name = "screen", vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; sheet.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); return sheet; } }
        public static void Make(Game game)
        {
            if (I) return; var sh = Shader.Find("RoomWars/Room"); if (!sh) return; var go = new GameObject("night"); I = go.AddComponent<RoomShade>(); I.g = game; I.m = new Material(sh); go.AddComponent<MeshFilter>().sharedMesh = Sheet; I.r = go.AddComponent<MeshRenderer>(); I.r.sharedMaterial = I.m; I.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; I.r.receiveShadows = false; I.r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; I.r.enabled = false;
        }
        // k: 0 the room as it is, 1 no light at all
        public static void Want(float k, float seconds = 1.4f, Color? c = null) { if (!I) return; I.want = k; I.speed = 1 / Mathf.Max(.05f, seconds); I.wantTone = c ?? Blue; if (I.night < .02f) I.tone = I.wantTone; }
        // crackers outside: now and then a rocket lights the room through the window
        public static void Party(bool on) { if (I) { I.party = on; I.flashT = Random.Range(1.2f, 2.6f); } }
        // called every frame by a small light that moves. The strongest one counts
        public static void Lamp(Vector3 at, Color c, float k) { if (!I || k <= I.lampK) return; I.lampK = k; I.lampP = at; I.lampC = c; }
        public static void Off() { if (!I) return; I.want = I.night = 0; I.party = false; I.flash = 0; I.lampK = 0; I.r.enabled = false; Shine(0); }
        // guns shine less in a dark room
        static float shone; static void Shine(float k) { if (k == shone) return; shone = k; Shader.SetGlobalColor("_RWEnv", new Color(.34f, .35f, .42f, k)); }

        static readonly int NightId = Shader.PropertyToID("_Night"), DoorCId = Shader.PropertyToID("_DoorC"), DoorPId = Shader.PropertyToID("_DoorP"), DoorInId = Shader.PropertyToID("_DoorIn"), LampCId = Shader.PropertyToID("_LampC"), LampPId = Shader.PropertyToID("_LampP"), FlashId = Shader.PropertyToID("_Flash"), FloorId = Shader.PropertyToID("_FloorY");
        void LateUpdate()
        {
            float dt = Time.deltaTime; night = Mathf.MoveTowards(night, want, dt * speed); warm = g.WarmK; tone = Color.Lerp(tone, wantTone, 1 - Mathf.Exp(-dt * 5)); float lk = lampK; lampK = 0; bool on = (night > .004f || warm > .004f) && !Film.On; if (r.enabled != on) r.enabled = on; if (Film.On) return; Shine(on ? Mathf.Clamp01(Night * 1.2f) : 0); if (!on) return;
            if (party && night > .2f) { flashT -= dt; if (flashT <= 0) { flashT = Random.Range(1.6f, 5.2f); flash = Random.Range(.55f, 1f); side = Random.value < .5f ? -1 : 1; flashC = Fireworks.Any; if (Sfx.I) Sfx.I.Play("firework" + Random.Range(1, 4), .16f + .16f * flash, Random.Range(.8f, 1f)); } } flash = Mathf.Max(0, flash - dt * (flash > .6f ? 5f : 1.1f));
            // when the sun is up the night is over: warm and bright
            var n = Color.Lerp(tone, Dawn, warm * warm); float a = Mathf.Max(night, warm * .85f); m.SetVector(NightId, new Vector4(n.r, n.g, n.b, a)); m.SetFloat(FloorId, g.floor.Y); float f = flash * flash * night * .55f; m.SetVector(FlashId, new Vector4(flashC.r * f, flashC.g * f, flashC.b * f, side));
            var d = Door7.I; if (d && d.Here) { var c = d.Tint; float k = d.Pour * a * 1.15f; m.SetVector(DoorCId, new Vector4(c.r * k, c.g * k, c.b * k, 1)); m.SetVector(DoorPId, d.Foot); m.SetVector(DoorInId, d.In); } else m.SetVector(DoorCId, Vector4.zero); lk *= a; m.SetVector(LampPId, lampP); m.SetVector(LampCId, new Vector4(lampC.r * lk, lampC.g * lk, lampC.b * lk, 1));
        }
        void OnDestroy() { if (m) Destroy(m); if (I == this) I = null; }
    }
}
