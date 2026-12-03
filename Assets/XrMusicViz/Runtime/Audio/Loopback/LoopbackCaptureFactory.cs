using UnityEngine;

namespace XrMusicViz.Audio
{
    /// <summary>Picks the platform loopback adapter. Editor defaults to a supported simulated backend for Play Mode.</summary>
    public static class LoopbackCaptureFactory
    {
        public static ILoopbackCapture CreateDefault()
        {
#if UNITY_EDITOR
            // Editor: simulated so [S] Loopback is exercisable without native plugins.
            // macOS Editor can still construct MacLoopbackCapture explicitly when a BlackHole device exists.
            if (Application.platform == RuntimePlatform.OSXEditor &&
                !string.IsNullOrEmpty(MacLoopbackCapture.FindVirtualDevice()))
            {
                return new MacLoopbackCapture();
            }
            return new SimulatedLoopbackCapture();
#elif UNITY_ANDROID
            // Quest headsets report Android; prefer Quest messaging when Meta Quest is detected.
            if (IsQuestRuntime()) return new QuestLoopbackCapture();
            return new AndroidLoopbackCapture();
#elif UNITY_IOS || UNITY_TVOS
            return new IosLoopbackCapture();
#elif UNITY_STANDALONE_OSX
            return new MacLoopbackCapture();
#elif UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX
            // No first-party loopback adapter yet; keep the source out of the cycle.
            return new SimulatedLoopbackCapture(supported: false);
#else
            // visionOS / unknown mobile: no third-party system-audio capture.
            return new IosLoopbackCapture();
#endif
        }

        static bool IsQuestRuntime()
        {
            string model = SystemInfo.deviceModel ?? string.Empty;
            string name = SystemInfo.deviceName ?? string.Empty;
            return model.IndexOf("Quest", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || name.IndexOf("Quest", System.StringComparison.OrdinalIgnoreCase) >= 0
                   || model.IndexOf("Oculus", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
