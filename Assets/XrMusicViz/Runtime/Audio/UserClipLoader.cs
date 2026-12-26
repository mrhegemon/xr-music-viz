using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace XrMusicViz.Audio
{
    /// <summary>Decodes a local file explicitly chosen by the listener.</summary>
    public static class UserClipLoader
    {
        public static IEnumerator LoadClip(string path, Action<AudioClip> onLoaded)
        {
            string url = new Uri(Path.GetFullPath(path)).AbsoluteUri;
            AudioType type = AudioTypeFromPath(path);
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, type))
            {
                DownloadHandlerAudioClip handler = (DownloadHandlerAudioClip)req.downloadHandler;
                handler.streamAudio = false;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"XR Music Viz: failed to load selected audio ({req.result})");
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
    }
}
