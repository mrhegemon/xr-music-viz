using System;
using System.Collections.Generic;
using System.IO;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Engine-free checks for the overhead visual catalog. Confirms stable indices and that
    /// <c>MusicVizApp.BuildVisualCatalog</c> instantiates the same types in the same order.
    /// </summary>
    public static class VisualCatalogChecks
    {
        public static void Run(string musicVizAppSource)
        {
            VisualCatalogContract.Validate();
            ValidateAppSource(musicVizAppSource);
            TonandiSimChecks.Run();
            FlockChecks.Run();
        }

        /// <summary>Resources.Load uses extensionless keys, so even a PNG/JPEG pair would collide.</summary>
        public static void ValidateThumbnails(string repoRoot)
        {
            string folder = Path.Combine(repoRoot, "Assets", "XrMusicViz", "Resources", "Thumbs");
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (!keys.Add(Path.GetFileNameWithoutExtension(file)))
                    throw new InvalidOperationException("Duplicate thumbnail resource: " + file);
            }

            foreach (var scene in VisualCatalogContract.Entries)
            {
                string key = HudCopy.ThumbnailKey(scene.DisplayName);
                string file = Path.Combine(folder, key + ".jpg");
                if (!keys.Remove(key) || !File.Exists(file) || !File.Exists(file + ".meta"))
                    throw new InvalidOperationException("Missing thumbnail or metadata for " + scene.DisplayName);
                using var stream = File.OpenRead(file);
                if (stream.Length < 4 || stream.ReadByte() != 0xFF || stream.ReadByte() != 0xD8)
                    throw new InvalidOperationException("Invalid JPEG thumbnail: " + file);
            }

            if (keys.Count > 0)
                throw new InvalidOperationException("Unregistered thumbnails: " + string.Join(", ", keys));
        }

        public static void ValidateAppSource(string source)
        {
            if (string.IsNullOrEmpty(source))
            {
                throw new InvalidOperationException("MusicVizApp source is empty");
            }

            const string signature = "static VisualBase[] BuildVisualCatalog()";
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0)
            {
                throw new InvalidOperationException("BuildVisualCatalog missing");
            }

            int end = source.IndexOf("};", start, StringComparison.Ordinal);
            if (end < 0)
            {
                throw new InvalidOperationException("catalog method end missing");
            }

            string body = source.Substring(start, end - start);
            var found = new List<string>();
            int i = 0;
            while (i < body.Length)
            {
                int n = body.IndexOf("new ", i, StringComparison.Ordinal);
                if (n < 0) break;
                int j = n + 4;
                int k = j;
                while (k < body.Length && (char.IsLetterOrDigit(body[k]) || body[k] == '_')) k++;
                if (k < body.Length && body[k] == '(')
                {
                    found.Add(body.Substring(j, k - j));
                }

                i = Math.Max(k, n + 4);
            }

            if (found.Count != VisualCatalogContract.Count)
            {
                throw new InvalidOperationException(
                    "BuildVisualCatalog has " + found.Count + " visuals, contract has " + VisualCatalogContract.Count);
            }

            for (int e = 0; e < found.Count; e++)
            {
                string expected = VisualCatalogContract.Entries[e].TypeName;
                if (found[e] != expected)
                {
                    throw new InvalidOperationException(
                        "catalog index " + e + " is " + found[e] + ", expected " + expected);
                }
            }
        }
    }
}
