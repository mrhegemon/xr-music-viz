using System;

namespace XrMusicViz.Core
{
    /// <summary>Engine-free checks for catalog order, HUD copy, and device presentation.</summary>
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
            string block = HudCopy.WorldBlock("Flat", "Keyboard", "Demo Signal", "Crystal Drops", "Synthwave", "Solid", pinned: true);
            Expect(block.Contains("Source: Demo Signal"), "source line");
            Expect(block.Contains("Visual: Crystal Drops"), "visual line");
            Expect(block.Contains("Palette: Synthwave"), "palette line");
            Expect(block.Contains("Background: Solid"), "background line");
            Expect(block.Contains("PINNED"), "pin state");
            Expect(block.Contains("Recenter"), "recenter hint");
            Expect(HudCopy.PinLine(false) == "Pin: free", "pin free");
            Expect(HudCopy.DesktopFooter.Contains("G pin"), "pin key");
            Expect(HudCopy.DesktopFooter.Contains("[ ] feel"), "feel keys");
            string withMusic = HudCopy.WorldBlock("Flat", "Keyboard", "Demo Signal", "Crystal Drops", "Synthwave", "Solid", true, "Calm  B####");
            Expect(withMusic.Contains("Source: Demo Signal"), "music block keeps source");
            Expect(withMusic.EndsWith("Calm  B####"), "music line");
            Expect(HudCopy.SourceLine(null) == "Source: none", "empty source");
            Expect(HudCopy.Fit("abcdefghijklmnopqrstuvwxyz", 8) == "abcde...", "fit");
        }

        static void CheckLayout()
        {
            Expect(ScreenHudLayout.Labels.Length == ScreenHudLayout.RowCount, "label count");
            Expect(ScreenHudLayout.Labels[0] == "Source", "source label");
            Expect(ScreenHudLayout.Labels[1] == "Visual", "visual label");
            Expect(ScreenHudLayout.Labels[2] == "Palette", "palette label");
            Expect(ScreenHudLayout.Labels[3] == "Background", "background label");
            Expect(ScreenHudLayout.Labels[4] == "Pin", "pin label");
            Expect(ScreenHudLayout.Labels[5] == "Recenter", "recenter label");
            Expect(ScreenHudLayout.Labels[6] == "Feel", "feel label");
            Expect(ScreenHudLayout.Actions[6] == "Cycle", "feel action");

            ScreenHudLayout.RectF panel = ScreenHudLayout.Panel(16f, 12f);
            ScreenHudLayout.RectF previous = default;
            for (int i = 0; i < ScreenHudLayout.RowCount; i++)
            {
                ScreenHudLayout.RectF button = ScreenHudLayout.RowButton(panel, i);
                Expect(button.Inside(panel), "button " + i + " inside panel");
                Expect(ScreenHudLayout.ContainsPanel(panel, button.X + 1f, button.Y + 1f), "hit " + i);
                if (i > 0)
                {
                    Expect(!button.Overlaps(previous), "button overlap " + i);
                }

                previous = button;
            }

            Expect(!ScreenHudLayout.ContainsPanel(panel, 0f, 0f), "outside panel");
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
