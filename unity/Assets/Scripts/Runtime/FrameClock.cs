// The exact moment the picture on the screen was taken, on this phone's NetClock. ARCore stamps each camera frame with
// the sensor's clock; Android has two of those (with and without sleep time), so the one that makes the picture
// 0-250 ms old is the right one. Also remembers where the camera was for the last pictures.
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace TorchTag
{
    [DefaultExecutionOrder(-20000)]                 // after ARCore and the camera pose, before the game
    public class FrameClock : MonoBehaviour
    {
        public static FrameClock I;
        public double T { get; private set; }       // when the picture on screen was taken (NetClock seconds)
        public float Age { get; private set; } = .07f;
        public bool IsNew { get; private set; }     // a new camera picture this frame
        public bool Exact { get; private set; }
        ARCameraManager cam; Transform eye;
        long ns, seenNs; double baseOff; int which = -1; float calAt = -99; public double Boot { get; private set; }       // the phone's clock since it was switched on, against the NetClock: the sensors use it
        struct P { public double t; public Vector3 p; public Quaternion q; }
        readonly P[] past = new P[24]; int pw;

        public void Init(ARCameraManager c, Camera e) { I = this; cam = c; eye = e.transform; if (cam) cam.frameReceived += OnFrame; T = Net.NetClock.Now - Age; }
        void OnDestroy() { if (cam) cam.frameReceived -= OnFrame; }
        void OnFrame(ARCameraFrameEventArgs a) { if (a.timestampNs.HasValue) ns = a.timestampNs.Value; }

        // a sensor time (seconds) on the NetClock
        public double ToNet(double sensor) => sensor - baseOff;

        void Update()
        {
            double now = Net.NetClock.Now;
            IsNew = ns != 0 && ns != seenNs;
            if (IsNew)
            {
                seenNs = ns;
                if (which < 0 || Time.unscaledTime - calAt > 8) Calibrate(now, ns * 1e-9);
            }
            if (which >= 0)
            {
                double t = ns * 1e-9 - baseOff; float age = (float)(now - t);
                if (IsNew) Age = Mathf.Lerp(Age, Mathf.Clamp(age, 0, .3f), .1f);
                T = age < .5f ? t : now - Age; Exact = true;
            }
            else { T = now - Age; IsNew = true; Exact = false; }        // no usable stamps: a typical phone shows a 70 ms old picture
            if (IsNew && eye) { past[pw] = new P { t = T, p = eye.position, q = eye.rotation }; pw = (pw + 1) % past.Length; }
        }

        void Calibrate(double now, double stamp)
        {
            calAt = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                double boot, mono;
                using (var sc = new AndroidJavaClass("android.os.SystemClock")) boot = sc.CallStatic<long>("elapsedRealtimeNanos") * 1e-9 - Net.NetClock.Now;
                using (var sy = new AndroidJavaClass("java.lang.System")) mono = sy.CallStatic<long>("nanoTime") * 1e-9 - Net.NetClock.Now;
                Boot = boot; double ab = now - (stamp - boot), am = now - (stamp - mono);
                bool okB = ab > -.005 && ab < .25, okM = am > -.005 && am < .25;
                if (okB) { which = 0; baseOff = boot; } else if (okM) { which = 1; baseOff = mono; } else which = -1;
                if (which < 0) Debug.Log("Room Wars: camera clock unknown (" + ab.ToString("0.000") + ", " + am.ToString("0.000") + ")");
            }
            catch (System.Exception e) { which = -1; Debug.Log("Room Wars: camera clock: " + e.Message); }
#endif
        }

#if UNITY_EDITOR
        // for the build's own check: a picture of this moment, taken from here
        public void CheckSet(double t, Vector3 p, Quaternion q) { T = t; IsNew = Exact = true; past[pw] = new P { t = t, p = p, q = q }; pw = (pw + 1) % past.Length; }
#endif
        // where the camera was when the picture of moment t was taken
        public bool PoseAt(double t, out Vector3 p, out Quaternion q)
        {
            p = Vector3.zero; q = Quaternion.identity; double best = .02;
            for (int i = 0; i < past.Length; i++)
            {
                double d = System.Math.Abs(past[i].t - t);
                if (past[i].t > 0 && d < best) { best = d; p = past[i].p; q = past[i].q; }
            }
            return best < .02;
        }
    }
}
