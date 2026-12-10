using System;
using System.Collections.Generic;
using System.IO;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Development builds keep the seven sample tracks for local play.
    /// A store or release player build does not package them. Demo signal and microphone stay.
    /// The MP3s remain in the repo. ID3 tags are not rewritten.
    /// </summary>
    public static class StoreAudioPolicy
    {
        public const string StoreBuildArgument = "-storeBuild";

        /// <summary>
        /// <paramref name="storeBuildRequested"/> is <c>-storeBuild 1</c>.
        /// A release build is <paramref name="developmentBuild"/> false.
        /// Either one excludes the tracks. The store flag wins over a development build.
        /// </summary>
        public static bool IncludeSampleTracks(bool developmentBuild, bool storeBuildRequested)
        {
            if (storeBuildRequested) return false;
            return developmentBuild;
        }

        /// <summary>
        /// Clears <c>demoClips</c> and forces <c>loadStreamingAssetsClips</c> off so a player
        /// build does not follow the AudioClip references. The audio files on disk are unchanged.
        /// </summary>
        public static string SceneWithoutSampleTracks(string sceneText)
        {
            if (string.IsNullOrEmpty(sceneText))
            {
                throw new InvalidOperationException("scene is missing demoClips");
            }

            string[] lines = sceneText.Replace("\r\n", "\n").Split('\n');
            var output = new List<string>(lines.Length);
            bool found = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (!found && lines[i] == "  demoClips:")
                {
                    found = true;
                    output.Add("  demoClips: []");
                    int next = i + 1;
                    while (next < lines.Length && lines[next].StartsWith("  - ", StringComparison.Ordinal))
                    {
                        next++;
                    }

                    i = next - 1;
                    continue;
                }

                if (lines[i] == "  demoClips: []")
                {
                    found = true;
                    output.Add(lines[i]);
                    continue;
                }

                if (lines[i] == "  loadStreamingAssetsClips: 1")
                {
                    output.Add("  loadStreamingAssetsClips: 0");
                    continue;
                }

                output.Add(lines[i]);
            }

            if (!found)
            {
                throw new InvalidOperationException("scene is missing demoClips");
            }

            return string.Join("\n", output);
        }

        public static void AssertStreamingAssetsHaveNoSampleAudio(string repoRoot)
        {
            string folder = Path.Combine(repoRoot, "Assets", "StreamingAssets", "Audio");
            if (!Directory.Exists(folder)) return;

            foreach (string path in Directory.GetFiles(folder))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".mp3" || ext == ".wav" || ext == ".ogg")
                {
                    throw new InvalidOperationException(
                        "StreamingAssets must not hold sample audio (a store build copies that folder whole): " + path);
                }
            }
        }
    }
}
