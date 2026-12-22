// Sees people in the camera picture, on the phone itself (nothing is sent or saved). Used in multiplayer to pull each
// player's hit area onto the real body and to double-check shots that just missed.
// Model: SSD MobileNet V2, trained on COCO (Apache 2.0, from google-coral/test_data), run by LiteRT / TensorFlow Lite
// (Apache 2.0) on its own thread, about 12 times a second. If anything about it fails, the game plays on without it.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace TorchTag
{
    // LiteRT's C interface, straight from its Android library
    static class Lite
    {
        const string L = "tensorflowlite_jni";
        [DllImport(L)] public static extern IntPtr TfLiteModelCreate(IntPtr data, UIntPtr size);
        [DllImport(L)] public static extern void TfLiteModelDelete(IntPtr m);
        [DllImport(L)] public static extern IntPtr TfLiteInterpreterOptionsCreate();
        [DllImport(L)] public static extern void TfLiteInterpreterOptionsSetNumThreads(IntPtr o, int n);
        [DllImport(L)] public static extern void TfLiteInterpreterOptionsDelete(IntPtr o);
        [DllImport(L)] public static extern IntPtr TfLiteInterpreterCreate(IntPtr m, IntPtr o);
        [DllImport(L)] public static extern void TfLiteInterpreterDelete(IntPtr i);
        [DllImport(L)] public static extern int TfLiteInterpreterAllocateTensors(IntPtr i);
        [DllImport(L)] public static extern int TfLiteInterpreterInvoke(IntPtr i);
        [DllImport(L)] public static extern IntPtr TfLiteInterpreterGetInputTensor(IntPtr i, int k);
        [DllImport(L)] public static extern IntPtr TfLiteInterpreterGetOutputTensor(IntPtr i, int k);
        [DllImport(L)] public static extern UIntPtr TfLiteTensorByteSize(IntPtr t);
        [DllImport(L)] public static extern int TfLiteTensorCopyFromBuffer(IntPtr t, byte[] src, UIntPtr size);
        [DllImport(L)] public static extern int TfLiteTensorCopyToBuffer(IntPtr t, float[] dst, UIntPtr size);
    }

    // one person in one picture. u/v are slopes from the picture's middle ray: u = right, v = up
    public struct SeenBox { public float u0, u1, v0, v1, score; public bool cutTop, cutBottom; public int player; }
    public class Seen { public double t; public Vector3 pos; public Quaternion rot; public readonly SeenBox[] box = new SeenBox[8]; public int n; }

    public class Eyes : MonoBehaviour
    {
        public bool Wanted;                                    // the match sets this
        public bool Broken { get; private set; }
        public float Ms { get; private set; }
        public Action<Seen> OnSeen;

        const int S = 300; const float MinScore = .45f;
        ARCameraManager cam; Thread th; readonly AutoResetEvent go = new AutoResetEvent(false);
        volatile bool stop; volatile int step;                 // 0 idle, 1 picture being converted, 2 looking, 3 result ready
        readonly byte[] pic = new byte[S * S * 3]; byte[] model;
        readonly float[] scores = new float[20], boxes = new float[80], classes = new float[20];
        XRCpuImage.AsyncConversion conv; bool converting; float nextAt, startAt; volatile float ms; volatile string error;
        // the picture being looked at
        double picT; Vector3 picP; Quaternion picQ; float fx, fy, cx, cy, sq, x0;
        readonly Seen[] ring = new Seen[12]; int rw;

        public void Init(ARCameraManager c) { cam = c; for (int i = 0; i < ring.Length; i++) ring[i] = new Seen { t = -99 }; }

        void OnDestroy() { stop = true; go.Set(); if (converting) { conv.Dispose(); converting = false; } }

        void Begin()
        {
            var ta = Resources.Load<TextAsset>("people");
            if (!ta) { Broken = true; return; }
            model = ta.bytes; Resources.UnloadAsset(ta);
            th = new Thread(Work) { IsBackground = true, Name = "rw-eyes", Priority = System.Threading.ThreadPriority.BelowNormal };
            th.Start();
        }

        void Work()
        {
            IntPtr mem = IntPtr.Zero, m = IntPtr.Zero, o = IntPtr.Zero, it = IntPtr.Zero;
            try
            {
                mem = Marshal.AllocHGlobal(model.Length); Marshal.Copy(model, 0, mem, model.Length);
                m = Lite.TfLiteModelCreate(mem, (UIntPtr)(uint)model.Length); model = null;
                if (m == IntPtr.Zero) throw new Exception("model");
                o = Lite.TfLiteInterpreterOptionsCreate(); Lite.TfLiteInterpreterOptionsSetNumThreads(o, 2);
                it = Lite.TfLiteInterpreterCreate(m, o); if (it == IntPtr.Zero) throw new Exception("interpreter");
                if (Lite.TfLiteInterpreterAllocateTensors(it) != 0) throw new Exception("tensors");
                var inp = Lite.TfLiteInterpreterGetInputTensor(it, 0);
                if (Lite.TfLiteTensorByteSize(inp).ToUInt64() != (ulong)pic.Length) throw new Exception("input size");
                while (true)
                {
                    go.WaitOne(); if (stop) break; if (step != 2) continue;
                    double a = Net.NetClock.Now;
                    if (Lite.TfLiteTensorCopyFromBuffer(inp, pic, (UIntPtr)(uint)pic.Length) != 0 || Lite.TfLiteInterpreterInvoke(it) != 0) throw new Exception("run");
                    // outputs: 0 scores, 1 boxes (top, left, bottom, right; 0..1), 2 count, 3 classes (0 = person)
                    Lite.TfLiteTensorCopyToBuffer(Lite.TfLiteInterpreterGetOutputTensor(it, 0), scores, (UIntPtr)80u);
                    Lite.TfLiteTensorCopyToBuffer(Lite.TfLiteInterpreterGetOutputTensor(it, 1), boxes, (UIntPtr)320u);
                    Lite.TfLiteTensorCopyToBuffer(Lite.TfLiteInterpreterGetOutputTensor(it, 3), classes, (UIntPtr)80u);
                    ms = (float)((Net.NetClock.Now - a) * 1000);
                    step = 3;
                }
            }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            try
            {
                if (it != IntPtr.Zero) Lite.TfLiteInterpreterDelete(it); if (o != IntPtr.Zero) Lite.TfLiteInterpreterOptionsDelete(o);
                if (m != IntPtr.Zero) Lite.TfLiteModelDelete(m); if (mem != IntPtr.Zero) Marshal.FreeHGlobal(mem);
            }
            catch { }
        }

        void Update()
        {
            if (Broken || !cam) return;
            if (error != null) { Broken = true; Debug.Log("Room Wars: camera lock off: " + error); return; }
            if (step == 3) { Read(); step = 0; }
            if (step == 1 && converting)
            {
                var st = conv.status;
                if (st == XRCpuImage.AsyncConversionStatus.Ready)
                {
                    var data = conv.GetData<byte>(); bool ok = data.Length == pic.Length; if (ok) data.CopyTo(pic);
                    conv.Dispose(); converting = false;
                    if (ok) { step = 2; go.Set(); } else step = 0;
                }
                else if ((st != XRCpuImage.AsyncConversionStatus.Pending && st != XRCpuImage.AsyncConversionStatus.Processing) || Time.unscaledTime - startAt > 1) { conv.Dispose(); converting = false; step = 0; }
            }
            if (!Wanted || step != 0 || Time.unscaledTime < nextAt) return;
            if (th == null) { Begin(); if (Broken) return; }
            Take();
        }

        void Take()
        {
            var fc = FrameClock.I; if (!fc || !fc.Exact || !fc.IsNew) return;
            // about 12 a second; a slow phone gets fewer, so the game itself stays smooth
            startAt = Time.unscaledTime; nextAt = startAt + Mathf.Clamp(Ms * .0035f, .075f, .5f);
            if (!cam.TryGetIntrinsics(out var k) || !cam.TryAcquireLatestCpuImage(out var img)) return;
            using (img)
            {
                int w = img.width, h = img.height; if (h < S || w < h) return;
                picT = fc.ToNet(img.timestamp);
                if (!fc.PoseAt(picT, out picP, out picQ)) return;
                // the middle square, full height. The sensor picture is upright in landscape-left, upside down in landscape-right
                bool turned = Screen.orientation == ScreenOrientation.LandscapeRight;
                float r = (float)w / Mathf.Max(1, k.resolution.x);
                fx = k.focalLength.x * r; fy = k.focalLength.y * r; cx = k.principalPoint.x * r; cy = k.principalPoint.y * r;
                if (turned) { cx = w - cx; cy = h - cy; }
                if (fx < 50 || fy < 50) return;
                sq = h; x0 = (w - h) / 2;
                conv = img.ConvertAsync(new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt((w - h) / 2, 0, h, h), outputDimensions = new Vector2Int(S, S), outputFormat = TextureFormat.RGB24,
                    transformation = turned ? XRCpuImage.Transformation.MirrorX | XRCpuImage.Transformation.MirrorY : XRCpuImage.Transformation.None
                });
                converting = true; step = 1;
            }
        }

        void Read()
        {
            Ms = Ms <= 0 ? ms : Mathf.Lerp(Ms, ms, .2f);
            var s = ring[rw]; rw = (rw + 1) % ring.Length; s.t = picT; s.pos = picP; s.rot = picQ; s.n = 0;
            for (int i = 0; i < 20 && s.n < s.box.Length; i++)           // best score first
            {
                if (scores[i] < MinScore || scores[i] > 1.01f || classes[i] > .5f || classes[i] < -.5f) continue;
                float t = boxes[i * 4], l = boxes[i * 4 + 1], b = boxes[i * 4 + 2], r = boxes[i * 4 + 3];
                if (r - l < .02f || b - t < .05f) continue;
                var x = new SeenBox
                {
                    u0 = (x0 + l * sq - cx) / fx, u1 = (x0 + r * sq - cx) / fx, v1 = -(t * sq - cy) / fy, v0 = -(b * sq - cy) / fy,
                    score = scores[i], cutTop = t < .015f, cutBottom = b > .985f, player = -1
                };
                // the model often marks one person twice (whole body and upper body): keep the surer one
                bool dup = false; for (int k = 0; k < s.n && !dup; k++) dup = Same(x, s.box[k]);
                // cut off at the side: the middle of the box isn't the middle of the person
                if (!dup && l > .01f && r < .99f) s.box[s.n++] = x;
            }
            OnSeen?.Invoke(s);
        }
        static bool Same(SeenBox a, SeenBox b)
        {
            float w = Mathf.Min(a.u1, b.u1) - Mathf.Max(a.u0, b.u0), h = Mathf.Min(a.v1, b.v1) - Mathf.Max(a.v0, b.v0); if (w <= 0 || h <= 0) return false;
            float i = w * h, aa = (a.u1 - a.u0) * (a.v1 - a.v0), bb = (b.u1 - b.u0) * (b.v1 - b.v0);
            return i > .7f * Mathf.Min(aa, bb) || i > .45f * (aa + bb - i);
        }

        // the picture nearest to moment t (null if none within 'max' seconds), and the newest one's time
        public Seen Near(double t, double max) { Seen b = null; foreach (var s in ring) { double d = Math.Abs(s.t - t); if (d < max) { max = d; b = s; } } return b; }
        public double Newest => ring[(rw + ring.Length - 1) % ring.Length].t;
    }
}
