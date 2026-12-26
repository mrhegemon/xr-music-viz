using System;
using System.IO;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Locks the store-path decisions that can be checked without the Unity editor:
    /// Quest manifest, one Android loader, application ids, sample-track exclusion, privacy page.
    /// </summary>
    public static class StoreSubmissionChecks
    {
        public static void Run(string repoRoot)
        {
            if (string.IsNullOrEmpty(repoRoot))
            {
                throw new InvalidOperationException("missing repo root");
            }

            StoreAudioPolicy.ValidateSources(repoRoot);
            VisualCatalogChecks.ValidateThumbnails(repoRoot);
            CheckManifest(repoRoot);
            CheckIdentifiers(repoRoot);
            CheckLoaders(repoRoot);
            CheckPrivacyPage(repoRoot);
        }

        static void CheckManifest(string repoRoot)
        {
            string path = Path.Combine(repoRoot, "Assets", "Plugins", "Android", "AndroidManifest.xml");
            string onDisk = File.ReadAllText(path).Replace("\r\n", "\n");
            string expected = AndroidLaunchProfile.ManifestXml(AndroidLaunchProfile.Kind.Quest);
            if (!string.Equals(onDisk, expected, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("checked-in Android manifest must match the Quest profile");
            }

            string arCorePath = Path.Combine(repoRoot, "Assets", "XR", "Settings", "ARCoreSettings.asset");
            string arCoreSettings = File.ReadAllText(arCorePath).Replace("\r\n", "\n");
            Require(arCoreSettings, "  m_Requirement: 1\n", "ARCore is optional for phones");
            Require(arCoreSettings, "  m_Depth: 1\n", "depth is optional for phones");
        }

        static void CheckIdentifiers(string repoRoot)
        {
            string path = Path.Combine(repoRoot, "ProjectSettings", "ProjectSettings.asset");
            string yaml = File.ReadAllText(path).Replace("\r\n", "\n");
            Require(yaml, "    Android: " + StoreIdentifiers.QuestApplicationId + "\n", "Quest application id");
            Require(yaml, "    iPhone: " + StoreIdentifiers.QuestApplicationId + "\n", "iOS application id");
            Require(yaml, "    VisionOS: " + StoreIdentifiers.QuestApplicationId + "\n", "visionOS application id");
            Require(yaml, "  appleDeveloperTeamID: " + StoreIdentifiers.AppleTeamId + "\n", "Apple team id");
            Require(yaml, "  AndroidTargetSdkVersion: " + StoreIdentifiers.QuestTargetSdk + "\n", "Quest target SDK");

            if (yaml.IndexOf(StoreIdentifiers.PhoneArApplicationId, StringComparison.Ordinal) >= 0
                || yaml.IndexOf(StoreIdentifiers.AndroidXrApplicationId, StringComparison.Ordinal) >= 0
                || yaml.IndexOf(StoreIdentifiers.PicoApplicationId, StringComparison.Ordinal) >= 0)
            {
                throw new InvalidOperationException("phone, Android XR, and Pico ids are applied at build time, not in the Quest player settings");
            }

            if (StoreIdentifiers.ApplicationId(AndroidLaunchProfile.Kind.Quest) != StoreIdentifiers.QuestApplicationId
                || StoreIdentifiers.ApplicationId(AndroidLaunchProfile.Kind.PhoneAr) != StoreIdentifiers.PhoneArApplicationId
                || StoreIdentifiers.ApplicationId(AndroidLaunchProfile.Kind.AndroidXr) != StoreIdentifiers.AndroidXrApplicationId
                || StoreIdentifiers.ApplicationId(AndroidLaunchProfile.Kind.Pico) != StoreIdentifiers.PicoApplicationId)
            {
                throw new InvalidOperationException("application id map drifted");
            }

            if (StoreIdentifiers.TargetSdk(AndroidLaunchProfile.Kind.Quest) != StoreIdentifiers.QuestTargetSdk
                || StoreIdentifiers.TargetSdk(AndroidLaunchProfile.Kind.PhoneAr) != StoreIdentifiers.PhoneArTargetSdk
                || StoreIdentifiers.TargetSdk(AndroidLaunchProfile.Kind.AndroidXr) != StoreIdentifiers.AndroidXrTargetSdk
                || StoreIdentifiers.TargetSdk(AndroidLaunchProfile.Kind.Pico) != StoreIdentifiers.PicoTargetSdk)
            {
                throw new InvalidOperationException("target SDK map drifted");
            }

            if (StoreIdentifiers.PhoneArApplicationId == StoreIdentifiers.QuestApplicationId
                || StoreIdentifiers.AndroidXrApplicationId == StoreIdentifiers.QuestApplicationId
                || StoreIdentifiers.PicoApplicationId == StoreIdentifiers.QuestApplicationId
                || StoreIdentifiers.PhoneArApplicationId == StoreIdentifiers.AndroidXrApplicationId
                || StoreIdentifiers.PicoApplicationId == StoreIdentifiers.AndroidXrApplicationId
                || StoreIdentifiers.PicoApplicationId == StoreIdentifiers.PhoneArApplicationId)
            {
                throw new InvalidOperationException("Play and Pico binaries need distinct application ids");
            }
        }

        static void CheckLoaders(string repoRoot)
        {
            string xr = File.ReadAllText(Path.Combine(repoRoot, "Assets", "XR", "XRGeneralSettingsPerBuildTarget.asset"));
            AndroidLoaderSelection.ValidateCommittedAndroidProviders(xr);
            string openXr = File.ReadAllText(Path.Combine(repoRoot, "Assets", "XR", "Settings", "OpenXR Package Settings.asset"));
            AndroidLoaderSelection.ValidateCommittedAndroidXrFeaturesOff(openXr);
        }

        static void CheckPrivacyPage(string repoRoot)
        {
            string privacyPath = Path.Combine(repoRoot, "docs", "privacy.md");
            if (!File.Exists(privacyPath))
            {
                throw new InvalidOperationException("docs/privacy.md is missing");
            }

            string privacy = File.ReadAllText(privacyPath);
            Require(privacy, "analysed in memory", "privacy memory");
            Require(privacy, "not recorded", "privacy recording");
            Require(privacy, "not stored", "privacy storage");
            Require(privacy, "not uploaded", "privacy upload");
            Require(privacy, "Nothing is retained", "privacy deletion");
            Require(privacy, "ages 13 and up", "intended audience");
            Require(privacy, "flashing lights", "flashing note");
            Require(privacy, "camera access", "camera permission");

            string readme = File.ReadAllText(Path.Combine(repoRoot, "README.md"));
            Require(readme, "docs/privacy.md", "readme privacy link");
        }

        static void Require(string text, string needle, string message)
        {
            if (text.IndexOf(needle, StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException("store check failed: " + message);
            }
        }

    }
}
