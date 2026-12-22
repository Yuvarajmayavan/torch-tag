// Puts a player's face into the game: the front camera (or a photo from the gallery) is read on the phone itself by two small
// models (MediaPipe face finder and 478 face points, Apache 2.0). Nothing leaves the phone except to friends in the same room.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    // one picture, upright, first row on top
    public class RgbPic { public byte[] d; public int w, h; public Color At(int x, int y) { int o = (Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)) * 3; return new Color(d[o] / 255f, d[o + 1] / 255f, d[o + 2] / 255f); } }

    public class FaceFinder : IDisposable
    {
        Eyes.Net1 find, points; int iBox, iScore, iPts = -1, iFlag = -1; readonly float[] inA = new float[128 * 128 * 3], inB = new float[256 * 256 * 3], box = new float[896 * 16], cls = new float[896], pt = new float[1434], fl = new float[1], fl2 = new float[1]; byte[] bytesA, bytesB; float[] anchors;
        public string Error;
        public FaceFinder(byte[] a, byte[] b)
        {
            find = new Eyes.Net1(a, 2); points = new Eyes.Net1(b, 2); iBox = find.OutSize(0) == 896 * 16 * 4 ? 0 : 1; iScore = 1 - iBox; for (int k = 0; k < 3; k++) { if (points.OutSize(k) == 1434 * 4) iPts = k; else if (iFlag < 0) iFlag = k; }
            bytesA = new byte[inA.Length * 4]; bytesB = new byte[inB.Length * 4]; var l = new List<float>(); foreach (var (g, k) in new[] { (16, 2), (8, 6) }) for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) for (int q = 0; q < k; q++) { l.Add((x + .5f) / g); l.Add((y + .5f) / g); } anchors = l.ToArray();
        }
        public void Dispose() { find?.Dispose(); points?.Dispose(); find = points = null; }

        // the best face: middle, size and turn, in pixels
        // looks in one square of the picture (left, top, side)
        bool Detect(RgbPic p, float left, float top, float s, out Vector2 c, out float size, out float roll)
        {
            c = Vector2.zero; size = roll = 0; float ox = -left, oy = -top, k = s / 128; int o = 0, step = Mathf.Max(1, (int)(k / 3));
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) { float r = 0, g = 0, b = 0; int n = 0; int x0 = (int)(x * k - ox), y0 = (int)(y * k - oy); for (int j = y0; j < y0 + k; j += step) { if (j < 0 || j >= p.h) continue; for (int i = x0; i < x0 + k; i += step) { if (i < 0 || i >= p.w) continue; int q = (j * p.w + i) * 3; r += p.d[q]; g += p.d[q + 1]; b += p.d[q + 2]; n++; } } if (n > 0) { r /= n; g /= n; b /= n; } inA[o++] = r / 127.5f - 1; inA[o++] = g / 127.5f - 1; inA[o++] = b / 127.5f - 1; }
            Buffer.BlockCopy(inA, 0, bytesA, 0, bytesA.Length); if (Lite.TfLiteTensorCopyFromBuffer(find.inp, bytesA, (UIntPtr)(uint)bytesA.Length) != 0 || Lite.TfLiteInterpreterInvoke(find.it) != 0) return false; find.Out(iBox, box); find.Out(iScore, cls);
            // the biggest of the sure ones, so a friend in the background isn't taken
            int best = -1; float area = 0; for (int i = 0; i < 896; i++) { if (cls[i] < .85f) continue; float a = Mathf.Abs(box[i * 16 + 2]) * (.5f + Sig(cls[i])); if (a > area) { area = a; best = i; } } if (best < 0) return false;
            int e = best * 16; float ax = anchors[best * 2], ay = anchors[best * 2 + 1]; c = new Vector2((box[e] / 128 + ax) * s - ox, (box[e + 1] / 128 + ay) * s - oy); size = Mathf.Max(box[e + 2], box[e + 3]) / 128 * s * 1.5f; roll = Mathf.Atan2(box[e + 7] - box[e + 5], box[e + 6] - box[e + 4]); return size > 24;
        }
        static float Sig(float x) => 1 / (1 + Mathf.Exp(-Mathf.Clamp(x, -50, 50)));
        bool Points(RgbPic p, Vector2 c, float size, float roll, Vector3[] o)
        {
            float ca = Mathf.Cos(roll), sa = Mathf.Sin(roll), k = size / 256; int q = 0;
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) { float u = (x - 127.5f) * k, v = (y - 127.5f) * k, px = c.x + ca * u - sa * v, py = c.y + sa * u + ca * v; int x0 = Mathf.Clamp((int)px, 0, p.w - 2), y0 = Mathf.Clamp((int)py, 0, p.h - 2); float fx = Mathf.Clamp01(px - x0), fy = Mathf.Clamp01(py - y0); int a = (y0 * p.w + x0) * 3, b = a + p.w * 3; for (int j = 0; j < 3; j++) inB[q++] = ((p.d[a + j] * (1 - fx) + p.d[a + 3 + j] * fx) * (1 - fy) + (p.d[b + j] * (1 - fx) + p.d[b + 3 + j] * fx) * fy) / 255f; }
            Buffer.BlockCopy(inB, 0, bytesB, 0, bytesB.Length); if (Lite.TfLiteTensorCopyFromBuffer(points.inp, bytesB, (UIntPtr)(uint)bytesB.Length) != 0 || Lite.TfLiteInterpreterInvoke(points.it) != 0) return false; points.Out(iPts, pt); points.Out(iFlag, fl); points.Out(3 - iPts - iFlag, fl2); if (Mathf.Max(fl[0], fl2[0]) < 3) return false;
            for (int i = 0; i < 478; i++) { float u = (pt[i * 3] - 128) * k, v = (pt[i * 3 + 1] - 128) * k; o[i] = new Vector3(c.x + ca * u - sa * v, c.y + sa * u + ca * v, pt[i * 3 + 2] * k); } return true;
        }
        static void Frame(Vector3[] o, out Vector2 c, out float size, out float roll, float margin) { Vector2 lo = Vector2.one * 1e9f, hi = -lo; var e = o[263] - o[33]; roll = Mathf.Atan2(e.y, e.x); for (int i = 0; i < 468; i++) { lo = Vector2.Min(lo, o[i]); hi = Vector2.Max(hi, o[i]); } c = (lo + hi) / 2; size = Mathf.Max(hi.x - lo.x, hi.y - lo.y) * margin; }
        // finds the 478 points of the nearest face, in pixels. had = the last picture had a face at o (faster, steadier)
        // deep: a photo from the gallery, where the face may be small, is also searched piece by piece
        public bool Find(RgbPic p, Vector3[] o, bool had, bool deep = false)
        {
            Vector2 c; float size, roll; if (had) { Frame(o, out c, out size, out roll, 1.5f); if (Points(p, c, size, roll, o)) return true; }
            float S = Mathf.Max(p.w, p.h); bool ok = Detect(p, (p.w - S) / 2, (p.h - S) / 2, S, out c, out size, out roll) && Points(p, c, size, roll, o);
            if (!ok && deep) foreach (float part in new[] { .5f, .28f }) { float q = Mathf.Max(96, S * part), best = 0; for (float y = 0; y < p.h - q * .25f; y += q * .5f) for (float x = 0; x < p.w - q * .25f; x += q * .5f) if (Detect(p, x, y, q, out var c1, out float s1, out float r1) && s1 > best) { best = s1; c = c1; size = s1; roll = r1; } ok = best > 0 && Points(p, c, size, roll, o); if (ok) break; }
            if (!ok) return false; Frame(o, out c, out size, out roll, 1.5f); return Points(p, c, size, roll, o);
        }

        // the straightened photo of the face, ready to be kept
        public static FacePic Cut(RgbPic p, Vector3[] o, string name)
        {
            Frame(o, out var c, out float size, out float roll, 1.24f); const int S = 512; float ca = Mathf.Cos(roll), sa = Mathf.Sin(roll), k = size / S; var t = new Texture2D(S, S, TextureFormat.RGB24, false); var px = new Color32[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float u = (x + .5f - S / 2f) * k, v = (y + .5f - S / 2f) * k, fx = c.x + ca * u - sa * v - .5f, fy = c.y + sa * u + ca * v - .5f; int x0 = Mathf.Clamp((int)fx, 0, p.w - 2), y0 = Mathf.Clamp((int)fy, 0, p.h - 2); float a = Mathf.Clamp01(fx - x0), b = Mathf.Clamp01(fy - y0); int q = (y0 * p.w + x0) * 3, r = q + p.w * 3;
                    byte C(int j) => (byte)((p.d[q + j] * (1 - a) + p.d[q + 3 + j] * a) * (1 - b) + (p.d[r + j] * (1 - a) + p.d[r + 3 + j] * a) * b + .5f); px[(S - 1 - y) * S + x] = new Color32(C(0), C(1), C(2), 255);
                }
            t.SetPixels32(px); t.Apply(); var f = new FacePic { name = name, jpg = t.EncodeToJPG(84) }; if (Application.isPlaying) UnityEngine.Object.Destroy(t); else UnityEngine.Object.DestroyImmediate(t);
            for (int i = 0; i < FacePic.N; i++) { float dx = o[i].x - c.x, dy = o[i].y - c.y; f.pts[i] = new Vector3((ca * dx + sa * dy) / size + .5f, (-sa * dx + ca * dy) / size + .5f, o[i].z / size); }
            f.Measure(); return f;
        }

        // what is wrong with this view of the face, or null if it is good. strict: live camera, loose: a chosen photo
        public static string Judge(RgbPic p, Vector3[] o, bool strict)
        {
            Vector2 lo = Vector2.one * 1e9f, hi = -lo; for (int i = 0; i < 468; i++) { lo = Vector2.Min(lo, o[i]); hi = Vector2.Max(hi, o[i]); } float H = hi.y - lo.y, W = hi.x - lo.x; float D(int a, int b) => ((Vector2)(o[a] - o[b])).magnitude;
            if (strict) { if (H < p.h * .34f) return "COME CLOSER"; if (H > p.h * .86f) return "A LITTLE FURTHER"; if (lo.x < 2 || hi.x > p.w - 2 || lo.y < 2 || hi.y > p.h - 2) return "FACE INTO THE FRAME"; } else if (H < 110) return "THE FACE IS TOO SMALL IN THIS PHOTO";
            float l = D(1, 234), r = D(1, 454), yaw = Mathf.Abs(l - r) / (l + r); if (yaw > (strict ? .17f : .3f)) return "LOOK STRAIGHT AHEAD"; float up = D(1, 10), dn = D(1, 152), pit = up / Mathf.Max(1, dn); if (pit < (strict ? .84f : .7f)) return "CHIN DOWN A LITTLE"; if (pit > (strict ? 1.6f : 1.9f)) return "CHIN UP A LITTLE";
            if (D(13, 14) > H * (strict ? .035f : .06f)) return "CLOSE YOUR MOUTH"; if (strict && (D(159, 145) + D(386, 374)) / Mathf.Max(1, D(33, 133) + D(362, 263)) < .13f) return "OPEN YOUR EYES";
            float Lu(int i) { float s = 0; int n = 0; int R = Mathf.Max(1, (int)(W * .03f)); for (int y = -R; y <= R; y += 2) for (int x = -R; x <= R; x += 2) { var c = p.At((int)o[i].x + x, (int)o[i].y + y); s += c.r * .3f + c.g * .59f + c.b * .11f; n++; } return s / n; }
            float a1 = (Lu(50) + Lu(118) + Lu(205)) / 3, b1 = (Lu(280) + Lu(347) + Lu(425)) / 3; if ((a1 + b1) / 2 < .13f) return "MORE LIGHT ON THE FACE"; if (strict && Mathf.Abs(a1 - b1) / (a1 + b1) > .3f) return "TURN TOWARDS THE LIGHT"; return null;
        }
    }

    public class FaceScan : MonoBehaviour
    {
        public static FaceScan I; public Texture View => web; public WebCamTexture Web => web; public string Hint = ""; public float Hold; public bool HasFace, Failed; public readonly Vector3[] Pts = new Vector3[478]; public int PicW, PicH; public Action<FacePic> OnFace; public Action<string> OnSay;
        WebCamTexture web; Thread th; readonly AutoResetEvent go = new AutoResetEvent(false); volatile bool stop; volatile int step; Color32[] px; RgbPic pic = new RgbPic(), oneShot; readonly Vector3[] work = new Vector3[478]; bool had, found; string judged; int rot; bool flip; string title; byte[] m1, m2; float openAt; string pickPath; bool fromPhoto; volatile string err;

        void Awake() { I = this; }
        void Models() { if (m1 != null) return; var a = Resources.Load<TextAsset>("face_find"); var b = Resources.Load<TextAsset>("face_points"); if (!a || !b) { Failed = true; return; } m1 = a.bytes; m2 = b.bytes; Resources.UnloadAsset(a); Resources.UnloadAsset(b); }
        void Run() { if (th != null) return; Models(); if (Failed) return; stop = false; step = 0; th = new Thread(Work) { IsBackground = true, Name = "rw-face" }; th.Start(); }
        // live camera
        public void Open(string forWhom)
        {
            title = forWhom; Hint = "STARTING THE CAMERA"; Hold = 0; HasFace = had = false; fromPhoto = false; openAt = Time.unscaledTime; Run(); if (Application.isEditor) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            // somebody who has not played yet was never asked for the camera
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)) { asked = true; Hint = "PLEASE ALLOW THE CAMERA"; UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera); return; }
#endif
            Camera();
        }
        bool asked;
        void Camera()
        {
            asked = false; Hint = "STARTING THE CAMERA"; openAt = Time.unscaledTime; string dev = null; foreach (var d in WebCamTexture.devices) if (d.isFrontFacing) { dev = d.name; break; }
            if (dev == null) { Hint = "NO FRONT CAMERA. CHOOSE A PHOTO"; return; } web = new WebCamTexture(dev, 1280, 720, 30); web.Play();
        }
        public void Close() { asked = false; if (web) { web.Stop(); Destroy(web); web = null; } stop = true; go.Set(); th = null; HasFace = false; Hold = 0; step = 0; }
        void OnDestroy() { Close(); }

        // a photo from the gallery, through Android's own picker
        public void Pick(string forWhom)
        {
            title = forWhom; pickPath = Path.Combine(Application.persistentDataPath, "pick.jpg"); try { File.Delete(pickPath); File.Delete(pickPath + ".none"); } catch { }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var act = up.GetStatic<AndroidJavaObject>("currentActivity")) using (var cls = new AndroidJavaClass("com.yuvaraj.roomwars.PickActivity")) using (var it = new AndroidJavaObject("android.content.Intent", act, cls)) { it.Call<AndroidJavaObject>("putExtra", "out", pickPath).Dispose(); act.Call("startActivity", it); }
            }
            catch (Exception e) { Debug.Log("Room Wars: photo picker: " + e.Message); pickPath = null; OnSay?.Invoke("THE GALLERY COULDN'T BE OPENED"); }
#endif
        }
        void PollPick()
        {
            if (pickPath == null) return; if (File.Exists(pickPath + ".none")) { try { File.Delete(pickPath + ".none"); } catch { } pickPath = null; return; } if (!File.Exists(pickPath)) return;
            byte[] b = null; try { b = File.ReadAllBytes(pickPath); File.Delete(pickPath); } catch (Exception e) { Debug.Log("Room Wars: photo: " + e.Message); } pickPath = null; if (b != null) FromPhoto(b);
        }
        public void FromPhoto(byte[] file) { var t = new Texture2D(2, 2, TextureFormat.RGB24, false); if (!t.LoadImage(file, false)) { Destroy(t); OnSay?.Invoke("THIS PHOTO CAN'T BE READ"); return; } oneShot = Of(t); Destroy(t); Run(); }
        static RgbPic Of(Texture2D t) { var c = t.GetPixels32(); int w = t.width, h = t.height; var p = new RgbPic { w = w, h = h, d = new byte[w * h * 3] }; int o = 0; for (int y = h - 1; y >= 0; y--) for (int x = 0; x < w; x++) { var q = c[y * w + x]; p.d[o++] = q.r; p.d[o++] = q.g; p.d[o++] = q.b; } return p; }

        void Update()
        {
            PollPick();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (asked && Time.frameCount % 10 == 0) { if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)) Camera(); else if (Application.isFocused && Time.unscaledTime - openAt > 2) Hint = "NO CAMERA PERMISSION. CHOOSE A PHOTO"; }
#endif
            if (err != null) { Debug.Log("Room Wars: face finder: " + err); err = null; Failed = true; Hint = "NOT SUPPORTED ON THIS PHONE"; OnSay?.Invoke(Hint); }
            if (step == 2) Finished(); if (step != 0 || th == null) return;
            if (oneShot != null) { pic = oneShot; oneShot = null; fromPhoto = true; had = false; step = 1; go.Set(); return; }
            if (web && web.isPlaying && web.didUpdateThisFrame && web.width > 32) { int n = web.width * web.height; if (px == null || px.Length != n) px = new Color32[n]; web.GetPixels32(px); webW = web.width; webH = web.height; used = missed % 3 == 2 ? missed / 3 % 4 * 90 : good; rot = (web.videoRotationAngle + used) % 360; flip = web.videoVerticallyMirrored; fromPhoto = false; step = 1; go.Set(); }
            else if (web && Time.unscaledTime - openAt > 6 && web.width <= 32) Hint = "CAMERA BUSY. CHOOSE A PHOTO";
        }
        // upright picture from what the camera gives (it may lie on its side)
        void Turn()
        {
            int sw = webW, sh = webH; bool side = rot == 90 || rot == 270; int w = side ? sh : sw, h = side ? sw : sh; if (pic.d == null || pic.d.Length != w * h * 3) pic = new RgbPic { d = new byte[w * h * 3] }; pic.w = w; pic.h = h; int o = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int sx, sy; switch (rot) { case 90: sx = y; sy = flip ? sh - 1 - x : x; break; case 180: sx = sw - 1 - x; sy = flip ? sh - 1 - y : y; break; case 270: sx = sw - 1 - y; sy = flip ? x : sh - 1 - x; break; default: sx = x; sy = flip ? y : sh - 1 - y; break; }
                    var c = px[sy * sw + sx]; pic.d[o++] = c.r; pic.d[o++] = c.g; pic.d[o++] = c.b;
                }
        }
        int webW, webH;
        // some phones say the wrong thing about which way their front camera lies: while no face is found, every third picture is tried
        // another way round, and the way that shows a face is kept
        int used, good, missed; public int Angle => web ? (web.videoRotationAngle + good) % 360 : 0;
        void Work()
        {
            FaceFinder f = null; try { f = new FaceFinder(m1, m2); while (true) { go.WaitOne(); if (stop) break; if (step != 1) continue; if (!fromPhoto) Turn(); found = f.Find(pic, work, had, fromPhoto); judged = found ? FaceFinder.Judge(pic, work, !fromPhoto) : null; step = 2; } } catch (Exception e) { if (!stop) err = e.GetType().Name + ": " + e.Message; } finally { f?.Dispose(); }
        }
        void Finished()
        {
            step = 0; HasFace = had = found; PicW = pic.w; PicH = pic.h; if (found) Array.Copy(work, Pts, 478);
            if (fromPhoto) { fromPhoto = false; had = false; HasFace = false; if (!found) { OnSay?.Invoke("NO FACE FOUND. USE A CLEAR FRONT PHOTO"); return; } if (judged != null) { OnSay?.Invoke(judged); return; } OnFace?.Invoke(FaceFinder.Cut(pic, Pts, title)); return; }
            if (!found) { missed++; Hint = "PUT YOUR FACE IN THE FRAME"; Hold = 0; return; } missed = 0; good = used; if (judged != null) { Hint = judged; Hold = Mathf.Max(0, Hold - .2f); return; }
            Hint = "HOLD STILL"; Hold += .13f; if (Hold >= 1) { Hold = 0; var face = FaceFinder.Cut(pic, Pts, title); TT.Vibrate(60); OnFace?.Invoke(face); }
        }
    }

    // the points of the face, drawn as a fine glowing net over the camera picture
    public class FaceNet : MaskableGraphic
    {
        public bool mirror = true; Vector3[] p; int w, h; float glow; static int[] edges;
        public void Set(Vector3[] pts, int pw, int ph, float k) { p = pts; w = pw; h = ph; glow = k; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (p == null || w == 0) return; if (edges == null) { var t = FacePic.Tris; if (t == null) return; var set = new HashSet<int>(); var l = new List<int>(); for (int i = 0; i < t.Length; i += 3) for (int k = 0; k < 3; k++) { int a = t[i + k], b = t[i + (k + 1) % 3]; int key = Mathf.Min(a, b) * 1000 + Mathf.Max(a, b); if (set.Add(key)) { l.Add(a); l.Add(b); } } edges = l.ToArray(); }
            var r = rectTransform.rect; Vector2 P(int i) { float u = p[i].x / w, v = p[i].y / h; if (mirror) u = 1 - u; return new Vector2(r.xMin + u * r.width, r.yMax - v * r.height); }
            var c = (Color32)new Color(color.r, color.g, color.b, color.a * (.28f + .5f * glow)); var vt = UIVertex.simpleVert; vt.color = c;
            for (int i = 0; i < edges.Length; i += 2) { Vector2 a = P(edges[i]), b = P(edges[i + 1]), d = (b - a).normalized, n = new Vector2(-d.y, d.x) * 1.1f; int o = vh.currentVertCount; vt.position = a - n; vh.AddVert(vt); vt.position = a + n; vh.AddVert(vt); vt.position = b + n; vh.AddVert(vt); vt.position = b - n; vh.AddVert(vt); vh.AddTriangle(o, o + 1, o + 2); vh.AddTriangle(o, o + 2, o + 3); }
        }
    }
}
