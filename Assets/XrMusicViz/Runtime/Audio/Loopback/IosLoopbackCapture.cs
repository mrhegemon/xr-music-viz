namespace XrMusicViz.Audio
{
    /// <summary>
    /// iOS / visionOS cannot expose other apps' audio to third-party apps. This stub keeps the
    /// Loopback source out of the available set and documents the platform limit in <see cref="StatusMessage"/>.
    /// </summary>
    public sealed class IosLoopbackCapture : ILoopbackCapture
    {
        readonly PcmRingBuffer _ring = new PcmRingBuffer(48000);

        public string PlatformLabel => "iOS";
        public bool IsSupported => false;
        public LoopbackCaptureState State => LoopbackCaptureState.Unsupported;
        public string StatusMessage =>
            "iOS / visionOS: system audio capture is unavailable for third-party apps. Use Arcane Synth, Silent or Microphone.";
        public int SampleRate => 48000;
        public PcmRingBuffer Ring => _ring;

        public void Start()
        {
            // No-op: Apple does not allow reading other apps' audio.
        }

        public void Stop()
        {
        }

        public void Tick()
        {
        }
    }
}
