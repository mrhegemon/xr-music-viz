using System;
using System.Collections.Generic;
using System.IO;
using XrMusicViz.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARCore;
using UnityEngine.XR.ARKit;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using XrMusicViz.App;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// One-time project setup: player settings and XR loaders per platform, Main scene, materials,
    /// Build Settings. Safe to run again. Menu: XR Music Viz > Apply Project Setup.
    /// </summary>
    public static class ProjectSetup
    {
        public enum AndroidXrProfile
        {
            /// <summary>OpenXR + Meta Quest Support (Quest 3 / Meta headsets).</summary>
            Quest,
            /// <summary>ARCore handheld AR (phones / AR emulator).</summary>
            ArCore,
            /// <summary>OpenXR + Android XR extensions (Android XR headsets).</summary>
            AndroidXr,
            /// <summary>OpenXR for Pico, with PICO XR Support when its SDK is installed.</summary>
            Pico
        }

        const string MaterialsFolder = "Assets/XrMusicViz/Materials";
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string OpenXrLoaderPath = "Assets/XR/Loaders/OpenXRLoader.asset";
        const string ArCoreLoaderPath = "Assets/XR/Loaders/ARCoreLoader.asset";
        const string ArKitLoaderPath = "Assets/XR/Loaders/ARKitLoader.asset";
        const string XrGeneralSettingsPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
        const string AppleTeamId = StoreIdentifiers.AppleTeamId;
        const string MicrophoneReason =
            "Vibe Vision analyses live audio on the device (microphone, and system audio when you allow capture) to draw visuals. Audio is not recorded or uploaded.";
        const string CameraReason =
            "Vibe Vision uses the camera for AR placement of the music visualizer in your space.";

        [MenuItem("XR Music Viz/Apply Project Setup")]
        public static void ApplyFromMenu()
        {
            Apply();
        }

        /// <summary>
        /// Command-line entry point:
        /// Unity -batchmode -nographics -projectPath . -executeMethod XrMusicViz.EditorTools.ProjectSetup.ApplyFromBatch -quit
        /// </summary>
        public static void ApplyFromBatch()
        {
            Apply();
        }

        /// <summary>
        /// Default setup: Quest OpenXR on Android, ARKit on iOS, OpenXR on Standalone (simulator).
        /// </summary>
        public static void Apply()
        {
            EnsureFolders();
            ConfigurePlayerSettings();
            ConfigureAndroidProfile(AndroidXrProfile.Quest);
            ConfigureIosArKit();
            // Meta Quest Support on Standalone so Meta XR Simulator gets Quest profiles + passthrough.
            ConfigureOpenXr(BuildTargetGroup.Standalone, includeMetaQuestFeature: true, enableAndroidXrFeatures: false);
            EnsureContentAssets();
            Debug.Log("XR Music Viz: project setup applied (Quest OpenXR, iOS ARKit, Standalone Meta OpenXR).");
        }

        public static void ApplyForAndroidProfile(AndroidXrProfile profile)
        {
            EnsureFolders();
            ConfigurePlayerSettings();
            ConfigureAndroidProfile(profile);
            EnsureContentAssets();
            Debug.Log($"XR Music Viz: Android XR profile set to {profile}.");
        }

        public static void ApplyForIos()
        {
            EnsureFolders();
            ConfigurePlayerSettings();
            ConfigureIosArKit();
            EnsureContentAssets();
            Debug.Log("XR Music Viz: iOS ARKit setup applied.");
        }

        public static void ApplyForVisionOs()
        {
            EnsureFolders();
            ConfigurePlayerSettings();
            // Windowed visionOS needs no XR provider (immersive/PolySpatial requires Unity Pro).
            EnsureContentAssets();
            Debug.Log("XR Music Viz: visionOS player settings applied (windowed; no PolySpatial on Personal).");
        }

        static void EnsureFolders()
        {
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "XR");
            EnsureFolder("Assets/XR", "Loaders");
            EnsureFolder("Assets/XR", "Settings");
            EnsureFolder("Assets", "StreamingAssets");
            EnsureFolder("Assets/StreamingAssets", "Audio");
            EnsureFolder("Assets/XrMusicViz", "Materials");
        }

        static void EnsureContentAssets()
        {
            Material bar = EnsureMaterial("Bar", "Unlit/Color");
            Material textured = EnsureMaterial("TexturedUnlit", "Unlit/Texture");
            AudioClip[] demoClips = EnsureDemoAudioClips();
            EnsureScene(bar, textured, demoClips);
            AssetDatabase.SaveAssets();
        }

        static AudioClip[] EnsureDemoAudioClips()
        {
            EnsureFolder("Assets/XrMusicViz", "Audio");
            string audioFolder = "Assets/XrMusicViz/Audio";
            var clips = new List<AudioClip>();

            // Local and development builds reference these clips from the scene.
            // StoreTrackExclusion clears that list for a store/release player build.
            foreach (DemoTracks.Entry entry in DemoTracks.All)
            {
                string fileName = entry.FileName;
                string assetPath = $"{audioFolder}/{fileName}";
                if (!File.Exists(assetPath))
                {
                    string streaming = Path.Combine("Assets/StreamingAssets/Audio", fileName);
                    if (File.Exists(streaming))
                    {
                        File.Copy(streaming, assetPath, overwrite: true);
                    }
                }

                if (!File.Exists(assetPath)) continue;

                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(assetPath) is AudioImporter importer)
                {
                    AudioImporterSampleSettings sample = importer.defaultSampleSettings;
                    // GetData (ClipWindowReader) fails every frame on compressed-in-memory clips
                    // on Quest. Decompress on load; ADPCM keeps the decoded tracks ~3.5x smaller
                    // than PCM, and preload off means only the playing track is resident.
                    sample.loadType = AudioClipLoadType.DecompressOnLoad;
                    sample.compressionFormat = AudioCompressionFormat.ADPCM;
                    sample.preloadAudioData = false;
                    importer.defaultSampleSettings = sample;
                    importer.forceToMono = false;
                    importer.SaveAndReimport();
                }

                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                if (clip != null) clips.Add(clip);
            }

            Debug.Log($"XR Music Viz: demo audio clips ready ({clips.Count}).");
            return clips.ToArray();
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "mrhegemon";
            PlayerSettings.productName = "Vibe Vision";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, StoreIdentifiers.QuestApplicationId);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, StoreIdentifiers.QuestApplicationId);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.VisionOS, StoreIdentifiers.QuestApplicationId);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, StoreIdentifiers.QuestApplicationId);

            // Desktop / windowed players (editor Game view uses its own size; standalone builds honor this).
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true;
            PlayerSettings.preserveFramebufferAlpha = true;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.VisionOS, ScriptingImplementation.IL2CPP);

            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Horizon rejects preferExternal and a non-landscape orientation.
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            // Quest target. Phone AR raises this only inside ConfigureAndroidProfile, then restores it.
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)StoreIdentifiers.QuestTargetSdk;
            PlayerSettings.Android.androidTVCompatibility = false;
            PlayerSettings.Android.androidIsGame = true;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.microphoneUsageDescription = MicrophoneReason;
            PlayerSettings.iOS.cameraUsageDescription = CameraReason;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.appleDeveloperTeamID = AppleTeamId;

            PlayerSettings.VisionOS.targetOSVersionString = "1.0";
            // visionOS / macOS Standalone reuse the same ProjectSettings usage-description fields in Unity 6.
            SetProjectSettingsString("microphoneUsageDescription", MicrophoneReason);
            SetProjectSettingsString("cameraUsageDescription", CameraReason);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, StoreIdentifiers.QuestApplicationId);

            ApplyIcons();
        }

        const string IconFolder = "Assets/XrMusicViz/Icon";

        /// <summary>
        /// App icons drawn by tools/icon/make_icon.py: the default, macOS and Windows, Android (adaptive, round and
        /// legacy) and iOS. visionOS keeps Unity's placeholder layers: its icon is three stacked layers whose order
        /// has not been checked in the visionOS toolchain.
        /// </summary>
        [MenuItem("XR Music Viz/Apply App Icons")]
        public static void ApplyIcons()
        {
            Texture2D square = LoadIcon("icon-1024");
            if (square == null)
            {
                Debug.LogWarning("XR Music Viz: no icons in " + IconFolder + "; run tools/icon/make_icon.py.");
                return;
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { square }, IconKind.Any);

            Texture2D mac = LoadIcon("icon-macos");
            var sizes = new Texture2D[PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any).Length];
            for (int i = 0; i < sizes.Length; i++) sizes[i] = mac;
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, sizes, IconKind.Any);

            Texture2D legacy = LoadIcon("icon-android-legacy");
            Texture2D round = LoadIcon("icon-round");
            Texture2D back = LoadIcon("icon-adaptive-background");
            Texture2D front = LoadIcon("icon-adaptive-foreground");
            foreach (NamedBuildTarget target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS })
            {
                foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(target))
                {
                    PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kind);
                    foreach (PlatformIcon icon in icons)
                    {
                        if (target == NamedBuildTarget.iOS) icon.SetTexture(square);
                        else if (icon.maxLayerCount > 1) icon.SetTextures(back, front);   // Android adaptive
                        else icon.SetTexture(kind.ToString().Contains("Round") ? round : legacy);
                    }

                    PlayerSettings.SetPlatformIcons(target, kind, icons);
                    Debug.Log($"XR Music Viz: {target.TargetName} {kind} icons set ({icons.Length} sizes)");
                }
            }
        }

        static Texture2D LoadIcon(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconFolder}/{name}.png");

        public static void ConfigureAndroidProfile(AndroidXrProfile profile)
        {
            // One profile at a time. Phone AR is the only one on API 36; Quest stays on 34,
            // which this tree's Meta OpenXR setup accepts. Android XR stays on the API 34 floor.
            switch (profile)
            {
                case AndroidXrProfile.ArCore:
                    AndroidLoaderSelection.RequireExactlyOne(questOpenXr: false, arCore: true, androidXrOpenXr: false);
                    ApplyAndroidIdentity(AndroidLaunchProfile.Kind.PhoneAr);
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
                    SetAndroidLoaders(CreateArCoreLoader());
                    ApplyAndroidDisplay(homeSpaceWindow: false);
                    break;
                case AndroidXrProfile.AndroidXr:
                    AndroidLoaderSelection.RequireExactlyOne(questOpenXr: false, arCore: false, androidXrOpenXr: true);
                    ApplyAndroidIdentity(AndroidLaunchProfile.Kind.AndroidXr);
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
                    ConfigureOpenXr(BuildTargetGroup.Android, includeMetaQuestFeature: false, enableAndroidXrFeatures: true);
                    ApplyAndroidDisplay(homeSpaceWindow: true);
                    break;
                case AndroidXrProfile.Pico:
                    AndroidLoaderSelection.RequireExactlyOne(questOpenXr: false, arCore: false, androidXrOpenXr: false, picoOpenXr: true);
                    ApplyAndroidIdentity(AndroidLaunchProfile.Kind.Pico);
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
                    ConfigureOpenXr(BuildTargetGroup.Android, includeMetaQuestFeature: false, enableAndroidXrFeatures: false, picoKhronos: true);
                    ApplyAndroidDisplay(homeSpaceWindow: false);
                    break;
                case AndroidXrProfile.Quest:
                    AndroidLoaderSelection.RequireExactlyOne(questOpenXr: true, arCore: false, androidXrOpenXr: false);
                    ApplyAndroidIdentity(AndroidLaunchProfile.Kind.Quest);
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
                    ConfigureOpenXr(BuildTargetGroup.Android, includeMetaQuestFeature: true, enableAndroidXrFeatures: false);
                    ApplyAndroidDisplay(homeSpaceWindow: false);
                    break;
                default:
                    throw new InvalidOperationException("XR Music Viz: unknown Android profile " + profile);
            }
        }

        static void ApplyAndroidIdentity(AndroidLaunchProfile.Kind kind)
        {
            string id = StoreIdentifiers.ApplicationId(kind);
            int targetSdk = StoreIdentifiers.TargetSdk(kind);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, id);
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)targetSdk;
            Debug.Log($"XR Music Viz: Android id {id}, target SDK {targetSdk} ({kind}).");
        }

        /// <summary>
        /// Android XR on the puck is a freeform home-space window. Fullscreen start replaced that window
        /// and the activity paused before the UI. Other profiles keep the fullscreen headset/phone player.
        /// </summary>
        static void ApplyAndroidDisplay(bool homeSpaceWindow)
        {
            PlayerSettings.Android.resizeableActivity = true;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            PlayerSettings.Android.startInFullscreen = !homeSpaceWindow;
            PlayerSettings.Android.fullscreenMode = homeSpaceWindow
                ? FullScreenMode.Windowed
                : FullScreenMode.FullScreenWindow;
        }

        static void ConfigureIosArKit()
        {
            XRGeneralSettingsPerBuildTarget perTarget = LoadOrCreateXrGeneralSettings();
            BuildTargetGroup group = BuildTargetGroup.iOS;
            EnsureManager(perTarget, group);

            XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(group);
            ARKitLoader arKit = CreateArKitLoader();
            if (!manager.TrySetLoaders(new List<XRLoader> { arKit }))
            {
                if (!manager.TryAddLoader(arKit))
                {
                    Debug.LogError("XR Music Viz: failed to assign ARKitLoader to iOS XR Management.");
                }
            }

            XRGeneralSettings groupSettings = perTarget.SettingsForBuildTarget(group);
            groupSettings.InitManagerOnStart = true;
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(groupSettings);
            EditorUtility.SetDirty(perTarget);
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
        }

        static void SetAndroidLoaders(XRLoader loader)
        {
            if (loader == null)
            {
                throw new InvalidOperationException("XR Music Viz: Android builds enable exactly one XR loader.");
            }

            XRGeneralSettingsPerBuildTarget perTarget = LoadOrCreateXrGeneralSettings();
            EnsureManager(perTarget, BuildTargetGroup.Android);
            XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!manager.TrySetLoaders(new List<XRLoader> { loader }))
            {
                throw new InvalidOperationException(
                    "XR Music Viz: failed to set the single Android loader " + loader.GetType().Name + ".");
            }

            RequireSingleAndroidLoader(manager);

            XRGeneralSettings groupSettings = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            groupSettings.InitManagerOnStart = true;
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(groupSettings);
            EditorUtility.SetDirty(perTarget);
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
        }

        static void RequireSingleAndroidLoader(XRManagerSettings manager)
        {
            var serialized = new SerializedObject(manager);
            SerializedProperty loaders = serialized.FindProperty("m_Loaders");
            if (loaders == null || loaders.arraySize != 1)
            {
                throw new InvalidOperationException(
                    "XR Music Viz: Android enables one loader at a time (Quest OpenXR, ARCore, or Android XR).");
            }
        }

        // Meta OpenXR feature ids (string constants avoid a hard Editor asmdef dependency on MetaOpenXR).
        const string MetaCameraFeatureId = "com.unity.openxr.feature.arfoundation-meta-camera";
        const string MetaSessionFeatureId = "com.unity.openxr.feature.arfoundation-meta-session";
        const string CompositionLayersFeatureId = "com.unity.openxr.feature.compositionlayers";
        const string MetaLifeCycleFeatureId = "MetaOpenXR-OpenXRLifeCycle";
        const string HandTrackingFeatureId = "com.unity.openxr.feature.input.handtracking";
        const string MetaHandTrackingAimFeatureId = "com.unity.openxr.feature.input.metahandtrackingaim";
        const string KhrSimpleControllerFeatureId = "com.unity.openxr.feature.input.khrsimpleprofile";
        const string HandInteractionFeatureId = "com.unity.openxr.feature.input.handinteraction";

        /// <summary>
        /// Session features for Android XR. Scene meshing is omitted: the puck logged
        /// "Android scene-mesh subsystem failed to initialize" and then lost its window.
        /// </summary>
        static readonly string[] AndroidXrSessionFeatureIds =
        {
            "com.unity.openxr.feature.androidxr-support",
            "AndroidXR-OpenXRLifeCycle",
            "com.unity.openxr.feature.arfoundation-androidxr-session",
            "com.unity.openxr.feature.androidxr-display-utilities",
            "com.unity.openxr.feature.arfoundation-androidxr-plane",
            "com.unity.openxr.feature.arfoundation-androidxr-camera",
        };

        const string PicoSupportFeatureId = "com.unity.openxr.feature.pico";
        const string Pico4ControllerFeatureId = "com.unity.openxr.feature.input.PICO4touch";
        const string Pico4UltraControllerFeatureId = "com.unity.openxr.feature.input.PICO4Ultratouch";

        public static bool IsPicoOpenXrSupportEnabled()
        {
            OpenXRFeature feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, PicoSupportFeatureId);
            return feature != null && feature.enabled;
        }

        /// <summary>Enables OpenXR as the XR loader for a build target.</summary>
        static void ConfigureOpenXr(BuildTargetGroup group, bool includeMetaQuestFeature, bool enableAndroidXrFeatures, bool picoKhronos = false)
        {
            XRGeneralSettingsPerBuildTarget perTarget = LoadOrCreateXrGeneralSettings();
            EnsureManager(perTarget, group);

            XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(group);
            OpenXRLoader openXrLoader = CreateOpenXrLoader();

            if (!manager.TrySetLoaders(new List<XRLoader> { openXrLoader }))
            {
                if (group == BuildTargetGroup.Android)
                {
                    throw new InvalidOperationException("XR Music Viz: failed to set the single Android OpenXR loader.");
                }

                if (!manager.TryAddLoader(openXrLoader))
                {
                    Debug.LogError($"XR Music Viz: failed to assign OpenXRLoader to {group} XR Management.");
                }
            }

            if (group == BuildTargetGroup.Android)
            {
                RequireSingleAndroidLoader(manager);
            }

            XRGeneralSettings groupSettings = perTarget.SettingsForBuildTarget(group);
            groupSettings.InitManagerOnStart = true;
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(groupSettings);
            EditorUtility.SetDirty(perTarget);

            FeatureHelpers.RefreshFeatures(group);
            if (group == BuildTargetGroup.Android && !picoKhronos)
            {
                DisableOpenXrFeature(group, PicoSupportFeatureId);
                DisableOpenXrFeature(group, Pico4ControllerFeatureId);
                DisableOpenXrFeature(group, Pico4UltraControllerFeatureId);
            }

            if (includeMetaQuestFeature)
            {
                EnableOpenXrFeature(group, MetaQuestFeature.featureId);
                // Passthrough + MR synthetic env in Meta XR Simulator need these.
                EnableOpenXrFeature(group, MetaCameraFeatureId);
                EnableOpenXrFeature(group, MetaSessionFeatureId);
                EnableOpenXrFeature(group, CompositionLayersFeatureId);
                EnableOpenXrFeature(group, MetaLifeCycleFeatureId);
                DisableAndroidXrOpenXrFeatures(group);
                if (group == BuildTargetGroup.Android)
                {
                    // Meta ARCameraFeature validation requires API 32+.
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
                }
            }
            else
            {
                DisableOpenXrFeature(group, MetaQuestFeature.featureId);
                DisableOpenXrFeature(group, MetaCameraFeatureId);
                DisableOpenXrFeature(group, MetaSessionFeatureId);
                DisableOpenXrFeature(group, MetaLifeCycleFeatureId);
                DisableOpenXrFeature(group, MetaQuestTouchPlusControllerProfile.featureId);
                DisableOpenXrFeature(group, MetaHandTrackingAimFeatureId);
            }

            if (includeMetaQuestFeature)
            {
                EnableOpenXrFeature(group, OculusTouchControllerProfile.featureId);
                EnableOpenXrFeature(group, MetaQuestTouchPlusControllerProfile.featureId);
                EnableOpenXrFeature(group, HandTrackingFeatureId);
                EnableOpenXrFeature(group, MetaHandTrackingAimFeatureId);
                DisableOpenXrFeature(group, KhrSimpleControllerFeatureId);
                DisableOpenXrFeature(group, HandInteractionFeatureId);
            }
            else if (picoKhronos)
            {
                DisableAndroidXrOpenXrFeatures(group);
                if (FeatureHelpers.GetFeatureWithIdForBuildTarget(group, PicoSupportFeatureId) != null)
                {
                    OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                    foreach (OpenXRFeature profile in settings.GetFeatures<OpenXRInteractionFeature>())
                    {
                        if (!profile.enabled) continue;
                        profile.enabled = false;
                        EditorUtility.SetDirty(profile);
                    }

                    EnableOpenXrFeature(group, PicoSupportFeatureId);
                    EnableOpenXrFeature(group, Pico4ControllerFeatureId);
                    EnableOpenXrFeature(group, Pico4UltraControllerFeatureId);
                    EnableOpenXrFeature(group, HandInteractionFeatureId);
                    // The Microsoft hand interaction profile shares this subsystem's feature ID.
                    HandTracking handTracking = settings.GetFeature<HandTracking>();
                    if (handTracking != null && !handTracking.enabled)
                    {
                        handTracking.enabled = true;
                        EditorUtility.SetDirty(handTracking);
                    }
                }
                else
                {
                    EnableOpenXrFeature(group, KhrSimpleControllerFeatureId);
                    EnableOpenXrFeature(group, OculusTouchControllerProfile.featureId);
                    EnableOpenXrFeature(group, HandInteractionFeatureId);
                    EnableOpenXrFeature(group, HandTrackingFeatureId);
                }
            }
            else if (enableAndroidXrFeatures)
            {
                EnableAndroidXrOpenXrFeatures(group);
                EnableOpenXrFeature(group, KhrSimpleControllerFeatureId);
                EnableOpenXrFeature(group, HandInteractionFeatureId);
                DisableOpenXrFeature(group, OculusTouchControllerProfile.featureId);
            }

            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
            AssetDatabase.SaveAssets();
        }

        static void EnableAndroidXrOpenXrFeatures(BuildTargetGroup group)
        {
            SetAndroidXrOpenXrFeatures(group, enable: true);
        }

        static void DisableAndroidXrOpenXrFeatures(BuildTargetGroup group)
        {
            SetAndroidXrOpenXrFeatures(group, enable: false);
        }

        static void SetAndroidXrOpenXrFeatures(BuildTargetGroup group, bool enable)
        {
            FeatureHelpers.RefreshFeatures(group);
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (settings == null)
            {
                Debug.LogWarning("XR Music Viz: OpenXR settings missing; cannot change Android XR features.");
                return;
            }

            int touched = 0;
            foreach (OpenXRFeature feature in settings.GetFeatures<OpenXRFeature>())
            {
                if (feature == null) continue;
                string typeName = feature.GetType().FullName ?? string.Empty;
                string displayName = feature.name ?? string.Empty;
                string featureIdValue = string.Empty;
                var idField = feature.GetType().GetField("featureId",
                    System.Reflection.BindingFlags.Public
                    | System.Reflection.BindingFlags.Static
                    | System.Reflection.BindingFlags.FlattenHierarchy);
                if (idField != null)
                {
                    featureIdValue = idField.GetValue(null) as string ?? string.Empty;
                }

                bool isAndroidXr =
                    typeName.IndexOf("AndroidXR", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || typeName.IndexOf("UnityEngine.XR.OpenXR.Features.Android", System.StringComparison.Ordinal) >= 0
                    || displayName.IndexOf("Android XR", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || featureIdValue.IndexOf("androidxr", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || featureIdValue.IndexOf("AndroidXR", System.StringComparison.Ordinal) >= 0;

                if (!isAndroidXr) continue;

                bool shouldEnable = enable && IsAndroidXrSessionFeature(featureIdValue);
                if (feature.enabled != shouldEnable)
                {
                    feature.enabled = shouldEnable;
                    EditorUtility.SetDirty(feature);
                }

                touched++;
            }

            Debug.Log($"XR Music Viz: {(enable ? "set session" : "disabled")} {touched} Android XR OpenXR feature(s) for {group}.");
        }

        static bool IsAndroidXrSessionFeature(string featureId)
        {
            if (string.IsNullOrEmpty(featureId)) return false;
            for (int i = 0; i < AndroidXrSessionFeatureIds.Length; i++)
            {
                if (featureId == AndroidXrSessionFeatureIds[i]) return true;
            }

            return false;
        }

        static void EnsureManager(XRGeneralSettingsPerBuildTarget perTarget, BuildTargetGroup group)
        {
            if (!perTarget.HasSettingsForBuildTarget(group))
            {
                perTarget.CreateDefaultSettingsForBuildTarget(group);
            }

            if (!perTarget.HasManagerSettingsForBuildTarget(group))
            {
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            }
        }

        static XRGeneralSettingsPerBuildTarget LoadOrCreateXrGeneralSettings()
        {
            if (EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget existing)
                && existing != null)
            {
                return existing;
            }

            string[] guids = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                var found = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                if (found != null)
                {
                    EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, found, true);
                    return found;
                }
            }

            var created = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(created, XrGeneralSettingsPath);
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, created, true);
            return created;
        }

        static OpenXRLoader CreateOpenXrLoader()
        {
            OpenXRLoader openXrLoader = AssetDatabase.LoadAssetAtPath<OpenXRLoader>(OpenXrLoaderPath);
            if (openXrLoader == null)
            {
                openXrLoader = ScriptableObject.CreateInstance<OpenXRLoader>();
                AssetDatabase.CreateAsset(openXrLoader, OpenXrLoaderPath);
            }

            return openXrLoader;
        }

        static ARCoreLoader CreateArCoreLoader()
        {
            ARCoreLoader loader = AssetDatabase.LoadAssetAtPath<ARCoreLoader>(ArCoreLoaderPath);
            if (loader == null)
            {
                loader = ScriptableObject.CreateInstance<ARCoreLoader>();
                AssetDatabase.CreateAsset(loader, ArCoreLoaderPath);
            }

            return loader;
        }

        static ARKitLoader CreateArKitLoader()
        {
            ARKitLoader loader = AssetDatabase.LoadAssetAtPath<ARKitLoader>(ArKitLoaderPath);
            if (loader == null)
            {
                loader = ScriptableObject.CreateInstance<ARKitLoader>();
                AssetDatabase.CreateAsset(loader, ArKitLoaderPath);
            }

            return loader;
        }

        static void EnableOpenXrFeature(BuildTargetGroup group, string featureId)
        {
            OpenXRFeature feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature == null)
            {
                Debug.LogWarning($"XR Music Viz: OpenXR feature '{featureId}' was not found for {group}.");
                return;
            }

            if (!feature.enabled)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
        }

        static void DisableOpenXrFeature(BuildTargetGroup group, string featureId)
        {
            OpenXRFeature feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature == null || !feature.enabled)
            {
                return;
            }

            feature.enabled = false;
            EditorUtility.SetDirty(feature);
        }

        static Material EnsureMaterial(string name, string shaderName)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    throw new FileNotFoundException($"XR Music Viz: shader '{shaderName}' not found in this Unity install.");
                }
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        static void EnsureScene(Material bar, Material textured, AudioClip[] demoClips)
        {
            Scene scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            if (cam != null)
            {
                // Alpha 0 so Meta passthrough / XR Simulator synthetic MR can show through.
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.02f, 0.04f, 0f);
                cam.nearClipPlane = 0.1f;
                cam.stereoTargetEye = StereoTargetEyeMask.Both;
                cam.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                if (cam.GetComponent<TrackedPoseDriver>() == null)
                {
                    TrackedPoseDriver driver = cam.gameObject.AddComponent<TrackedPoseDriver>();
                    driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
                    driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
                }
            }

            MusicVizApp app = UnityEngine.Object.FindFirstObjectByType<MusicVizApp>();
            if (app == null)
            {
                app = new GameObject("XR Music Viz").AddComponent<MusicVizApp>();
            }

            var so = new SerializedObject(app);
            so.FindProperty("barMaterial").objectReferenceValue = bar;
            so.FindProperty("texturedMaterial").objectReferenceValue = textured;
            so.FindProperty("preferMicrophone").boolValue = false;
            // Inspector clips are authoritative when Project Setup imported them.
            so.FindProperty("loadStreamingAssetsClips").boolValue = demoClips == null || demoClips.Length == 0;
            so.FindProperty("defaultPassthroughInImmersive").boolValue = true;
            SerializedProperty clipsProp = so.FindProperty("demoClips");
            if (clipsProp != null && demoClips != null)
            {
                clipsProp.arraySize = demoClips.Length;
                for (int i = 0; i < demoClips.Length; i++)
                {
                    clipsProp.GetArrayElementAtIndex(i).objectReferenceValue = demoClips[i];
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        static void SetProjectSettingsString(string propertyName, string value)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null) return;
            prop.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
