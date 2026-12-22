// Live content: small updates without reinstalling the app.
// GitHub release "content" holds manifest.json plus its files (poster, gun models). The app reads its saved copy at
// start (so new skins, guns and posters are there from the first frame), checks GitHub a few seconds later, downloads
// only the files that changed, and saves the new copy for the next time the app opens. Game balance and the home
// message switch over at once. Code changes (new modes, fixes) still need an APK update.
//
// Published by .github/workflows/rw-content.yml from content/live.json (see content/README.md).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

namespace TorchTag
{
    public class LiveContent : MonoBehaviour
    {
        const string Url = "https://github.com/Yuvarajmayavan/torch-tag/releases/download/content/";

        [Serializable] public class FileRef { public string file; public int size; public string sha1; }
        [Serializable] public class GunTune { public string id; public float damage, rate, reload; public int mag; }
        [Serializable] public class Balance
        {
            public float playerHp, robotHp, robotDamage, drinkEvery, boostTime, boostRate;
            public int coopWaves;
            public GunTune[] guns;
        }
        [Serializable] public class SkinDef { public string name, c1, c2, c3, paint; public int mode, level; }
        [Serializable] public class GunDef
        {
            public string replace, name, type, credit, rot;   // rot: "auto" or degrees ("90")
            public FileRef model;
            public float length;                              // metres; 0 = same as the gun it replaces
            public bool flip;                                 // barrel the other way round
        }
        [Serializable] public class Manifest
        {
            public int version, minApp;
            public string message;
            public FileRef poster;
            public Balance balance;
            public SkinDef[] skins;
            public GunDef[] guns;
            public FileRef studio;                            // a newer Gun Studio (zip), used without an app update
        }

        public static string StudioDir { get; private set; }
        public static LiveContent I { get; private set; }
        public static float DrinkEvery = 37.5f;
        public static string Message = "";
        public static int Version { get; private set; }
        public static Texture2D Poster { get; private set; }
        public static string Credits = "";                  // CC-BY credits of downloaded models (shown in Settings)
        public static bool NewReady { get; private set; }   // a newer pack was downloaded: shows next time the app opens

        Manifest cur;
        static string Dir => Path.Combine(Application.persistentDataPath, "live");
        static string Path_(string f) => Path.Combine(Dir, Path.GetFileName(f ?? ""));
        // JsonUtility fills a missing object with an empty one, so "is there a file" means a file name
        static bool Has(FileRef f) => f != null && !string.IsNullOrEmpty(f.file);

        /* ---------- at start: the saved pack ---------- */
        public static void Boot(Game g)
        {
            I = new GameObject("LiveContent").AddComponent<LiveContent>();
            DontDestroyOnLoad(I.gameObject);
            try
            {
                var mf = Path_("manifest.json");
                if (File.Exists(mf))
                {
                    var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(mf));
                    if (m != null && m.minApp <= AppBuild) { I.cur = m; Version = m.version; I.ApplyAll(m, true); }
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: saved live content unreadable: " + e.Message); }
        }
        // guns load after the weapon is built (glTF loading takes a moment)
        public void LoadGuns(Weapon w)
        {
            if (cur == null || cur.guns == null) return;
            foreach (var gd in cur.guns)
                if (gd != null && Has(gd.model) && !string.IsNullOrEmpty(gd.replace) && File.Exists(Path_(gd.model.file)))
                    LiveGun.Load(Path_(gd.model.file), gd, w);
        }
        public void CheckSoon() => StartCoroutine(Check());

        static int AppBuild { get { var p = Application.version.Split('.'); return int.TryParse(p[p.Length - 1], out var n) ? n : 0; } }

        /* ---------- applying a pack ---------- */
        static readonly Dictionary<RobotType, Vector2> robotBase = new Dictionary<RobotType, Vector2>();
        void ApplyAll(Manifest m, bool boot)
        {
            ApplyBalance(m.balance);
            if (Has(m.studio)) Unpack(m.studio);
            Message = m.message ?? "";
            if (!boot) return;                               // skins, guns and the poster change on the next start
            if (m.skins != null)
            {
                var add = new List<Skins.Skin>();
                foreach (var s in m.skins)
                {
                    if (s == null || string.IsNullOrEmpty(s.name)) continue;
                    add.Add(new Skins.Skin { name = s.name.ToUpperInvariant(), mode = Mathf.Clamp(s.mode, 0, 7), level = Mathf.Max(1, s.level), c1 = Col(s.c1), c2 = Col(s.c2), c3 = Col(s.c3), paint = Col(s.paint) });
                }
                Skins.AddLive(add);
            }
            if (Has(m.poster) && File.Exists(Path_(m.poster.file)))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
                if (t.LoadImage(File.ReadAllBytes(Path_(m.poster.file)), true)) Poster = t; else Destroy(t);
            }
            var cr = new List<string>();
            if (m.guns != null) foreach (var gd in m.guns) if (gd != null && !string.IsNullOrEmpty(gd.credit)) cr.Add(gd.credit);
            Credits = string.Join("\n", cr);
        }
        // Gun Studio files into their own folder; StudioActivity uses them if they are newer than the copy in the app
        static void Unpack(FileRef z)
        {
            try
            {
                string zip = Path_(z.file), dir = Path.Combine(Dir, "studio-" + (z.sha1 ?? "x").Substring(0, Mathf.Min(8, (z.sha1 ?? "x").Length))), done = Path.Combine(dir, "ok");
                if (!File.Exists(done))
                {
                    if (!File.Exists(zip)) return;
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    string full = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
                    using (var a = System.IO.Compression.ZipFile.OpenRead(zip))
                        foreach (var e in a.Entries)
                        {
                            if (e.FullName.EndsWith("/")) continue;
                            string to = Path.GetFullPath(Path.Combine(dir, e.FullName)); if (!to.StartsWith(full)) continue;      // never outside its folder
                            Directory.CreateDirectory(Path.GetDirectoryName(to));
                            using (var i = e.Open()) using (var o = File.Create(to)) i.CopyTo(o);
                        }
                    File.WriteAllText(done, "1");
                    foreach (var old in Directory.GetDirectories(Dir, "studio-*")) if (old != dir) Directory.Delete(old, true);
                }
                StudioDir = dir;
            }
            catch (Exception e) { Debug.Log("Room Wars: studio update: " + e.Message); }
        }
        static void ApplyBalance(Balance b)
        {
            if (b == null) return;
            if (b.playerHp > 0) TT.MaxHp = Mathf.Clamp(b.playerHp, 20, 1000);
            if (b.coopWaves > 0) Coop.Waves = Mathf.Clamp(b.coopWaves, 1, 30);
            if (b.drinkEvery > 0) DrinkEvery = Mathf.Clamp(b.drinkEvery, 8, 300);
            if (b.boostTime > 0) Weapon.BoostTime = Mathf.Clamp(b.boostTime, 3, 120);
            if (b.boostRate > 0) Weapon.BoostRate = Mathf.Clamp(b.boostRate, 1, 5);
            foreach (var t in TT.RobotTypes)
            {
                if (!robotBase.TryGetValue(t, out var v)) robotBase[t] = v = new Vector2(t.hp, t.dmg);
                t.hp = v.x * (b.robotHp > 0 ? Mathf.Clamp(b.robotHp, .2f, 5) : 1);
                t.dmg = v.y * (b.robotDamage > 0 ? Mathf.Clamp(b.robotDamage, 0, 5) : 1);
            }
            if (b.guns != null)
                foreach (var gt in b.guns)
                    foreach (var s in TT.Weapons)
                        if (gt != null && s.id == gt.id)
                        {
                            if (gt.damage > 0) s.damage = Mathf.Clamp(gt.damage, 1, 400);
                            if (gt.rate > 0) s.rate = Mathf.Clamp(gt.rate, .03f, 3);
                            if (gt.reload > 0) s.reload = Mathf.Clamp(gt.reload, .3f, 8);
                            if (gt.mag > 0) s.mag = Mathf.Clamp(gt.mag, 1, 200);
                        }
        }
        static Color Col(string hex) { return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : default; }

        /* ---------- checking GitHub ---------- */
        IEnumerator Check()
        {
            yield return new WaitForSecondsRealtime(5);
            string text;
            using (var rq = UnityWebRequest.Get(Url + "manifest.json?t=" + DateTime.UtcNow.Ticks))
            {
                rq.timeout = 20; rq.SetRequestHeader("User-Agent", "RoomWars-App");
                yield return rq.SendWebRequest();
                if (rq.result != UnityWebRequest.Result.Success) { Debug.Log("Room Wars: live content check failed: " + rq.error); yield break; }
                text = rq.downloadHandler.text;
            }
            Manifest m = null;
            try { m = JsonUtility.FromJson<Manifest>(text); } catch (Exception e) { Debug.Log("Room Wars: live content bad: " + e.Message); }
            if (m == null || m.version <= Version || m.minApp > AppBuild) yield break;

            Directory.CreateDirectory(Dir);
            var files = new List<FileRef>();
            if (Has(m.poster)) files.Add(m.poster);
            if (Has(m.studio)) files.Add(m.studio);
            if (m.guns != null) foreach (var gd in m.guns) if (gd != null && Has(gd.model)) files.Add(gd.model);
            int got = 0;
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f.file)) continue;
                string dst = Path_(f.file);
                if (File.Exists(dst) && Sha1(dst) == f.sha1) continue;      // already have this one
                using (var rq = UnityWebRequest.Get(Url + Uri.EscapeDataString(Path.GetFileName(f.file))))
                {
                    rq.timeout = 120; rq.SetRequestHeader("User-Agent", "RoomWars-App");
                    rq.downloadHandler = new DownloadHandlerFile(dst + ".part") { removeFileOnAbort = true };
                    yield return rq.SendWebRequest();
                    if (rq.result != UnityWebRequest.Result.Success) { Debug.Log("Room Wars: live file failed: " + f.file + " " + rq.error); yield break; }
                }
                if (Sha1(dst + ".part") != f.sha1) { File.Delete(dst + ".part"); Debug.Log("Room Wars: live file damaged: " + f.file); yield break; }
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(dst + ".part", dst); got++;
            }
            // every file is in: keep this pack (written last, so a half download never counts)
            File.WriteAllText(Path_("manifest.json"), text);
            bool visual = Looks(m) != Looks(cur);
            Version = m.version;
            ApplyAll(m, false);
            NewReady = visual;
            Debug.Log("Room Wars: live content " + m.version + " saved");
        }

        // what a pack changes on screen (skins, guns, poster): if this differs, the next start looks different
        static string Looks(Manifest x)
        {
            if (x == null) return "";
            var sb = new System.Text.StringBuilder();
            if (x.skins != null) foreach (var k in x.skins) sb.Append(JsonUtility.ToJson(k));
            if (x.guns != null) foreach (var k in x.guns) sb.Append(JsonUtility.ToJson(k));
            if (Has(x.poster)) sb.Append(x.poster.sha1);
            return sb.ToString();
        }

        static string Sha1(string path)
        {
            try
            {
                using (var s = File.OpenRead(path)) using (var h = SHA1.Create())
                    return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
            }
            catch { return ""; }
        }
    }
}
