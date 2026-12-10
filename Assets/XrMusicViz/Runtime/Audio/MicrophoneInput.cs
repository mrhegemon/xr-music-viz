using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Live microphone input. Reads the capture ring buffer directly, so no AudioSource and no playback are
    /// involved (no feedback loop, and no AudioSource spectrum quirks).
    /// </summary>
    public sealed class MicrophoneInput : IAudioInput
    {
        public const int PreferredSampleRate = 48000;
        const int RingSeconds = 4;

        readonly string _requestedDevice;
        readonly ClipWindowReader _reader = new ClipWindowReader();
        AudioClip _clip;
        string _device;

        /// <param name="device">Device name, or null for the platform default.</param>
        public MicrophoneInput(string device = null)
        {
            _requestedDevice = device;
        }

        public static bool HasDevice => Microphone.devices.Length > 0;

        /// <summary>True when microphone access is allowed. Always true outside Android builds (iOS prompts on first use).</summary>
        public static bool PermissionGranted
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
                return true;
#endif
            }
        }

        /// <summary>
        /// Asks the user for microphone access (Android and Quest). No-op elsewhere.
        /// <paramref name="onDenied"/> runs if the request is refused, dismissed or blocked for good.
        /// </summary>
        public static void RequestPermission(Action onDenied = null)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(Permission.Microphone)) return;
            var callbacks = new PermissionCallbacks();
            // Unity reports dismissed and "don't ask again" results as a denial when nothing else is subscribed.
            if (onDenied != null) callbacks.PermissionDenied += _ => onDenied();
            Permission.RequestUserPermission(Permission.Microphone, callbacks);
#endif
        }

        public string DisplayName => _device == null ? "Microphone" : $"Microphone ({_device})";
        public bool IsAvailable => HasDevice && PermissionGranted;
        public bool IsRunning => _clip != null && _device != null && Microphone.IsRecording(_device);
        public int SampleRate => _clip != null ? _clip.frequency : PreferredSampleRate;

        public void Start()
        {
            Stop();
            if (!IsAvailable) return;

            _device = _requestedDevice ?? Microphone.devices[0];
            Microphone.GetDeviceCaps(_device, out int minRate, out int maxRate);
            int rate = PreferredSampleRate;
            if (maxRate > 0) rate = Mathf.Min(rate, maxRate);
            if (minRate > 0) rate = Mathf.Max(rate, minRate);
            _clip = Microphone.Start(_device, true, RingSeconds, rate);
        }

        public void Stop()
        {
            if (_device != null && Microphone.IsRecording(_device)) Microphone.End(_device);
            _clip = null;
            _device = null;
        }

        public bool ReadLatest(float[] destination)
        {
            if (!IsRunning) return false;
            int position = Microphone.GetPosition(_device);
            if (position <= 0) return false;    // capture has not started writing yet
            return _reader.ReadWindow(_clip, position, destination);
        }
    }
}
