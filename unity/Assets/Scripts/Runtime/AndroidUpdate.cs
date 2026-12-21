// In-app APK update (Android): the new version downloads inside the game with Android's own download service
// (shows progress, survives the screen turning off), then Android's installer opens straight away.
// Android always asks the player to tap INSTALL for an app that isn't from the Play Store; the first time it also
// asks to allow installs from Room Wars. Anything that fails falls back to the browser download.
using System;
using UnityEngine;

namespace TorchTag
{
    public static class AndroidUpdate
    {
        public enum State { None, Running, Done, Failed }
        const string PrefId = "rw-update-dl";

        static AndroidJavaObject Activity()
        {
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) return up.GetStatic<AndroidJavaObject>("currentActivity");
        }
        static AndroidJavaObject Manager(AndroidJavaObject act) => act.Call<AndroidJavaObject>("getSystemService", "download");
        static int Sdk { get { using (var v = new AndroidJavaClass("android.os.Build$VERSION")) return v.GetStatic<int>("SDK_INT"); } }

        // start downloading; returns false if Android's download service isn't usable (then use the browser)
        public static bool Start(string url, string version)
        {
            if (Application.platform != RuntimePlatform.Android) return false;
            try
            {
                using (var act = Activity())
                using (var dm = Manager(act))
                {
                    long old = long.Parse(PlayerPrefs.GetString(PrefId, "-1"));
                    if (old >= 0) { try { dm.Call<int>("remove", new long[] { old }); } catch { } }
                    using (var uri = new AndroidJavaClass("android.net.Uri").CallStatic<AndroidJavaObject>("parse", url))
                    using (var rq = new AndroidJavaObject("android.app.DownloadManager$Request", uri))
                    {
                        rq.Call<AndroidJavaObject>("setTitle", "Room Wars " + version);
                        rq.Call<AndroidJavaObject>("setDescription", "Downloading the new version");
                        rq.Call<AndroidJavaObject>("setMimeType", "application/vnd.android.package-archive");
                        rq.Call<AndroidJavaObject>("setNotificationVisibility", 0);         // visible while running
                        // the app's own download folder: no storage permission needed, Android cleans it on uninstall
                        rq.Call<AndroidJavaObject>("setDestinationInExternalFilesDir", act, "Download", "RoomWars-" + version + ".apk");
                        long id = dm.Call<long>("enqueue", rq);
                        PlayerPrefs.SetString(PrefId, id.ToString()); PlayerPrefs.Save();
                        return true;
                    }
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: in-app download failed to start: " + e.Message); return false; }
        }

        public static State Poll(out long done, out long total)
        {
            done = 0; total = 0;
            if (Application.platform != RuntimePlatform.Android) return State.None;
            try
            {
                long id = long.Parse(PlayerPrefs.GetString(PrefId, "-1"));
                if (id < 0) return State.None;
                using (var act = Activity())
                using (var dm = Manager(act))
                using (var q = new AndroidJavaObject("android.app.DownloadManager$Query"))
                {
                    q.Call<AndroidJavaObject>("setFilterById", new long[] { id });
                    using (var c = dm.Call<AndroidJavaObject>("query", q))
                    {
                        if (c == null) return State.Failed;
                        try
                        {
                            if (!c.Call<bool>("moveToFirst")) return State.Failed;
                            int status = c.Call<int>("getInt", c.Call<int>("getColumnIndex", "status"));
                            done = c.Call<long>("getLong", c.Call<int>("getColumnIndex", "bytes_so_far"));
                            total = c.Call<long>("getLong", c.Call<int>("getColumnIndex", "total_size"));
                            if (status == 8) return State.Done;          // STATUS_SUCCESSFUL
                            if (status == 16) return State.Failed;       // STATUS_FAILED
                            return State.Running;                        // pending, running or paused (waiting for Wi-Fi)
                        }
                        finally { c.Call("close"); }
                    }
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: download check failed: " + e.Message); return State.Failed; }
        }

        // Android 8+: Room Wars needs the "install unknown apps" switch once
        public static bool CanInstall()
        {
            if (Application.platform != RuntimePlatform.Android) return false;
            try
            {
                if (Sdk < 26) return true;
                using (var act = Activity()) using (var pm = act.Call<AndroidJavaObject>("getPackageManager")) return pm.Call<bool>("canRequestPackageInstalls");
            }
            catch { return true; }
        }
        public static void OpenInstallPermission()
        {
            try
            {
                using (var act = Activity())
                using (var uri = new AndroidJavaClass("android.net.Uri").CallStatic<AndroidJavaObject>("parse", "package:" + act.Call<string>("getPackageName")))
                using (var it = new AndroidJavaObject("android.content.Intent", "android.settings.MANAGE_UNKNOWN_APP_SOURCES", uri))
                    act.Call("startActivity", it);
            }
            catch (Exception e) { Debug.Log("Room Wars: install settings failed: " + e.Message); }
        }

        // opens Android's installer for the finished download; false = do it from the browser instead
        public static bool Install()
        {
            try
            {
                long id = long.Parse(PlayerPrefs.GetString(PrefId, "-1"));
                if (id < 0) return false;
                using (var act = Activity())
                using (var dm = Manager(act))
                using (var uri = dm.Call<AndroidJavaObject>("getUriForDownloadedFile", id))
                {
                    if (uri == null) return false;
                    using (var it = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW"))
                    {
                        it.Call<AndroidJavaObject>("setDataAndType", uri, "application/vnd.android.package-archive");
                        it.Call<AndroidJavaObject>("addFlags", 0x00000001 | 0x10000000);   // FLAG_GRANT_READ_URI_PERMISSION | FLAG_ACTIVITY_NEW_TASK
                        act.Call("startActivity", it);
                        return true;
                    }
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: installer failed: " + e.Message); return false; }
        }
    }
}
