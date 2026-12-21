// In-app update check: on start the app asks GitHub for the newest Room Wars APK. If it is newer than this one,
// the home screen shows an UPDATE button; tapping it downloads the new APK in the browser, and Android's installer
// updates the app over the old one (same signing key), keeping the player's progress.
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

        GameObject updateGo; Text updateTxt; string updateUrl, updateVer;

        void BuildUpdate()
        {
            var t = Btn(menu.transform, "", new Vector2(.5f, 1), new Vector2(0, -205), new Vector2(760, 82), OnUpdateTap, true);
            t.fontSize = 28; updateTxt = t; updateGo = t.transform.parent.gameObject; updateGo.SetActive(false);
            Label(menu.transform, "v" + Application.version, 20, Dim, new Vector2(0, 0), new Vector2(80, 28), new Vector2(140, 30), TextAnchor.MiddleLeft, true);
            StartCoroutine(CheckUpdate());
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

        void OnUpdateTap()
        {
            if (string.IsNullOrEmpty(updateUrl)) return;
            Application.OpenURL(updateUrl);
            Message("DOWNLOADING VERSION " + updateVer + "\n\nWhen it finishes, tap the downloaded file and choose UPDATE.\nYour progress is kept.");
        }
    }
}
