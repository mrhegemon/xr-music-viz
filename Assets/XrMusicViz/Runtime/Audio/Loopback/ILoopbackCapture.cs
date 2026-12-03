namespace XrMusicViz.Audio
{
    /// <summary>
    /// Platform adapter that fills a <see cref="PcmRingBuffer"/> with system / loopback audio
    /// (YouTube, Spotify, browser, etc.) when the OS allows it.
    /// </summary>
    public interface ILoopbackCapture
    {
        /// <summary>Short platform label for HUD (Android, Quest, macOS, iOS, Simulated).</summary>
        string PlatformLabel { get; }

        /// <summary>True when this OS build can attempt loopback (permission may still be required).</summary>
        bool IsSupported { get; }

        LoopbackCaptureState State { get; }

        /// <summary>Human-readable status / error for the HUD. Never null.</summary>
        string StatusMessage { get; }

        int SampleRate { get; }

        /// <summary>Shared mono PCM ring consumed by <see cref="LoopbackInput"/>.</summary>
        PcmRingBuffer Ring { get; }

        /// <summary>Begins permission / capture. Safe to call repeatedly.</summary>
        void Start();

        void Stop();

        /// <summary>Poll native permission / capture threads. Called from the main thread.</summary>
        void Tick();
    }
}
