using System;
using UnityEngine;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Best-effort macOS system-audio path.
    /// Prefer a virtual loopback device (BlackHole, Soundflower, Loopback) listed by <see cref="Microphone"/>.
    /// ScreenCaptureKit can also capture process/system audio on macOS 13+, but requires a native helper;
    /// see docs/loopback-audio.md for setup. This class uses the virtual-device path when present.
    /// </summary>
    public sealed class MacLoopbackCapture : ILoopbackCapture
    {
        public const int PreferredSampleRate = 48000;
        const int RingSeconds = 4;

        static readonly string[] PreferredDeviceHints =
        {
            "BlackHole",
            "Soundflower",
            "Loopback",
            "Multi-Output",
            "Aggregate"
        };

        readonly PcmRingBuffer _ring = new PcmRingBuffer(PreferredSampleRate * RingSeconds);
        readonly ClipWindowReader _reader = new ClipWindowReader();
        readonly float[] _scratch = new float[2048];
        AudioClip _clip;
        string _device;
        LoopbackCaptureState _state = LoopbackCaptureState.Idle;
        string _status = "macOS loopback idle. Install BlackHole or set a multi-output device.";
        int _sampleRate = PreferredSampleRate;

        public string PlatformLabel => "macOS";

        /// <summary>macOS builds and Editor tests can attempt virtual-device capture.</summary>
        public bool IsSupported => true;

        public LoopbackCaptureState State => _state;
        public string StatusMessage => _status;
        public int SampleRate => _sampleRate;
        public PcmRingBuffer Ring => _ring;

        public void Start()
        {
            Stop();
            if (!IsSupported)
            {
                _state = LoopbackCaptureState.Unsupported;
                _status = "macOS loopback is only available on macOS builds.";
                return;
            }

            _device = FindVirtualDevice();
            if (string.IsNullOrEmpty(_device))
            {
                _state = LoopbackCaptureState.DeviceMissing;
                _status =
                    "No virtual loopback device found. Install BlackHole (https://existential.audio/blackhole/), " +
                    "create a Multi-Output Device that includes BlackHole + your speakers, set it as system output, " +
                    "then press [S] again. ScreenCaptureKit native capture is documented in docs/loopback-audio.md.";
                return;
            }

            Microphone.GetDeviceCaps(_device, out int minRate, out int maxRate);
            int rate = PreferredSampleRate;
            if (maxRate > 0) rate = Mathf.Min(rate, maxRate);
            if (minRate > 0) rate = Mathf.Max(rate, minRate);
            _sampleRate = rate;
            _ring.EnsureCapacity(rate * RingSeconds);
            _ring.Clear();

            try
            {
                _clip = Microphone.Start(_device, true, RingSeconds, rate);
            }
            catch (Exception ex)
            {
                _state = LoopbackCaptureState.Error;
                _status = $"Failed to open '{_device}': {ex.Message}";
                _clip = null;
                _device = null;
                return;
            }

            _state = LoopbackCaptureState.Capturing;
            _status = $"Capturing via '{_device}'. Route YouTube/Spotify/browser through that device.";
        }

        public void Stop()
        {
            if (_device != null && Microphone.IsRecording(_device)) Microphone.End(_device);
            _clip = null;
            _device = null;
            _ring.Clear();
            if (_state != LoopbackCaptureState.Unsupported)
            {
                _state = LoopbackCaptureState.Idle;
                _status = "macOS loopback idle. Install BlackHole or set a multi-output device.";
            }
        }

        public void Tick()
        {
            if (_state != LoopbackCaptureState.Capturing || _clip == null || _device == null) return;
            if (!Microphone.IsRecording(_device))
            {
                _state = LoopbackCaptureState.Error;
                _status = $"Microphone recording stopped on '{_device}'.";
                return;
            }

            int position = Microphone.GetPosition(_device);
            if (position <= 0) return;
            if (!_reader.ReadWindow(_clip, position, _scratch)) return;
            _ring.Write(_scratch);
        }

        public static string FindVirtualDevice()
        {
            string[] devices = Microphone.devices;
            if (devices == null || devices.Length == 0) return null;

            for (int h = 0; h < PreferredDeviceHints.Length; h++)
            {
                string hint = PreferredDeviceHints[h];
                for (int i = 0; i < devices.Length; i++)
                {
                    if (devices[i] != null &&
                        devices[i].IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return devices[i];
                    }
                }
            }

            return null;
        }
    }
}
