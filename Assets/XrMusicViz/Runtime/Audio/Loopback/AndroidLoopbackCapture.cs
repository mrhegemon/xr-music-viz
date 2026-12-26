using System;
using UnityEngine;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Android 10+ (API 29+) system-audio capture via AudioPlaybackCapture + MediaProjection.
    /// Native work lives in <c>com.xrmusicviz.loopback.LoopbackCapture</c>. Quest builds use
    /// <see cref="QuestLoopbackCapture"/> which wraps this path with headset-specific messaging.
    /// </summary>
    public class AndroidLoopbackCapture : ILoopbackCapture
    {
        public const int PreferredSampleRate = 48000;
        const int RingSeconds = 4;
        const string JavaClass = "com.xrmusicviz.loopback.LoopbackCapture";

        readonly PcmRingBuffer _ring = new PcmRingBuffer(PreferredSampleRate * RingSeconds);
        readonly float[] _scratch = new float[2048];
        readonly bool _questFlavor;

        LoopbackCaptureState _state = LoopbackCaptureState.Idle;
        string _status;
        int _sampleRate = PreferredSampleRate;
        bool _startRequested;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _bridge;
#endif

        public AndroidLoopbackCapture(bool questFlavor = false)
        {
            _questFlavor = questFlavor;
            _status = DefaultIdleMessage();
        }

        public virtual string PlatformLabel => _questFlavor ? "Quest" : "Android";

        public virtual bool IsSupported
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return GetSdkInt() >= 29;
#elif UNITY_EDITOR
                // Editor compiles the path; runtime uses Simulated via factory unless forced.
                return true;
#else
                return false;
#endif
            }
        }

        public LoopbackCaptureState State => _state;
        public string StatusMessage => _status;
        public int SampleRate => _sampleRate;
        public PcmRingBuffer Ring => _ring;

        public void Start()
        {
            if (!IsSupported)
            {
                _state = LoopbackCaptureState.Unsupported;
                _status = _questFlavor
                    ? "Quest / Android XR: system audio capture needs Android 10+ AudioPlaybackCapture."
                    : "Android system audio capture requires API 29+ (Android 10).";
                return;
            }

            _startRequested = true;
            _ring.Clear();
            _state = LoopbackCaptureState.AwaitingPermission;
            _status = _questFlavor
                ? "Quest: waiting for MediaProjection / capture consent. Some titles opt out of AudioPlaybackCapture."
                : "Waiting for MediaProjection consent (system capture prompt).";

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureBridge();
                _bridge.Call("requestPermission");
            }
            catch (Exception ex)
            {
                _state = LoopbackCaptureState.Error;
                _status = $"Loopback bridge error: {ex.Message}";
                _startRequested = false;
            }
#else
            _state = LoopbackCaptureState.DeviceMissing;
            _status =
                "Android AudioPlaybackCapture runs on device builds. In the Editor use Arcane Synth, Silent or Microphone, " +
                "or inject SimulatedLoopbackCapture in tests.";
            _startRequested = false;
#endif
        }

        public void Stop()
        {
            _startRequested = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureBridge();
                _bridge.Call("stop");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"XR Music Viz: loopback stop failed: {ex.Message}");
            }
#endif
            _ring.Clear();
            if (_state != LoopbackCaptureState.Unsupported)
            {
                _state = LoopbackCaptureState.Idle;
                _status = DefaultIdleMessage();
            }
        }

        public void Tick()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!_startRequested && _state != LoopbackCaptureState.Capturing) return;
            try
            {
                EnsureBridge();
                int nativeState = _bridge.Call<int>("getState");
                string message = _bridge.Call<string>("getStatusMessage");
                int rate = _bridge.Call<int>("getSampleRate");
                if (rate > 0) _sampleRate = rate;
                ApplyNativeState(nativeState, message);

                if (_state == LoopbackCaptureState.Capturing)
                {
                    int read = _bridge.Call<int>("readFloats", _scratch);
                    if (read > 0) _ring.Write(_scratch, 0, read);
                }
            }
            catch (Exception ex)
            {
                _state = LoopbackCaptureState.Error;
                _status = $"Loopback tick error: {ex.Message}";
            }
#endif
        }

        string DefaultIdleMessage()
        {
            return _questFlavor
                ? "Quest loopback idle. [S] selects Loopback and requests capture consent when supported."
                : "Android loopback idle. [S] selects Loopback and requests MediaProjection consent.";
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void EnsureBridge()
        {
            if (_bridge != null) return;
            using (var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer")
                       .GetStatic<AndroidJavaObject>("currentActivity"))
            {
                _bridge = new AndroidJavaObject(JavaClass, activity);
            }
        }

        static int GetSdkInt()
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                return version.GetStatic<int>("SDK_INT");
            }
        }

        void ApplyNativeState(int nativeState, string message)
        {
            // Mirrors LoopbackCapture.STATE_* in the Java plugin.
            switch (nativeState)
            {
                case 0: _state = LoopbackCaptureState.Unsupported; break;
                case 1: _state = LoopbackCaptureState.Idle; break;
                case 2: _state = LoopbackCaptureState.NeedsPermission; break;
                case 3: _state = LoopbackCaptureState.AwaitingPermission; break;
                case 4: _state = LoopbackCaptureState.PermissionDenied; break;
                case 5: _state = LoopbackCaptureState.Starting; break;
                case 6: _state = LoopbackCaptureState.Capturing; break;
                case 7: _state = LoopbackCaptureState.Error; break;
                case 8: _state = LoopbackCaptureState.DeviceMissing; break;
                default: _state = LoopbackCaptureState.Error; break;
            }

            if (!string.IsNullOrEmpty(message)) _status = message;
        }
#endif
    }
}
