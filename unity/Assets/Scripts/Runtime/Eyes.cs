// Sees people (and common things) in the camera picture, on the phone itself: nothing is sent or saved.
// Two models on their own thread, about 10 times a second, both run by LiteRT / TensorFlow Lite (Apache 2.0):
//   finder   SSD MobileNet V2, trained on COCO (Apache 2.0, google-coral/test_data): boxes around people, TVs, sofas, cars...
//   outline  MediaPipe BlazePose landmark model (Apache 2.0): for the person nearest the crosshair, the exact shape of the
//            body, pixel by pixel, and where the head, shoulders and hips are
// Once it has a person, the outline model stays on them by itself (each picture tells it where to look in the next one); the
// finder only looks for new people now and then. In a match the phone also knows roughly where the others are: if the finder
// sees nobody (dark, moving fast), the outline model is asked at that very place.
// If anything about it fails, the game plays on without it.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Unity.Collections;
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
        [DllImport(L)] public static extern int TfLiteTensorCopyFromBuffer(IntPtr t, IntPtr src, UIntPtr size);
        [DllImport(L)] public static extern int TfLiteTensorCopyToBuffer(IntPtr t, float[] dst, UIntPtr size);
        [DllImport(L)] public static extern void TfLiteInterpreterOptionsAddDelegate(IntPtr o, IntPtr d);
        [DllImport(L)] public static extern IntPtr TfLiteXNNPackDelegateCreate(IntPtr options);
        [DllImport(L)] public static extern void TfLiteXNNPackDelegateDelete(IntPtr d);
    }

    // one person in one picture. u/v are slopes from the picture's middle ray: u = right, v = up
    public struct SeenBox { public float u0, u1, v0, v1, score; public bool cutTop, cutBottom, cutSide; public int player, kind; public int guess; public float sure, stranger, range; public Vector3 top, low; public bool dressed, lone; }     // lone: the only person there, about where the only other player should be. kind: COCO class, 0 = person. guess, sure, stranger: Match.cs. top, low: colours of the clothes
    // the exact shape of one person: a 128 x 128 picture of "is this the body", placed by u, v
    public class BodyMask
    {
        public const int N = 128; public readonly byte[] m = new byte[N * N];
        public float au, bu, av, bv;                       // column = au * u + bu, row (from the top) = av * v + bv
        public Vector2 head; public float headR, hipV, shoulderV, shoulderW; public bool sureHead, sureHips, sureMid; public float mid; public int box = -1; public float sure;       // sure: 0..1, that this is a person at all
        // inside = 1 .. 0 outside, tested over a small spot
        public float At(float u, float v, float spot = 0)
        {
            float x = au * u + bu, y = av * v + bv, best = 0; int k = spot > 0 ? 1 : 0; float d = Mathf.Abs(au) * spot;
            for (int i = -k; i <= k; i++) for (int j = -k; j <= k; j++) { int a = (int)(x + i * d), b = (int)(y + j * d); if (a >= 0 && b >= 0 && a < N && b < N) best = Mathf.Max(best, m[b * N + a] / 255f); }
            return best;
        }
        public Zone ZoneAt(float u, float v)
        {
            if (sureHead && (new Vector2(u, v) - head).sqrMagnitude < headR * headR * 1.35f) return Zone.Weak;
            if (sureHead && v > head.y) return Zone.Weak;
            return sureHips && v < hipV ? Zone.Legs : Zone.Body;
        }
    }
    public class Seen { public double t; public Vector3 pos; public Quaternion rot; public readonly SeenBox[] box = new SeenBox[8]; public int n; public readonly SeenBox[] thing = new SeenBox[8]; public int things; public readonly BodyMask shape = new BodyMask(); public int denied = -1; public bool whole; public float left, right;
        // the middle of the body, left to right: between shoulders and hips if they are seen (an arm with a gun moves the middle of the box)
        public float Middle(int k) => k == shape.box && shape.sureMid ? shape.mid : (box[k].u0 + box[k].u1) * .5f; }    // denied: the outline model looked at this box and said: that is no person. whole: the finder looked at all of it. left, right: its edges (u)

    public class Eyes : MonoBehaviour
    {
        public bool Wanted;                                    // the match sets this
        public bool Broken { get; private set; }
        public float Ms { get; private set; }
        public event Action<Seen> OnSeen;
        public bool Crowd;                                     // several players: look at the whole picture more often, and at their clothes
        public bool Outlines { get; private set; }             // the outline model is running
        public bool Half { get; private set; }                 // it counts in half precision (2.6 times as fast)
        public bool Hot;                                       // shots are being fired at people: look as often as it goes
        // where somebody should be standing in the picture of moment t (the middle of the body), if anybody knows
        public delegate bool Where(double t, out Vector3 at); public Where Place;
        public int Confirmed { get; private set; }             // pictures in which the outline model has recognised a person, since the app was started
        public bool Expected { get; private set; }             // the last picture should have had that somebody in it
        public float MsAlone { get; private set; } public float MsSearch { get; private set; }       // a look that only follows, a look that searches

        const int S = 300, B = 480, C = 256; const float MinScore = .42f;
        ARCameraManager cam; Thread th; readonly AutoResetEvent go = new AutoResetEvent(false);
        volatile bool stop; volatile int step;                 // 0 idle, 1 picture being converted, 2 looking, 3 result ready
        readonly byte[] pic = new byte[B * B * 3], small = new byte[S * S * 3]; byte[] model, model2;
        readonly float[] crop = new float[C * C * 3], mask = new float[C * C], lm = new float[195], sure = new float[1];
        int bn = B; float aimX = .5f, aimY = .5f; volatile bool hasShape, asked, searched; float cropX, cropY, cropS; int shapeOf;
        readonly float[] scores = new float[20], boxes = new float[80], classes = new float[20];
        XRCpuImage.AsyncConversion conv; bool converting; float nextAt, startAt; volatile float ms; volatile string error;
        // the picture being looked at
        double picT; Vector3 picP; Quaternion picQ; float fx, fy, cx, cy, sq, x0;
        readonly Seen[] ring = new Seen[24]; int rw;
        // staying on one person: where they were, how fast they cross the view, and how big
        bool fGood; Vector3 fDir, fVel; float fNextS; double fT; float foundAt;
        // a place to ask at without the finder: have, and locked (they were there a moment ago; otherwise it is only where they should be)
        bool have, locked, search; float heldX, heldY, heldS;

        public void Init(ARCameraManager c) { cam = c; for (int i = 0; i < ring.Length; i++) ring[i] = new Seen { t = -99 }; }

        void OnDestroy() { stop = true; go.Set(); if (converting) { conv.Dispose(); converting = false; } }

        // loads the finder before the first fight (while the app starts), so the first look costs no picture
        public void Ready() { if (th == null && !Broken && cam && !Application.isEditor) Begin(); }
        void Begin()
        {
            var ta = Resources.Load<TextAsset>("people");
            if (!ta) { Broken = true; return; }
            model = ta.bytes; Resources.UnloadAsset(ta);
            var tb = Resources.Load<TextAsset>("outline"); if (tb) { model2 = tb.bytes; Resources.UnloadAsset(tb); }
            th = new Thread(Work) { IsBackground = true, Name = "rw-eyes", Priority = System.Threading.ThreadPriority.BelowNormal };
            th.Start();
        }

        internal class Net1 : IDisposable
        {
            public IntPtr mem, m, o, it, inp, fast, opt;
            // half: count in half precision. Only on chips that can (Cores.Half); the answers are the same (measured: tools/eyes)
            public Net1(byte[] d, int threads, bool half = false)
            {
                mem = Marshal.AllocHGlobal(d.Length); Marshal.Copy(d, 0, mem, d.Length);
                m = Lite.TfLiteModelCreate(mem, (UIntPtr)(uint)d.Length); if (m == IntPtr.Zero) Fail("model");
                o = Lite.TfLiteInterpreterOptionsCreate(); Lite.TfLiteInterpreterOptionsSetNumThreads(o, threads);
                if (half)
                {
                    // TfLiteXNNPackDelegateOptions: threads, flags (4 = force half precision), everything else 0
                    opt = Marshal.AllocHGlobal(512); for (int i = 0; i < 512; i += 8) Marshal.WriteInt64(opt, i, 0); Marshal.WriteInt32(opt, 0, threads); Marshal.WriteInt32(opt, 4, 4);
                    fast = Lite.TfLiteXNNPackDelegateCreate(opt); if (fast == IntPtr.Zero) Fail("half precision"); Lite.TfLiteInterpreterOptionsAddDelegate(o, fast);
                }
                it = Lite.TfLiteInterpreterCreate(m, o); if (it == IntPtr.Zero) Fail("interpreter");
                if (Lite.TfLiteInterpreterAllocateTensors(it) != 0) Fail("tensors");
                inp = Lite.TfLiteInterpreterGetInputTensor(it, 0);
            }
            void Fail(string what) { Dispose(); throw new Exception(what); }
            public ulong InSize => Lite.TfLiteTensorByteSize(inp).ToUInt64();
            public ulong OutSize(int k) => Lite.TfLiteTensorByteSize(Lite.TfLiteInterpreterGetOutputTensor(it, k)).ToUInt64();
            public void Out(int k, float[] d) { if (Lite.TfLiteTensorCopyToBuffer(Lite.TfLiteInterpreterGetOutputTensor(it, k), d, (UIntPtr)(uint)(d.Length * 4)) != 0) throw new Exception("output " + k); }
            public void Dispose()
            {
                try
                {
                    if (it != IntPtr.Zero) Lite.TfLiteInterpreterDelete(it); if (o != IntPtr.Zero) Lite.TfLiteInterpreterOptionsDelete(o); if (m != IntPtr.Zero) Lite.TfLiteModelDelete(m);
                    if (fast != IntPtr.Zero) Lite.TfLiteXNNPackDelegateDelete(fast); if (opt != IntPtr.Zero) Marshal.FreeHGlobal(opt); if (mem != IntPtr.Zero) Marshal.FreeHGlobal(mem);
                }
                catch { }
                it = o = m = fast = opt = mem = inp = IntPtr.Zero;
            }
        }

        static Net1 Outliner(byte[] d, bool half)
        {
            var n = new Net1(d, 2, half); if (n.InSize == (ulong)(C * C * 3 * 4) && n.OutSize(0) == 780 && n.OutSize(2) == (ulong)(C * C * 4)) return n; n.Dispose(); throw new Exception("outline sizes");
        }

        void Work()
        {
            Net1 find = null, shape = null; int odd = 0;
            try
            {
                Cores.Mine();                                  // before the library starts its helper threads: they inherit it
                find = new Net1(model, 2); model = null; if (find.InSize != (ulong)small.Length) throw new Exception("input size");
                if (model2 != null)
                {
                    if (Cores.Half) try { shape = Outliner(model2, true); Half = true; } catch (Exception) { shape = null; }
                    if (shape == null) try { shape = Outliner(model2, false); } catch (Exception e) { shape = null; warn = e.Message; }
                    Outlines = shape != null;
                }
                while (true)
                {
                    go.WaitOne(); if (stop) break; if (step != 2) continue;
                    double a = Net.NetClock.Now; hasShape = asked = searched = false;
                    bool look = search || !have || shape == null; if (look) Search(find); else for (int i = 0; i < 20; i++) scores[i] = 0;
                    // the person the finder sees nearest to the crosshair
                    if (look && shape != null && Pick()) { asked = true; hasShape = Ask(shape, .4f, 40); }
                    // where they were a moment ago, or where the network has them
                    if (!hasShape && have && shape != null) { cropX = heldX; cropY = heldY; cropS = heldS; if ((locked ? Ask(shape, .4f, 56) : Ask(shape, .7f, 66)) && BoxFromShape()) { hasShape = true; asked = false; } }
                    // lost them: the finder looks in this same picture
                    if (!hasShape && !look && shape != null) { Search(find); if (Pick()) { asked = true; hasShape = Ask(shape, .4f, 40); } }
                    // a chip whose half precision gives nonsense: go on in full precision
                    if (shape != null && Half && (float.IsNaN(sure[0]) || float.IsNaN(lm[0])) && ++odd > 2) { shape.Dispose(); Half = false; shape = Outliner(model2, false); }
                    ms = (float)((Net.NetClock.Now - a) * 1000);
                    step = 3;
                }
            }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            find?.Dispose(); shape?.Dispose(); Outlines = false;
        }
        // outputs: 0 scores, 1 boxes (top, left, bottom, right; 0..1), 2 count, 3 classes (0 = person)
        void Search(Net1 find)
        {
            searched = true; Shrink(); if (Lite.TfLiteTensorCopyFromBuffer(find.inp, small, (UIntPtr)(uint)small.Length) != 0 || Lite.TfLiteInterpreterInvoke(find.it) != 0) throw new Exception("run");
            find.Out(0, scores); find.Out(1, boxes); find.Out(3, classes);
        }
        // is there a person in this part of the picture? Then their joints are in lm, and their shape in mask. tall: how far at least it
        // must be from the nose to the feet (of 256): the model likes to call a covered car or a heap of clothes a person, but then
        // it puts all joints on one spot
        bool Ask(Net1 shape, float least, float tall)
        {
            Cut(); var h = GCHandle.Alloc(crop, GCHandleType.Pinned);
            try { if (Lite.TfLiteTensorCopyFromBuffer(shape.inp, h.AddrOfPinnedObject(), (UIntPtr)(uint)(crop.Length * 4)) != 0) throw new Exception("crop"); } finally { h.Free(); }
            if (Lite.TfLiteInterpreterInvoke(shape.it) != 0) throw new Exception("outline run");
            shape.Out(0, lm); shape.Out(1, sure); shape.Out(2, mask); if (!(sure[0] > least)) return false;
            float x = lm[0] - (lm[27 * 5] + lm[28 * 5]) * .5f, y = lm[1] - (lm[27 * 5 + 1] + lm[28 * 5 + 1]) * .5f; return x * x + y * y > tall * tall;
        }
        volatile string warn;
        // the person's box, read off the outline (when the finder didn't run, or didn't see them). It goes into the last place of the list
        const int Own = 19;
        bool BoxFromShape()
        {
            int x0 = C, x1 = -1, y0 = C, y1 = -1, n = 0; for (int y = 0; y < C; y += 4) for (int x = 0; x < C; x += 4) if (mask[y * C + x] > .5f) { n++; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; } if (n < 60 || !locked && (y1 - y0 < C * .3f || x1 - x0 < C * .06f)) return false;
            int o = Own * 4; shapeOf = Own; scores[Own] = .9f; classes[Own] = 0;
            boxes[o] = Mathf.Clamp01(cropY + (y0 - 2f) / C * cropS); boxes[o + 1] = Mathf.Clamp01(cropX + (x0 - 2f) / C * cropS); boxes[o + 2] = Mathf.Clamp01(cropY + (y1 + 4f) / C * cropS); boxes[o + 3] = Mathf.Clamp01(cropX + (x1 + 4f) / C * cropS); bool good = boxes[o + 2] - boxes[o] > .06f && boxes[o + 3] - boxes[o + 1] > .025f; if (!good) scores[Own] = 0; return good;
        }
        // the 480 picture down to the finder's 300
        void Shrink()
        {
            for (int y = 0; y < S; y++)
            {
                int y0 = y * bn / S, y1 = Math.Min(bn - 1, y0 + 1);
                for (int x = 0; x < S; x++)
                {
                    int x0 = x * bn / S, x1 = Math.Min(bn - 1, x0 + 1), a = (y0 * bn + x0) * 3, b = (y0 * bn + x1) * 3, c = (y1 * bn + x0) * 3, d = (y1 * bn + x1) * 3, o = (y * S + x) * 3;
                    small[o] = (byte)((pic[a] + pic[b] + pic[c] + pic[d]) >> 2); small[o + 1] = (byte)((pic[a + 1] + pic[b + 1] + pic[c + 1] + pic[d + 1]) >> 2); small[o + 2] = (byte)((pic[a + 2] + pic[b + 2] + pic[c + 2] + pic[d + 2]) >> 2);
                }
            }
        }
        // whose outline: the person nearest the crosshair
        bool Pick()
        {
            int best = -1; float bd = 9;
            for (int i = 0; i < 20; i++)
            {
                if (scores[i] < MinScore || scores[i] > 1.01f || classes[i] > .5f || classes[i] < -.5f) continue;
                float t = boxes[i * 4], l = boxes[i * 4 + 1], b = boxes[i * 4 + 2], r = boxes[i * 4 + 3]; if (r - l < .03f || b - t < .07f) continue;
                float dx = Math.Max(0, Math.Max(l - aimX, aimX - r)), dy = Math.Max(0, Math.Max(t - aimY, aimY - b)), d = dx * dx + dy * dy - (b - t) * .002f; if (d < bd) { bd = d; best = i; }
            }
            if (best < 0) return false;
            { float t = boxes[best * 4], l = boxes[best * 4 + 1], b = boxes[best * 4 + 2], r = boxes[best * 4 + 3]; cropS = Math.Max(r - l, b - t) * 1.25f; cropX = (l + r) * .5f - cropS * .5f; cropY = (t + b) * .5f - cropS * .5f; shapeOf = best; }
            return true;
        }
        void Cut()
        {
            float k = cropS * bn / C, ox = cropX * bn - .5f, oy = cropY * bn - .5f;
            for (int y = 0; y < C; y++)
            {
                float fy_ = oy + (y + .5f) * k; int y0 = (int)Math.Floor(fy_); float ty = fy_ - y0;
                for (int x = 0; x < C; x++)
                {
                    float fx_ = ox + (x + .5f) * k; int x0 = (int)Math.Floor(fx_); float tx = fx_ - x0; int o = (y * C + x) * 3;
                    if (x0 < 0 || y0 < 0 || x0 >= bn - 1 || y0 >= bn - 1) { crop[o] = crop[o + 1] = crop[o + 2] = 0; continue; }
                    int a = (y0 * bn + x0) * 3, c = a + bn * 3; float w0 = (1 - tx) * (1 - ty) / 255f, w1 = tx * (1 - ty) / 255f, w2 = (1 - tx) * ty / 255f, w3 = tx * ty / 255f;
                    crop[o] = pic[a] * w0 + pic[a + 3] * w1 + pic[c] * w2 + pic[c + 3] * w3; crop[o + 1] = pic[a + 1] * w0 + pic[a + 4] * w1 + pic[c + 1] * w2 + pic[c + 4] * w3; crop[o + 2] = pic[a + 2] * w0 + pic[a + 5] * w1 + pic[c + 2] * w2 + pic[c + 5] * w3;
                }
            }
        }

        void Update()
        {
            if (Broken || !cam) return;
            if (error != null) { Broken = true; Debug.Log("Room Wars: camera lock off: " + error); return; }
            if (warn != null) { Debug.Log("Room Wars: outline model off: " + warn); warn = null; }
            if (step == 3) { Read(); step = 0; }
            if (step == 1 && converting)
            {
                var st = conv.status;
                if (st == XRCpuImage.AsyncConversionStatus.Ready)
                {
                    var data = conv.GetData<byte>(); bool ok = data.Length == bn * bn * 3; if (ok) NativeArray<byte>.Copy(data, 0, pic, 0, data.Length);
                    conv.Dispose(); converting = false;
                    if (ok) { int sum = 0, c = 0; for (int i = 0; i < pic.Length - 3; i += 3001) { sum += pic[i] + pic[i + 1] + pic[i + 2]; c += 3; } bright = Mathf.Lerp(bright, sum / (float)Mathf.Max(1, c), .3f); }
                    if (ok) { step = 2; go.Set(); } else step = 0;
                }
                else if ((st != XRCpuImage.AsyncConversionStatus.Pending && st != XRCpuImage.AsyncConversionStatus.Processing) || Time.unscaledTime - startAt > 1) { conv.Dispose(); converting = false; step = 0; }
            }
            if (!Wanted || step != 0 || Time.unscaledTime < nextAt) return;
            if (th == null) { Begin(); if (Broken) return; }
            Take();
        }

        // How long until the next look. Between two looks the network (or, alone, their last steps) carries people on: eight looks a second
        // hit as well as fifteen (tools/tracktest), and take half as much from the phone. With nobody about, a few are enough to notice
        // somebody. Never more than a third of one core, and less when the game is not smooth
        float Pause()
        {
            float least = Hot ? .085f : Time.unscaledTime - somebodyAt < 1.5f ? .115f : Expected ? .13f : .28f; return Mathf.Clamp(Ms * .003f, least, .45f) * AutoSmooth.Ease;
        }
        float somebodyAt = -9;                                 // when a person was in the picture the last time
        void Take()
        {
            var fc = FrameClock.I; if (!fc || !fc.Exact || !fc.IsNew) return;
            startAt = Time.unscaledTime; nextAt = startAt + Pause();
            if (!cam.TryGetIntrinsics(out var k) || !cam.TryAcquireLatestCpuImage(out var img)) return;
            using (img)
            {
                int w = img.width, h = img.height; if (h < S || w < h) return; bn = Math.Min(B, h);
                picT = fc.ToNet(img.timestamp);
                if (!fc.PoseAt(picT, out picP, out picQ)) return;
                // the middle square, full height. The sensor picture is upright in landscape-left, upside down in landscape-right
                bool turned = Screen.orientation == ScreenOrientation.LandscapeRight;
                float r = (float)w / Mathf.Max(1, k.resolution.x);
                fx = k.focalLength.x * r; fy = k.focalLength.y * r; cx = k.principalPoint.x * r; cy = k.principalPoint.y * r;
                if (turned) { cx = w - cx; cy = h - cy; }
                if (fx < 50 || fy < 50) return;
                sq = h; x0 = (w - h) / 2; aimX = (cx - x0) / sq; aimY = cy / sq; if (SteadyView.Ahead(out var dir) && Spot(dir, out float ax, out float ay, out _)) { aimX = ax; aimY = ay; }      // where the crosshair points in this picture
                // the finder looks at the whole picture twice a second, more often when several players walk about
                bool due = startAt - foundAt >= (Crowd ? .16f : .55f); have = locked = Expected = false; float age = (float)(picT - fT), px, py;
                // where the person should be in this picture: their last place, carried on, seen from where the phone is now
                if (fGood && age > 0 && age < .45f && Spot(fDir + fVel * Mathf.Min(age, .15f), out px, out py, out _) && px > .04f && px < .96f && py > -.1f && py < 1.1f) { have = locked = true; heldS = Mathf.Clamp(fNextS * (1 + Mathf.Max(0, age - .1f)), .12f, 1.7f); heldX = px - heldS * .5f; heldY = py - heldS * .5f; }
                // or where the network has them: 2.5 m of the room around that place. Also when it is clearly nearer to the crosshair than the one followed so far
                if (Place != null && Place(picT, out var at) && Spot(at - picP, out px, out py, out float z) && z > .5f && px > 0 && px < 1 && py > -.3f && py < 1.3f) { Expected = true; if (!have || Mathf.Abs(px - aimX) + .15f < Mathf.Abs(heldX + heldS * .5f - aimX)) { have = true; locked = false; heldS = Mathf.Clamp(2.5f / z * fy / sq, .12f, 1.9f); heldX = px - heldS * .5f; heldY = py - heldS * .5f; } }
                search = due || !have;
                conv = img.ConvertAsync(new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt((w - h) / 2, 0, h, h), outputDimensions = new Vector2Int(bn, bn), outputFormat = TextureFormat.RGB24,
                    transformation = turned ? XRCpuImage.Transformation.MirrorX | XRCpuImage.Transformation.MirrorY : XRCpuImage.Transformation.None
                });
                converting = true; step = 1;
            }
        }

        // where a direction (or a place, seen from the lens) shows in the square the finder gets: 0..1. z: how far in front of the lens
        bool Spot(Vector3 dir, out float px, out float py, out float z)
        {
            var l = Quaternion.Inverse(picQ) * dir; z = l.z; px = py = 0; if (l.z < .1f || l.z < .3f * dir.magnitude) return false; px = (l.x / l.z * fx + cx - x0) / sq; py = (-l.y / l.z * fy + cy) / sq; return true;
        }

        void Read()
        {
            Ms = Ms <= 0 ? ms : Mathf.Lerp(Ms, ms, .2f); if (searched) MsSearch = MsSearch <= 0 ? ms : Mathf.Lerp(MsSearch, ms, .1f); else MsAlone = MsAlone <= 0 ? ms : Mathf.Lerp(MsAlone, ms, .1f); Report.Look(hasShape, Expected);
            var s = ring[rw]; rw = (rw + 1) % ring.Length; s.t = picT; s.pos = picP; s.rot = picQ; s.n = s.things = 0; s.shape.box = s.denied = -1; s.whole = searched; s.left = (x0 - cx) / fx; s.right = (x0 + sq - cx) / fx;
            for (int i = 0; i < 20; i++)           // best score first
            {
                if (scores[i] < MinScore || scores[i] > 1.01f) continue;
                float t = boxes[i * 4], l = boxes[i * 4 + 1], b = boxes[i * 4 + 2], r = boxes[i * 4 + 3]; int kind = Mathf.RoundToInt(classes[i]);
                if (r - l < .02f || b - t < .05f) continue;
                var x = new SeenBox
                {
                    u0 = (x0 + l * sq - cx) / fx, u1 = (x0 + r * sq - cx) / fx, v1 = -(t * sq - cy) / fy, v0 = -(b * sq - cy) / fy,
                    guess = -1, score = scores[i], cutTop = t < .015f, cutBottom = b > .985f, cutSide = l <= .01f || r >= .99f, player = -1, kind = kind
                };
                if (kind != 0) { if (s.things < s.thing.Length && scores[i] > .5f) s.thing[s.things++] = x; continue; }
                // the model often marks one person twice (whole body and upper body): keep the surer one
                int dup = -1; for (int k = 0; k < s.n && dup < 0; k++) if (Same(x, s.box[k])) dup = k;
                if (dup < 0 && s.n < s.box.Length) { dup = s.n; s.box[s.n++] = x; }
                if (i == shapeOf && dup >= 0) { if (hasShape) s.shape.box = dup; else if (asked) s.denied = dup; }
            }
            if (searched) foundAt = Time.unscaledTime; if (s.n > 0) somebodyAt = Time.unscaledTime;
            if (s.shape.box >= 0) { Shape(s.shape); s.shape.sure = sure[0]; Confirmed++; Remember(); } else { fGood = false; }
            if (Crowd) for (int i = 0; i < s.n; i++) Dress(ref s.box[i], s.shape.box == i ? s.shape : null);
            OnSeen?.Invoke(s);
        }
        // the colours of somebody's shirt, chest and waist: how red and how blue against green, and how bright against the room.
        // Only a few numbers in memory while a match runs, to tell friends apart when they cross
        void Dress(ref SeenBox b, BodyMask m)
        {
            float w = b.u1 - b.u0, h = b.v1 - b.v0, k = Mathf.Min(w, h * .45f), uc = (b.u0 + b.u1) * .5f; if (b.cutTop || k < .02f) return; bool a = Shirt(uc, k * .26f, b.v1 - k * .95f, b.v1 - k * .55f, m, out b.top), c = Shirt(uc, k * .26f, b.v1 - k * 1.45f, b.v1 - k * 1.0f, m, out b.low); b.dressed = a; if (!c) b.low = b.top;
        }
        bool Shirt(float uc, float half, float v0, float v1, BodyMask m, out Vector3 col)
        {
            col = Vector3.zero; float r = 0, gr = 0, bl = 0; int n = 0; for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++)
                {
                    float u = uc + (i / 4f - 1) * half, v = Mathf.Lerp(v0, v1, j / 8f); if (m != null && m.At(u, v) < .5f) continue; int x = (int)((u * fx + cx - x0) / sq * bn), y = (int)((-v * fy + cy) / sq * bn); if (x < 0 || y < 0 || x >= bn || y >= bn) continue; int o = (y * bn + x) * 3; r += pic[o]; gr += pic[o + 1]; bl += pic[o + 2]; n++;
                }
            if (n < 14) return false; r = r / n + 10; gr = gr / n + 10; bl = bl / n + 10; col = new Vector3(Mathf.Log(r / gr), Mathf.Log(bl / gr), Mathf.Log((r + gr + bl) / 3 / Mathf.Max(20, bright + 10))); return true;
        }
        float bright = 100; public float Bright => bright;             // 0 black .. 255
        // the outline model also says where the whole body's middle is and how big its circle: that is where to look next
        void Remember()
        {
            float hx = lm[33 * 5] / C, hy = lm[33 * 5 + 1] / C, ex = lm[34 * 5] / C, ey = lm[34 * 5 + 1] / C, r = Mathf.Sqrt((ex - hx) * (ex - hx) + (ey - hy) * (ey - hy)) * cropS; float next = Mathf.Clamp(r * 2.5f, cropS * .8f, cropS * 1.25f); bool ok = hx > .05f && hx < .95f && hy > .02f && hy < 1.1f && r > .02f; if (!ok) { hx = hy = .5f; next = cropS; }
            float px = (x0 + (cropX + hx * cropS) * sq - cx) / fx, py = -((cropY + hy * cropS) * sq - cy) / fy; var d = (picQ * new Vector3(px, py, 1)).normalized; float el = (float)(picT - fT); if (fGood && el > .01f && el < .4f) fVel = Vector3.Lerp(fVel, Vector3.ClampMagnitude((d - fDir) / el, 4), .5f); else fVel = Vector3.zero; fDir = d; fT = picT; fNextS = next; fGood = true;
        }
        // the outline model's answer in the shared u, v space
        void Shape(BodyMask o)
        {
            const int N = BodyMask.N, K = C / N;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float a = 0; for (int j = 0; j < K; j++) for (int i = 0; i < K; i++) a += mask[(y * K + j) * C + x * K + i];
                o.m[y * N + x] = (byte)(255 * Mathf.Clamp01(a / (K * K)));
            }
            // picture 0..1 -> u: u = (x0 + p * sq - cx) / fx ; column = (p - cropX) / cropS * N
            o.au = fx / sq / cropS * N; o.bu = ((cx - x0) / sq - cropX) / cropS * N; o.av = -fy / sq / cropS * N; o.bv = (cy / sq - cropY) / cropS * N;
            Vector2 P(int i) => new Vector2((x0 + (cropX + lm[i * 5] / C * cropS) * sq - cx) / fx, -((cropY + lm[i * 5 + 1] / C * cropS) * sq - cy) / fy);
            float V(int i) { float v = lm[i * 5 + 3]; return 1 / (1 + Mathf.Exp(-Mathf.Clamp(v, -20, 20))); }
            var hd = Vector2.zero; float hw = 0; for (int i = 0; i <= 10; i++) { float w = V(i) + .05f; hd += P(i) * w; hw += w; } hd /= hw;
            Vector2 sl = P(11), sr = P(12), hl = P(23), hr = P(24); var neck = (sl + sr) * .5f;
            o.shoulderV = neck.y; o.shoulderW = (sl - sr).magnitude; o.hipV = (hl.y + hr.y) * .5f; o.sureHips = V(23) > .5f && V(24) > .5f; o.sureMid = o.sureHips && V(11) > .5f && V(12) > .5f; o.mid = (sl.x + sr.x + hl.x + hr.x) * .25f; o.sureHead = V(0) > .4f || V(7) > .4f || V(8) > .4f;
            var up = hd - neck; o.head = hd + up.normalized * up.magnitude * .12f; o.headR = Mathf.Clamp(up.magnitude * .52f, .012f, .3f);
        }
        static bool Same(SeenBox a, SeenBox b)
        {
            float w = Mathf.Min(a.u1, b.u1) - Mathf.Max(a.u0, b.u0), h = Mathf.Min(a.v1, b.v1) - Mathf.Max(a.v0, b.v0); if (w <= 0 || h <= 0) return false;
            float i = w * h, aa = (a.u1 - a.u0) * (a.v1 - a.v0), bb = (b.u1 - b.u0) * (b.v1 - b.v0);
            return i > .7f * Mathf.Min(aa, bb) || i > .45f * (aa + bb - i);
        }

#if UNITY_EDITOR
        // for the build's own check: the next picture, filled in by hand
        public void CheckPut(double t, Vector3 p, Quaternion q, Action<Seen> fill) { Wanted = true; Broken = false; var s = ring[rw]; rw = (rw + 1) % ring.Length; s.t = t; s.pos = p; s.rot = q; s.n = s.things = 0; s.shape.box = s.denied = -1; s.whole = true; s.left = -.5f; s.right = .5f; fill(s); if (s.shape.box >= 0) Confirmed++; OnSeen?.Invoke(s); }
#endif
        // the phone's map was corrected: everything remembered is moved along
        public void MapMoved(Vector3 from, Vector3 to, Quaternion turn)
        {
            foreach (var s in ring) { s.pos = turn * (s.pos - from) + to; s.rot = turn * s.rot; } picP = turn * (picP - from) + to; picQ = turn * picQ; fDir = turn * fDir; fVel = turn * fVel;
        }
        // the pictures of the last moments before t
        public void Before(double t, double max, Action<Seen> what) { foreach (var s in ring) if (s.t < t && t - s.t < max) what(s); }
        // the picture nearest to moment t (null if none within 'max' seconds), and the newest one's time
        public Seen Near(double t, double max) { Seen b = null; foreach (var s in ring) { double d = Math.Abs(s.t - t); if (d < max) { max = d; b = s; } } return b; }
        public double Newest => ring[(rw + ring.Length - 1) % ring.Length].t;
    }
}
