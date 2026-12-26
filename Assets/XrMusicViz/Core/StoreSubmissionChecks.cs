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

            CheckTrackPolicy(repoRoot);
            CheckManifest(repoRoot);
            CheckIdentifiers(repoRoot);
            CheckLoaders(repoRoot);
            CheckPrivacyPage(repoRoot);
        }

        static void CheckTrackPolicy(string repoRoot)
        {
            if (StoreAudioPolicy.IncludeSampleTracks(developmentBuild: true, storeBuildRequested: false) != true)
            {
                throw new InvalidOperationException("development builds keep sample tracks");
            }

            if (StoreAudioPolicy.IncludeSampleTracks(developmentBuild: false, storeBuildRequested: false))
            {
                throw new InvalidOperationException("release builds must omit sample tracks");
            }

            if (StoreAudioPolicy.IncludeSampleTracks(developmentBuild: true, storeBuildRequested: true))
            {
                throw new InvalidOperationException("store flag must omit sample tracks");
            }

            if (StoreAudioPolicy.IncludeSampleTracks(developmentBuild: false, storeBuildRequested: true))
            {
                throw new InvalidOperationException("store release builds must omit sample tracks");
            }

            string scenePath = Path.Combine(repoRoot, "Assets", "Scenes", "Main.unity");
            string scene = File.ReadAllText(scenePath);
            DemoTracks.ValidateBundle(repoRoot, scene);

            string stripped = StoreAudioPolicy.SceneWithoutSampleTracks(scene);
            if (stripped.IndexOf("demoClips: []", StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException("store scene must clear demoClips");
            }

            if (stripped.IndexOf("loadStreamingAssetsClips: 1", StringComparison.Ordinal) >= 0)
            {
                throw new InvalidOperationException("store scene must not load StreamingAssets clips");
            }

            if (stripped.IndexOf("loadStreamingAssetsClips: 0", StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException("store scene must turn StreamingAssets clips off");
            }

            for (int i = 0; i < DemoTracks.All.Length; i++)
            {
                string audioPath = Path.Combine(repoRoot, DemoTracks.AssetFolder, DemoTracks.All[i].FileName);
                string guid = ReadGuid(File.ReadAllText(audioPath + ".meta"));
                if (stripped.IndexOf(guid, StringComparison.Ordinal) >= 0)
                {
                    throw new InvalidOperationException("store scene still references " + DemoTracks.All[i].FileName);
                }
            }

            StoreAudioPolicy.AssertStreamingAssetsHaveNoSampleAudio(repoRoot);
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
            Require(readme, "docs/store/listings.md", "readme listings link");

            string listings = File.ReadAllText(Path.Combine(repoRoot, "docs", "store", "listings.md"));
            Require(listings, "https://lab.liambroza.com/VibeViz/privacy.html", "listings privacy url");
            Require(listings, "Meta Quest", "listings quest");
            Require(listings, "PICO", "listings pico");
            Require(listings, "Android XR", "listings android xr");
            Require(listings, "iOS", "listings ios");
            Require(listings, "visionOS", "listings visionos");
            Require(listings, "Steam", "listings steam");

            string release = File.ReadAllText(Path.Combine(repoRoot, "docs", "store", "release.md"));
            Require(release, "visionOS", "release visionos");
            Require(release, "Steam", "release steam");
            Require(release, "Android XR", "release android xr");
        }

        static void Require(string text, string needle, string message)
        {
            if (text.IndexOf(needle, StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException("store check failed: " + message);
            }
        }

        static string ReadGuid(string meta)
        {
            const string key = "guid:";
            int at = meta.IndexOf(key, StringComparison.Ordinal);
            if (at < 0) throw new InvalidOperationException("meta has no guid");
            int start = at + key.Length;
            while (start < meta.Length && char.IsWhiteSpace(meta[start])) start++;
            int end = start;
            while (end < meta.Length && !char.IsWhiteSpace(meta[end])) end++;
            return meta.Substring(start, end - start);
        }
    }
}
