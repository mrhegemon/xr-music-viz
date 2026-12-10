using System;

namespace XrMusicViz.Core
{
    /// <summary>Engine-free checks for the catalog, UI wording and layout, and device presentation.</summary>
    public static class CoreChecks
    {
        public static void Run()
        {
            VisualCatalogContract.Validate();
            CheckHud();
            CheckLayout();
            CheckDevices();
            CheckAndroidProfiles();
        }

        static void CheckHud()
        {
            Expect(HudCopy.Fit("abcdefghijklmnopqrstuvwxyz", 8) == "abcde...", "fit");
            Expect(HudCopy.Fit(null, 8) == "none", "fit nothing");
            Expect(HudCopy.DesktopHint.Contains("space play/pause") && HudCopy.DesktopHint.Contains("H hide"), "key hint");
            Expect(HudCopy.TrackTitle("dopamine-by-kv") == "Dopamine" && HudCopy.TrackArtist("dopamine-by-kv") == "KV", "bundled track");
            Expect(HudCopy.TrackTitle("my_own-loop") == "My own loop" && HudCopy.TrackArtist("my_own-loop") == "", "other clip");
            Expect(HudCopy.ThumbnailKey("Tónandi Grove") == "tonandi-grove", "thumbnail key accents");
            Expect(HudCopy.ThumbnailKey("Dual-Hub Wave Bridge") == "dual-hub-wave-bridge", "thumbnail key dashes");
            for (int i = 0; i < VisualCatalogContract.Count; i++)
            {
                string name = VisualCatalogContract.DisplayName(i);
                Expect(VisualCategories.Knows(name), "category for " + name);
            }
        }

        static void CheckLayout()
        {
            // A phone keeps at least 340 points across; a desktop window at least 600 down.
            Expect(ScreenUiScale.For(460f, true, 1179, 2556) <= 1179f / 340f + 0.001f, "phone width");
            Expect(ScreenUiScale.For(220f, false, 1600, 900) <= 1.5f + 0.001f, "short window");
            Expect(System.Math.Abs(ScreenUiScale.For(220f, false, 3456, 2234) - 2f) < 0.001f, "retina desktop");
            Expect(ScreenUiScale.For(96f, false, 1920, 1080) == 1f, "plain desktop");

            StagePose floating = StageLayout.Floating(1.5f, 20f);
            Expect(floating.Distance >= 2.1f && floating.Distance <= 3.4f, "floating distance");
            Expect(floating.Height > 0f, "floating hangs above eye level");
            double seen = System.Math.Atan2(floating.Height, floating.Distance) * 180.0 / System.Math.PI - floating.Tilt;
            Expect(System.Math.Abs(seen - 20.0) < 0.01, "floating seen from its framing angle, got " + seen);
            StagePose panel = StageLayout.Panel(1.2f);
            Expect(System.Math.Abs(panel.Tilt - System.Math.Atan2(panel.Height, panel.Distance) * 180.0 / System.Math.PI) < 0.01, "panel faces the viewer");
            StagePose ground = StageLayout.Ground(1.5f, -25f);
            Expect(ground.Height < 0f, "ground sits low");
            double groundSeen = System.Math.Atan2(ground.Height, ground.Distance) * 180.0 / System.Math.PI - ground.Tilt;
            Expect(System.Math.Abs(groundSeen + 25.0) < 0.01, "ground seen from above at its framing angle, got " + groundSeen);
            // Portrait screens fit by width, so they back off further.
            Expect(StageLayout.FitDistance(1f, 60f, 0.5f) > StageLayout.FitDistance(1f, 60f, 1.8f), "portrait backs off");
            Expect(System.Math.Abs(StageLayout.FitDistance(1f, 60f, 2f) - 2f) < 0.001f, "fit by height");
            // A box fits by its own width and height: a wide strip comes closer than its sphere would, never farther.
            Expect(StageLayout.BoxFitRadius(0f, 0f, 0f, 1.4f, 60f, 1.6f) == 1.4f, "no box keeps the sphere");
            float strip = StageLayout.BoxFitRadius(1.3f, 0.35f, 0f, 1.4f, 60f, 1.6f);
            Expect(strip < 1.4f && strip > 0.5f, "strip comes closer, got " + strip);
            float widthDistance = StageLayout.FitDistance(strip, 60f, 1.6f);
            Expect(System.Math.Abs(widthDistance - 1.3f / (float)(System.Math.Tan(30.0 * System.Math.PI / 180.0) * 1.6)) < 0.01f, "strip fitted by width, got " + widthDistance);
            Expect(StageLayout.BoxFitRadius(1.3f, 0.35f, 0f, 1.4f, 60f, 0.5f) > strip, "a portrait screen backs off from a strip");
            Expect(StageLayout.BoxFitRadius(3f, 3f, 0f, 1.4f, 60f, 1.6f) == 1.4f, "a box never moves the camera back past the sphere");
        }

        static void CheckDevices()
        {
            Expect(LoaderClassification.Classify(null) == "Flat", "null loader");
            Expect(LoaderClassification.Classify("") == "Flat", "empty loader");
            Expect(LoaderClassification.Classify("OpenXRLoader") == "Immersive", "openxr");
            Expect(LoaderClassification.Classify("ARCoreLoader") == "Augmented", "arcore");
            Expect(LoaderClassification.Classify("ARKitLoader") == "Augmented", "arkit");
            Expect(DevicePresentation.FromLoaderClass("VisionOSLoader") == DevicePresentation.Surface.Immersive, "vision immersive loader");

            Expect(DevicePresentation.ShowVrRoom(DevicePresentation.Surface.Flat, false), "desktop room");
            Expect(!DevicePresentation.ShowVrRoom(DevicePresentation.Surface.Flat, true), "desktop passthrough hides room");
            Expect(DevicePresentation.ShowVrRoom(DevicePresentation.Surface.Immersive, false), "vr room");
            Expect(!DevicePresentation.ShowVrRoom(DevicePresentation.Surface.Immersive, true), "quest passthrough");
            Expect(!DevicePresentation.ShowVrRoom(DevicePresentation.Surface.Augmented, true), "phone camera");
            Expect(DevicePresentation.EnableArCameraBackground(DevicePresentation.Surface.Augmented), "ar camera");
            Expect(!DevicePresentation.EnableArCameraBackground(DevicePresentation.Surface.Immersive), "no ar bg on quest");
            Expect(DevicePresentation.EnableOpenXrPassthrough(DevicePresentation.Surface.Immersive), "openxr pt");
            Expect(!DevicePresentation.EnableOpenXrPassthrough(DevicePresentation.Surface.Flat), "desktop not openxr pt");
            Expect(DevicePresentation.OnScreenHudIsPrimary(DevicePresentation.Surface.Flat), "desktop hud");
            Expect(!DevicePresentation.OnScreenHudIsPrimary(DevicePresentation.Surface.Immersive), "headset world hud leads");
        }

        static void CheckAndroidProfiles()
        {
            string quest = AndroidLaunchProfile.ManifestXml(AndroidLaunchProfile.Kind.Quest);
            string phone = AndroidLaunchProfile.ManifestXml(AndroidLaunchProfile.Kind.PhoneAr);
            string xr = AndroidLaunchProfile.ManifestXml(AndroidLaunchProfile.Kind.AndroidXr);

            Expect(quest.Contains("com.oculus.intent.category.VR"), "quest vr category");
            Expect(!quest.Contains("IMMERSIVE_HMD"), "quest is not android xr category");
            Expect(!phone.Contains("com.oculus.intent.category.VR"), "phone ar omits quest category");
            Expect(!phone.Contains("IMMERSIVE_HMD"), "phone ar omits hmd category");
            Expect(phone.Contains("android.intent.category.LAUNCHER"), "phone still launches");
            Expect(xr.Contains("org.khronos.openxr.intent.category.IMMERSIVE_HMD"), "android xr category");
            Expect(!xr.Contains("com.oculus.intent.category.VR"), "android xr omits quest category");
            Expect(xr.Contains("android.software.xr.api.openxr"), "android xr feature");
            Expect(quest.Contains("RECORD_AUDIO") && quest.Contains("CAMERA"), "shared permissions");
            Expect(quest.Contains("MODIFY_AUDIO_SETTINGS"), "audio settings");
            Expect(quest.Contains("LoopbackPermissionActivity"), "loopback consent activity");
            Expect(phone.Contains("LoopbackPermissionActivity"), "phone keeps loopback activity");
        }

        static void Expect(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("core check failed: " + message);
        }
    }
}
