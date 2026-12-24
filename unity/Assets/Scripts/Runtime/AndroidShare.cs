// Gives the app's own file to Android's sharing (Quick Share, Bluetooth, WhatsApp ...). Android wants a shared file in a public place, so a
// copy is put into Downloads / WARDOOR first, once for every version (Android 10 and newer).
using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace TorchTag
{
    public static class AndroidShare
    {
        public static volatile float Part; public static volatile bool Working; public static volatile string Trouble; static volatile string ready; const string Pref = "sd-apk-copy";
        // where this app was installed from
        public static string Apk { get { var p = Application.dataPath; return Application.platform == RuntimePlatform.Android && p.EndsWith(".apk") ? p : null; } }
        static AndroidJavaObject Activity() { using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) return up.GetStatic<AndroidJavaObject>("currentActivity"); }
        public static void Send(string version)
        {
            if (Working || Apk == null) return; Trouble = null; ready = null; Part = 0; Working = true; string apk = Apk, name = "WARDOOR-" + version + ".apk", old = PlayerPrefs.GetString(Pref, ""), had = old.StartsWith(version + "|") ? old.Substring(version.Length + 1) : null; new Thread(() =>
            {
                AndroidJNI.AttachCurrentThread(); try
                {
                    int sdk; using (var v = new AndroidJavaClass("android.os.Build$VERSION")) sdk = v.GetStatic<int>("SDK_INT"); if (sdk < 29) { Trouble = "THIS ANDROID IS TOO OLD FOR IT. USE THE SQUARE"; return; } long size = new FileInfo(apk).Length;
                    using (var act = Activity()) using (var cr = act.Call<AndroidJavaObject>("getContentResolver"))
                    {
                        if (had != null) try { using (var u = Uri(had)) using (var fd = cr.Call<AndroidJavaObject>("openFileDescriptor", u, "r")) if (fd != null) { long n = fd.Call<long>("getStatSize"); fd.Call("close"); if (n == size) { Part = 1; ready = had; return; } } } catch { }
                        using (var val = new AndroidJavaObject("android.content.ContentValues")) using (var dl = new AndroidJavaClass("android.provider.MediaStore$Downloads")) using (var where = dl.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                        {
                            val.Call("put", "_display_name", name); val.Call("put", "mime_type", "application/vnd.android.package-archive"); val.Call("put", "relative_path", "Download/WARDOOR");
                            using (var u = cr.Call<AndroidJavaObject>("insert", where, val)) { if (u == null) { Trouble = "ANDROID DID NOT TAKE THE FILE. USE THE SQUARE"; return; } using (var o = cr.Call<AndroidJavaObject>("openOutputStream", u)) using (var f = new FileStream(apk, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20)) { var b = new byte[1 << 20]; var sb = new sbyte[1 << 20]; long at = 0; int n; while ((n = f.Read(b, 0, b.Length)) > 0) { Buffer.BlockCopy(b, 0, sb, 0, n); o.Call("write", sb, 0, n); at += n; Part = at / (float)size; } o.Call("flush"); o.Call("close"); } ready = u.Call<string>("toString"); }
                        }
                    }
                }
                catch (Exception e) { Debug.Log("Room Wars: sharing: " + e.Message); Trouble = "THIS DID NOT WORK. USE THE SQUARE"; }
                finally { AndroidJNI.DetachCurrentThread(); if (ready == null) Working = false; }
            }) { IsBackground = true, Name = "wd-copy" }.Start();
        }
        // a few words for a friend: the number of the room
        public static void Text(string s)
        {
            if (Application.platform != RuntimePlatform.Android) { GUIUtility.systemCopyBuffer = s; return; } try { using (var act = Activity()) using (var it = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND")) using (var ic = new AndroidJavaClass("android.content.Intent")) { it.Call<AndroidJavaObject>("setType", "text/plain").Dispose(); it.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", s).Dispose(); using (var ch = ic.CallStatic<AndroidJavaObject>("createChooser", it, "Send the number")) act.Call("startActivity", ch); } } catch (Exception e) { Debug.Log("Room Wars: sharing a text: " + e.Message); }
        }
        static AndroidJavaObject Uri(string s) { using (var c = new AndroidJavaClass("android.net.Uri")) return c.CallStatic<AndroidJavaObject>("parse", s); }
        // on the page, every picture: when the copy is there, Android asks to whom
        public static void Tick(string version)
        {
            if (ready == null) return; string s = ready; ready = null; Working = false; PlayerPrefs.SetString(Pref, version + "|" + s); PlayerPrefs.Save(); try
            {
                using (var act = Activity()) using (var u = Uri(s)) using (var it = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND")) using (var ic = new AndroidJavaClass("android.content.Intent")) using (var cc = new AndroidJavaClass("android.content.ClipData")) using (var cl = cc.CallStatic<AndroidJavaObject>("newRawUri", "WARDOOR", u))
                { it.Call<AndroidJavaObject>("setType", "application/vnd.android.package-archive").Dispose(); it.Call<AndroidJavaObject>("putExtra", "android.intent.extra.STREAM", u).Dispose(); it.Call("setClipData", cl); it.Call<AndroidJavaObject>("addFlags", 1).Dispose(); using (var ch = ic.CallStatic<AndroidJavaObject>("createChooser", it, "Send WARDOOR")) act.Call("startActivity", ch); }
            }
            catch (Exception e) { Debug.Log("Room Wars: sharing: " + e.Message); Trouble = "THIS DID NOT WORK. USE THE SQUARE"; }
        }
    }
}
