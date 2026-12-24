// Android network helpers for local multiplayer.
// 1) Multicast lock: many phones throw away Wi-Fi broadcast packets to save battery, so "GAMES NEARBY" stayed empty.
// 2) Use the Wi-Fi network: when the Wi-Fi or hotspot has no internet, Android sends traffic over mobile data instead,
//    so the phones never reached each other. While in multiplayer the game binds to the Wi-Fi network; it lets go
//    when you leave (so the update check and other internet use go back to normal).
using System;
using UnityEngine;

namespace TorchTag
{
    public static class AndroidNet
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject mlock, wlock;
        static bool bound;
        static AndroidJavaObject Activity()
        {
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) return up.GetStatic<AndroidJavaObject>("currentActivity");
        }
#endif
        public static string Info = "";        // what the multiplayer screen can show when something is wrong

        // the phone's own page for the hotspot, or for the Wi-Fi: one tap instead of a search
        public static void OpenSettings(bool hotspot)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var act = Activity())
                {
                    if (hotspot) try { using (var it = new AndroidJavaObject("android.content.Intent")) { it.Call<AndroidJavaObject>("setClassName", "com.android.settings", "com.android.settings.TetherSettings").Dispose(); act.Call("startActivity", it); return; } } catch (Exception e) { Debug.Log("Room Wars: hotspot page: " + e.Message); }
                    using (var it = new AndroidJavaObject("android.content.Intent", hotspot ? "android.settings.WIRELESS_SETTINGS" : "android.settings.WIFI_SETTINGS")) act.Call("startActivity", it);
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: network page: " + e.Message); }
#endif
        }

        public static void Acquire()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var act = Activity())
                {
                    if (mlock == null)
                    {
                        using (var ctx = act.Call<AndroidJavaObject>("getApplicationContext"))
                        using (var wm = ctx.Call<AndroidJavaObject>("getSystemService", "wifi"))
                        {
                            if (wm != null)
                            {
                                mlock = wm.Call<AndroidJavaObject>("createMulticastLock", "roomwars");
                                mlock.Call("setReferenceCounted", false);
                                mlock.Call("acquire");
                                // 3) Low-latency Wi-Fi: normally the Wi-Fi chip naps between packets and adds 50-200 ms bumps
                                try
                                {
                                    int sdk; using (var v = new AndroidJavaClass("android.os.Build$VERSION")) sdk = v.GetStatic<int>("SDK_INT");
                                    wlock = wm.Call<AndroidJavaObject>("createWifiLock", sdk >= 29 ? 4 : 3, "roomwars");
                                    wlock.Call("setReferenceCounted", false); wlock.Call("acquire");
                                }
                                catch (Exception e) { wlock = null; Debug.Log("Room Wars: wifi lock: " + e.Message); }
                            }
                        }
                    }
                    // bind to the Wi-Fi network if this phone is a Wi-Fi client (the hotspot phone itself has none: fine)
                    using (var cm = act.Call<AndroidJavaObject>("getSystemService", "connectivity"))
                    {
                        var nets = cm.Call<AndroidJavaObject[]>("getAllNetworks");
                        bool found = false;
                        if (nets != null)
                            foreach (var n in nets)
                            {
                                if (n == null) continue;
                                using (var caps = cm.Call<AndroidJavaObject>("getNetworkCapabilities", n))
                                    if (!found && caps != null && caps.Call<bool>("hasTransport", 1))   // TRANSPORT_WIFI
                                    { bound = cm.Call<bool>("bindProcessToNetwork", n); found = true; }
                                n.Dispose();
                            }
                        Info = found ? (bound ? "" : "Could not use the Wi-Fi network.") : "";
                    }
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: network setup: " + e.Message); }
#endif
        }

        public static void Release()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { if (mlock != null) { mlock.Call("release"); mlock.Dispose(); mlock = null; } } catch { }
            try { if (wlock != null) { wlock.Call("release"); wlock.Dispose(); wlock = null; } } catch { }
            if (!bound) return;
            try
            {
                using (var act = Activity())
                using (var cm = act.Call<AndroidJavaObject>("getSystemService", "connectivity"))
                {
                    // bindProcessToNetwork(null): call by explicit signature (a null argument has no type for Unity to match)
                    var mid = AndroidJNIHelper.GetMethodID(cm.GetRawClass(), "bindProcessToNetwork", "(Landroid/net/Network;)Z");
                    AndroidJNI.CallBooleanMethod(cm.GetRawObject(), mid, new jvalue[] { new jvalue { l = IntPtr.Zero } });
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: network release: " + e.Message); }
            bound = false;
#endif
        }
    }
}
