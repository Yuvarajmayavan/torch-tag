// Finds the real floor with ARCore (lowest horizontal plane under the phone), places a hidden floor collider there
// for bullet marks, matches scene light to the room, and asks ARCore for a 60 fps camera when the phone has one.
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace TorchTag
{
    public class ARFloor : MonoBehaviour
    {
        public ARSession session;
        public ARPlaneManager planes;
        public ARCameraManager camMgr;
        public Camera cam;
        public Light sun;
        public float Y { get; private set; }
        public bool Ready { get; private set; }
        public bool Fallback { get; private set; }
        public float ScanTime { get; private set; }
        public bool Scanning { get; private set; }
        public string Hint { get; private set; } = "";
        Transform floorCol;
        bool cfgTried;
        float lightK = 1, ambK = 1;

        void Awake()
        {
            var go = new GameObject("floorCollider");
            var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(80, .02f, 80); bc.center = new Vector3(0, -.01f, 0);
            go.AddComponent<FloorTag>();
            floorCol = go.transform; go.SetActive(false);
        }

        void OnEnable()
        {
            if (camMgr) camMgr.frameReceived += OnFrame;
            if (session) session.matchFrameRateRequested = true;
            if (planes) planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            if (camMgr) camMgr.requestedLightEstimation = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor;
        }
        void OnDisable() { if (camMgr) camMgr.frameReceived -= OnFrame; }

        public void BeginScan()
        {
            Ready = false; Fallback = false; ScanTime = 0; Scanning = true;
            if (planes) { planes.enabled = true; SetPlanesVisible(true); }
        }
        public void EndScan()
        {
            Scanning = false;
            SetPlanesVisible(false);
        }
        void SetPlanesVisible(bool on)
        {
            if (!planes) return;
            foreach (var p in planes.trackables) foreach (var r in p.GetComponentsInChildren<Renderer>()) r.enabled = on;
        }

        void OnFrame(ARCameraFrameEventArgs a)
        {
            // room light: robots get darker in a dark room and brighter outdoors
            var le = a.lightEstimation;
            if (le.averageBrightness.HasValue) lightK = Mathf.Clamp(le.averageBrightness.Value * 2.2f, .35f, 1.6f);
            else if (le.averageIntensityInLumens.HasValue) lightK = Mathf.Clamp(le.averageIntensityInLumens.Value / 600f, .35f, 1.6f);
            if (le.colorCorrection.HasValue && sun) { var c = le.colorCorrection.Value; sun.color = Color.Lerp(Color.white, new Color(c.r, c.g, c.b), .5f); }
            if (!cfgTried) { cfgTried = true; TryFastCamera(); }
        }

        void TryFastCamera()
        {
            if (!camMgr || camMgr.subsystem == null) { cfgTried = false; return; }
            try
            {
                using (var cfgs = camMgr.GetConfigurations(Allocator.Temp))
                {
                    if (!cfgs.IsCreated || cfgs.Length == 0) return;
                    int best = -1; int bestScore = int.MinValue;
                    for (int i = 0; i < cfgs.Length; i++)
                    {
                        var c = cfgs[i];
                        int fps = c.framerate.HasValue ? c.framerate.Value : 30;
                        int px = c.width * c.height;
                        // 60 fps first, then the size closest to 1280x720 (bigger costs CPU on small phones)
                        int score = fps * 100000 - Mathf.Abs(px - 1280 * 720) / 100;
                        if (score > bestScore) { bestScore = score; best = i; }
                    }
                    if (best >= 0) camMgr.currentConfiguration = cfgs[best];
                }
            }
            catch (System.Exception e) { Debug.Log("Torch Tag: camera config not set: " + e.Message); }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (sun) { sun.intensity = Mathf.Lerp(sun.intensity, 1.05f * lightK, dt * 2); }
            ambK = Mathf.Lerp(ambK, lightK, dt * 2);
            RenderSettings.ambientIntensity = .9f * ambK;
            RenderSettings.ambientLight = new Color(.55f, .58f, .62f) * ambK;
            if (!cam) return;

            // the lowest horizontal plane at least 50 cm under the phone is the floor; keep refining while playing
            float camY = cam.transform.position.y;
            bool found = false; float lowest = float.MaxValue; float area = 0;
            if (planes)
                foreach (var p in planes.trackables)
                {
                    if (p.alignment != PlaneAlignment.HorizontalUp || p.trackingState == TrackingState.None) continue;
                    float y = p.center.y;
                    if (y > camY - .5f) continue;
                    float a = p.size.x * p.size.y;
                    if (a < .08f) continue;
                    if (y < lowest - .05f || (Mathf.Abs(y - lowest) < .05f && a > area)) { lowest = y; area = a; found = true; }
                }

            if (Scanning)
            {
                ScanTime += dt;
                Hint = ScanTime < 2.5f ? "POINT AT THE FLOOR" : "MOVE THE PHONE SLOWLY";
                if (found && (area > .25f || ScanTime > 2.5f)) { SetFloor(lowest, false); }
                else if (ScanTime > 9) SetFloor(camY - 1.45f, true);          // no floor found: assume standing height
            }
            else if (Ready && found && (Fallback || Mathf.Abs(lowest - Y) > .04f))
            {
                // a better floor appeared: move to it smoothly
                Fallback = false;
                Y = Mathf.Lerp(Y, lowest, dt * 2);
                floorCol.position = new Vector3(cam.transform.position.x, Y, cam.transform.position.z);
            }
            if (Ready) { var fp = floorCol.position; floorCol.position = new Vector3(cam.transform.position.x, Y, cam.transform.position.z); }
        }

        void SetFloor(float y, bool fallback)
        {
            Y = y; Ready = true; Fallback = fallback;
            floorCol.gameObject.SetActive(true);
            floorCol.position = new Vector3(cam.transform.position.x, Y, cam.transform.position.z);
        }

        public float ScanProgress => Ready ? 1 : Mathf.Clamp01(ScanTime / 9f);
    }
}
