// The player's own guns, built in Gun Studio inside the app (StudioActivity.java) and stored on the phone in
// "myguns": <id>.glb is the model, <id>.json the card with its name, hand position, parts and the build itself (so it can
// be changed later). They join the armory after the built-in guns and work in every mode.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace TorchTag
{
    public class MyGuns : MonoBehaviour
    {
        [Serializable] public class Card
        {
            public int v; public string id, name, kind, @base, pose;
            public float size = 1, gripZ, gripY, sightY;      // metres in the model's space
            public bool scope;
            public string sight, muzzle, mag, under, stock, state;
        }
        public const int Max = 10;
        public static MyGuns I { get; private set; }
        readonly Dictionary<string, Card> cards = new Dictionary<string, Card>();
        public int Count => cards.Count;
        Game g; bool back, ready;
        static string Dir => Path.Combine(Application.persistentDataPath, "myguns");
        static string IdOf(string gunId) => gunId != null && gunId.StartsWith("my:") ? gunId.Substring(3) : null;
        public static bool IsMine(string gunId) => IdOf(gunId) != null;

        public void Init(Game game) { I = this; g = game; StartCoroutine(LoadAll()); }

        /* ---------- the studio ---------- */
        // gunId null = a new gun, or one of the player's guns to change
        public void Open(string gunId = null)
        {
            Card c = null; var id = IdOf(gunId); if (id != null) cards.TryGetValue(id, out c);
            if (c == null && cards.Count >= Max) { g.Hud.Message("You have " + Max + " guns of your own.\n\nDelete one first to make room."); return; }
            string start = c != null && !string.IsNullOrEmpty(c.state) ? "{\"id\":\"" + c.id + "\",\"state\":" + c.state + "}" : "";
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                Directory.CreateDirectory(Dir);
                using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var cls = new AndroidJavaClass("com.yuvaraj.roomwars.StudioActivity"))
                using (var it = new AndroidJavaObject("android.content.Intent", act, cls))
                {
                    it.Call<AndroidJavaObject>("putExtra", "out", Dir).Dispose();
                    it.Call<AndroidJavaObject>("putExtra", "live", LiveContent.StudioDir ?? "").Dispose();
                    it.Call<AndroidJavaObject>("putExtra", "start", start).Dispose();
                    act.Call("startActivity", it);
                }
            }
            catch (Exception e) { Debug.Log("Room Wars: Gun Studio: " + e); g.Hud.Message("Gun Studio could not open on this phone."); }
#else
            Debug.Log("Gun Studio opens on the phone only. " + start.Length);
#endif
        }
        // back from the studio (or any other app): is there a new gun?
        void OnApplicationFocus(bool on) { if (on) back = true; }
        void OnApplicationPause(bool paused) { if (!paused) back = true; }
        void Update() { if (!back || !ready) return; back = false; TakeNew(); }
        static string Waiting()
        {
            try { var f = Path.Combine(Dir, "equip.txt"); if (!File.Exists(f)) return null; var id = File.ReadAllText(f).Trim(); File.Delete(f); return id.Length > 0 ? id : null; }
            catch (Exception e) { Debug.Log("Room Wars: my guns: " + e.Message); return null; }
        }
        async void TakeNew()
        {
            string id = Waiting(); if (id == null) return;
            g.Hud.Banner("FITTING YOUR GUN", "", 1.5f);
            if (await Load(id))
            {
                g.Weapon.SelectId("my:" + id, true); g.Weapon.SaveChoice();
                Sfx.I.Play("confirm", .9f); Sfx.I.Play("draw", .8f); TT.Vibrate(40);
                g.Hud.Banner(g.Weapon.NameOf(g.Weapon.Cur) + " EQUIPPED", "READY FOR EVERY MODE", 2.2f);
            }
            else g.Hud.Message("That gun could not be loaded.\n\nOpen Gun Studio and tap EQUIP again.");
            g.Weapon.SetPreview(true); g.Hud.RefreshMenu();
        }

        /* ---------- storage ---------- */
        IEnumerator LoadAll()
        {
            yield return null;
            var files = new List<FileInfo>();
            try { if (Directory.Exists(Dir)) files.AddRange(new DirectoryInfo(Dir).GetFiles("*.json")); } catch (Exception e) { Debug.Log("Room Wars: my guns: " + e.Message); }
            files.Sort((a, b) => a.CreationTimeUtc != b.CreationTimeUtc ? a.CreationTimeUtc.CompareTo(b.CreationTimeUtc) : string.CompareOrdinal(a.Name, b.Name));
            string want = PlayerPrefs.GetString("rw-gun-id", "");
            // Android closed the game while the studio was open: the finished gun is still waiting
            var late = Waiting(); if (late != null) { want = "my:" + late; PlayerPrefs.SetString("rw-gun-id", want); }
            foreach (var f in files)
            {
                if (cards.Count >= Max) break;
                var t = Load(Path.GetFileNameWithoutExtension(f.Name));
                while (!t.IsCompleted) yield return null;
                // the gun chosen last time, unless the player has already picked another or started playing
                if (t.Result && want == "my:" + Path.GetFileNameWithoutExtension(f.Name) && g.InMenu && !g.Weapon.Picked) { g.Weapon.SelectId(want, true); g.Weapon.SetPreview(true); }
                g.Hud.RefreshMenu();
            }
            ready = true;
        }
        async Task<bool> Load(string id)
        {
            try
            {
                string j = Path.Combine(Dir, id + ".json"), m = Path.Combine(Dir, id + ".glb");
                if (!File.Exists(j) || !File.Exists(m)) return false;
                var c = JsonUtility.FromJson<Card>(File.ReadAllText(j)); if (c == null) return false; c.id = id;
                if (!await Fit(g.Weapon, c, File.ReadAllBytes(m))) return false;
                cards[id] = c; return true;
            }
            catch (Exception e) { Debug.Log("Room Wars: my gun " + id + ": " + e); return false; }
        }
        // also used by the build's own check (Editor/StudioCheck)
        public static async Task<bool> Fit(Weapon w, Card c, byte[] glb)
        {
            var root = await LiveGun.Import(glb, "my-" + c.id, w.GunMaterial, .01f);
            if (!root) return false;
            if (w && w.AddCustom(c, root)) return true;
            LiveGun.Kill(root); return false;
        }
        public void Delete(string gunId)
        {
            var id = IdOf(gunId); if (id == null) return;
            try { File.Delete(Path.Combine(Dir, id + ".json")); File.Delete(Path.Combine(Dir, id + ".glb")); } catch (Exception e) { Debug.Log("Room Wars: delete gun: " + e.Message); }
            cards.Remove(id); g.Weapon.RemoveCustom(gunId); g.Weapon.SaveChoice();
        }

        /* ---------- what the parts do ---------- */
        // small, honest effects: a part helps with one thing and never makes a gun unbeatable
        public static void Tune(WeaponStats s, Card c)
        {
            float mag = 1, reload = 1, kick = 1, spread = 1, dmg = 1;
            switch (c.mag)
            {
                case "short": mag = .7f; reload = .8f; break;
                case "extended": mag = 1.35f; reload = 1.1f; break;
                case "clear": mag = 1.1f; break;
                case "drum": mag = 1.9f; reload = 1.35f; break;
                case "twin": reload = .75f; kick = 1.05f; break;
            }
            switch (c.muzzle)
            {
                case "birdcage": kick *= .9f; break;
                case "comp": kick *= .78f; break;
                case "tank": kick *= .72f; spread *= 1.06f; break;
                case "cone": kick *= .94f; break;
                case "silencer": case "silencerS": case "hex": s.quiet = true; s.snd = "spectre"; spread *= .92f; dmg = c.muzzle == "silencer" ? .94f : .96f; break;
            }
            switch (c.under)
            {
                case "vertical": kick *= .85f; break;
                case "angled": spread *= .85f; break;
                case "stubby": kick *= .92f; spread *= .92f; break;
                case "stop": spread *= .92f; break;
                case "bipod": kick *= .8f; reload *= 1.08f; break;
            }
            switch (c.stock)
            {
                case "": case null: if (s.cls != "pistol") kick *= 1.18f; break;
                case "precision": kick *= .85f; spread *= .92f; break;
                case "tactical": kick *= .88f; break;
                case "classic": kick *= .9f; break;
                case "skeleton": kick *= .94f; break;
            }
            s.mag = Mathf.Max(1, Mathf.RoundToInt(s.mag * mag)); s.reload *= reload; s.kick *= kick; s.spread *= spread; s.damage *= dmg;
            s.scope = c.scope; if (!c.scope) s.zoom = 1;
        }
    }
}
