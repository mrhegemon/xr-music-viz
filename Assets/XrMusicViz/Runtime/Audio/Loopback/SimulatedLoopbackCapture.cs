using System;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Test / editor backend. Push synthetic PCM with <see cref="PushPcm"/>; permission failures are mockable.
    /// </summary>
    public sealed class SimulatedLoopbackCapture : ILoopbackCapture
    {
        public const int DefaultSampleRate = 48000;

        readonly PcmRingBuffer _ring;
        readonly int _sampleRate;
        readonly bool _autoTone;
        double _tonePhase;
        bool _supported;
        bool _denyNextStart;
        LoopbackCaptureState _state = LoopbackCaptureState.Idle;
        string _status = "Simulated loopback idle.";

        public SimulatedLoopbackCapture(int sampleRate = DefaultSampleRate, int ringSeconds = 4, bool supported = true, bool autoTone = true)
        {
            _sampleRate = sampleRate;
            _supported = supported;
            _autoTone = autoTone;
            _ring = new PcmRingBuffer(Math.Max(sampleRate * Math.Max(1, ringSeconds), 4096));
            if (!supported)
            {
                _state = LoopbackCaptureState.Unsupported;
                _status = "Simulated loopback unsupported.";
            }
        }

        public string PlatformLabel => "Simulated";
        public bool IsSupported => _supported;
        public LoopbackCaptureState State => _state;
        public string StatusMessage => _status;
        public int SampleRate => _sampleRate;
        public PcmRingBuffer Ring => _ring;

        /// <summary>Next <see cref="Start"/> reports <see cref="LoopbackCaptureState.PermissionDenied"/>.</summary>
        public void SimulatePermissionDenial(bool deny = true) => _denyNextStart = deny;

        public void SetSupported(bool supported)
        {
            _supported = supported;
            if (!supported)
            {
                Stop();
                _state = LoopbackCaptureState.Unsupported;
                _status = "Simulated loopback unsupported.";
            }
            else if (_state == LoopbackCaptureState.Unsupported)
            {
                _state = LoopbackCaptureState.Idle;
                _status = "Simulated loopback idle.";
            }
        }

        public void PushPcm(float[] samples)
        {
            if (_state != LoopbackCaptureState.Capturing || samples == null) return;
            _ring.Write(samples);
        }

        public void PushTone(float frequencyHz, int sampleCount, float amplitude = 0.4f)
        {
            if (_state != LoopbackCaptureState.Capturing || sampleCount <= 0) return;
            var block = new float[sampleCount];
            double step = 2.0 * Math.PI * frequencyHz / _sampleRate;
            for (int i = 0; i < sampleCount; i++)
            {
                block[i] = (float)(Math.Sin(step * i) * amplitude);
            }
            _ring.Write(block);
        }

        public void Start()
        {
            if (!_supported)
            {
                _state = LoopbackCaptureState.Unsupported;
                _status = "Simulated loopback unsupported.";
                return;
            }

            if (_denyNextStart)
            {
                _denyNextStart = false;
                _state = LoopbackCaptureState.PermissionDenied;
                _status = "Simulated permission denied.";
                return;
            }

            _ring.Clear();
            _state = LoopbackCaptureState.Capturing;
            _status = "Simulated loopback capturing.";
        }

        public void Stop()
        {
            if (_state == LoopbackCaptureState.Unsupported) return;
            _ring.Clear();
            _state = LoopbackCaptureState.Idle;
            _status = "Simulated loopback idle.";
        }

        public void Tick()
        {
            if (!_autoTone || _state != LoopbackCaptureState.Capturing) return;
            // Keep a moving window so editor / Play Mode Loopback is not silent when nothing pushes PCM.
            if (_ring.Count >= _sampleRate / 2) return;
            const int block = 1024;
            var samples = new float[block];
            double step = 2.0 * Math.PI * 220.0 / _sampleRate;
            for (int i = 0; i < block; i++)
            {
                samples[i] = (float)(Math.Sin(_tonePhase) * 0.25);
                _tonePhase += step;
                if (_tonePhase > Math.PI * 2.0) _tonePhase -= Math.PI * 2.0;
            }
            _ring.Write(samples);
        }
    }
}
