using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Release players synthesize sound or open a listener's input at runtime.
    /// Check the input tree, Unity's serialized assets and the delivered files separately.
    /// The last check alone cannot identify clips inside Unity's opaque data files.
    /// </summary>
    public static class StoreAudioPolicy
    {
        public const string StoreBuildArgument = "-storeBuild";

        static readonly HashSet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".mp2", ".wav", ".wave", ".aif", ".aiff", ".aifc", ".ogg", ".oga", ".opus",
            ".flac", ".aac", ".m4a", ".alac", ".wma", ".caf", ".mid", ".midi", ".mod", ".it", ".s3m", ".xm"
        };

        static readonly HashSet<string> PackageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".apk", ".aab", ".ipa", ".zip", ".aar", ".jar"
        };

        public static bool RequiresValidation(bool developmentBuild, bool storeBuildRequested)
            => !developmentBuild || storeBuildRequested;

        public static void ValidateSources(string repoRoot)
        {
            string assets = Path.Combine(repoRoot, "Assets");
            string scene = Path.Combine(assets, "Scenes", "Main.unity");
            if (new FileInfo(scene).Length == 0) throw new InvalidOperationException("Empty release scene: " + scene);
            foreach (string line in File.ReadLines(scene))
            {
                string field = line.TrimStart();
                if (field.StartsWith("demoClips:", StringComparison.Ordinal)
                    || field.StartsWith("loadStreamingAssetsClips:", StringComparison.Ordinal)
                    || field.Contains("fileID: 8300000,")) // imported AudioClip, even if the original file is gone
                    throw new InvalidOperationException("Remove the bundled-audio references from " + scene);
            }

            // Includes nested StreamingAssets, Resources, plug-ins and stale recording sidecars.
            ValidateDirectory(assets);
        }

        public static void ValidatePackedAssets(IEnumerable<(string path, bool isAudioClip)> entries)
        {
            if (entries == null) throw new InvalidOperationException("Missing Unity packed-assets report.");
            bool hasSource = false;
            foreach (var entry in entries)
            {
                if (entry.isAudioClip)
                    throw new InvalidOperationException("Release contains a packed AudioClip: " + entry.path);
                if (string.IsNullOrWhiteSpace(entry.path)) continue; // Unity-generated objects
                RejectAudioPath(entry.path);
                hasSource = true;
            }

            if (!hasSource)
                throw new InvalidOperationException("Cannot verify release audio without a populated Unity packed-assets report.");
        }

        public static void ValidateArtifact(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Missing player output path.");
            if (Directory.Exists(path))
            {
                ValidateDirectory(path); // Xcode export, .app, Gradle or extracted player
                return;
            }

            RejectAudioPath(path);
            if (PackageExtensions.Contains(Path.GetExtension(path)))
            {
                ValidatePackage(path);
                return;
            }

            // Windows and Linux standalone builds place content alongside the executable.
            if (!File.Exists(path) || new FileInfo(path).Length == 0)
                throw new InvalidOperationException("Missing or empty player output: " + path);
            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            ValidateDirectory(Path.Combine(directory, Path.GetFileNameWithoutExtension(path) + "_Data"));
        }

        static void ValidateDirectory(string directory)
        {
            bool hasData = false;
            foreach (string path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                RejectAudioPath(path);
                if (PackageExtensions.Contains(Path.GetExtension(path)))
                {
                    ValidatePackage(path);
                    hasData = true;
                }
                else
                {
                    using var stream = File.OpenRead(path);
                    hasData |= CheckHeader(stream, path);
                }
            }

            if (!hasData) throw new InvalidOperationException("Empty release directory: " + directory);
        }

        static void ValidatePackage(string path)
        {
            using var file = File.OpenRead(path);
            using var archive = new ZipArchive(file, ZipArchiveMode.Read);
            bool hasData = false;
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (entry.Name.Length == 0) continue;
                string location = path + "!/" + entry.FullName;
                RejectAudioPath(location);
                using var stream = entry.Open();
                hasData |= CheckHeader(stream, location);
            }

            if (!hasData) throw new InvalidOperationException("Empty release package: " + path);
        }

        static void RejectAudioPath(string path)
        {
            string name = path.TrimEnd(' ', '.');
            if (name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) name = Path.GetFileNameWithoutExtension(name);
            if (AudioExtensions.Contains(Path.GetExtension(name)))
                throw new InvalidOperationException("Remove bundled audio from the release: " + path);
        }

        // Check common audio signatures even for renamed files, e.g. StreamingAssets/*.bytes.
        // Read a prefix only. Neither Unity data files nor APK contents need to be extracted.
        static bool CheckHeader(Stream stream, string location)
        {
            var prefix = new byte[12];
            int length = 0;
            while (length < prefix.Length)
            {
                int read = stream.Read(prefix, length, prefix.Length - length);
                if (read == 0) break;
                length += read;
            }

            string header = Encoding.ASCII.GetString(prefix, 0, length);
            if (header.StartsWith("ID3", StringComparison.Ordinal)
                || header.StartsWith("fLaC", StringComparison.Ordinal)
                || header.StartsWith("OggS", StringComparison.Ordinal)
                || (header.StartsWith("RIFF", StringComparison.Ordinal) && header.EndsWith("WAVE", StringComparison.Ordinal))
                || (header.StartsWith("FORM", StringComparison.Ordinal) && header.EndsWith("AIFF", StringComparison.Ordinal))
                || header.EndsWith("ftypM4A ", StringComparison.Ordinal))
                throw new InvalidOperationException("Release contains an audio file header: " + location);
            return length > 0;
        }
    }
}
