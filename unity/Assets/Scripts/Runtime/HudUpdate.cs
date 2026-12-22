// In-app update check: on start the app asks GitHub for the newest Room Wars APK. If it is newer than this one,
// the home screen shows an UPDATE button; tapping it downloads the new APK inside the game (AndroidUpdate), and
// Android's installer updates the app over the old one (same signing key), keeping the player's progress.
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        const string ReleasesApi = "https://api.github.com/repos/Yuvarajmayavan/torch-tag/releases/latest";
        [Serializable] class GhAsset { public string name; public string browser_download_url; }
        [Serializable] class GhRelease { public string tag_name; public GhAsset[] assets; }

        GameObject updateGo; Text updateTxt, newsTxt, verTxt, creditTxt; string updateUrl, updateVer;

        // live content: its home message, its pack number, and a note when a new pack is waiting for the next start
        IEnumerator LiveNews()
        {
            while (true)
            {
                string t = LiveContent.Message ?? "";
                if (LiveContent.NewReady) t = "NEW SKINS / GUNS DOWNLOADED  ·  CLOSE AND REOPEN THE APP TO GET THEM";
                newsTxt.text = t;
                verTxt.text = "v" + Application.version + (LiveContent.Version > 0 ? "  ·  content " + LiveContent.Version : "");
                creditTxt.text = LiveContent.Credits;
                yield return new WaitForSecondsRealtime(2);
            }
        }

        void BuildUpdate()
        {
            var t = Btn(menu.transform, "", new Vector2(.5f, 1), new Vector2(0, -246), new Vector2(760, 86), OnUpdateTap, true);
            t.fontSize = 28; updateTxt = t; updateGo = t.transform.parent.gameObject; updateGo.SetActive(false);
            verTxt = Label(menu.transform, "v" + Application.version, 20, Dim, new Vector2(0, 0), new Vector2(150, 28), new Vector2(280, 30), TextAnchor.MiddleLeft, true);
            newsTxt = Label(menu.transform, "", 20, new Color(1f, .85f, .45f), new Vector2(.5f, 1), new Vector2(0, -126), new Vector2(1100, 30), TextAnchor.MiddleCenter, true);
            creditTxt = Label(menu.transform, "", 16, Dim, new Vector2(1, 1), new Vector2(-270, -200), new Vector2(500, 80), TextAnchor.UpperRight, true);
            StartCoroutine(CheckUpdate());
            StartCoroutine(LiveNews());
        }

        // last number of "0.6.14" / "apk-0.6.14": the build number, which only goes up
        static int BuildNo(string v)
        {
            if (string.IsNullOrEmpty(v)) return -1;
            var p = v.Split('.'); return int.TryParse(p[p.Length - 1], out var n) ? n : -1;
        }

        IEnumerator CheckUpdate()
        {
            yield return new WaitForSecondsRealtime(3);                 // let the home screen settle first
            if (Application.platform != RuntimePlatform.Android) yield break;
            using (var rq = UnityWebRequest.Get(ReleasesApi))
            {
                rq.SetRequestHeader("Accept", "application/vnd.github+json");
                rq.SetRequestHeader("User-Agent", "RoomWars-App");
                rq.timeout = 15;
                yield return rq.SendWebRequest();
                if (rq.result != UnityWebRequest.Result.Success) { Debug.Log("Room Wars: update check failed: " + rq.error); yield break; }
                GhRelease rel = null;
                try { rel = JsonUtility.FromJson<GhRelease>(rq.downloadHandler.text); } catch (Exception e) { Debug.Log("Room Wars: update check: " + e.Message); }
                if (rel == null || rel.assets == null) yield break;
                int mine = BuildNo(Application.version), latest = BuildNo(rel.tag_name);
                if (latest <= mine || mine < 0) yield break;
                foreach (var a in rel.assets)
                    if (a != null && !string.IsNullOrEmpty(a.name) && a.name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) { updateUrl = a.browser_download_url; break; }
                if (string.IsNullOrEmpty(updateUrl)) yield break;
                updateVer = rel.tag_name.Replace("apk-", "");
                updateTxt.text = "NEW VERSION " + updateVer + "  ·  TAP TO UPDATE";
                updateGo.SetActive(true);
            }
        }

        // 0.6.21: the update downloads inside the game (progress on the button), then Android's installer opens
        bool updating, waitPermission;
        void OnUpdateTap()
        {
            if (string.IsNullOrEmpty(updateUrl) || updating) return;
            if (AndroidUpdate.Poll(out _, out _) == AndroidUpdate.State.Done && updateTxt.text.StartsWith("DOWNLOADED")) { TryInstall(); return; }
            if (AndroidUpdate.Start(updateUrl, updateVer)) { updating = true; StartCoroutine(Downloading()); }
            else BrowserUpdate();
        }
        void BrowserUpdate()
        {
            Application.OpenURL(updateUrl);
            Message("DOWNLOADING VERSION " + updateVer + "\n\nWhen it finishes, tap the downloaded file and choose UPDATE.\nYour progress is kept.");
        }
        IEnumerator Downloading()
        {
            float stuck = 0; long last = -1;
            while (true)
            {
                var st = AndroidUpdate.Poll(out long done, out long total);
                if (st == AndroidUpdate.State.Done) break;
                if (st != AndroidUpdate.State.Running)
                {
                    updating = false; updateTxt.text = "NEW VERSION " + updateVer + "  ·  TAP TO UPDATE";
                    Message("The download stopped.\n\nCheck the internet and tap UPDATE again.");
                    yield break;
                }
                if (done != last) { last = done; stuck = 0; } else stuck += .3f;
                string mb = total > 0 ? (done / 1048576f).ToString("0.0") + " / " + (total / 1048576f).ToString("0") + " MB" : "STARTING";
                int pct = total > 0 ? Mathf.RoundToInt(100f * done / total) : 0;
                updateTxt.text = (stuck > 20 ? "WAITING FOR INTERNET  ·  " : "DOWNLOADING " + pct + "%  ·  ") + mb;
                yield return new WaitForSecondsRealtime(.3f);
            }
            updating = false;
            updateTxt.text = "DOWNLOADED  ·  TAP TO INSTALL " + updateVer;
            TryInstall();
        }
        void TryInstall()
        {
            if (!AndroidUpdate.CanInstall())
            {
                // first time only: Android needs "Allow from this source" switched on for Room Wars
                waitPermission = true;
                Message("ONE-TIME STEP\n\nAndroid will open a settings page.\nTurn on  ALLOW FROM THIS SOURCE,  then press back.\nThe update installs right after.");
                AndroidUpdate.OpenInstallPermission();
                return;
            }
            if (!AndroidUpdate.Install()) BrowserUpdate();
        }
        void OnApplicationFocus(bool on)
        {
            if (!on || !waitPermission) return;
            waitPermission = false;
            if (AndroidUpdate.CanInstall()) { msg.SetActive(false); if (!AndroidUpdate.Install()) BrowserUpdate(); }
            else Message("Updates need  ALLOW FROM THIS SOURCE  turned on for Room Wars.\n\nTap the update button to try again.");
        }
    }
}
