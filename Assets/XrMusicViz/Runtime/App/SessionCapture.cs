#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using UnityEngine;

namespace XrMusicViz.App
{
    /// <summary>
    /// Writes a PNG frame sequence for promo clips. The Meta XR Simulator mirror and
    /// ScreenCapture both come back black on this host, so each frame is rendered by a
    /// mono camera that follows the headset. Passthrough is OpenXR-composited outside
    /// Unity, so these frames show the app and visual layer.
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

            Camera source = Camera.main;
            Camera promo = null;
            RenderTexture target = null;
            if (source != null)
            {
                var go = new GameObject("Promo Camera");
                promo = go.AddComponent<Camera>();
                promo.CopyFrom(source);
                promo.stereoTargetEye = StereoTargetEyeMask.None;
                promo.enabled = false;
                int width = Mathf.Max(1280, Screen.width);
                int height = Mathf.Max(720, Screen.height);
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                promo.targetTexture = target;
            }

            for (int i = 0; i < frames; i++)
            {
                yield return new WaitForEndOfFrame();
                Texture2D tex = promo != null ? RenderPromoFrame(source, promo, target) : ScreenCapture.CaptureScreenshotAsTexture();
                string path = Path.Combine(outputDir, $"frame_{i:D4}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                if (interval > 0f) yield return new WaitForSecondsRealtime(interval);
            }

            if (promo != null) Destroy(promo.gameObject);
            if (target != null)
            {
                target.Release();
                Destroy(target);
            }

            Debug.Log($"XR Music Viz: wrote {frames} capture frames to {outputDir}");
        }

        static Texture2D RenderPromoFrame(Camera source, Camera promo, RenderTexture target)
        {
            if (source != null)
            {
                promo.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                promo.fieldOfView = source.fieldOfView;
                promo.nearClipPlane = source.nearClipPlane;
                promo.farClipPlane = source.farClipPlane;
                promo.backgroundColor = source.backgroundColor;
                promo.clearFlags = source.clearFlags;
                promo.cullingMask = source.cullingMask;
            }

            promo.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            return tex;
        }
    }
}
#endif
