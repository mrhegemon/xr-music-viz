#if UNITY_EDITOR || !UNITY_5_3_OR_NEWER
using System;
using System.IO;
using System.IO.Compression;

namespace XrMusicViz.Core
{
    /// <summary>Offline release checks. Fixtures contain only text markers, never recordings.</summary>
    public static class StoreAudioPolicyChecks
    {
        public static void Run()
        {
            if (StoreAudioPolicy.RequiresValidation(true, false)
                || !StoreAudioPolicy.RequiresValidation(true, true)
                || !StoreAudioPolicy.RequiresValidation(false, false)
                || !StoreAudioPolicy.RequiresValidation(false, true))
                throw new InvalidOperationException("The release audio guard must run for every store or non-development build.");

            StoreAudioPolicy.ValidatePackedAssets(new[] { ("Assets/Scenes/Main.unity", false) });
            ExpectBlocked(() => StoreAudioPolicy.ValidatePackedAssets(Array.Empty<(string, bool)>()), "packed-assets report");
            ExpectBlocked(() => StoreAudioPolicy.ValidatePackedAssets(new[] { ("Assets/Embedded.asset", true) }), "AudioClip");
            ExpectBlocked(() => StoreAudioPolicy.ValidatePackedAssets(new[] { ("Packages/import.WaV", false) }), "import.WaV");

            string root = Path.Combine(Path.GetTempPath(), "VibeVision-AudioCheck-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string scene = Put(root, "Assets/Scenes/Main.unity");
                StoreAudioPolicy.ValidateSources(root);
                File.AppendAllText(scene, "\n  demoClips:\n  - {fileID: 8300000}");
                ExpectBlocked(() => StoreAudioPolicy.ValidateSources(root), "Main.unity");
                File.WriteAllText(scene, "  m_audioClip: {fileID: 8300000, guid: stale, type: 3}");
                ExpectBlocked(() => StoreAudioPolicy.ValidateSources(root), "Main.unity");
                File.WriteAllText(scene, "Scene");
                Put(root, "Assets/StreamingAssets/nested/old.OGG");
                ExpectBlocked(() => StoreAudioPolicy.ValidateSources(root), "old.OGG");

                string app = Path.Combine(root, "Player.app");
                Directory.CreateDirectory(app);
                ExpectBlocked(() => StoreAudioPolicy.ValidateArtifact(app), "Empty release directory");
                Put(app, "Contents/Data/level0");
                StoreAudioPolicy.ValidateArtifact(app);
                Put(app, "Contents/Data/Raw/tracks/hidden.bytes", "ID3 test marker");
                ExpectBlocked(() => StoreAudioPolicy.ValidateArtifact(app), "hidden.bytes");

                string player = Put(root, "Player.exe");
                Put(root, "Player_Data/level0");
                StoreAudioPolicy.ValidateArtifact(player);
                Put(root, "Player_Data/StreamingAssets/track.aif");
                ExpectBlocked(() => StoreAudioPolicy.ValidateArtifact(player), "track.aif");

                string clean = Package(root, "clean.apk", "assets/bin/Data/level0");
                StoreAudioPolicy.ValidateArtifact(clean);
                string empty = Package(root, "empty.apk", "assets/empty", "");
                ExpectBlocked(() => StoreAudioPolicy.ValidateArtifact(empty), "Empty release package");
                string leaking = Package(root, "bad.aab", "base/assets/nested/audio.MP3");
                ExpectBlocked(() => StoreAudioPolicy.ValidateArtifact(leaking), "audio.MP3");
                string renamed = Package(root, "bad.ipa", "Payload/Game.app/Data/track.bin", "OggS marker");
                ExpectBlocked(() => StoreAudioPolicy.ValidateArtifact(renamed), "track.bin");

                ExpectInvalidPackage(Put(root, "invalid.apk"));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        static void ExpectInvalidPackage(string path)
        {
            try { StoreAudioPolicy.ValidateArtifact(path); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Invalid release package was accepted.");
        }

        static string Put(string root, string name, string marker = "fixture")
        {
            string path = Path.Combine(root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, marker);
            return path;
        }

        static string Package(string root, string name, string entry, string marker = "fixture")
        {
            string path = Path.Combine(root, name);
            using var stream = File.Create(path);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
            using var writer = new StreamWriter(archive.CreateEntry(entry).Open());
            writer.Write(marker);
            return path;
        }

        static void ExpectBlocked(Action check, string reason)
        {
            try { check(); }
            catch (InvalidOperationException error) when (error.Message.Contains(reason)) { return; }
            throw new InvalidOperationException("Expected release audio guard to reject: " + reason);
        }
    }
}
#endif
