using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Quest OpenXR, ARCore, Android XR, and Pico OpenXR are separate Android profiles.
    /// Pico uses the same OpenXR loader asset as Quest, with Meta and Android XR features off.
    /// The checked-in Android settings asset enables the Quest OpenXR loader only.
    /// </summary>
    public static class AndroidLoaderSelection
    {
        public const string QuestOpenXrLoaderGuid = "8ebc5dcd39498481eb4036b83b9e6737";
        public const string ArCoreLoaderGuid = "8852eec17d4064fcc86b62900d3d3163";

        public static void RequireExactlyOne(bool questOpenXr, bool arCore, bool androidXrOpenXr, bool picoOpenXr = false)
        {
            int selected = 0;
            if (questOpenXr) selected++;
            if (arCore) selected++;
            if (androidXrOpenXr) selected++;
            if (picoOpenXr) selected++;
            if (selected != 1)
            {
                throw new InvalidOperationException(
                    "Android enables one loader at a time (Quest OpenXR, ARCore, Android XR, or Pico OpenXR).");
            }
        }

        /// <summary>
        /// The committed Android Providers block lists the Quest OpenXR loader and not ARCore.
        /// </summary>
        public static void ValidateCommittedAndroidProviders(string settingsYaml)
        {
            if (string.IsNullOrEmpty(settingsYaml))
            {
                throw new InvalidOperationException("missing XR settings");
            }

            const string name = "m_Name: Android Providers";
            int at = settingsYaml.IndexOf(name, StringComparison.Ordinal);
            if (at < 0) throw new InvalidOperationException("missing Android Providers");

            int loaders = settingsYaml.IndexOf("m_Loaders:", at, StringComparison.Ordinal);
            if (loaders < 0) throw new InvalidOperationException("Android Providers have no loaders");

            int end = settingsYaml.IndexOf("\n---", loaders, StringComparison.Ordinal);
            if (end < 0) end = settingsYaml.Length;
            string block = settingsYaml.Substring(loaders, end - loaders);

            int count = 0;
            int cursor = 0;
            const string item = "- {fileID:";
            while ((cursor = block.IndexOf(item, cursor, StringComparison.Ordinal)) >= 0)
            {
                count++;
                cursor += item.Length;
            }

            if (count != 1)
            {
                throw new InvalidOperationException("Android providers must list one loader, found " + count);
            }

            if (block.IndexOf(QuestOpenXrLoaderGuid, StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException("committed Android loader must be OpenXR");
            }

            if (block.IndexOf(ArCoreLoaderGuid, StringComparison.Ordinal) >= 0)
            {
                throw new InvalidOperationException("ARCore must not sit beside the Quest OpenXR loader");
            }
        }

        /// <summary>
        /// Android XR OpenXR features for the Android build target stay off in the committed Quest profile.
        /// </summary>
        public static void ValidateCommittedAndroidXrFeaturesOff(string openXrSettingsYaml)
        {
            if (string.IsNullOrEmpty(openXrSettingsYaml))
            {
                throw new InvalidOperationException("missing OpenXR settings");
            }

            string[] lines = openXrSettingsYaml.Replace("\r\n", "\n").Split('\n');
            int seen = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                const string prefix = "  m_Name: ";
                if (!lines[i].StartsWith(prefix, StringComparison.Ordinal)) continue;
                string featureName = lines[i].Substring(prefix.Length);
                if (featureName.IndexOf("AndroidXR", StringComparison.Ordinal) < 0) continue;
                if (!featureName.EndsWith(" Android", StringComparison.Ordinal)) continue;
                seen++;

                string enabled = null;
                int limit = Math.Min(lines.Length, i + 8);
                for (int j = i + 1; j < limit; j++)
                {
                    if (lines[j].StartsWith("  m_enabled:", StringComparison.Ordinal))
                    {
                        enabled = lines[j].Trim();
                        break;
                    }
                }

                if (enabled != "m_enabled: 0")
                {
                    throw new InvalidOperationException(
                        "committed Android XR feature must stay off beside Quest OpenXR: " + featureName);
                }
            }

            if (seen == 0)
            {
                throw new InvalidOperationException("no Android XR features found to check");
            }
        }
    }
}
