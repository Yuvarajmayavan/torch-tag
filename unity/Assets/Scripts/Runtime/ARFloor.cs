// Finds the real floor with ARCore (lowest horizontal plane under the phone), tells where a shot at the room lands,
// matches scene light to the room, and asks ARCore for a 60 fps camera when the phone has one.
// 0.2: the room's real light (direction, colour, ambient) lights the robots, an invisible floor catches their shadows,
// real objects hide robots behind them (ARCore Depth), and walls are measured so robots appear inside the room.
using System.Collections.Generic;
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
        public AROcclusionManager occlusion;
        public Material shadowMat;
        public float Y { get; private set; }
        public bool Ready { get; private set; }
        public bool Fallback { get; private set; }
        public float ScanTime { get; private set; }
        public bool Scanning { get; private set; }
        public string Hint { get; private set; } = "";
        bool cfgTried;
        float lightK = 1, ambK = 1;
        bool hdr;                                   // ARCore gave us the room's light direction and ambient
        Vector3 lightDir = new Vector3(.4f, -1f, .3f);
        Color lightCol = Color.white;
        Transform shadowPlane; MeshRenderer shadowR;
        ARRaycastManager rays;
        static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        public bool RealWorld { get; private set; } = true; public bool DepthSeen { get; private set; }       // the phone really gave depth
        public bool Shadows { get; private set; } = true;

        void Awake()
        {
            if (shadowMat)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sp.GetComponent<Collider>());
                sp.name = "shadowCatcher"; sp.transform.rotation = Quaternion.Euler(90, 0, 0); sp.transform.localScale = new Vector3(40, 40, 1);
                shadowR = sp.GetComponent<MeshRenderer>(); shadowR.sharedMaterial = shadowMat;
                shadowR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; shadowR.receiveShadows = true;   // casting keeps it in the depth texture
                shadowR.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; shadowR.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                shadowPlane = sp.transform; sp.SetActive(false);
            }
            rays = FindObjectOfType<ARRaycastManager>();
            RealWorld = PlayerPrefs.GetInt("tt-real", 1) == 1;
            Shadows = PlayerPrefs.GetInt("tt-shadows", 1) == 1;
            ApplyRealWorld();
            ApplyShadows();
        }

        /* ---------- settings ---------- */
        public void SetRealWorld(bool on) { RealWorld = on; PlayerPrefs.SetInt("tt-real", on ? 1 : 0); ApplyRealWorld(); }
        public void SetShadows(bool on) { Shadows = on; PlayerPrefs.SetInt("tt-shadows", on ? 1 : 0); ApplyShadows(); }
        int quality;
        public void SetQuality(int q) { quality = q; ApplyRealWorld(); ApplyShadows(); }
        void ApplyRealWorld()
        {
            if (!occlusion) return;
            bool on = RealWorld && !AutoSmooth.NoDepth;            // measuring how far everything is keeps a weak phone busy all the time
            occlusion.requestedEnvironmentDepthMode = on ? (quality == 2 ? EnvironmentDepthMode.Medium : EnvironmentDepthMode.Fastest) : EnvironmentDepthMode.Disabled;
            occlusion.requestedOcclusionPreferenceMode = on ? OcclusionPreferenceMode.PreferEnvironmentOcclusion : OcclusionPreferenceMode.NoOcclusion;
            occlusion.environmentDepthTemporalSmoothingRequested = true;
            occlusion.enabled = on;
        }
        public void ShadowsAgain() => ApplyShadows();
        // What ARCore has to work out besides the phone's place. Where the light comes from is only worth it with robots about, and on a
        // phone that has time for it: against other players nothing shows it. Otherwise only how bright the room is
        int askedFor = -1; bool askLight = true;
        public void AskFor(bool light)
        {
            int k = (light ? 1 : 0) + (AutoSmooth.NoDepth ? 2 : 0); if (k == askedFor) return; askedFor = k; askLight = light; if (!light && hdr) { hdr = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; }          // (the sun stays where it was)
            if (camMgr) camMgr.requestedLightEstimation = light ? LightEstimation.MainLightDirection | LightEstimation.MainLightIntensity | LightEstimation.AmbientSphericalHarmonics : LightEstimation.AmbientIntensity | LightEstimation.AmbientColor; ApplyRealWorld();
        }
        void ApplyShadows()
        {
            QualitySettings.shadows = Shadows && !AutoSmooth.NoShadows ? ShadowQuality.HardOnly : ShadowQuality.Disable;
            QualitySettings.shadowResolution = quality == 2 ? ShadowResolution.High : ShadowResolution.Medium;
            QualitySettings.shadowCascades = 0;
            QualitySettings.shadowDistance = 18;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            if (sun)
            {
                sun.shadows = Shadows ? LightShadows.Hard : LightShadows.None;
                sun.shadowStrength = 1; sun.shadowBias = .06f; sun.shadowNormalBias = .35f;
            }
        }

        // a real wall, door or piece of furniture between the shooter and what the shot hit (ARCore planes and depth).
        // Only called when a shot hits a player or a robot, so it costs nothing the rest of the time.
        public bool Blocked(Ray ray, float dist, out Vector3 at)
        {
            at = Vector3.zero;
            if (!rays || dist < .8f) return false; if (RealWorld && Covered(ray, dist, out at)) return true; if (RealWorld && covAt == Time.frameCount && covOk) return false;      // the depth picture knows best
            float best = float.MaxValue;
            try
            {
                if (rays.Raycast(ray, hits, TrackableType.PlaneWithinPolygon))
                    foreach (var h in hits) if (h.distance > .3f && h.distance < best && Mathf.Abs(h.pose.up.y) < .4f) best = h.distance;          // walls and doors only, never tables or beds
            }
            catch (System.Exception e) { Debug.Log("Torch Tag: cover check failed: " + e.Message); return false; }
            // the margin covers the depth noise and the target's own arms and phone held in front of them
            if (best < dist - .7f) { at = ray.origin + ray.direction * best; return true; }
            return false;
        }

        // is something at this distance hidden behind a real thing? Only if the phone's depth says so clearly, in the middle and
        // all around it. If the phone isn't sure, or doesn't really draw real things in front of robots, what you can see is
        // what you can hit
        static readonly Vector2[] Around = { Vector2.zero, new Vector2(.016f, 0), new Vector2(-.016f, 0), new Vector2(0, .03f), new Vector2(0, -.03f) }; int covAt = -1; float covFar, covMid; bool covOk; Vector2 covP;
        public bool Covered(Ray ray, float dist, out Vector3 at)
        {
            at = Vector3.zero; if (!rays || !cam || !RealWorld || dist < 1.1f || RoomKeep.Lost || !Hides) return false; var v = SteadyView.InPicture(cam, ray.origin + ray.direction * 3); if (v.z <= 0 || v.x < .02f || v.x > .98f || v.y < .04f || v.y > .96f) return false;
            // the pellets of one shot ask once
            if (covAt != Time.frameCount || (covP - (Vector2)v).sqrMagnitude > .0009f)
            {
                covAt = Time.frameCount; covP = v; covOk = true; covFar = 0; covMid = 0; try { for (int i = 0; i < Around.Length && covOk; i++) { float d = float.MaxValue; if (!rays.Raycast(new Vector2((v.x + Around[i].x) * Screen.width, (v.y + Around[i].y) * Screen.height), hits, TrackableType.Depth)) { covOk = false; break; } foreach (var h in hits) d = Mathf.Min(d, Vector3.Dot(h.pose.position - ray.origin, ray.direction)); if (d < .2f || d > 1e6f) { covOk = false; break; } if (i == 0) covMid = d; covFar = Mathf.Max(covFar, d); } } catch (System.Exception e) { covOk = false; Debug.Log("Room Wars: cover check failed: " + e.Message); }
            }
            if (covOk) DepthSeen = true; if (!covOk || covFar > dist - (.55f + dist * .07f)) return false; at = ray.origin + ray.direction * covMid; return true;
        }

        // real things are drawn in front of robots right now (the camera picture knows how far everything is)
        bool hides; float hidesAt = -9;
        bool Hides { get { if (Time.unscaledTime - hidesAt < .5f) return hides; hidesAt = Time.unscaledTime; var m = camBack && camBack.enabled ? camBack.material : null; return hides = occlusion && occlusion.enabled && m && m.IsKeywordEnabled("ARCORE_ENVIRONMENT_DEPTH_ENABLED"); } }

        // what a shot at the room hits: ARCore's flat surfaces (exact, steady) and its depth picture (everything else).
        // thing: nearer than any known surface. guess: nothing was measured right there, a wall is carried on. wild: no idea at all
        public struct Hit { public Vector3 p, n; public float d; public ARPlane plane; public bool upright, ground, thing, guess, wild; }
        public bool Surface(Ray ray, out Hit hit)
        {
            hit = default; if (!rays || RoomKeep.Lost) return false; ARPlane pl = null; Vector3 pp = Vector3.zero, pn = Vector3.up; float pd = float.MaxValue, dd = float.MaxValue; Vector3 dp = Vector3.zero, dn = Vector3.zero;
            try
            {
                if (rays.Raycast(ray, hits, TrackableType.PlaneWithinPolygon))
                    foreach (var h in hits)
                    {
                        float d = Vector3.Dot(h.pose.position - ray.origin, ray.direction); if (d < .25f || d >= pd) continue;
                        var x = planes ? planes.GetPlane(h.trackableId) : null; if (x && x.subsumedBy) x = x.subsumedBy;
                        pd = d; pl = x; pp = h.pose.position; pn = x ? x.normal : h.pose.up;
                    }
                if (cam && RealWorld && DepthRay(ray, out dp, out dn, out dd) && dn.sqrMagnitude < .5f) dn = -ray.direction;
            }
            catch (System.Exception e) { Debug.Log("Room Wars: surface check failed: " + e.Message); }
            if (pd == float.MaxValue && dd == float.MaxValue) return false;
            float near = .1f + dd * .05f;                                  // depth is rougher further away
            // the depth picture sees something clearly in front of the flat surface, or clearly through it (an open door)
            bool useDepth = pd == float.MaxValue || (dd < float.MaxValue && (dd < pd - near || (dd > pd + near * 2.5f && dd < 6)));
            if (useDepth) { if (Vector3.Dot(dn, ray.direction) > -.1f) dn = -ray.direction; hit.p = dp; hit.n = Vector3.Slerp(-ray.direction, dn, .8f).normalized; hit.d = dd; hit.thing = true; hit.ground = dn.y > .8f && dp.y < Y + .12f; hit.upright = Mathf.Abs(dn.y) < .4f; }
            else { if (Vector3.Dot(pn, ray.direction) > 0) pn = -pn; hit.p = pp; hit.n = pn; hit.d = pd; hit.plane = pl; hit.upright = Mathf.Abs(pn.y) < .4f; hit.ground = pn.y > .8f && pp.y < Y + .15f; }
            return true;
        }

        // Where a shot lands when nothing was measured in that very direction (a blank white wall, glass, a dark corner): walls and
        // the ceiling go on beyond the part the phone has seen, and so does the floor. A shot always lands somewhere
        struct Spot { public Vector3 p, n; public float t; } readonly Spot[] spots = new Spot[40]; int spotN; float spotAt, roomFar = 3;
        void Keep(Hit h) { if (h.ground || h.guess || h.d < .7f) return; spots[spotN] = new Spot { p = h.p, n = h.n, t = Time.unscaledTime }; spotN = (spotN + 1) % spots.Length; if (h.upright) roomFar = Mathf.Lerp(roomFar, Mathf.Clamp(h.d, 1.2f, 7), .25f); }
        public Hit Beyond(Ray ray)
        {
            Vector3 o = ray.origin, r = ray.direction, n = Vector3.zero; float best = 9.5f, near = .7f; ARPlane on = null; bool sure = false, any = false;
            // measured a moment ago, right beside it
            foreach (var s in spots) { if (s.t <= 0 || Time.unscaledTime - s.t > 60) continue; float k = Vector3.Dot(r, s.n); if (k > -.12f) continue; float d = Vector3.Dot(s.p - o, s.n) / k; if (d < .4f || d > 9.5f) continue; float off = (o + r * d - s.p).magnitude; if (off < near) { near = off; best = d; n = s.n; any = sure = true; } }
            if (!any && planes) foreach (var p in planes.trackables)
            {
                if (p.subsumedBy || p.trackingState == TrackingState.None) continue; var pn = p.normal; if (Mathf.Abs(pn.y) >= .4f && pn.y > 0) continue;            // a table ends where it ends
                float k = Vector3.Dot(r, pn); if (k > -.1f) continue; float d = Vector3.Dot(p.center - o, pn) / k; if (d < .4f || d >= best) continue;
                // the further from the part that was really seen, the less it says
                var l = p.transform.InverseTransformPoint(o + r * d); var c = p.centerInPlaneSpace; var e = p.extents; if (Mathf.Max(Mathf.Abs(l.x - c.x) - e.x, Mathf.Abs(l.z - c.y) - e.y) > .7f + 1.6f * Mathf.Max(e.x, e.y)) continue;
                best = d; n = pn; on = p; any = sure = true;
            }
            if (!any) { near = 9; foreach (var s in spots) { if (s.t <= 0 || Time.unscaledTime - s.t > 90) continue; float k = Vector3.Dot(r, s.n); if (k > -.2f) continue; float d = Vector3.Dot(s.p - o, s.n) / k; if (d < .8f || d > 8) continue; float off = (o + r * d - s.p).magnitude; if (off < near && off < .6f + d * .6f) { near = off; best = d; n = s.n; any = true; } } }
            // nothing at all: a wall as far away as walls here usually are, or a ceiling
            bool wild = !any; if (wild) { var f = new Vector3(r.x, 0, r.z); float m = f.magnitude; n = m > .2f ? -f / m : -r; best = Mathf.Min(roomFar / Mathf.Max(.35f, m), 7); if (Ready && r.y > .3f) { float d = (Y + 2.8f - o.y) / r.y; if (d > .3f && d < best) { best = d; n = Vector3.down; } } }
            bool ground = false; if (Ready && r.y < -.02f) { float d = (Y - o.y) / r.y; if (d > .15f && d <= best) { best = d; n = Vector3.up; on = null; ground = true; sure = !Fallback; wild = false; } }
            return new Hit { p = o + r * best, n = n, d = best, plane = on, upright = Mathf.Abs(n.y) < .4f, ground = ground, guess = !sure, wild = wild };
        }
        // the room is looked at twice a second while you play, so the walls are known before the first shot
        void Look() { if (!Ready || Scanning || !cam || Time.unscaledTime - spotAt < .5f || RoomKeep.Lost || Film.On) return; spotAt = Time.unscaledTime; if (People.I && People.I.Aimed != null) return; if (Surface(new Ray(cam.transform.position, cam.transform.forward), out var h)) Keep(h); }
        bool DepthRay(Ray ray, out Vector3 p, out Vector3 n, out float d)
        {
            p = n = Vector3.zero; d = float.MaxValue;
            var sp = Dots(ray.origin + ray.direction * 3);
            if (sp.z <= 0 || sp.x <= 0 || sp.y <= 0 || sp.x >= Screen.width || sp.y >= Screen.height || !rays.Raycast(new Vector2(sp.x, sp.y), hits, TrackableType.Depth)) return false;
            foreach (var h in hits) { float x = Vector3.Dot(h.pose.position - ray.origin, ray.direction); if (x > .25f && x < d) { d = x; p = ray.origin + ray.direction * x; n = h.pose.up; } }
            return d < float.MaxValue;
        }
        // where a place lies in the camera's own picture, in dots of the screen
        Vector3 Dots(Vector3 at) { var v = SteadyView.InPicture(cam, at); return new Vector3(v.x * Screen.width, v.y * Screen.height, v.z); }
        // the phone's depth in a direction, 0 if it has none
        public float DepthAt(Vector3 from, Vector3 dir)
        {
            if (!rays || !cam || !RealWorld) return 0;
            try { return DepthRay(new Ray(from, dir), out _, out _, out float d) ? d : 0; } catch { return 0; }
        }

        // how far the room goes in a flat direction from the eye (walls and furniture from ARCore planes and depth);
        // float.MaxValue when nothing is known (outdoors, or the room has not been seen yet)
        public float RoomDistance(Vector3 eye, Vector3 dir)
        {
            float best = float.MaxValue;
            if (!rays || dir.sqrMagnitude < 1e-4f) return best;
            dir.y = 0; dir.Normalize();
            try
            {
                if (rays.Raycast(new Ray(eye, dir), hits, TrackableType.PlaneWithinPolygon))
                    foreach (var h in hits) { var d = h.pose.position - eye; d.y = 0; if (h.distance > .3f) best = Mathf.Min(best, d.magnitude); }
                // depth hit along the same flat line, when it is on screen
                if (cam && RealWorld)
                {
                    var sp = Dots(eye + dir * 3);
                    if (sp.z > 0 && sp.x > 0 && sp.y > 0 && sp.x < Screen.width && sp.y < Screen.height &&
                        rays.Raycast(new Vector2(sp.x, sp.y), hits, TrackableType.Depth))
                        foreach (var h in hits) { var d = h.pose.position - eye; d.y = 0; if (d.magnitude > .5f) best = Mathf.Min(best, d.magnitude); }
                }
            }
            catch (System.Exception e) { Debug.Log("Torch Tag: room raycast failed: " + e.Message); }
            return best;
        }

        void OnEnable()
        {
            if (camMgr) camMgr.frameReceived += OnFrame;
            if (session) session.matchFrameRateRequested = false;      // don't lock the game to the camera's 30 fps
            if (planes) planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
        }
        void OnDisable() { if (camMgr) camMgr.frameReceived -= OnFrame; }

        // the phone camera runs only inside the game. Off: ARCore is paused and the camera (and its green dot) goes off.
        // Every start needs a fresh look at the floor, because the phone may have moved a long way in between
        public bool CamOn => camOn; bool camOn; float camOnAt; bool camLive;            // camLive: pictures are arriving
        ARCameraBackground camBack;
        public void SetCamera(bool on)
        {
            if (camOn == on || !session) return; if (SelfTest.On) { camOn = on; if (!on) Ready = Fallback = Scanning = false; return; }          // (a pretended phone has no camera and no Google AR)
            camOn = on; camOnAt = Time.unscaledTime; camLive = false;
            if (!camBack && camMgr) camBack = camMgr.GetComponent<ARCameraBackground>();
            if (on) SteadyView.Dress(camBack); if (camBack) camBack.enabled = on;               // so the last picture of the old game never flashes up
            session.enabled = on;
            if (on) return;
            Ready = false; Fallback = false; Scanning = false;
            // back to plain light: the home gun must not stay dark because the last room was
            hdr = false; lightK = 1; lightCol = Color.white; lightDir = new Vector3(.4f, -1f, .3f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        }

        public void BeginScan()
        {
            SetCamera(true);
            Ready = false; Fallback = false; ScanTime = 0; Scanning = true; for (int i = 0; i < spots.Length; i++) spots[i].t = 0; roomFar = 3;
            if (planes) planes.enabled = true;
        }
#if UNITY_EDITOR
        public void CheckFloor(float y) => SetFloor(y, false); public void CheckPlane(bool on) { if (shadowPlane) shadowPlane.gameObject.SetActive(on); }
#endif
        public void EndScan() { Scanning = false; }

        void OnFrame(ARCameraFrameEventArgs a)
        {
            camLive = camOn;
            // room light: robots get darker in a dark room and brighter outdoors
            var le = a.lightEstimation;
            if (le.averageBrightness.HasValue) lightK = Mathf.Clamp(le.averageBrightness.Value * 2.2f, .35f, 1.6f);
            else if (le.averageIntensityInLumens.HasValue) lightK = Mathf.Clamp(le.averageIntensityInLumens.Value / 600f, .35f, 1.6f);
            if (le.colorCorrection.HasValue && sun) { var c = le.colorCorrection.Value; sun.color = Color.Lerp(Color.white, new Color(c.r, c.g, c.b), .5f); }
            if (askLight && le.mainLightDirection.HasValue)
            {
                var d = le.mainLightDirection.Value;
                d.y = Mathf.Min(d.y, -.45f);                           // never a light from below or flat along the floor
                if (d.sqrMagnitude > 1e-4f) lightDir = d.normalized;
                hdr = true;
            }
            if (le.mainLightColor.HasValue)
            {
                var c = le.mainLightColor.Value; float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (m > 1e-4f) { lightCol = new Color(c.r / m, c.g / m, c.b / m); lightK = Mathf.Clamp(m * 1.2f, .45f, 1.6f); }
            }
            if (le.averageMainLightBrightness.HasValue) lightK = Mathf.Clamp(le.averageMainLightBrightness.Value * 2.2f, .45f, 1.6f);
            if (askLight && le.ambientSphericalHarmonics.HasValue && !Film.On)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientProbe = RoomShade.Night > 0 ? le.ambientSphericalHarmonics.Value * (1 - .60f * RoomShade.Night) : le.ambientSphericalHarmonics.Value;
                hdr = true;
            }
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
            if (sun)
            {
                float dark = 1 - .60f * RoomShade.Night; sun.intensity = Mathf.Lerp(sun.intensity, 1.05f * lightK * dark, dt * (RoomShade.Night > 0 ? 6 : 2));
                if (hdr)
                {
                    sun.transform.rotation = Quaternion.Slerp(sun.transform.rotation, Quaternion.LookRotation(lightDir), dt * 3);
                    sun.color = Color.Lerp(sun.color, lightCol, dt * 3);
                }
            }
            ambK = Mathf.Lerp(ambK, lightK, dt * 2); if (Fx.I) Fx.I.RoomLight(ambK);
            if (!hdr && !Film.On)          // (a film has its own light)
            {
                float dark = 1 - .60f * RoomShade.Night; RenderSettings.ambientIntensity = .9f * ambK * dark; RenderSettings.ambientLight = new Color(.55f, .58f, .62f) * (ambK * dark);
            }
            if (shadowPlane && cam)
            {
                bool show = Ready && Shadows && QualitySettings.shadows != ShadowQuality.Disable;       // (it would be drawn over the whole floor for nothing)
                if (shadowPlane.gameObject.activeSelf != show) shadowPlane.gameObject.SetActive(show);
                if (show) shadowPlane.position = new Vector3(cam.transform.position.x, Y + .002f, cam.transform.position.z);
            }
            if (!cam) return;

            // the lowest horizontal plane at least 50 cm under the phone is the floor; keep refining while playing
            float camY = cam.transform.position.y;
            bool found = false; float lowest = float.MaxValue; float area = 0;
            if (planes)
                foreach (var p in planes.trackables)
                {
                    if (p.alignment != PlaneAlignment.HorizontalUp || p.trackingState == TrackingState.None) continue;
                    if (Scanning && (p.trackingState != TrackingState.Tracking || ARSession.state != ARSessionState.SessionTracking)) continue;   // left over from the last game, not seen again yet
                    float y = p.center.y;
                    if (y > camY - .5f || y < camY - 2.3f) continue;           // a shiny floor mirrors the room: the mirror image is no deeper floor
                    float a = p.size.x * p.size.y;
                    if (a < .08f) continue;
                    if (y < lowest - .05f || (Mathf.Abs(y - lowest) < .05f && a > area)) { lowest = y; area = a; found = true; }
                }

            if (Scanning)
            {
                if (!camLive)
                {
                    // the camera needs a moment to start (the first time Android also asks for permission)
                    Hint = ARSession.state == ARSessionState.NeedsInstall || ARSession.state == ARSessionState.Installing ? "GOOGLE AR IS NEEDED TO PLAY" : Time.unscaledTime - camOnAt < 5 ? "STARTING CAMERA" : "ALLOW THE CAMERA TO PLAY";
                    return;
                }
                ScanTime += dt;
                Hint = ScanTime < 2.5f ? "POINT AT THE FLOOR" : "MOVE THE PHONE SLOWLY";
                if (found && (area > .25f || ScanTime > 2.5f)) { SetFloor(lowest, false); }
                else if (ScanTime > 9) SetFloor(camY - 1.45f, true);          // no floor found: assume standing height
            }
            else if (Ready && found && (Fallback || Mathf.Abs(lowest - Y) > .04f && area > .25f) && !RoomKeep.Lost)
            {
                // a better floor appeared, and it stays: move to it smoothly
                if (Mathf.Abs(lowest - newY) > .07f) { newY = lowest; newT = 0; } newT += dt; if (newT > (Fallback ? .5f : 1.5f)) { Y = Mathf.Lerp(Y, lowest, dt * 2); if (Mathf.Abs(Y - lowest) < .05f || !Fallback) Fallback = false; }
            }
            else newT = 0;
            Look();
        }
        float newY = -99, newT;

        void SetFloor(float y, bool fallback)
        {
            Y = y; Ready = true; Fallback = fallback; newY = y; newT = 0;
        }

        // for the check on a pretended phone, which has no room
        public void Pretend() => SetFloor((cam ? cam.transform.position.y : 0) - 1.45f, false);

        public float ScanProgress => Ready ? 1 : Mathf.Clamp01(ScanTime / 9f);
    }
}
