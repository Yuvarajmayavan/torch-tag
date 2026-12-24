// Builds the whole project from scripts (so it can run on GitHub's build machines with no hand setup):
// player settings, ARCore XR loader, materials, AR plane prefab, the scene, gun calibration, then the APK.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TorchTag;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEditor.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace TorchTag.EditorTools
{
    public static class Builder
    {
        const string Gen = "Assets/Generated";
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string Pkg = "com.yuvaraj.torchtag";

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        [MenuItem("Torch Tag/Set up project")]
        public static void SetupOnly() { Setup(); }

        [MenuItem("Torch Tag/Build Android APK")]
        public static void Build()
        {
            int code = 0;
            try
            {
                Setup();
                var slant = QualitySettings.anisotropicFiltering; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;          // (this computer has no graphics chip)
                StudioCheck.Run();                 // Gun Studio guns must load and fit before anything is released
                QualitySettings.anisotropicFiltering = slant;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                string path = Arg("-customBuildPath");
                if (string.IsNullOrEmpty(path)) path = "Builds/Android/TorchTag.apk";
                if (!path.EndsWith(".apk")) path = Path.Combine(path, "TorchTag.apk");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = path, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None };
                if (PhoneShaders.Check() > 0) throw new Exception("a shader does not work on the phone"); PhoneShaders.Listen(true);
                var rep = BuildPipeline.BuildPlayer(opts); PhoneShaders.Listen(false); if (PhoneShaders.Said.Count > 0) throw new Exception("the phone's compiler refused: " + string.Join("; ", PhoneShaders.Said));
                Debug.Log($"[TorchTag] build {rep.summary.result}, {rep.summary.totalSize / (1024 * 1024)} MB, {rep.summary.totalErrors} errors -> {path}");
                if (rep.summary.result != BuildResult.Succeeded) code = 1;
            }
            catch (Exception e) { Debug.LogError("[TorchTag] build failed: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        // only the Gun Studio check with its pictures, no APK (branch studio-check)
        public static void Check()
        {
            int code = 0;
            Plain = true; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; try { Setup(); ShaderUtil.allowAsyncCompilation = false; if (PhoneShaders.Check() > 0) code = 1; if (!File.Exists("speed.txt") && !File.Exists("story.txt") && !File.Exists("doors.txt")) StudioCheck.Run(); } catch (Exception e) { Debug.LogError("[TorchTag] check failed: " + e); code = 1; }
            PlayTest.Begin(ScenePath, code);                 // then a robot player plays the whole game; it ends the editor
        }

        static void Setup()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory(Gen); Directory.CreateDirectory("Assets/Scenes");
            Player();
            XR();
            ImportSettings(); LiteLib();
            AssetDatabase.Refresh();
            var mats = Materials();
            var plane = PlanePrefab();
            Scene(mats, plane);
            AssetDatabase.SaveAssets();
            Debug.Log("[TorchTag] setup done");
        }

        // Android 8 and newer cut the icon into the launcher's own shape: a picture with room around it, and nothing in front
        static void RoundIcon()
        {
#if UNITY_ANDROID
            try
            {
                var back = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/rw_icon_back.png"); var front = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/rw_icon_front.png"); if (!back || !front) { Debug.LogWarning("[TorchTag] round icon missing"); return; }
                var kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive; var l = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, kind); foreach (var i in l) i.SetTextures(back, front); PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, kind, l); Debug.Log("[TorchTag] round icon set, " + l.Length + " sizes");
            }
            catch (Exception e) { Debug.LogWarning("[TorchTag] round icon: " + e.Message); }
#endif
        }

        static void Player()
        {
            PlayerSettings.companyName = "Yuvaraj";
            PlayerSettings.productName = "WARDOOR";
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/rw_icon.png");
            if (icon) PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
            else Debug.LogWarning("[TorchTag] app icon missing");
            RoundIcon();
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, Pkg);
            string ver = Arg("-buildVersion"); if (string.IsNullOrEmpty(ver) || ver == "none") ver = "0.1.0";
            PlayerSettings.bundleVersion = ver;
            if (int.TryParse(Arg("-androidVersionCode"), out int vc) && vc > 0) PlayerSettings.Android.bundleVersionCode = vc;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            // off: it only ever shows 60, 30, 20 or 15 pictures a second. A phone that needs 18 ms for a picture was held at 30, and no lighter picture helped (0.9.58)
            PlayerSettings.Android.optimizedFramePacing = false;
            PlayerSettings.SetMobileMTRendering(BuildTargetGroup.Android, true);
            Debug.Log("[TorchTag] clean-up of memory in small steps was " + (PlayerSettings.gcIncremental ? "on" : "OFF")); PlayerSettings.gcIncremental = true;      // never one long stop in a fight
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.SplashScreen.backgroundColor = Color.black;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            PlayerSettings.Android.forceInternetPermission = true;      // local multiplayer sockets

            // signing key made on the build machine and kept in the build cache (not in the repo),
            // so each new APK installs over the old one; password comes in as a masked build argument
            string ks = Path.GetFullPath("Keystore/torchtag.keystore");
            string pass = Arg("-ttKeyPass");
            if (File.Exists(ks) && !string.IsNullOrEmpty(pass))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ks;
                PlayerSettings.Android.keystorePass = pass;
                PlayerSettings.Android.keyaliasName = "torchtag";
                PlayerSettings.Android.keyaliasPass = pass;
            }
            else Debug.LogWarning("[TorchTag] keystore missing, debug signing");

            // what the engine does for phones on its own: nothing that needs a second look at the whole picture
            foreach (GraphicsTier t in new[] { GraphicsTier.Tier1, GraphicsTier.Tier2, GraphicsTier.Tier3 })
            {
                var ts = UnityEditor.Rendering.EditorGraphicsSettings.GetTierSettings(BuildTargetGroup.Android, t); Debug.Log("[TorchTag] phone " + t + " was: standard shader " + ts.standardShaderQuality + ", shadows from the whole picture " + ts.cascadedShadowMaps + ", hdr " + ts.hdr + ", way " + ts.renderingPath + ", mirrors in boxes " + ts.reflectionProbeBoxProjection + " mixed " + ts.reflectionProbeBlending + ", 32 bit shadows " + ts.prefer32BitShadowMaps + ", see-through shadows " + ts.semitransparentShadows + ", detail bumps " + ts.detailNormalMap);
                ts.cascadedShadowMaps = false; ts.hdr = false; ts.reflectionProbeBoxProjection = false; ts.reflectionProbeBlending = false; ts.prefer32BitShadowMaps = false; ts.semitransparentShadows = false; ts.renderingPath = RenderingPath.Forward; UnityEditor.Rendering.EditorGraphicsSettings.SetTierSettings(BuildTargetGroup.Android, t, ts);
            }

            QualitySettings.shadows = ShadowQuality.Disable;
            QualitySettings.antiAliasing = 0;
            QualitySettings.vSyncCount = 0;
        }

        static void XR()
        {
            const string path = Gen + "/XRGeneralSettings.asset";
            XRGeneralSettingsPerBuildTarget perTarget = null;
            if (EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget existing) && existing) perTarget = existing;
            if (!perTarget)
            {
                perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                if (!perTarget) { perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>(); AssetDatabase.CreateAsset(perTarget, path); }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            var settings = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettings>(); settings.name = "Android Settings";
                AssetDatabase.AddObjectToAsset(settings, perTarget);
                perTarget.SetSettingsForBuildTarget(BuildTargetGroup.Android, settings);
            }
            if (!settings.Manager)
            {
                var mgr = ScriptableObject.CreateInstance<XRManagerSettings>(); mgr.name = "Android Providers";
                AssetDatabase.AddObjectToAsset(mgr, perTarget);
                settings.Manager = mgr;
            }
            settings.InitManagerOnStart = true;
            bool ok = XRPackageMetadataStore.AssignLoader(settings.Manager, "UnityEngine.XR.ARCore.ARCoreLoader", BuildTargetGroup.Android);
            EditorUtility.SetDirty(settings); EditorUtility.SetDirty(settings.Manager); EditorUtility.SetDirty(perTarget);
            AssetDatabase.SaveAssets();
            Debug.Log("[TorchTag] ARCore loader assigned: " + ok + ", loaders: " + string.Join(",", settings.Manager.activeLoaders.Select(l => l ? l.name : "null")));
        }

        // prefer legacy animation clips for the glTF robots (both kinds work in ClipPlayer)
        static void ImportSettings()
        {
            // home poster: keep its real size and shape (the default import would stretch it to a power of two, 2048x1024)
            foreach (var p in new[] { "Assets/Resources/rw_studio.jpg", "Assets/Resources/rw_poster.jpg" })
            {
                var ti = AssetImporter.GetAtPath(p) as TextureImporter; if (!ti) continue;
                if (ti.npotScale == TextureImporterNPOTScale.None && !ti.mipmapEnabled && ti.maxTextureSize == 2048 && ti.textureCompression == TextureImporterCompression.CompressedHQ) continue;
                ti.npotScale = TextureImporterNPOTScale.None; ti.mipmapEnabled = false; ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport(); Debug.Log("[TorchTag] poster import: " + p);
            }
            // interface and effect sheets: real size, see-through edges kept clean; small interface art uncompressed
            foreach (var (n, mip, raw) in new[] { ("rw_icons.png", true, true), ("rw_panel.png", false, true), ("rw_edge.png", false, true), ("rw_faces.jpg", false, false), ("rw_modes.jpg", false, false), ("rw_guns.png", false, false), ("rw_marks.png", true, false), ("rw_boom.png", true, false), ("rw_smoke.png", true, false), ("rw_flash.png", true, false), ("rw_square.png", true, false), ("rw_logo.png", true, true), ("rw_logo2.png", true, true), ("Street/sd_icons.png", true, true), ("Street/sd_keys.png", true, true), ("Street/map.png", true, false), ("Street/wide.jpg", false, false), ("Street/card.jpg", false, false), ("Street/steps.jpg", false, false), ("Street/where.jpg", false, false) })
            {
                var ti = AssetImporter.GetAtPath("Assets/Resources/" + n) as TextureImporter; if (!ti) { Debug.LogWarning("[TorchTag] art missing: " + n); continue; } var want = raw ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                if (ti.npotScale == TextureImporterNPOTScale.None && ti.alphaIsTransparency && ti.mipmapEnabled == mip && ti.textureCompression == want && ti.wrapMode == TextureWrapMode.Clamp) continue;
                ti.npotScale = TextureImporterNPOTScale.None; ti.alphaIsTransparency = true; ti.mipmapEnabled = mip; ti.textureCompression = want; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = n == "rw_modes.jpg" ? 4096 : 2048; ti.SaveAndReimport();
            }
            Pictures(); Voices();
            foreach (var p in Directory.GetFiles("Assets/Models", "*.glb", SearchOption.AllDirectories))
            {
                var imp = AssetImporter.GetAtPath(p.Replace('\\', '/'));
                if (!imp) { Debug.LogWarning("[TorchTag] no importer for " + p); continue; }
                var so = new SerializedObject(imp);
                bool changed = false;
                foreach (var name in new[] { "importSettings.animationMethod", "m_ImportSettings.animationMethod", "editorImportSettings.animationMethod" })
                {
                    var prop = so.FindProperty(name);
                    if (prop == null) continue;
                    if (prop.propertyType == SerializedPropertyType.Enum && prop.enumValueIndex != 1) { prop.enumValueIndex = 1; changed = true; }
                    else if (prop.propertyType == SerializedPropertyType.Integer && prop.intValue != 1) { prop.intValue = 1; changed = true; }
                }
                if (changed) { so.ApplyModifiedPropertiesWithoutUndo(); imp.SaveAndReimport(); Debug.Log("[TorchTag] legacy animation import: " + p); }
            }
        }

        // the people's skins and the home stage: small on the phone, sharp where you look (faces, clothes)
        public static bool Plain;       // the check draws without a graphics chip, which can't read packed pictures quickly: there they stay unpacked
        static void Pictures()
        {
            var l = new List<string>(); foreach (var d in new[] { "Assets/Resources/Fighters", "Assets/Resources/Stage", "Assets/Resources/Door", "Assets/Resources/Cards" }) if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d)) if (f.EndsWith(".jpg") || f.EndsWith(".png")) l.Add(f.Replace('\\', '/')); AssetDatabase.StartAssetEditing(); int n = 0;
            try
            {
                foreach (var f in l)
                {
                    var ti = AssetImporter.GetAtPath(f) as TextureImporter; if (!ti) continue; string nm = Path.GetFileNameWithoutExtension(f); bool col = nm.EndsWith("_c"), nor = nm.EndsWith("_n"), body = nm.Contains("_body"), head = nm.Contains("_head"), card = f.Contains("/Cards/"), door = f.Contains("/Door/"), carved = nm.StartsWith("door8"), stage = f.Contains("/Stage/") || card || door, see = nm.Contains("opacity") || card || nm == "tree" || nm == "flame8" || carved;
                    int max = stage ? (door && !carved ? 1024 : 2048) : see ? 512 : col ? (body ? 2048 : 1024) : nor ? (body ? 1024 : 512) : 512; var fmt = stage || see || col && head ? TextureImporterFormat.ASTC_5x5 : col && body ? TextureImporterFormat.ASTC_8x8 : nor ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_8x8; string fmtTag = ""; if (Plain) { fmt = TextureImporterFormat.RGBA32; if (!stage) max = Mathf.Min(max, 1024); fmtTag = "p1"; } string tag = "rw3:" + max + fmt + fmtTag; if (ti.userData == tag) continue;
                    ti.textureType = TextureImporterType.Default; ti.sRGBTexture = col; ti.npotScale = TextureImporterNPOTScale.None; ti.mipmapEnabled = !card; ti.streamingMipmaps = false; ti.anisoLevel = col && !Plain ? 4 : 1; ti.maxTextureSize = max; ti.wrapMode = stage ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; ti.filterMode = FilterMode.Trilinear; ti.alphaIsTransparency = see && nm != "tree" && !carved; ti.alphaSource = see ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = max, format = fmt, compressionQuality = 50 }); ti.userData = tag; ti.SaveAndReimport(); n++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log("[TorchTag] people and stage pictures: " + l.Count + ", imported now " + n);
        }
        // spoken lines: one channel, small, read from memory while they play
        static void Voices()
        {
            if (!Directory.Exists("Assets/Resources/Voice")) return; int n = 0; AssetDatabase.StartAssetEditing();
            try { foreach (var f in Directory.GetFiles("Assets/Resources/Voice", "*.ogg")) { var ai = AssetImporter.GetAtPath(f.Replace('\\', '/')) as AudioImporter; if (!ai || ai.userData == "rw1") continue; ai.forceToMono = true; ai.loadInBackground = false; var st = ai.defaultSampleSettings; st.loadType = AudioClipLoadType.CompressedInMemory; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = .55f; ai.defaultSampleSettings = st; ai.userData = "rw1"; ai.SaveAndReimport(); n++; } } finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log("[TorchTag] voices imported now " + n); n = 0;
            // music and long sounds stay small in memory and are unpacked while they play
            AssetDatabase.StartAssetEditing(); try { foreach (var d in new[] { "Assets/Resources/Music", "Assets/Resources/Audio" }) foreach (var f in Directory.GetFiles(d)) { if (f.EndsWith(".meta") || d.EndsWith("Audio") && new FileInfo(f).Length < 45000) continue; var ai = AssetImporter.GetAtPath(f.Replace('\\', '/')) as AudioImporter; if (!ai || ai.userData == "rwm1") continue; ai.loadInBackground = false; var st = ai.defaultSampleSettings; st.loadType = AudioClipLoadType.CompressedInMemory; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = .62f; ai.defaultSampleSettings = st; ai.userData = "rwm1"; ai.SaveAndReimport(); n++; } } finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log("[TorchTag] long sounds imported now " + n);
        }

        struct Mats { public Material add, alpha, particle, shadow, glove, gun; }
        static Material MatAsset(string name, string shader, string fallback)
        {
            string path = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader) ?? Shader.Find(fallback);
            if (!sh) throw new Exception("shader not found: " + shader);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            return m;
        }
        static Mats Materials()
        {
            return new Mats
            {
                add = MatAsset("FxAdd", "Legacy Shaders/Particles/Additive", "Particles/Additive"),
                alpha = MatAsset("FxAlpha", "Sprites/Default", "Sprites/Default"),
                particle = MatAsset("FxSmoke", "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended"),
                shadow = OptionalMat("ShadowCatcher", "TorchTag/ShadowCatcher"),
                glove = Glove(),
                gun = OptionalMat("GunPaint", "RoomWars/Gun"),
            };
        }
        static Material OptionalMat(string name, string shader)
        {
            try { return MatAsset(name, shader, shader); }
            catch (Exception e) { Debug.LogWarning("[TorchTag] " + e.Message); return null; }
        }
        // tactical glove: dark, slightly rough fabric and leather
        static Material Glove()
        {
            var m = OptionalMat("Glove", "Standard");
            if (!m) m = OptionalMat("GloveDiffuse", "Legacy Shaders/Diffuse");
            if (!m) return null;
            m.color = new Color(.2f, .21f, .23f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .28f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static XRReferenceImageLibrary MarkerLibrary()
        {
            const string path = Gen + "/MarkerLibrary.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/rw_square.png");
            if (!tex) { Debug.LogWarning("[TorchTag] marker image missing"); return null; }
            var lib = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(path);
            if (!lib) { lib = ScriptableObject.CreateInstance<XRReferenceImageLibrary>(); AssetDatabase.CreateAsset(lib, path); }
            while (lib.count > 0) lib.RemoveAt(0);
            lib.Add();
            lib.SetTexture(0, tex, false);
            lib.SetName(0, "rw-square");
            lib.SetSpecifySize(0, true);
            lib.SetSize(0, new Vector2(.06f, .06f));      // shown 6 cm wide on the host's screen
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[TorchTag] marker library: " + lib.count + " image");
            return lib;
        }

        // LiteRT (finds people in the camera picture): Android ARM64 only
        static void LiteLib()
        {
            var so = AssetImporter.GetAtPath("Assets/Plugins/Android/libs/arm64-v8a/libtensorflowlite_jni.so") as PluginImporter;
            if (!so) { Debug.LogError("[TorchTag] LiteRT library missing"); return; }
            so.SetCompatibleWithAnyPlatform(false); so.SetCompatibleWithEditor(false);
            so.SetCompatibleWithPlatform(BuildTarget.Android, true); so.SetPlatformData(BuildTarget.Android, "CPU", "ARM64");
            so.SaveAndReimport();
        }

        // what ARCore finds in the room (floor, walls, tables). It has no picture at all: the player never sees the measuring
        static GameObject PlanePrefab()
        {
            const string path = Gen + "/ARPlane.prefab"; var go = new GameObject("ARPlane"); go.AddComponent<ARPlane>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path); UnityEngine.Object.DestroyImmediate(go); return prefab;
        }

        static void Scene(Mats mats, GameObject planePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f, .58f, .62f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            var sessGo = new GameObject("AR Session");
            var session = sessGo.AddComponent<ARSession>(); session.enabled = false;      // the phone camera starts with the game (ARFloor.SetCamera)
            sessGo.AddComponent<ARInputManager>();

            var originGo = new GameObject("XR Origin");
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset"); offset.transform.SetParent(originGo.transform, false);
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = .05f; cam.farClipPlane = 120;
            cam.cullingMask = ~(1 << Weapon.ViewLayer); cam.allowHDR = false; cam.allowMSAA = false; cam.depth = 0;
            var camMgr = camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>().enabled = false;
            // real-world depth: robots behind a sofa or a door frame are hidden by it (phones with ARCore Depth)
            var occl = camGo.AddComponent<AROcclusionManager>();
            occl.requestedEnvironmentDepthMode = UnityEngine.XR.ARSubsystems.EnvironmentDepthMode.Fastest;
            occl.requestedOcclusionPreferenceMode = UnityEngine.XR.ARSubsystems.OcclusionPreferenceMode.PreferEnvironmentOcclusion;
            var tpd = camGo.AddComponent<UnityEngine.SpatialTracking.TrackedPoseDriver>();
            tpd.SetPoseSource(UnityEngine.SpatialTracking.TrackedPoseDriver.DeviceType.GenericXRDevice, UnityEngine.SpatialTracking.TrackedPoseDriver.TrackedPose.ColorCamera);
            tpd.trackingType = UnityEngine.SpatialTracking.TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = UnityEngine.SpatialTracking.TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            camGo.AddComponent<AudioListener>();
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            var planes = originGo.AddComponent<ARPlaneManager>(); planes.planePrefab = planePrefab;
            originGo.AddComponent<ARRaycastManager>();
            // multiplayer: friends line up by scanning the marker on the host's screen
            var tim = originGo.AddComponent<ARTrackedImageManager>();
            var lib = MarkerLibrary();
            if (lib) tim.referenceLibrary = lib;
            tim.requestedMaxNumberOfMovingImages = 1;
            tim.enabled = false;
            // (no mirror images of the room from ARCore any more, 0.9.39: a picture all around, made anew again and again, and only the robots' old paint showed it)

            // second camera that draws only the gun, on top, so it never sinks into robots or walls
            var viewGo = new GameObject("View Camera"); viewGo.transform.SetParent(camGo.transform, false);
            var view = viewGo.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.Depth; view.cullingMask = 1 << Weapon.ViewLayer; view.depth = 1;
            view.nearClipPlane = .01f; view.farClipPlane = 4; view.allowHDR = false; view.allowMSAA = false; view.fieldOfView = 60;
            var viewRoot = new GameObject("View Root"); viewRoot.transform.SetParent(viewGo.transform, false);
            viewRoot.layer = Weapon.ViewLayer;

            var sunGo = new GameObject("Sun"); var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.05f; sun.shadows = LightShadows.None; sun.cullingMask = ~0;
            sunGo.transform.rotation = Quaternion.Euler(50, -30, 0);

            var gameGo = new GameObject("Game");
            var floor = gameGo.AddComponent<ARFloor>();
            floor.session = session; floor.planes = planes; floor.camMgr = camMgr; floor.cam = cam; floor.sun = sun;
            floor.occlusion = occl; floor.shadowMat = mats.shadow;
            gameGo.AddComponent<ViewSync>().Set(cam, view);
            var game = gameGo.AddComponent<Game>();
            game.cam = cam; game.viewCam = view; game.viewRoot = viewRoot.transform; game.sun = sun; game.session = session; game.floor = floor;
            game.matAdd = mats.add; game.matAlpha = mats.alpha; game.matParticle = mats.particle; game.matGlove = mats.glove; game.matGun = mats.gun;
            game.matPoster = OptionalMat("Poster", "Unlit/Texture");
            game.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/ChakraPetch-Bold.ttf");
            game.fontSemi = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/ChakraPetch-SemiBold.ttf");
            if (!game.font) Debug.LogWarning("[TorchTag] font missing");

            var robots = new List<RobotAsset>();
            foreach (var m in new[] { "Enemy_EyeDrone", "Enemy_QuadShell", "Enemy_Trilobite" })
            {
                string p = $"Assets/Models/{m}.glb";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var clips = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
                Debug.Log($"[TorchTag] {m}: prefab {(prefab ? "ok" : "MISSING")}, clips {string.Join(",", clips.Select(c => c.name + (c.legacy ? "(L)" : "")))}");
                if (!prefab) throw new Exception("model did not import: " + p);
                robots.Add(new RobotAsset { model = m, prefab = prefab, clips = clips });
            }
            game.robots = robots.ToArray();

            // 0.5 arsenal: every weapon uses its own Quaternius model (Models/Guns/RW_<id>.fbx); a weapon whose model
            // is missing falls back to its family's old model, so the build never breaks
            var fam = new Dictionary<string, (string file, float rotY)>
            {
                { "pistol", ("Gun_Pistol", 180) }, { "smg", ("Gun_Rifle", 270) }, { "rifle", ("Gun_Rifle", 270) },
                { "shotgun", ("Gun_Shotgun", 90) }, { "sniper", ("Gun_Sniper", 270) },
            };
            var len = new Dictionary<string, float>
            {
                { "pistol", .21f }, { "magnum", .28f }, { "smg", .46f }, { "spectre", .56f }, { "rifle", .78f }, { "burst", .62f },
                { "dmr", .96f }, { "lmg", .80f }, { "shotgun", .82f }, { "riot", .70f }, { "sniper", 1.02f }, { "goliath", 1.16f },
            };
            var gl = new List<GunModel>();
            foreach (var w in TT.Weapons)
            {
                GunModel gm = Arsenal12(w.id);
                if (gm == null && GunPath(w.model) != null) gm = Calibrate(w.id, w.model, float.NaN, len.TryGetValue(w.id, out var L) ? L : .8f);
                if (gm == null) gm = Calibrate(w.id, fam[w.cls].file, fam[w.cls].rotY, len.TryGetValue(w.id, out var L2) ? L2 : .8f);
                if (gm != null) gl.Add(gm);
            }
            game.guns = gl.ToArray();
            game.armsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Arms/arms_rig.glb");
            if (!game.armsPrefab) Debug.LogError("[TorchTag] arms model did not import");

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // 0.7: the twelve guns of tools/arsenal are already in metres, muzzle forward, grip in the right hand
        static GunModel Arsenal12(string id)
        {
            string p = $"Assets/Models/Arsenal/RW_{id}.glb"; var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p); var c = TorchTag.Arsenal.Get(id);
            if (!prefab || c == null) { Debug.LogWarning("[TorchTag] arsenal gun missing: " + p); return null; }
            foreach (var n in new[] { "Body", "Mag", "Slide", "MuzzleTip" }) if (!FindDeep(prefab.transform, n)) throw new Exception("arsenal gun " + id + " has no " + n);
            return new GunModel { id = id, prefab = prefab, rotY = 0, scale = 1, offset = Vector3.zero, muzzle = c.muzzle, low = c.low, fbx = true };
        }
        // measure the gun mesh: scale to a real length, sight line at y = 0, stock end behind the eye, muzzle point
        static string GunPath(string file)
        {
            foreach (var d in new[] { "Assets/Models/" })
                foreach (var ext in new[] { ".glb", ".fbx", ".FBX" })
                    if (File.Exists(d + file + ext)) return d + file + ext;
            return null;
        }
        // measure the gun mesh: scale to a real length, sight line at y = 0, muzzle point.
        // rotY NaN = a Quaternius model: its origin is the pistol grip, the muzzle is the far end of its long axis,
        // and the grip goes to z = 0 (where the arms' right hand holds it).
        static GunModel Calibrate(string id, string file, float rotY, float length)
        {
            string p = GunPath(file) ?? $"Assets/Models/{file}.glb";
            if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) && AssetImporter.GetAtPath(p) is ModelImporter mi && !mi.isReadable)
            {
                mi.isReadable = true; mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false; mi.SaveAndReimport();
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (!prefab) { Debug.LogError("[TorchTag] gun missing: " + p); return null; }
            var raw = new List<Vector3>();
            void AddMesh(Mesh mesh, Transform t)
            {
                if (!mesh) return;
                var m = t.localToWorldMatrix;            // asset space, including the root's own rotation and scale
                if (mesh.isReadable) foreach (var v in mesh.vertices) raw.Add(m.MultiplyPoint3x4(v));
                else
                {
                    var bb = mesh.bounds;
                    for (int i = 0; i < 8; i++)
                        raw.Add(m.MultiplyPoint3x4(bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                }
            }
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true)) AddMesh(mf.sharedMesh, mf.transform);
            foreach (var sm in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)) AddMesh(sm.sharedMesh, sm.transform);
            if (raw.Count == 0) { Debug.LogError("[TorchTag] gun has no mesh: " + p); return null; }
            bool grip = float.IsNaN(rotY);
            var origin = Vector3.zero;                 // Quaternius models: the pistol grip sits at the file's origin
            if (grip)
            {
                Vector3 a0 = raw[0], a1 = raw[0];
                foreach (var v in raw) { a0 = Vector3.Min(a0, v); a1 = Vector3.Max(a1, v); }
                bool alongX = (a1.x - a0.x) >= (a1.z - a0.z);
                if (alongX) rotY = Mathf.Abs(a1.x - origin.x) >= Mathf.Abs(a0.x - origin.x) ? 270 : 90;     // muzzle +X or -X -> +Z
                else rotY = Mathf.Abs(a1.z - origin.z) >= Mathf.Abs(a0.z - origin.z) ? 0 : 180;
            }
            var rot = Quaternion.Euler(0, rotY, 0);
            var pts = new List<Vector3>(raw.Count);
            foreach (var v in raw) pts.Add(rot * v);
            Vector3 mn = pts[0], mx = pts[0];
            foreach (var v in pts) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
            float sizeZ = Mathf.Max(.001f, mx.z - mn.z);
            float s = length / sizeZ;
            float front = mx.z - sizeZ * .04f; float ySum = 0; int n = 0; float xSum = 0;
            foreach (var v in pts) if (v.z >= front) { ySum += v.y; xSum += v.x; n++; }
            float muzY = n > 0 ? ySum / n : (mn.y + mx.y) * .5f, muzX = n > 0 ? xSum / n : (mn.x + mx.x) * .5f;
            float cx = (mn.x + mx.x) * .5f;
            var o = rot * origin;
            var offset = grip
                ? new Vector3(-cx * s, -mx.y * s + .012f, -o.z * s)
                : new Vector3(-cx * s, -mx.y * s + .012f, -mn.z * s - length * (id == "pistol" ? .55f : .32f));
            var muzzle = new Vector3((muzX - cx) * s, muzY * s + offset.y, mx.z * s + offset.z);
            var mz = FindDeep(prefab.transform, "Muzzle");
            if (mz) { var mp = rot * mz.position; muzzle = mp * s + offset; }
            var g = new GunModel { id = id, prefab = prefab, rotY = rotY, scale = s, offset = offset, muzzle = muzzle, low = mn.y * s + offset.y, fbx = p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) };
            Debug.Log($"[TorchTag] gun {id} ({file}): size {mx - mn}, rotY {rotY}, scale {s:F4}, offset {offset}, muzzle {muzzle}");
            return g;
        }
        static Transform FindDeep(Transform t, string n) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == n) return c; return null; }
    }
}
