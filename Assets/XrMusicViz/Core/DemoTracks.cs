using System;
using System.IO;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Sample music kept in <c>Assets/XrMusicViz/Audio</c> and assigned on the main scene
    /// for the editor and for development builds. The copyright tag embedded in each file
    /// is recorded here and was not rewritten. Store and release player builds omit the files.
    /// </summary>
    public static class DemoTracks
    {
        public readonly struct Entry
        {
            public readonly string FileName;
            public readonly string Title;
            public readonly string Artist;
            public readonly string EmbeddedCopyright;

            public Entry(string fileName, string title, string artist, string embeddedCopyright)
            {
                FileName = fileName;
                Title = title;
                Artist = artist;
                EmbeddedCopyright = embeddedCopyright;
            }
        }

        public static readonly Entry[] All =
        {
            new Entry("dopamine-by-kv.mp3", "Dopamine", "KV", "all-rights-reserved"),
            new Entry("elevation-by-damtaro.mp3", "Elevation", "Damtaro", "cc-by-sa"),
            new Entry("fading-horizon-by-mehul-choudhary.mp3", "Fading Horizon", "Mehul Choudhary", "cc-by-nc-sa"),
            new Entry("lose-you-by-hotham.mp3", "Lose You", "Hotham", "cc-by"),
            new Entry("sunfade-by-roa-music.mp3", "Sunfade", "Roa", "cc-by"),
            new Entry("te-quiero-by-peyruis.mp3", "Te Quiero", "Peyruis", "all-rights-reserved"),
            new Entry("teddy-bear-by-sakura-girl.mp3", "Teddy Bear", "Sakura Girl", "cc-by")
        };

        public const string AssetFolder = "Assets/XrMusicViz/Audio";

        /// <summary>
        /// Files exist, look like MP3s, and the scene references their importer GUIDs in this order.
        /// </summary>
        public static void ValidateBundle(string repoRoot, string sceneText)
        {
            if (All.Length != 7)
            {
                throw new InvalidOperationException("expected 7 sample tracks");
            }

            if (string.IsNullOrEmpty(sceneText) || !sceneText.Contains("demoClips:"))
            {
                throw new InvalidOperationException("scene is missing demoClips");
            }

            int previous = -1;
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < All.Length; i++)
            {
                Entry entry = All[i];
                if (!seen.Add(entry.FileName))
                {
                    throw new InvalidOperationException("duplicate sample " + entry.FileName);
                }

                string audioPath = Path.Combine(repoRoot, AssetFolder, entry.FileName);
                if (!File.Exists(audioPath))
                {
                    throw new InvalidOperationException("missing sample " + entry.FileName);
                }

                var info = new FileInfo(audioPath);
                if (info.Length < 500000)
                {
                    throw new InvalidOperationException(entry.FileName + " is too small to be a full track");
                }

                if (!LooksLikeMp3(audioPath))
                {
                    throw new InvalidOperationException(entry.FileName + " is not an MP3");
                }

                string metaPath = audioPath + ".meta";
                if (!File.Exists(metaPath))
                {
                    throw new InvalidOperationException("missing importer meta for " + entry.FileName);
                }

                string guid = ReadGuid(File.ReadAllText(metaPath));
                int at = sceneText.IndexOf(guid, StringComparison.Ordinal);
                if (at < 0)
                {
                    throw new InvalidOperationException("scene does not reference " + entry.FileName);
                }

                if (at <= previous)
                {
                    throw new InvalidOperationException("scene clip order drifted at " + entry.FileName);
                }

                previous = at;
            }
        }

        static bool LooksLikeMp3(string path)
        {
            var head = new byte[4];
            using (var stream = File.OpenRead(path))
            {
                if (stream.Read(head, 0, 4) < 4) return false;
            }

            bool id3 = head[0] == (byte)'I' && head[1] == (byte)'D' && head[2] == (byte)'3';
            bool sync = head[0] == 0xFF && (head[1] & 0xE0) == 0xE0;
            return id3 || sync;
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
