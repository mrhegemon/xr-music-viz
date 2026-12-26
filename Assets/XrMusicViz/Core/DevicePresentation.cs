using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// How the app should present itself on desktop, phone AR, and headsets.
    /// Engine-free so EditMode and the command-line checks can lock the rules.
    /// </summary>
    public static class DevicePresentation
    {
        public enum Surface
        {
            Flat,
            Immersive,
            Augmented
        }

        public static Surface FromLoaderClass(string loaderTypeName)
        {
            string kind = LoaderClassification.Classify(loaderTypeName);
            if (kind == "Augmented") return Surface.Augmented;
            if (kind == "Immersive") return Surface.Immersive;
            return Surface.Flat;
        }

        /// <summary>
        /// Simple VR room cue whenever the background is a virtual look.
        /// Hidden for passthrough / live camera so the real room stays visible.
        /// </summary>
        public static bool ShowVrRoom(Surface surface, bool passthroughBackground)
        {
            return !passthroughBackground;
        }

        /// <summary>Phone AR (ARKit / ARCore) composites the device camera.</summary>
        public static bool EnableArCameraBackground(Surface surface)
        {
            return surface == Surface.Augmented;
        }

        /// <summary>Quest, Android XR, and macOS OpenXR sim use the OpenXR passthrough path.</summary>
        public static bool EnableOpenXrPassthrough(Surface surface)
        {
            return surface == Surface.Immersive;
        }

        /// <summary>Desktop, phones, and windowed visionOS lead with the on-screen panel.</summary>
        public static bool OnScreenHudIsPrimary(Surface surface)
        {
            return surface != Surface.Immersive;
        }
    }

    /// <summary>Maps an XR loader type name to Flat, Immersive, or Augmented.</summary>
    public static class LoaderClassification
    {
        public static string Classify(string loaderTypeName)
        {
            if (string.IsNullOrEmpty(loaderTypeName)) return "Flat";
            if (loaderTypeName.IndexOf("ARCore", StringComparison.OrdinalIgnoreCase) >= 0) return "Augmented";
            if (loaderTypeName.IndexOf("ARKit", StringComparison.OrdinalIgnoreCase) >= 0) return "Augmented";
            return "Immersive";
        }
    }

    /// <summary>Which Android launcher categories a build profile should declare.</summary>
    public static class AndroidLaunchProfile
    {
        public enum Kind
        {
            Quest,
            PhoneAr,
            AndroidXr,
            Pico
        }

        public static bool IncludeQuestVrCategory(Kind kind) => kind == Kind.Quest;

        public static bool IncludeOpenXrImmersiveCategory(Kind kind) =>
            kind == Kind.AndroidXr || kind == Kind.Pico;

        public static bool DeclareOpenXrSoftwareFeature(Kind kind) =>
            kind == Kind.AndroidXr || kind == Kind.Pico;

        /// <summary>
        /// The XREAL puck's last run was a freeform home-space window that the shell removed
        /// in the same second. Keep that activity resizable and singleTask so a resize does not finish it.
        /// </summary>
        public static bool KeepHomeSpaceWindow(Kind kind) => kind == Kind.AndroidXr;

        /// <summary>Phone AR only. Quest passthrough is OpenXR and does not declare CAMERA.</summary>
        public static bool DeclareCameraPermission(Kind kind) => kind == Kind.PhoneAr;

        /// <summary>
        /// Pico has no vendor SDK here. The Android head-tracking feature (version 1, the same
        /// version Quest's OpenXR manifest uses) asks the runtime for a position-and-rotation view.
        /// The scene TrackedPoseDriver is RotationAndPosition.
        /// </summary>
        public static bool DeclareHeadTracking(Kind kind) => kind == Kind.Pico;

        public static string ManifestXml(Kind kind, bool useUnityPlayerActivity = false)
        {
            string categories = "                <category android:name=\"android.intent.category.LAUNCHER\" />\n";
            if (IncludeQuestVrCategory(kind))
            {
                categories += "                <category android:name=\"com.oculus.intent.category.VR\" />\n";
            }

            if (IncludeOpenXrImmersiveCategory(kind))
            {
                categories += "                <category android:name=\"org.khronos.openxr.intent.category.IMMERSIVE_HMD\" />\n";
            }

            string xrFeature = DeclareOpenXrSoftwareFeature(kind)
                ? "    <uses-feature android:name=\"android.software.xr.api.openxr\" android:required=\"false\" />\n"
                : string.Empty;

            string headTracking = DeclareHeadTracking(kind)
                ? "    <uses-feature android:name=\"android.hardware.vr.headtracking\" android:required=\"false\" android:version=\"1\" />\n"
                : string.Empty;

            string cameraPermission = DeclareCameraPermission(kind)
                ? "    <uses-permission android:name=\"android.permission.CAMERA\" />\n"
                : string.Empty;

            string handPermission = kind == Kind.AndroidXr
                ? "    <uses-permission android:name=\"android.permission.HAND_TRACKING\" />\n"
                : string.Empty;

            // Let the phone check for an audio document handler with Android package visibility enabled.
            string pickerQuery = kind == Kind.PhoneAr
                ? "    <queries>\n"
                  + "        <intent>\n"
                  + "            <action android:name=\"android.intent.action.OPEN_DOCUMENT\" />\n"
                  + "            <data android:mimeType=\"audio/*\" />\n"
                  + "        </intent>\n"
                  + "    </queries>\n"
                : string.Empty;

            string questPackaging = kind == Kind.Quest
                ? "    android:installLocation=\"auto\"\n"
                  + "    tools:replace=\"android:installLocation\"\n"
                : string.Empty;

            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n"
                + "<!--\n"
                + "  Merged into the generated Android manifest for Quest, phone AR, and Android XR.\n"
                + "  Microphone: RECORD_AUDIO. Loopback / system-audio: RECORD_AUDIO + MODIFY_AUDIO_SETTINGS\n"
                + "  and LoopbackPermissionActivity (MediaProjection consent). Loopback is optional and never required.\n"
                + "  No CAPTURE_AUDIO_OUTPUT. System audio starts LoopbackCaptureService before MediaProjection.\n"
                + "  CAMERA is declared only for the phone AR profile. Quest passthrough is OpenXR and does not use it.\n"
                + "  Camera and ARCore features stay required=false so a build still installs without them.\n"
                + "  One Android loader at a time: Quest OpenXR, ARCore, Android XR, or Pico OpenXR. Never combined.\n"
                + "  XR Music Viz > Build * rewrites the launcher categories for the selected profile, then restores Quest.\n"
                + "-->\n"
                + "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"\n"
                + "    xmlns:tools=\"http://schemas.android.com/tools\"\n"
                + questPackaging
                + ">\n"
                + "    <uses-permission android:name=\"android.permission.RECORD_AUDIO\" />\n"
                + "    <uses-permission android:name=\"android.permission.MODIFY_AUDIO_SETTINGS\" />\n"
                + "    <uses-permission android:name=\"android.permission.FOREGROUND_SERVICE\" />\n"
                + "    <uses-permission android:name=\"android.permission.FOREGROUND_SERVICE_MEDIA_PROJECTION\" />\n"
                + "    <uses-permission android:name=\"android.permission.POST_NOTIFICATIONS\" />\n"
                + cameraPermission
                + handPermission
                + "    <uses-feature android:name=\"android.hardware.microphone\" android:required=\"false\" />\n"
                + "    <uses-feature android:name=\"android.hardware.camera.ar\" android:required=\"false\" />\n"
                + "    <uses-feature android:name=\"com.google.ar.core\" android:required=\"false\" />\n"
                + xrFeature
                + headTracking
                + pickerQuery
                + "    <application>\n"
                + ActivityElement(kind, useUnityPlayerActivity)
                + "            <intent-filter>\n"
                + "                <action android:name=\"android.intent.action.MAIN\" />\n"
                + categories
                + "            </intent-filter>\n"
                + "        </activity>\n"
                + "        <!-- Hosts the MediaProjection consent dialog for Loopback / system-audio capture. -->\n"
                + "        <activity\n"
                + "            android:name=\"com.xrmusicviz.loopback.LoopbackCapture$LoopbackPermissionActivity\"\n"
                + "            android:exported=\"false\"\n"
                + "            android:excludeFromRecents=\"true\"\n"
                + "            android:theme=\"@android:style/Theme.Translucent.NoTitleBar\" />\n"
                + "        <activity\n"
                + "            android:name=\"com.xrmusicviz.loopback.UserTrackPicker\"\n"
                + "            android:exported=\"false\"\n"
                + "            android:excludeFromRecents=\"true\"\n"
                + "            android:theme=\"@android:style/Theme.Translucent.NoTitleBar\" />\n"
                + "        <service\n"
                + "            android:name=\"com.xrmusicviz.loopback.LoopbackCaptureService\"\n"
                + "            android:exported=\"false\"\n"
                + "            android:foregroundServiceType=\"mediaProjection\" />\n"
                + "    </application>\n"
                + "</manifest>\n";
        }

        static string ActivityElement(Kind kind, bool useUnityPlayerActivity)
        {
            string homeSpace = KeepHomeSpaceWindow(kind)
                ? "            android:exported=\"true\"\n"
                  + "            android:resizeableActivity=\"true\"\n"
                  + "            android:launchMode=\"singleTask\"\n"
                : string.Empty;

            string orientation = kind == Kind.Quest
                ? "            android:screenOrientation=\"landscape\"\n"
                  + "            tools:replace=\"android:screenOrientation\"\n"
                : string.Empty;

            string activity = useUnityPlayerActivity ? "UnityPlayerActivity" : "UnityPlayerGameActivity";
            string theme = useUnityPlayerActivity ? "UnityThemeSelector" : "BaseUnityGameActivityTheme";
            return $"        <activity android:name=\"com.unity3d.player.{activity}\"\n"
                + homeSpace
                + orientation
                + $"            android:theme=\"@style/{theme}\"\n"
                + "            tools:node=\"merge\">\n";
        }
    }
}
