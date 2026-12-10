using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using XrMusicViz.Core;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Store and release player builds omit the seven sample tracks.
    /// Unity packages an AudioClip when a built scene references it, and it copies StreamingAssets whole.
    /// This clears <c>demoClips</c> on <c>Main.unity</c>, turns <c>loadStreamingAssetsClips</c> off,
    /// and moves any audio out of <c>Assets/StreamingAssets/Audio</c> for the build, then restores both.
    /// The files in <c>Assets/XrMusicViz/Audio</c> stay on disk. ID3 tags are not touched.
    /// Development builds (the editor menus) keep the scene references.
    /// Pass <c>-development 0</c> or <c>-storeBuild 1</c>. The store flag wins.
    /// </summary>
    public sealed class StoreTrackExclusion : IDisposable
    {
        const string SceneAsset = "Assets/Scenes/Main.unity";
        static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        readonly bool _active;
        string _originalScene;
        bool _sceneRewritten;
        readonly List<string> _heldAudio = new List<string>();

        StoreTrackExclusion(bool active)
        {
            _active = active;
        }

        public static StoreTrackExclusion For(bool developmentBuild)
        {
            if (StoreAudioPolicy.IncludeSampleTracks(developmentBuild, StoreBuildRequested()))
            {
                return new StoreTrackExclusion(active: false);
            }

            var gate = new StoreTrackExclusion(active: true);
            try
            {
                gate.RewriteScene();
                gate.HoldStreamingAudio();
                AssetDatabase.Refresh();
                Debug.Log(
                    "XR Music Viz: store/release build excludes the seven sample tracks. "
                    + "Demo signal and microphone stay. Files remain in Assets/XrMusicViz/Audio.");
                return gate;
            }
            catch
            {
                gate.Dispose();
                throw;
            }
        }

        public static BuildReport Build(BuildPlayerOptions options, bool developmentBuild)
        {
            using (For(developmentBuild))
            {
                return BuildPipeline.BuildPlayer(options);
            }
        }

        public static bool StoreBuildRequested()
        {
            return string.Equals(GetArg(StoreAudioPolicy.StoreBuildArgument), "1", StringComparison.Ordinal);
        }

        public void Dispose()
        {
            if (!_active) return;
            try
            {
                RestoreScene();
            }
            finally
            {
                RestoreStreamingAudio();
            }
        }

        void RewriteScene()
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), SceneAsset);
            var open = EditorSceneManager.GetSceneByPath(SceneAsset);
            if (open.IsValid() && open.isLoaded && open.isDirty)
            {
                EditorSceneManager.SaveScene(open);
            }

            _originalScene = File.ReadAllText(full);
            string stripped = StoreAudioPolicy.SceneWithoutSampleTracks(_originalScene);
            File.WriteAllText(full, stripped, Utf8);
            _sceneRewritten = true;
            AssetDatabase.ImportAsset(SceneAsset, ImportAssetOptions.ForceUpdate);
            if (open.IsValid() && open.isLoaded)
            {
                EditorSceneManager.OpenScene(SceneAsset, OpenSceneMode.Single);
            }
        }

        void RestoreScene()
        {
            if (!_sceneRewritten || _originalScene == null) return;
            string full = Path.Combine(Directory.GetCurrentDirectory(), SceneAsset);
            File.WriteAllText(full, _originalScene, Utf8);
            _sceneRewritten = false;
            AssetDatabase.ImportAsset(SceneAsset, ImportAssetOptions.ForceUpdate);
            var open = EditorSceneManager.GetSceneByPath(SceneAsset);
            if (open.IsValid() && open.isLoaded)
            {
                EditorSceneManager.OpenScene(SceneAsset, OpenSceneMode.Single);
            }
        }

        void HoldStreamingAudio()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "StreamingAssets", "Audio");
            if (!Directory.Exists(folder)) return;

            string hold = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "XrMusicVizStoreAudioHold");
            Directory.CreateDirectory(hold);
            foreach (string path in Directory.GetFiles(folder))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".mp3" && ext != ".wav" && ext != ".ogg") continue;
                MoveAside(path, hold);
                _heldAudio.Add(path);
            }
        }

        void RestoreStreamingAudio()
        {
            string hold = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "XrMusicVizStoreAudioHold");
            foreach (string original in _heldAudio)
            {
                MoveBack(Path.Combine(hold, Path.GetFileName(original)), original);
            }

            _heldAudio.Clear();
            AssetDatabase.Refresh();
        }

        static void MoveAside(string path, string holdDirectory)
        {
            string dest = Path.Combine(holdDirectory, Path.GetFileName(path));
            if (File.Exists(dest)) File.Delete(dest);
            File.Move(path, dest);
            string meta = path + ".meta";
            if (!File.Exists(meta)) return;
            string metaDest = dest + ".meta";
            if (File.Exists(metaDest)) File.Delete(metaDest);
            File.Move(meta, metaDest);
        }

        static void MoveBack(string held, string original)
        {
            if (File.Exists(held))
            {
                if (File.Exists(original)) File.Delete(original);
                File.Move(held, original);
            }

            string heldMeta = held + ".meta";
            string originalMeta = original + ".meta";
            if (!File.Exists(heldMeta)) return;
            if (File.Exists(originalMeta)) File.Delete(originalMeta);
            File.Move(heldMeta, originalMeta);
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
