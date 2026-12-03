namespace XrMusicViz.Audio
{
    /// <summary>
    /// First-class <see cref="IAudioInput"/> for system / loopback audio. Platform capture is delegated
    /// to an <see cref="ILoopbackCapture"/> adapter (Android AudioPlaybackCapture, Quest, macOS BlackHole,
    /// iOS unsupported stub, or a simulated backend for tests).
    /// </summary>
    public sealed class LoopbackInput : IAudioInput
    {
        readonly ILoopbackCapture _capture;

        public LoopbackInput(ILoopbackCapture capture = null)
        {
            _capture = capture ?? LoopbackCaptureFactory.CreateDefault();
        }

        public ILoopbackCapture Capture => _capture;

        public string DisplayName => "Loopback";

        /// <summary>
        /// True when the platform can attempt loopback. Permission / virtual-device setup may still be required;
        /// selecting this source triggers <see cref="Start"/>.
        /// </summary>
        public bool IsAvailable => _capture.IsSupported;

        public bool IsRunning => _capture.State == LoopbackCaptureState.Capturing;

        public int SampleRate => _capture.SampleRate;

        public LoopbackCaptureState State => _capture.State;

        public string StatusMessage => _capture.StatusMessage;

        public string PlatformLabel => _capture.PlatformLabel;

        public void Start() => _capture.Start();

        public void Stop() => _capture.Stop();

        public void Tick() => _capture.Tick();

        public bool ReadLatest(float[] destination)
        {
            _capture.Tick();
            if (_capture.State != LoopbackCaptureState.Capturing) return false;
            return _capture.Ring.TryReadLatest(destination);
        }
    }
}
