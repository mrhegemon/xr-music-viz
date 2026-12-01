using System.Collections;
using System.IO;
using UnityEngine;

namespace XrMusicViz.App
{
    /// <summary>
    /// Writes a PNG frame sequence from Unity's game/XR mirror view (no OS screen-recording permission).
    /// Used when Meta XR Simulator native MP4 recording is unavailable on the host runtime build.
    /// Passthrough is OpenXR-composited outside Unity, so these frames show the app/viz layer.
    /// </summary>
    public sealed class SessionCapture : MonoBehaviour
    {
        public static SessionCapture Ensure()
        {
            SessionCapture existing = FindFirstObjectByType<SessionCapture>();
            if (existing != null) return existing;
            var go = new GameObject("Session Capture");
            DontDestroyOnLoad(go);
            return go.AddComponent<SessionCapture>();
        }

        public IEnumerator CapturePngSequence(string outputDir, float durationSeconds, float fps)
        {
            Directory.CreateDirectory(outputDir);
            float interval = 1f / Mathf.Max(1f, fps);
            int frames = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * fps));
            for (int i = 0; i < frames; i++)
            {
                yield return new WaitForEndOfFrame();
                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                string path = Path.Combine(outputDir, $"frame_{i:D4}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                if (interval > 0f) yield return new WaitForSecondsRealtime(interval);
            }

            Debug.Log($"XR Music Viz: wrote {frames} capture frames to {outputDir}");
        }
    }
}
