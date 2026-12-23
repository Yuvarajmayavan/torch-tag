// Puts the steady view (Turns.cs) on the screen: reads the phone's turn sensor, turns the virtual camera with it between two camera
// pictures, and has the camera picture drawn turned by just as much (RWCamera.shader), so robots stay glued to the room.
// It switches itself on only when the sensor and ARCore agree, and the first time on a phone it compares its picture with ARCore's
// own: if they are not the same, ARCore's shader is used as before.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.SpatialTracking;
using UnityEngine.XR.ARFoundation;

namespace TorchTag
{
    // Android's turn sensor, about 200 values a second, each with the moment it was measured. A thread of its own waits for them
    static class TurnSensor
    {
        public struct Value { public long ns; public Vector3 w; }              // the phone's clock (time since it was switched on); radians a second around the phone's own axes (upright: right, up, towards you)
        static readonly Value[] box = new Value[256]; static int put, took; static readonly object key = new object(); static Thread th;
        public static volatile bool Want; public static volatile string Error; public static volatile int Heard; public static long Last;
        public static bool Take(out Value v) { lock (key) { v = default; if (took == put) return false; v = box[took & 255]; took++; return true; } }
        static void Put(Value v) { lock (key) { box[put & 255] = v; put++; if (put - took > 256) took = put - 256; } }
        public static void Run()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (th != null) return; name = Application.identifier; th = new Thread(Work) { IsBackground = true, Name = "rw-turns" }; th.Start();
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        static string name; const string A = "android";
        [DllImport(A)] static extern IntPtr ASensorManager_getInstanceForPackage([MarshalAs(UnmanagedType.LPStr)] string app);
        [DllImport(A)] static extern IntPtr ASensorManager_getInstance();
        [DllImport(A)] static extern IntPtr ASensorManager_getDefaultSensor(IntPtr m, int type);
        [DllImport(A)] static extern IntPtr ASensorManager_createEventQueue(IntPtr m, IntPtr looper, int ident, IntPtr call, IntPtr data);
        [DllImport(A)] static extern int ASensorEventQueue_enableSensor(IntPtr q, IntPtr s);
        [DllImport(A)] static extern int ASensorEventQueue_disableSensor(IntPtr q, IntPtr s);
        [DllImport(A)] static extern int ASensorEventQueue_setEventRate(IntPtr q, IntPtr s, int us);
        [DllImport(A)] static extern IntPtr ASensorEventQueue_getEvents(IntPtr q, IntPtr to, UIntPtr n);
        [DllImport(A)] static extern IntPtr ALooper_prepare(int how);
        [DllImport(A)] static extern int ALooper_pollOnce(int ms, IntPtr fd, IntPtr what, IntPtr data);
        static float F(IntPtr p, int at) => BitConverter.Int32BitsToSingle(Marshal.ReadInt32(p, at));
        static void Work()
        {
            try
            {
                IntPtr m; try { m = ASensorManager_getInstanceForPackage(name); } catch (EntryPointNotFoundException) { m = ASensorManager_getInstance(); }
                const int Gyroscope = 4, One = 104, Many = 16; var s = m == IntPtr.Zero ? m : ASensorManager_getDefaultSensor(m, Gyroscope); if (s == IntPtr.Zero) { Error = "no turn sensor"; return; }
                var looper = ALooper_prepare(1); var q = ASensorManager_createEventQueue(m, looper, 3, IntPtr.Zero, IntPtr.Zero); if (q == IntPtr.Zero) { Error = "no queue"; return; }
                var ev = Marshal.AllocHGlobal(One * Many); bool on = false; int bad = 0;
                while (true)
                {
                    if (Want != on) { if (Want) { if (ASensorEventQueue_enableSensor(q, s) < 0) { Error = "sensor refused"; return; } ASensorEventQueue_setEventRate(q, s, 5000); } else ASensorEventQueue_disableSensor(q, s); on = Want; }
                    if (!on) { Thread.Sleep(120); continue; }
                    if (ALooper_pollOnce(100, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) == -4) { if (++bad > 20) { Error = "waiting failed"; return; } Thread.Sleep(20); continue; }
                    long n; while ((n = (long)ASensorEventQueue_getEvents(q, ev, (UIntPtr)Many)) > 0) for (int i = 0; i < n; i++) { var p = ev + i * One; if (Marshal.ReadInt32(p, 8) != Gyroscope) continue; Put(new Value { ns = Marshal.ReadInt64(p, 16), w = new Vector3(F(p, 24), F(p, 28), F(p, 32)) }); Last = Marshal.ReadInt64(p, 16); Heard++; }
                }
            }
            catch (Exception e) { Error = e.GetType().Name + ": " + e.Message; }
        }
#endif
    }

    [DefaultExecutionOrder(-19000)]                 // after ARCore's pose, the room keeper and the picture clock, before the game
    public class SteadyView : MonoBehaviour
    {
        static SteadyView I; Game g; Camera cam; Transform tr; ARCameraManager mgr; Material mat, own; readonly Steady s = new Steady(); bool live, picture, lens; Quaternion raw = Quaternion.identity, given = Quaternion.identity; Matrix4x4 rawP, mine; ScreenOrientation side; int pics, tried; string said = ""; int heard0; float heardAt, rate;
        static readonly int TurnId = Shader.PropertyToID("_RWTurn"), ShowId = Shader.PropertyToID("_UnityDisplayTransform"), PictureId = Shader.PropertyToID("_MainTex"); const string Learned = "rw-turn2", Fine = "rw-cam-fine", Bad = "rw-cam-bad";

        public static void Make(Game game)
        {
            if (I) return; var sh = Shader.Find("RoomWars/Camera"); I = game.gameObject.AddComponent<SteadyView>(); I.g = game; I.cam = game.Cam; I.tr = I.cam.transform; I.mgr = I.cam.GetComponent<ARCameraManager>(); if (Application.isEditor) return;
            if (!sh || !sh.isSupported) { I.said = "no shader"; return; } if (PlayerPrefs.GetString(Bad, "") == Application.version) { I.said = "not on this phone"; return; } if (!SystemInfo.supportsGyroscope) { I.said = "no turn sensor"; return; }
            I.mat = new Material(sh); I.mat.SetMatrix(TurnId, Matrix4x4.identity); I.mat.SetMatrix(ShowId, Matrix4x4.identity); TurnSensor.Run(); int k = PlayerPrefs.GetInt(Learned, -1); if (k >= 0) I.s.Remember(k / 1000, (k % 1000 - 500) * .0001f);
            // its second reading, just before the picture is drawn, would undo the turn
            var d = I.cam.GetComponent<TrackedPoseDriver>(); if (d) d.updateType = TrackedPoseDriver.UpdateType.Update;
        }
        void OnEnable() { if (mgr) mgr.frameReceived += OnFrame; }
        void OnDestroy() { TurnSensor.Want = false; if (mgr) mgr.frameReceived -= OnFrame; if (mat) Destroy(mat); if (I == this) I = null; }
        void OnApplicationPause(bool p) { if (p) { TurnSensor.Want = false; s.Again(); } }

        // the sensor alone, for the check on a pretended phone
        static bool listen; public static void Listen(bool on) { listen = on; TurnSensor.Run(); TurnSensor.Want = on; }
        // the camera is about to start: our shader draws its picture. (No texture yet: what is there now belongs to the last game)
        public static void Dress(ARCameraBackground b) { if (!I || !b) return; bool use = I.mat && Settings.Steady; if (use) I.mat.SetTexture(PictureId, null); b.customMaterial = use ? I.mat : null; b.useCustomMaterial = use; I.picture = use; I.pics = 0; I.s.Again(); if (I.mgr) { I.mgr.frameReceived -= I.OnFrame; I.mgr.frameReceived += I.OnFrame; } }
        // switched on in the middle of a game
        public static void Switched() { if (!I || !I.mat || I.picture || !Settings.Steady || !I.g.floor.CamOn) return; var b = I.cam.GetComponent<ARCameraBackground>(); if (!b) return; b.enabled = false; Dress(b); b.enabled = true; }
        ARCameraFrameEventArgs last; bool haveLast; void OnFrame(ARCameraFrameEventArgs a) { pics++; lens = true; if (tried == 0) { last = a; haveLast = true; } }

        void Update()
        {
            TT.Step("ARCore"); if (!mat) return; bool want = g.floor.CamOn && picture; TurnSensor.Want = want || listen; if (!want) { if (live) Stop(); return; }
            // what the sensor said since the last frame
            var fc = FrameClock.I; if (!fc) return; var o = Screen.orientation; if (o != side) { side = o; s.Again(); } float k = o == ScreenOrientation.LandscapeRight ? -1 : 1; while (TurnSensor.Take(out var v)) if (fc.Boot != 0) s.turns.Feel(v.ns * 1e-9 - fc.Boot, new Vector3(v.w.y * k, -v.w.x * k, v.w.z));
            double now = Net.NetClock.Now; if (Time.unscaledTime - heardAt > 1) { rate = (TurnSensor.Heard - heard0) / (Time.unscaledTime - heardAt); heard0 = TurnSensor.Heard; heardAt = Time.unscaledTime; }
            // ARCore sets the lens anew with every picture
            if (lens || !live) { lens = false; rawP = cam.projectionMatrix; } var r = tr.localRotation; if (!live || !Same(r, given)) raw = r; live = true;      // (unless nobody has said anything new: then it is still what was put there in the last frame)
            if (fc.IsNew && fc.Exact) s.Picture(fc.T, raw, now, ARSession.state == ARSessionState.SessionTracking && !RoomKeep.Lost);
            s.Frame(now, Settings.Steady, out var view, out var turn); tr.localRotation = given = view; float zoom = 1 + (Steady.Zoom - 1) * s.On; mine = Closer(rawP, zoom); cam.projectionMatrix = mine; mat.SetMatrix(TurnId, Turned(rawP, zoom, turn)); most = Mathf.Max(most, s.Turned); if (tried == 0 && haveLast && pics > 8 && !g.Fighting) Compare();
        }
        void Stop()
        {
            live = false; tr.localRotation = raw; if (g.floor.CamOn) cam.projectionMatrix = rawP; mat.SetMatrix(TurnId, Matrix4x4.identity); if (s.Good && s.Seen > 12 && s.Quart >= 0) PlayerPrefs.SetInt(Learned, s.Quart * 1000 + Mathf.RoundToInt((float)s.Lag * 10000) + 500); s.Again();
        }

        static bool Same(Quaternion a, Quaternion b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) + Mathf.Abs(a.z - b.z) + Mathf.Abs(a.w - b.w) < 1e-7f;
        static Matrix4x4 Closer(Matrix4x4 p, float z) { for (int i = 0; i < 4; i++) { p[0, i] *= z; p[1, i] *= z; } return p; }
        // From a place on the screen (0..1, drawn z times closer, the view turned) to the place in the camera's picture (0..1, times the third number)
        public static Matrix4x4 Turned(Matrix4x4 p, float z, Quaternion turn)
        {
            var b = Matrix4x4.identity; b.m00 = 2 / (z * p.m00); b.m02 = (p.m02 - 1 / z) / p.m00; b.m11 = 2 / (z * p.m11); b.m12 = (p.m12 - 1 / z) / p.m11;
            var a = Matrix4x4.identity; a.m00 = .5f * p.m00; a.m02 = .5f * (1 - p.m02); a.m11 = .5f * p.m11; a.m12 = .5f * (1 - p.m12); return a * Matrix4x4.Rotate(turn) * b;
        }

        // which way the phone looked when the picture on the screen was taken (ARCore's own word)
        public static Quaternion Taken(Transform cam) => I && I.live ? (cam.parent ? cam.parent.rotation * I.raw : I.raw) : cam.rotation;
        // where a place in the room lies in the camera's own picture (0..1): that is what ARCore's depth has to be asked for
        public static Vector3 InPicture(Camera cam, Vector3 at)
        {
            if (!I || !I.live) return cam.WorldToViewportPoint(at); var l = Quaternion.Inverse(Taken(cam.transform)) * (at - cam.transform.position); var p = I.rawP; return l.z < 1e-4f ? new Vector3(0, 0, l.z) : new Vector3((p.m00 * l.x / l.z - p.m02 + 1) * .5f, (p.m11 * l.y / l.z - p.m12 + 1) * .5f, l.z);
        }
        // the way the crosshair points on the turned screen
        public static bool Ahead(out Vector3 dir) { dir = Vector3.forward; if (!I || !I.live) return false; var p = I.mine; dir = I.tr.rotation * new Vector3(p.m02 / p.m00, p.m12 / p.m11, 1).normalized; return true; }
        // how far the phone turned between two moments, by the sensor alone (when ARCore has lost the room)
        public static bool Knows => I && I.live && I.s.Good; public static bool Between(double a, double b, out Quaternion d) { d = Quaternion.identity; return Knows && I.s.Between(a, b, out d); }

        // the first time on a phone: does our shader draw the same picture as ARCore's own? (drivers differ, and a black room would be the end of the game)
        void Compare()
        {
            tried = 1; if (PlayerPrefs.GetString(Fine, "") == Application.version) { haveLast = false; last = default; return; }
            try
            {
                own = mgr.cameraMaterial; if (!own || own == mat) return; for (int i = 0; i < last.textures.Count; i++) own.SetTexture(last.propertyNameIds[i], last.textures[i]); if (last.displayMatrix.HasValue) own.SetMatrix(ShowId, last.displayMatrix.Value);
                var turn = mat.GetMatrix(TurnId); mat.SetMatrix(TurnId, Matrix4x4.identity); var a = Look(own); var b = Look(mat); mat.SetMatrix(TurnId, turn); float off = 0, light = 0; for (int i = 0; i < a.Length; i++) { off += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b); light += a[i].r + a[i].g + a[i].b; } off /= a.Length * 3; light /= a.Length * 3;
                if (light < 6 && off < 6) { tried = 0; pics = -60; return; }            // too dark to tell: later
                if (off < 14) { PlayerPrefs.SetString(Fine, Application.version); said = "same picture (" + off.ToString("0.0") + ")"; }
                else { said = "other picture (" + off.ToString("0") + ")"; PlayerPrefs.SetString(Bad, Application.version); PlayerPrefs.Save(); Debug.Log("Room Wars: steady view off, the camera picture looks different: " + off.ToString("0.0")); TurnSensor.Want = false; Stop(); Destroy(mat); mat = null; var bk = cam.GetComponent<ARCameraBackground>(); if (bk) { bk.enabled = false; bk.useCustomMaterial = false; bk.customMaterial = null; bk.enabled = true; } picture = false; }
            }
            catch (Exception e) { said = e.GetType().Name; Debug.Log("Room Wars: camera picture not compared: " + e.Message); }
            finally { if (tried == 1) { haveLast = false; last = default; } }
        }
        static Color32[] Look(Material m)
        {
            const int W = 48, H = 24; var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32); var was = RenderTexture.active; Graphics.Blit(null, rt, m); RenderTexture.active = rt; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); var c = t.GetPixels32(); Destroy(t); return c;
        }

#if UNITY_EDITOR
        // for the build's own check: the camera's picture from one direction, drawn turned. Is it what the camera sees when it really looks that way?
        public static string Check(Camera cam, string dir, out bool fine)
        {
            fine = false; var sh = Shader.Find("RoomWars/Camera"); if (!sh || !sh.isSupported) return "steady view: the shader does not work here"; const int W = 1200, H = 540; var m = new Material(sh); var p = Matrix4x4.Perspective(46, W / (float)H, .05f, 60); p.m02 = .012f; p.m12 = -.02f; var turn = Quaternion.Euler(-2.2f, 3.1f, 1.4f);
            var room = new GameObject("things"); for (int i = 0; i < 40; i++) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(room.transform); q.transform.position = cam.transform.position + cam.transform.rotation * new Vector3((i % 8 - 3.5f) * .62f, (i / 8 - 2) * .42f, 3 + i % 3 * .3f); q.transform.rotation = cam.transform.rotation; q.transform.localScale = Vector3.one * .27f; q.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = Color.HSVToRGB(i / 40f, .8f, .9f), renderQueue = 950 }; }
            var r0 = cam.transform.rotation; var was = cam.projectionMatrix; var cf = cam.clearFlags; var flip = Matrix4x4.identity; flip.m11 = -1; flip.m12 = 1; var a = new RenderTexture(W, H, 24); var b = new RenderTexture(W, H, 24); var c = new RenderTexture(W, H, 24); void Shoot(RenderTexture to, Quaternion r, Matrix4x4 pm) { cam.transform.rotation = r; cam.projectionMatrix = pm; cam.clearFlags = CameraClearFlags.SolidColor; cam.targetTexture = to; cam.Render(); cam.targetTexture = null; }
            Shoot(a, r0, p); Shoot(c, r0 * turn, Closer(p, Steady.Zoom)); cam.transform.rotation = r0; cam.projectionMatrix = was; cam.ResetProjectionMatrix(); cam.clearFlags = cf; m.SetMatrix(ShowId, flip); m.SetMatrix(TurnId, Turned(p, Steady.Zoom, turn)); Graphics.Blit(a, b, m); DestroyImmediate(room);
            Color32[] Read(RenderTexture t, string name) { RenderTexture.active = t; var x = new Texture2D(W, H, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, W, H), 0, 0); x.Apply(); RenderTexture.active = null; System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), x.EncodeToPNG()); return x.GetPixels32(); }
            var ca = Read(a, "steady_picture"); var cb = Read(b, "steady_turned"); var cc = Read(c, "steady_real"); double off = 0, plain = 0; int n = 0; for (int y = 40; y < H - 40; y++) for (int x = 110; x < W - 110; x++) { int i = y * W + x; off += Mathf.Abs(cb[i].r - cc[i].r) + Mathf.Abs(cb[i].g - cc[i].g) + Mathf.Abs(cb[i].b - cc[i].b); plain += Mathf.Abs(ca[i].r - cc[i].r) + Mathf.Abs(ca[i].g - cc[i].g) + Mathf.Abs(ca[i].b - cc[i].b); n += 3; }
            off /= n; plain /= n; fine = off < 1.5 && plain > off * 6; return "steady view" + (fine ? "" : " NOT GOOD") + ": the turned picture is off by " + off.ToString("0.00") + " of 255 from what the camera sees there (not turned: " + plain.ToString("0.0") + ")";
        }
#endif
        /* ---------- for the test report ---------- */
        float most; public static string Info
        {
            get
            {
                if (!I) return "off"; var s = I.s; string c = Mathf.RoundToInt((float)(1 / Math.Max(.001, s.Gap))) + " pictures a second, " + Mathf.RoundToInt((float)s.Age * 1000) + " ms old. Steady view "; if (!I.mat) return c + "off (" + I.said + ")"; if (!Settings.Steady) return c + "switched off";
                return c + (s.Good ? "on" : "waiting") + ": sensor " + (TurnSensor.Error ?? Mathf.RoundToInt(I.rate) + " a second") + ", quarter " + s.Quart + ", " + (s.Lag * 1000).ToString("0.0") + " ms, off by " + Mathf.RoundToInt(s.Off * 100) + "% after " + s.Seen + " turns, turned by up to " + I.most.ToString("0.0") + " deg" + (I.said.Length > 0 ? ", " + I.said : "");
            }
        }
        public static void Fresh() { if (I) I.most = 0; }
    }
}
