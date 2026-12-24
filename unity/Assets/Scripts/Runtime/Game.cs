// The game: menu -> floor scan -> waves of robots -> game over. Owns enemies, bolts, score and player health.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace TorchTag
{
    [Serializable]
    public class RobotAsset
    {
        public string model;
        public GameObject prefab;
        public AnimationClip[] clips;
    }

    public class Game : MonoBehaviour
    {
        // set by the editor build script
        public Camera cam, viewCam;
        public Transform viewRoot;
        public Light sun;
        public ARSession session;
        public ARFloor floor;
        public RobotAsset[] robots;
        public GunModel[] guns;
        public GameObject armsPrefab;
        public Stage Stage { get; private set; }
        public Material matAdd, matAlpha, matParticle, matGlove, matPoster, matGun;
        EnergyDrink drink; float drinkT = 15;
        public Font font, fontSemi;

        public Hud Hud { get; private set; }
        public Weapon Weapon { get; private set; }
        public Mp Mp { get; private set; }
        public Coop Coop { get; private set; }
        public MyGuns MyGuns { get; private set; }
        public People People { get; private set; }
        public bool InMenu => state == State.Menu || state == State.Boot;
        public Camera Cam => cam;
        public Material ShadowMat, GlowMat, ShieldMat;
        Material boltMat;

        enum State { Boot, Menu, Scan, Play, Paused, Over, MpMenu, Mp, Film, Doors, Rooms }
        State state = State.Boot; public bool Fighting => state == State.Play || state == State.Mp;
        public bool Training { get; private set; }
        public float Hp { get; set; } = TT.MaxHp;
        public float HpMax => TT.MaxHp;
        public int Score { get; private set; }
        public int Combo { get; private set; } = 1;
        public float CamSpeed { get; private set; }
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public int EnemyCount { get { int n = 0; foreach (var e in Enemies) if (e.alive) n++; return n; } }
        int runKills, runHeads, waveSize;
        public float WaveK => waveSize > 0 ? Mathf.Clamp01(1 - (toSpawn.Count + EnemyCount) / (float)waveSize) : 0;      // how much of this wave is done
        int wave; Queue<RobotType> toSpawn = new Queue<RobotType>();
        float spawnT, comboT, waveGap, startT, heartbeatT;
        Vector3 lastCamPos;
        readonly List<Bolt> bolts = new List<Bolt>();
        int bestAtStart;

        void Start()
        {
            TT.QuietLog(); Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if UNITY_ANDROID && !UNITY_EDITOR
            // the camera is asked for at the first start, as always; the microphone only in SEVEN DOORS, with the reason (Hud.AskMic)
            if (!Opening.Can) AskCamera(); Opening.GuardSound();
#endif
            Story.Fresh(); LiveContent.Boot(this);           // saved live update: balance, skins, poster (before anything is built)
            cam.allowMSAA = true; if (viewCam) viewCam.allowMSAA = true;

            new GameObject("Sfx").AddComponent<Sfx>().transform.SetParent(transform);
            // frame rate, anti-aliasing, shadows, volumes and vibration all come from the player's settings
            Settings.Floor = floor; Settings.Apply();
            var fx = new GameObject("Fx").AddComponent<Fx>();
            fx.matAdd = matAdd; fx.matAlpha = matAlpha; fx.matParticle = matParticle; fx.Init(cam); if (matGun) { fx.bitMat = new Material(matGun); fx.bitMat.SetFloat("_Metal", .75f); fx.bitMat.SetFloat("_Gloss", .5f); fx.bitMat.SetFloat("_Skin", 0); }

            ShadowMat = new Material(matAlpha) { mainTexture = TT.Shadow, color = new Color(1, 1, 1, .6f) };   // soft contact shadow under the real one
            GlowMat = new Material(matAdd) { mainTexture = TT.Glow };
            ShieldMat = new Material(matAdd) { mainTexture = TT.Glow };
            boltMat = new Material(matAdd) { mainTexture = TT.Glow };

            if (sun) sun.cullingMask &= ~(1 << 30);          // portraits and radio faces have their own light
            Weapon = viewRoot.gameObject.AddComponent<Weapon>();
            var armsTex = Resources.Load<Texture2D>("rw_arms");
            if (matGlove) Arms.Mat = new Material(matGlove) { mainTexture = armsTex, color = Color.white };
                        Weapon.Init(this, cam, viewRoot, guns, matAdd, matGlove);
            Loadout.Check(Weapon); Weapon.Take(0, true);
            LiveContent.I.LoadGuns(Weapon);
            fx.Floor = floor;
            People = gameObject.AddComponent<People>(); People.Init(this); People.OnLate = Weapon.LateMan; RoomKeep.Make(this); SteadyView.Make(this); PhoneWork.Make(this); SelfTest.Arm(this);
            Mp = gameObject.AddComponent<Mp>();
            Mp.Init(this);
            Coop = new Coop(this);
            Hud = gameObject.AddComponent<Hud>();
            Hud.Init(this, font, fontSemi);
            LiveContent.I.CheckSoon();
            MyGuns = gameObject.AddComponent<MyGuns>(); MyGuns.Init(this);

            MakeStage(); RoomShade.Make(this); smooth = gameObject.AddComponent<AutoSmooth>();
            for (int i = 0; i < 30; i++) bolts.Add(MakeBolt());
            lastCamPos = cam.transform.position;
            StartCoroutine(Boot());
        }

        static void AskCamera()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!SelfTest.On && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)) UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
#endif
        }
        // on a phone: after the film, when the home screen is there
        IEnumerator AskSoon() { yield return new WaitForSecondsRealtime(1.4f); AskCamera(); }
        public string OpeningTell { get; private set; } = "not here";
        IEnumerator Boot()
        {
            // loading screen while Google AR checks the phone (at least 1.6 s, so the art is seen)
            state = State.Boot;
            Weapon.SetPreview(true);
            Hud.Show("loading");
            // the opening film begins as soon as the engine's own sign is gone; the game loads underneath
            bool film = Opening.Can; if (film) { Hud.LoadDark(true); float ts = Time.unscaledTime; while (!UnityEngine.Rendering.SplashScreen.isFinished && Time.unscaledTime - ts < 6) yield return null; film = Opening.Begin(); } if (!film) { Hud.LoadDark(false); Sfx.I.Music("menu"); }
            float t0 = Time.unscaledTime;
            if (ARSession.state == ARSessionState.None || ARSession.state == ARSessionState.CheckingAvailability)
            {
                var chk = ARSession.CheckAvailability();
                while (chk.MoveNext()) { Hud.ShowLoading((Time.unscaledTime - t0) / 1.6f * .6f); yield return chk.Current; }
            }
            // everything a fight can show is drawn once now, so nothing stutters the first time it appears (never waits for ever)
            StartCoroutine(Warm.Run(this)); float t1 = Time.unscaledTime; while (Time.unscaledTime - t0 < 1.6f || !Warm.Done && Time.unscaledTime - t1 < 20) { float part = Mathf.Max(.15f, Mathf.Min((Time.unscaledTime - t0) / 1.6f, Warm.Part)); Hud.ShowLoading(part); if (film) { Opening.Part(part); if (Opening.State == 5) { film = false; OpeningTell = Opening.Tell; Hud.LoadDark(false); Sfx.I.Music("menu"); } } yield return null; }
            Hud.ShowLoading(1);
            yield return null;
            if (film)
            {
                Opening.Ready(); UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 3; float t2 = Time.unscaledTime; while (Opening.State < 4 && Time.unscaledTime - t2 < 40) yield return null; UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 1; Hud.LoadDark(false); Hud.Bright(true); yield return null;
            }
            ToMenu(); if (film) { OpeningTell = Opening.Tell; Sfx.I.MusicLater("menu", OpeningTell.Contains("skipped") ? .35f : 1.4f); yield return null; yield return null; Debug.Log("Room Wars: opening film: " + OpeningTell); Opening.Close(); Hud.Bright(false); } if (Opening.Can) StartCoroutine(AskSoon()); if (Stage) Stage.Arrive();
            if (!Hud.HasProfile) Hud.ShowProfile(); else if (!Film.Seen) Film.First(this);
            if (SelfTest.On) yield break; if (ARSession.state == ARSessionState.NeedsInstall) yield return ARSession.Install();
            if (ARSession.state == ARSessionState.Unsupported && !Application.isEditor)
                Hud.Message("This phone does not support Google AR (ARCore). The game needs it to place robots in your room.");
        }

        /* ---------- the home stage: your fighter in the garage, painted by the gun camera ---------- */
        void MakeStage()
        {
            if (!viewCam || Stage) return; try { var go = new GameObject("Stage"); go.transform.SetParent(viewCam.transform, false); Stage = go.AddComponent<Stage>(); Stage.Init(this, viewCam); Stage.OnTap = k => { if (Hud && Hud.StageTap(k)) return; }; Stage.Solo(); }
            catch (Exception e) { Debug.LogError("Room Wars: stage failed: " + e); }
        }
        // home, loading and the multiplayer start page: the picture behind the gun, phone camera off
        public bool OnHome => state == State.Menu; bool AtHome => state == State.Menu || state == State.Rooms || state == State.Boot || (state == State.MpMenu && (Mp.phase == Mp.Phase.Browse || Mp.phase == Mp.Phase.Off));
        // the lobby shows everybody on the stage too, but there the phone keeps looking around, so the lined-up places stay true.
        // A friend who still has to line up sees the camera instead
        AutoSmooth smooth;
        public SevenDoors Doors { get; private set; } public bool InDoors => state == State.Doors;
        bool OnStage => state != State.Film && AtHome || state == State.Over || (state == State.MpMenu && (Mp.phase == Mp.Phase.Over || Mp.role == Mp.Role.Host || Mp.Settled));
        void LateUpdate()
        {
            if (state == State.Doors) { floor.SetCamera(false); People.Playing = false; ShowHome(false); if (Stage) Stage.Tick(Time.unscaledDeltaTime); return; } bool home = AtHome || state == State.Film;
            floor.SetCamera(!home); People.Playing = state == State.Play || state == State.Paused || (state == State.Mp && Mp.IsCoop);
            ShowHome(OnStage, state == State.Film); TickWarm(); if (Stage) Stage.Tick(Time.unscaledDeltaTime); { bool fight = state == State.Play || state == State.Mp; if (smooth) smooth.Tick(fight, floor.CamOn && state != State.Over); if (fight) Report.Frame(Time.unscaledDeltaTime); }
        }
        void ShowHome(bool stage, bool film = false)
        {
            bool show = stage || film; if (Stage) Stage.Show(stage); ViewSync.Home = show; if (Weapon) Weapon.Hide(film || Story.Scene || show && !(Hud && !Hud.CoversGun)); if (!viewCam) return;
            // at home the gun camera paints the whole screen itself, so nothing behind it can ever show through
            viewCam.clearFlags = show ? CameraClearFlags.SolidColor : CameraClearFlags.Depth; viewCam.backgroundColor = film ? Color.black : new Color(.05f, .06f, .1f, 1); viewCam.farClipPlane = show ? 90 : 4;
        }
        // a film takes the whole screen: no fight, no phone camera, no garage
        State before; public void FilmMode(bool on)
        {
            if (on) { before = state == State.Film ? State.Menu : state; ClearArena(); state = State.Film; if (Weapon) { Weapon.ClearInput(); Weapon.SetPreview(false); } if (Stage) Stage.Show(false); if (sun) sun.enabled = false; QualitySettings.shadows = AutoSmooth.Home < 3 ? ShadowQuality.All : ShadowQuality.HardOnly; QualitySettings.shadowDistance = 14; ShowHome(false, true); }          // a film has its own lamps: the sun of the room would shine on the guns
            else { state = before == State.Play || before == State.Paused ? State.Over : before; if (sun) sun.enabled = !(Stage && Stage.On); if (floor) floor.ShadowsAgain(); }
        }
        // the light in the player's room turns orange when the night is over: a window's patch on the floor, warmer light on people and robots
        public float WarmK { get; private set; } float warmWant; Transform sunPatch; Material sunPatchM; public void WarmLight(float k) { warmWant = k; }
        void TickWarm()
        {
            WarmK = Mathf.MoveTowards(WarmK, warmWant, Time.deltaTime * (warmWant <= 0 ? 2 : .22f)); if (WarmK <= 0) { if (sunPatch) { Destroy(sunPatch.gameObject); Destroy(sunPatchM); sunPatch = null; } return; }
            if (!sunPatch) { var c = cam.transform; var f = c.forward; f.y = 0; f = f.sqrMagnitude < .01f ? Vector3.forward : f.normalized; var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "sun patch"; sunPatch = q.transform; var p = c.position + Quaternion.Euler(0, -24, 0) * f * 2.0f; p.y = floor.Y + .016f; sunPatch.position = p; sunPatch.rotation = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, 28, 0) * f); sunPatch.localScale = new Vector3(1.5f, 2.3f, 1); sunPatchM = new Material(matAdd) { mainTexture = TT.Window }; var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = sunPatchM; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            sunPatchM.SetColor("_TintColor", TT.Lamp(new Color(1f, .60f, .27f), .62f * WarmK));
        }
#if UNITY_EDITOR
        public string CheckState => state.ToString(); public StageView checkView = StageView.Home;
        // for the build's own check: every screen, drawn into pictures. shot(name, home picture or fight)
        public void CheckHud(Weapon w, System.Action<string, bool> shot)
        {
            Weapon = w; Hud = gameObject.AddComponent<Hud>(); Hud.Init(this, font, fontSemi); var keep = new int[4]; for (int i = 0; i < 4; i++) { keep[i] = PlayerPrefs.GetInt("rw-st-" + i, 0); PlayerPrefs.SetInt("rw-st-" + i, i < 3 ? 3 - i % 2 : 0); } PlayerPrefs.SetInt("rw-xp", 2300); PlayerPrefs.SetInt("rw-coins", 1840);
            checkView = StageView.Home; MakeStage(); Hud.Show("menu"); shot("menu", true); Hud.CheckModes(true); checkView = StageView.Plain; shot("modes", true); Hud.CheckModes(false); checkView = StageView.Guns; Hud.Show("armory"); shot("armory", true); checkView = StageView.Hero; Hud.Show("hero"); shot("hero", true); checkView = StageView.Plain; Hud.Show("story"); shot("story", true); Hud.Show("menu"); Hud.ShowSettings(true); shot("settings", true); Hud.ShowSettings(false); Hud.CheckMissions(true); shot("missions", true); Hud.CheckMissions(false); Hud.Show("mpbrowse"); shot("mp", true); checkView = StageView.Home; Hud.ShowProfile(); shot("profile", true); Hud.Show("loading"); Hud.ShowLoading(.6f); shot("loading", true); Hud.Show("scan"); shot("scan", false);
            Story.Pick(1); Story.CheckOn(this, "CLOSE THE GATES  1 / 3", .4f); Hp = 92; Score = 3450; Combo = 3; Hud.SetScore(Score, 3); w.CheckIdle(4, 21); Hud.Show("play"); Hud.Radio(Story.Now.talk[1], 9); Hud.Popup("+300", "WEAK SPOT  ·  WALKER  x2"); Hud.HitMarker(2); Hud.Kill(true); for (int i = 0; i < 9; i++) Hud.Tick(i < 8 ? .2f : .01f, this); Hud.Popup("+150", "DRONE"); Hud.HitMarker(1); Hud.Kill(false); Hud.Tick(.05f, this); w.CheckFire(4); shot("play", false);
            Hud.PersonHit("BODY HIT", Zone.Body, false); Hud.HitMarker(3); w.CheckReload(4, .5f, true); Hud.Tick(.05f, this); shot("reload", false); Hud.CheckPause(); shot("pause", false);
            checkView = StageView.Win; Hud.StoryOver(true, 3, 84, 5320, 14, 320, 210, true, false); for (int i = 0; i < 12; i++) Hud.CheckTick(.2f); shot("won", true); Hud.Over("DOWN", 12840, 7, true, false); shot("over", true); Story.Off(); for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("rw-st-" + i, keep[i]);
        }
        // for the build's own check: the home stage and lens on the gun camera
        public void CheckHome(bool on, float aspect, StageView v = StageView.Home)
        {
            if (on && !Weapon) Weapon = FindObjectOfType<Weapon>(); if (on && !Stage) MakeStage(); ShowHome(on); if (Stage && on) Stage.CheckShow(v);
            if (on) viewCam.projectionMatrix = Matrix4x4.Perspective(ViewSync.HomeFov, aspect, viewCam.nearClipPlane, viewCam.farClipPlane); else viewCam.ResetProjectionMatrix();
        }
#endif

        Bolt MakeBolt()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>()); go.name = "bolt";
            go.transform.SetParent(transform);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = boltMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tr = go.AddComponent<TrailRenderer>(); tr.sharedMaterial = boltMat; tr.time = .12f; tr.minVertexDistance = .05f;
            tr.widthCurve = AnimationCurve.Linear(0, 1, 1, 0); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tr.numCapVertices = 2;
            go.SetActive(false);
            return new Bolt { t = go.transform, trail = tr, head = r };
        }

        /* ---------- flow ---------- */
        public void ToMenu()
        {
            Time.timeScale = 1; EndDoors(); SdParty.Leave(); SdParty.Look(false);
            if (Mp && Mp.Active) Mp.Leave();
            AndroidNet.Release(); Story.Off();
            if (Hud) Hud.SetMpMode(false);
            ClearArena();
            state = State.Menu; if (Voice.I) Voice.I.Stop();
            floor.EndScan();
            Weapon.ClearInput();
            Weapon.SetPreview(true);
            Hud.Show("menu");
            Sfx.I.Music("menu");
        }

        // SEVEN DOORS: a street of its own, no phone camera, no Google AR
        public void StartDoors()
        {
            Time.timeScale = 1; if (Mp && Mp.Active) Mp.Leave(); if (Doors) Doors.Leave(false); ClearArena(); Story.Off(); floor.EndScan(); Training = false; Score = 0; Combo = 1; state = State.Doors; Weapon.ClearInput(); Weapon.SetPreview(false); if (Voice.I) Voice.I.Stop(); Doors = gameObject.AddComponent<SevenDoors>(); Doors.Begin(this);
        }
        void EndDoors() { if (Doors) { Doors.Leave(); Doors = null; } else if (SdStreet.I) { FighterData.ForgetPlain(); SdBody.Forget(); Destroy(SdStreet.I.gameObject); } }
        // how to play the street: alone, with friends near you, with friends far away; the list of rooms; the room
        public void OpenStreet(string page = "sdwhere") { Time.timeScale = 1; if (Mp && Mp.Active) Mp.Leave(); state = State.Rooms; Weapon.ClearInput(); Weapon.SetPreview(false); Hud.Show(page); }
        // back from a match into the room: the street stays in memory for the next match
        public void ToRoom()
        {
            Time.timeScale = 1; if (Doors) { Doors.Leave(false); Doors = null; if (SdStreet.I) SdStreet.I.gameObject.SetActive(false); } ClearArena(); if (Voice.I) Voice.I.Stop(); state = State.Rooms; Weapon.ClearInput(); Weapon.SetPreview(false); Hud.Show("sdroom"); Sfx.I.Music("menu");
        }

        // back to the home state (camera off, no fight) while the campaign map is shown
        public void HomeQuiet() { ToMenu(); }
        public void StartStory(int i)
        {
            Story.Pick(i); if (ARSession.state != ARSessionState.Unsupported || Application.isEditor || SelfTest.On) { Story.Off(); if (i == 10) { if (Story.Answer("major") == 2) Squad.Prepare(this, "major"); else Squad.Prepare(this, "arjun", "ghost"); } if (i == 11) Squad.Prepare(this, "kabir", "arjun", "vix", "meera", "ghost", Story.Answer("major") == 2 ? "major" : "kabir"); } StartRun(false, true, true); Hud.Warm(Story.Cast(i));
        }
        public void StartRun(bool training, bool story = false, bool keepSquad = false)
        {
            if (ARSession.state == ARSessionState.Unsupported && !Application.isEditor && !SelfTest.On) { Hud.Message("This phone does not support Google AR (ARCore)."); return; }
            Time.timeScale = 1;
            ClearArena(); if (!keepSquad) Story.Off(); if (story) Story.Arm(this);
            Training = training; Report.Begin(story ? "mission " + (Story.Index + 1) : training ? "training" : "solo");
            Weapon.SetPreview(false);
            Weapon.Take(0, true);
            Weapon.RefillAll(); Weapon.ClearInput();
            Hp = HpMax; Score = 0; Combo = 1; wave = 0;
            bestAtStart = PlayerPrefs.GetInt("tt-best", 0);
            runKills = runHeads = 0;
            Hud.SetScore(0, 1);
            if (floor.Ready && !floor.Fallback) { BeginPlay(); return; }
            state = State.Scan; Weapon.Stow(true);
            floor.BeginScan();
            Hud.Show("scan"); if (!story) Hud.Warm(new[] { 0, 3, 2, 1 });
            Sfx.I.Music("calm");
        }

        void BeginPlay()
        {
            floor.EndScan(); Weapon.Stow(false); Hud.WarmText();
            state = State.Play;
            Hud.Show("play");
            Sfx.I.Music("combat"); People.Clear();
            Sfx.I.Play("start", .9f);
            startT = 1.2f; waveGap = 0; storyStand = false;
            if (!Story.On) Hud.Call("start", 0);
            if (Story.On) { wave = Story.Now.level; startT = .4f; Hud.SetWave(0, false); Story.Begin(); return; }
            NextWave();
        }

        void NextWave()
        {
            wave++;
            toSpawn.Clear();
            foreach (var t in TT.WaveList(wave, Training)) toSpawn.Enqueue(t); waveSize = toSpawn.Count;
            spawnT = 1.6f;
            Hud.SetWave(wave, Training);
            if (Training) Hud.Banner("TRAINING", Settings.Controls == 1 ? "HOLD AIM  ·  HOLD FIRE" : Settings.LeftHanded ? "RIGHT HALF AIM  ·  LEFT HALF FIRE" : "LEFT HALF AIM  ·  RIGHT HALF FIRE", 3.2f);
            else Hud.Banner("WAVE " + wave, wave % 5 == 0 ? "TITAN INBOUND" : "", 2.2f);
            Sfx.I.Play("wave", .9f); if (!Training && wave > 1) Hud.Call(wave % 5 == 0 ? "boss" : "wave", 0); lastCall = false;
        }

        /* ---------- multiplayer flow (Mp drives these) ---------- */
        public void OpenMultiplayer()
        {
            Time.timeScale = 1; ClearArena();
            state = State.MpMenu;
            Mp.OpenBrowser();
            Weapon.SetPreview(true);
            Hud.Show("mpbrowse");
        }
        public void MpLobby()
        {
            state = State.MpMenu; Hud.SetMpMode(false);
            Weapon.ClearInput(); Weapon.SetPreview(true);
            Hud.Show("mplobby"); Hud.Warm(new[] { 0, 3, 2, 1 });
            Sfx.I.Music("calm");
        }
        public void MpFight()
        {
            state = State.Mp; mpPaused = false; Report.Begin(Mp.IsCoop ? "squad against robots" : "players, " + Mp.players.Count);
            Weapon.SetPreview(false); Weapon.Take(0, true); Weapon.RefillAll(); Weapon.ClearInput();
            Hp = HpMax;
            Hud.SetMpMode(true); Hud.WarmText();
            Hud.Show("play");
            Sfx.I.Music("combat");
        }
        public void MpOver()
        {
            { int lb = Progress.Level; Progress.Add(150, 40); if (Mp.IWon) Missions.Add("mpwin"); Hud.Rewards(150, 40, Progress.Level > lb); }
            state = State.MpMenu; Weapon.ClearInput(); Weapon.SetPreview(true);
            Hud.SetMpMode(false);
            Hud.MpResults(Mp);
            Hud.Show("mpover");
            Sfx.I.Music("calm");
        }
        public void MpHurt(Vector3 from, bool killed)
        {
            Hud.Hurt(); Sfx.I.Play(killed ? "die" : "hurt", .9f); TT.Vibrate(killed ? 120 : 60);
            if (killed) Weapon.ClearInput();
        }
        bool mpPaused;
        // the same fight again, from the pause menu
        public void Again() { Time.timeScale = 1; if (state == State.Doors) { StartDoors(); return; } if (Story.On) StartStory(Story.Index); else StartRun(Training); }

        public void Pause(bool on)
        {
            if (state == State.Doors) { if (Doors) Doors.Pause(on); return; }
            if (state == State.Mp)
            {
                // a match can't stop for one phone: the menu just covers the screen
                mpPaused = on; Weapon.ClearInput(); Hud.Show(on ? "pause" : "play");
                return;
            }
            if (on && state == State.Play) { state = State.Paused; Time.timeScale = 0; Weapon.ClearInput(); Hud.Show("pause"); }
            else if (!on && state == State.Paused) { state = State.Play; Time.timeScale = 1; Hud.Show(Story.Scene ? "film" : "play"); if (Story.Scene) Hud.FilmStart(); }
        }

        /* ---------- story ---------- */
        bool storyStand; float calm;
        // the goal is reached: what is left in the room gives up
        public void StoryStand() { storyStand = true; foreach (var e in Enemies) if (e.alive) e.GiveUp(this); }
        public void StorySpawn(RobotType t) => Spawn(t);
        // a robot from one direction, measured from where the player looks (180: behind him)
        public Enemy SpawnTurn(RobotType t, float ang)
        {
            var a = Asset(t.model); if (a == null) return null; var f = cam.transform.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; f.Normalize(); var eye = cam.transform.position; var d = Quaternion.Euler(0, ang, 0) * f; float dist = Mathf.Min(t.rMin, 4.2f), room = floor.RoomDistance(eye, d); if (room < float.MaxValue) dist = Mathf.Clamp(room - .45f, 1.5f, dist); var p = eye + d * dist; p.y = t.fly ? floor.Y + 1.5f : floor.Y; var e = SpawnAt(t, p, a); if (e != null) e.rangeK = Mathf.Clamp(dist / Mathf.Max(1, t.rMax), .25f, 1); return e;
        }
        public void SpawnFrom(RobotType t, Vector3 gate)
        {
            var a = Asset(t.model); if (a == null) return; var to = cam.transform.position - gate; to.y = 0;
            var p = gate + to.normalized * .35f; p.y = t.fly ? floor.Y + UnityEngine.Random.Range(1.1f, 1.8f) : floor.Y; var e = SpawnAt(t, p, a, true); if (e != null) e.rangeK = Mathf.Clamp(to.magnitude / Mathf.Max(1, t.rMax), .25f, 1);
        }
        public void StoryPoints(int pts, string what) { Score += pts; Hud.SetScore(Score, Combo); Hud.Popup("+" + pts, what); }
        public void StoryWon(int stars, bool first, float time, bool finale)
        {
            state = State.Over; Weapon.ClearInput(); int before = Progress.Level, xp = Story.MissionXp(first) + Score / 20, coins = Story.MissionCoins(first) + runKills * 3; Progress.Add(xp, coins); Missions.Add("games"); Missions.Best("score", Score);
            Sfx.I.Play("victory", 1); Sfx.I.Music("calm"); Hud.StoryOver(true, stars, time, Score, runKills, xp, coins, Progress.Level > before, finale);
        }

        void GameOver(bool won)
        {
            state = State.Over;
            Weapon.ClearInput(); if (!won && !Training && Voice.I) { Voice.I.Stop(); Voice.I.Call("down", 0); }
            if (Story.On && !won) { Story.Fallen(); int c = runKills * 2; Progress.Add(Score / 30, c); Sfx.I.Play("defeat", 1); Sfx.I.Music("calm"); Hud.StoryOver(false, 0, 0, Score, runKills, Score / 30, c, false, false); return; }
            bool best = !Training && Score > bestAtStart;
            if (best) PlayerPrefs.SetInt("tt-best", Score);
            PlayerPrefs.Save();
            // rewards: XP from score and waves, coins from robots destroyed
            int xp = (Score / 10 + wave * 40) / (Training ? 3 : 1), coins = runKills * 5 + runHeads * 3;
            int lvlBefore = Progress.Level;
            Progress.Add(xp, coins);
            if (!Training) { Missions.Add("games"); Missions.Best("wave", wave); Missions.Best("score", Score); }
            Hud.Rewards(xp, coins, Progress.Level > lvlBefore);
            Sfx.I.Play(won ? "victory" : "defeat", 1);
            Sfx.I.Music("calm");
            Hud.Over(won ? "DONE" : "DOWN", Score, wave, best, Training);
        }

        void ClearArena()
        {
            foreach (var e in Enemies) e.Destroy();
            Enemies.Clear();
            foreach (var b in bolts) { b.on = false; b.t.gameObject.SetActive(false); }
            toSpawn.Clear();
            if (drink) Destroy(drink.gameObject); drink = null; drinkT = 15; if (Weapon) Weapon.BoostLeft = 0;
        }

        void OnApplicationPause(bool p) { if (p) Pause(true); }

        /* ---------- per frame ---------- */
        void Update()
        {
            float dt = Time.deltaTime; TT.Step("before Game");
            var cp = cam.transform.position;
            if (dt > 0) CamSpeed = Mathf.Lerp(CamSpeed, (cp - lastCamPos).magnitude / dt, Mathf.Min(1, dt * 5));
            lastCamPos = cp;
            if (Input.GetKeyDown(KeyCode.Escape)) { if (state == State.Play) Pause(true); else if (state == State.Paused) Pause(false); else if (state == State.Mp) Pause(!mpPaused); else if (state == State.Doors) { if (Doors) Doors.Back(); } else if (Film.On) Film.I.Skip(); else if (state == State.Rooms) { if (!Hud.RoomsBack()) ToMenu(); } else if (state != State.Menu) ToMenu(); }

            if (SdParty.N != null) { if (!(state == State.Doors && Doors && Doors.Live)) SdParty.Tick(Mathf.Min(Time.unscaledDeltaTime, .05f)); SdParty.Do(this); }
            switch (state)
            {
                case State.Scan:
                    Hud.Scan(floor.ScanProgress, PhoneWork.Hint ?? floor.Hint);
                    if (floor.Ready) { Sfx.I.Play("confirm", .8f); BeginPlay(); }
                    break;
                case State.Play: TickPlay(dt); break;
                case State.MpMenu: Hud.TickMpMenu(Mp); break;
                case State.Mp:
                    Weapon.Tick(dt, Mp.Fighting && Mp.MeAlive && !mpPaused);
                    Hud.Tick(dt, this);
                    Hud.TickMp(dt, Mp);
                    if (Coop.On) Coop.Tick(dt);
                    break;
                case State.Doors: if (Doors) Doors.Tick(dt); break;
                case State.Rooms: Hud.TickRooms(dt); break;
                case State.Over:
                case State.Paused:
                    break;
            }
        }

        void TickPlay(float dt)
        {
            Vector3 eye = cam.transform.position;
            Weapon.Tick(dt, startT <= 0 && !Story.HoldFire && !Story.Scene); TT.Step("weapon");
            startT -= dt;
            Hud.Tick(dt, this); TT.Step("hud");

            comboT -= dt; if (comboT <= 0 && Combo > 1) { Combo = 1; }
            // story: catch your breath. A few seconds without a hit and health comes back
            calm += dt; if (Story.On && calm > 3.5f && Hp < HpMax) Hp = Mathf.Min(HpMax, Hp + dt * 22);

            if (startT <= 0 && !storyStand) TickDrinks(dt);

            // spawning
            if (Story.On) { TT.Step("drinks"); if (startT <= 0) Story.Tick(dt); TT.Step("story"); if (state != State.Play) return; }
            else if (waveGap > 0)
            {
                waveGap -= dt;
                if (waveGap <= 0) { if (Training) { GameOver(true); return; } NextWave(); }
            }
            else
            {
                spawnT -= dt;
                int maxAlive = 6 + wave;
                if (toSpawn.Count > 0 && spawnT <= 0 && EnemyCount < maxAlive)
                {
                    Spawn(toSpawn.Dequeue());
                    spawnT = Mathf.Max(.45f, 1.5f - wave * .06f);
                }
                if (toSpawn.Count == 0 && EnemyCount == 0)
                {
                    waveGap = 3;
                    Hp = Mathf.Min(HpMax, Hp + 15);
                    Weapon.RefillAll();
                    Hud.Banner(Training ? "WELL DONE" : "WAVE CLEAR", Training ? "" : "+15 HEALTH", 2.6f);
                    Sfx.I.Play("waveclear", .9f); if (!Training) Hud.Call("clear", 0);
                }
                if (!Training && !lastCall && toSpawn.Count == 0 && waveSize > 3 && EnemyCount == 1) { lastCall = true; Hud.Call("last", 20); }
            }
            Watch(dt, eye);

            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                var e = Enemies[i];
                e.Tick(dt, eye, floor.Y, this);
                if (e.gone || (!e.alive && e.T.kamikaze))
                {
                    if (e.gone || e.T.kamikaze) { e.Destroy(); Enemies.RemoveAt(i); }
                }
            }

            TT.Step("robots"); TickBolts(dt, eye); TT.Step("bolts");

            // heartbeat when low
            if (Hp < 30) { heartbeatT -= dt; if (heartbeatT <= 0) { Sfx.I.Play("heartbeat", .7f); heartbeatT = .9f; } }
        }

        // your crew keeps an eye on you: behind you, badly hurt
        bool lastCall; float watchT;
        void Watch(float dt, Vector3 eye)
        {
            watchT -= dt; if (watchT > 0) return; watchT = .7f; if (storyStand) return; if (Hp < 38 && calm < 2) { Hud.Call("low", 22); return; } var f = cam.transform.forward; f.y = 0; foreach (var e in Enemies) { if (!e.alive || e.InWarp) continue; var d = e.Pos - eye; d.y = 0; if (d.magnitude < 4.5f && Vector3.Angle(f, d) > 110) { Hud.Call("behind", 18); return; } }
        }
        void Spawn(RobotType t)
        {
            var a = Asset(t.model);
            if (a == null) { Debug.LogError("Torch Tag: missing model " + t.model); return; }
            var f = cam.transform.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; f.Normalize();
            // mostly in front of you, so you see them arrive through the portal
            float ang = UnityEngine.Random.Range(-45f, 45f) * (t.boss ? .3f : 1); if (Door7.I) for (int i = 0; i < 8 && Door7.Hides(cam.transform.position, Quaternion.Euler(0, ang, 0) * f, 99); i++) ang = UnityEngine.Random.Range(-50f, 50f);
            float dist = t.boss ? (Story.On ? UnityEngine.Random.Range(6.5f, 7.8f) : UnityEngine.Random.Range(12f, 15f)) : UnityEngine.Random.Range(t.rMax - 1, t.rMax + 3);
            var dir = Quaternion.Euler(0, ang, 0) * f;
            var eye = cam.transform.position;
            // inside the room: never behind a wall or a cupboard the phone has seen
            float room = floor.RoomDistance(eye, dir);
            float rangeK = 1;
            if (room < float.MaxValue)
            {
                float fit = Mathf.Max(1.6f, room - .45f);
                if (fit < dist) { dist = fit; rangeK = Mathf.Clamp(fit / Mathf.Max(1, t.rMax), .25f, 1); }
                if (t.boss && t.scale > 1.3f) { t = t.Copy(); t.scale = 1.3f; }          // indoors a boss has to fit under the ceiling, or its eye can't be hit
            }
            var p = eye + dir * dist;
            p.y = t.fly ? floor.Y + UnityEngine.Random.Range(1.1f, 2.1f) : floor.Y;
            var e = SpawnAt(t, p, a);
            if (e != null) e.rangeK = rangeK;
        }
        public void SpawnNear(RobotType t, Vector3 near)
        {
            var a = Asset(t.model); if (a == null) return;
            var p = near + new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0, UnityEngine.Random.Range(-1.5f, 1.5f));
            p.y = floor.Y + UnityEngine.Random.Range(1.2f, 2f);
            SpawnAt(t, p, a);
        }
        Enemy SpawnAt(RobotType t, Vector3 p, RobotAsset a, bool gate = false)
        {
            float yaw = Mathf.Atan2(cam.transform.position.x - p.x, cam.transform.position.z - p.z) * Mathf.Rad2Deg;
            Report.Note("robot in: " + t.id); var e = new Enemy(t, a.prefab, a.clips, p, yaw, wave, this);
            Enemies.Add(e);
            Fx.I.Flash(p + Vector3.up * (t.fly ? 0 : .6f * t.scale), .2f, 1.6f * Mathf.Max(1, t.scale * .7f), new Color(.3f, .9f, 1f), .5f);
            if (!gate) Fx.I.Portal(t.fly ? p : new Vector3(p.x, floor.Y, p.z), Mathf.Max(.55f, e.Top * .45f + .25f), !t.fly, t.boss ? new Color(1f, .3f, .25f) : new Color(.3f, .9f, 1f));
            Sfx.I.PlayAt("warp", p, t.boss ? 1 : .7f, t.boss ? .7f : 1);
            if (t.boss) { Hud.Banner(t.id.ToUpperInvariant(), "AIM FOR THE GLOWING EYE", 2.6f); }
            return e;
        }
        /* ---------- co-op helpers ---------- */
        public int CoopWave { set { wave = value; } }
        // host: a robot around the core, at fighting range, kept inside the room
        public Enemy CoopSpawn(RobotType t, Vector3 center)
        {
            var a = Asset(t.model); if (a == null) return null;
            var dir = Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0) * Vector3.forward;
            float dist = t.boss ? UnityEngine.Random.Range(9f, 12f) : UnityEngine.Random.Range(t.rMax, t.rMax + 3);
            float room = floor.RoomDistance(center + Vector3.up * 1.2f, dir), rangeK = 1;
            if (room < float.MaxValue) { float fit = Mathf.Max(1.8f, room - .45f); if (fit < dist) { dist = fit; rangeK = Mathf.Clamp(fit / Mathf.Max(1, t.rMax), .25f, 1); } }
            var p = center + dir * dist;
            p.y = t.fly ? floor.Y + UnityEngine.Random.Range(1.1f, 2.1f) : floor.Y;
            var e = SpawnAt(t, p, a);
            if (e != null) e.rangeK = rangeK;
            return e;
        }
        // other phones: a robot that only follows the host's snapshots (it never dies on its own)
        public Enemy CoopPuppet(RobotType t, Vector3 p, float yaw)
        {
            var a = Asset(t.model); if (a == null) return null;
            int keep = wave; wave = 0;
            var e = SpawnAt(t, p, a);
            wave = keep;
            if (e == null) return null;
            e.puppet = true; e.hp = e.max = 1e9f;
            e.root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            return e;
        }
        public void ClearRobots() { ClearArena(); }
        // flying energy drink every 30-45 s: shoot it for fast reload (each phone has its own in co-op)
        public void NoDrink() { if (drink) Destroy(drink.gameObject); drink = null; drinkT = Mathf.Max(drinkT, 4); }
        public void TickDrinks(float dt)
        {
            if (Story.On && (Story.Scene || Story.HoldFire)) { NoDrink(); return; }          // not in the middle of a scene
            drinkT -= dt;
            if (drinkT > 0 || drink) return;
            drinkT = LiveContent.DrinkEvery * UnityEngine.Random.Range(.8f, 1.2f);
            var eye = cam.transform.position;
            var f = cam.transform.forward; f.y = 0; if (f.sqrMagnitude < .01f) f = Vector3.forward; f.Normalize();
            var at = eye + Quaternion.Euler(0, UnityEngine.Random.Range(-50f, 50f), 0) * f * UnityEngine.Random.Range(1.8f, 3f) + Vector3.up * UnityEngine.Random.Range(-.25f, .2f);
            drink = EnergyDrink.Make(this, at); Hud.Call("drink", 60);
        }

        // a robot that only stands there for the warm-up picture: not in the game, no sound
        public Enemy WarmRobot(RobotType t, Vector3 p) { var a = Asset(t.model); return a == null ? null : new Enemy(t, a.prefab, a.clips, p, 180, 1, this); }
        RobotAsset Asset(string model) { foreach (var r in robots) if (r != null && r.model == model) return r; return null; }

        /* ---------- combat ---------- */
        public void OnKill(Enemy e, bool weak)
        {
            Report.Note("robot destroyed"); if (comboT > 0) Combo = Mathf.Min(5, Combo + 1); else Combo = 1;
            comboT = 3;
            int pts = Mathf.RoundToInt(e.T.score * Combo * (weak ? 1.5f : 1));
            Score += pts;
            Hud.SetScore(Score, Combo); Hud.Popup("+" + pts, (weak ? "WEAK SPOT  ·  " : "") + e.T.id.ToUpperInvariant() + (Combo > 1 ? "  x" + Combo : "")); Hud.Kill(weak);
            Story.Killed(e); runKills++; if (weak) runHeads++;
            Missions.Add("kills"); if (weak) Missions.Add("heads"); if (Combo >= 4) Hud.Call("streak", 35); else if (weak && UnityEngine.Random.value < .3f) Hud.Call("head", 30);
            Sfx.I.Play(weak ? "hm_head" : "hm_kill", .9f);
            TT.Vibrate(e.T.big ? 60 : 30);
        }

        // the last boss is not destroyed, it gives up: the points count all the same
        public void Knelt(Enemy e) { Score += e.T.score; runKills++; Missions.Add("kills"); Hud.SetScore(Score, Combo); }
        public void DamagePlayer(float dmg, Vector3 from)
        {
            Report.Note("you were hit");
            if (Coop != null && Coop.On) { Coop.Blast(from, dmg); return; }
            if (state != State.Play || storyStand) return;
            if (Story.On) dmg *= Story.Now.chapter == 0 ? .7f : .5f;          // more robots at once in the later chapters, so each hit counts less
            Hp -= dmg; calm = 0; Story.Hurt(dmg);
            Hud.Hurt(from);
            Sfx.I.Play("hurt", .9f);
            TT.Vibrate(70);
            if (Hp <= 0) { Hp = 0; Sfx.I.Play("die", 1); GameOver(false); }
        }

        public void FireBolt(Vector3 from, Vector3 at, float speed, float dmg, bool big)
        {
            if (Coop != null && Coop.On && Coop.IsHost) Coop.SendBolt(from, at, speed, big);
            Bolt b = null; foreach (var x in bolts) if (!x.on) { b = x; break; }
            if (b == null) return;
            b.on = true; b.big = big; b.dmg = dmg; b.life = 3.5f; b.whoosh = false;
            b.v = (at - from).normalized * speed;
            b.t.position = from; b.t.localScale = Vector3.one * (big ? .32f : .2f);
            b.trail.Clear(); b.trail.widthMultiplier = big ? .12f : .07f;
            var c = big ? new Color(1f, .35f, .2f) : new Color(1f, .2f, .35f);
            b.trail.startColor = c; b.trail.endColor = new Color(c.r, c.g, c.b, 0);
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_TintColor", c); b.head.SetPropertyBlock(mpb);
            b.t.gameObject.SetActive(true);
            Sfx.I.PlayAt(big ? "laserBig" : (UnityEngine.Random.value < .5f ? "laser1" : "laser2"), from, .55f, UnityEngine.Random.Range(.95f, 1.05f));
            Fx.I.Flash(from, .1f, .5f, c, .1f);
        }

        // co-op: bolts are checked against every player and the core (host), or only drawn (other phones: dmg 0)
        public void TickBoltsCoop(float dt) => TickBolts(dt, cam.transform.position);
        void TickBolts(float dt, Vector3 eye)
        {
            var cq = cam.transform.rotation;
            foreach (var b in bolts)
            {
                if (!b.on) continue;
                var p0 = b.t.position; var p1 = p0 + b.v * dt;
                b.t.position = p1; b.t.rotation = cq;
                b.life -= dt;
                // closest approach to the player's head this frame
                var seg = p1 - p0; float tt = Mathf.Clamp01(Vector3.Dot(eye - p0, seg) / Mathf.Max(1e-5f, seg.sqrMagnitude));
                float d = (p0 + seg * tt - eye).magnitude;
                if (Coop != null && Coop.On)
                {
                    if (b.dmg > 0 && Coop.BoltHits(p0, p1, b.big ? .4f : .3f, b.dmg)) { Off(b); continue; }
                    if (b.dmg <= 0 && d < (b.big ? .4f : .3f)) { Off(b); continue; }   // drawn-only bolt reached this phone: the host sends the damage
                }
                else if (d < (b.big ? .4f : .3f)) { DamagePlayer(b.dmg, p0); Off(b); continue; }
                if (!b.whoosh && d < 1.3f) { b.whoosh = true; Sfx.I.Play("bolt", .6f, UnityEngine.Random.Range(.9f, 1.1f)); }
                if (p1.y < floor.Y) { Fx.I.Sparks(new Vector3(p1.x, floor.Y + .01f, p1.z), Vector3.up, 8, new Color(1, .3f, .3f), 2.5f, .04f); Off(b); continue; }
                if (b.life <= 0) Off(b);
            }
        }
        void Off(Bolt b) { b.on = false; b.t.gameObject.SetActive(false); }
    }
}
