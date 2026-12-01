using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Loads MP3/WAV demo clips from StreamingAssets/Audio at runtime so large tracks
    /// stay out of the AudioClip inspector while still plugging into ClipInput.
    /// </summary>
    public static class StreamingAssetsClipLoader
    {
        public const string RelativeFolder = "Audio";

        static readonly string[] PreferredOrder =
        {
            "dopamine-by-kv.mp3",
            "elevation-by-damtaro.mp3",
            "fading-horizon-by-mehul-choudhary.mp3",
            "lose-you-by-hotham.mp3",
            "sunfade-by-roa-music.mp3",
            "te-quiero-by-peyruis.mp3",
            "teddy-bear-by-sakura-girl.mp3"
        };

        public static IEnumerator LoadDemoClips(Action<AudioClip[]> onComplete)
        {
            string folder = Path.Combine(Application.streamingAssetsPath, RelativeFolder);
            var paths = new List<string>();

            foreach (string fileName in PreferredOrder)
            {
                string candidate = Path.Combine(folder, fileName);
                if (FileExists(candidate)) paths.Add(candidate);
            }

            // Pick up any extra audio files in the folder.
            if (DirectoryExists(folder))
            {
                foreach (string path in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext != ".mp3" && ext != ".wav" && ext != ".ogg") continue;
                    if (!paths.Exists(p => PathsEqual(p, path))) paths.Add(path);
                }
            }

            var clips = new List<AudioClip>();
            foreach (string path in paths)
            {
                AudioClip clip = null;
                yield return LoadClip(path, loaded => clip = loaded);
                if (clip != null) clips.Add(clip);
            }

            if (onComplete != null) onComplete(clips.ToArray());
        }

        static IEnumerator LoadClip(string path, Action<AudioClip> onLoaded)
        {
            string url = path.Contains("://") ? path : "file://" + path;
            AudioType type = AudioTypeFromPath(path);
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, type))
            {
                DownloadHandlerAudioClip handler = (DownloadHandlerAudioClip)req.downloadHandler;
                handler.streamAudio = false;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"XR Music Viz: failed to load demo clip '{path}': {req.error}");
                    if (onLoaded != null) onLoaded(null);
                    yield break;
                }

                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip != null)
                {
                    clip.name = Path.GetFileNameWithoutExtension(path);
                    if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
                }

                if (onLoaded != null) onLoaded(clip);
            }
        }

        static AudioType AudioTypeFromPath(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext switch
            {
                ".wav" => AudioType.WAV,
                ".ogg" => AudioType.OGGVORBIS,
                _ => AudioType.MPEG
            };
        }

        static bool FileExists(string path)
        {
            if (path.Contains("://")) return true; // jar/android: try load anyway
            return File.Exists(path);
        }

        static bool DirectoryExists(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Contains("://")) return false;
            return Directory.Exists(path);
        }

        static bool PathsEqual(string a, string b)
        {
            return string.Equals(
                Path.GetFullPath(a).Replace('\\', '/'),
                Path.GetFullPath(b).Replace('\\', '/'),
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
