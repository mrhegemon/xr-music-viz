using System;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.IO;
#endif
using XrMusicViz.Core;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#else
using Mathf = System.MathF;
#endif

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Real-time procedural VR synthesizer, 16-step beat generator, 8-pad drum/chord instrument,
    /// and scale-quantized mid-air arcane harp. Synthesizes stereo PCM with zero per-block allocations,
    /// writes mono into a ring buffer for <see cref="SpectrumAnalyzer"/>, and can play out
    /// through an attached <see cref="AudioSource"/> or render offline/deterministic audio for video capture.
    /// </summary>
    public sealed class ArcaneSynthInput : IAudioInput
    {
        public enum GroovePreset
        {
            House = 0,
            Synthwave = 1,
            Breakbeat = 2,
            AmbientPulse = 3
        }

        public static readonly string[] GrooveNames = { "House", "Synthwave", "Breakbeat", "Ambient" };
        public static readonly string[] ScaleNames = { "A Min Pent", "D Dorian", "F Lydian", "E Phrygian" };

        // MIDI note numbers for each 8-note musical scale (two octaves of playable harmonic notes).
        static readonly int[][] Scales =
        {
            new[] { 57, 60, 62, 64, 67, 69, 72, 74, 76, 79, 81 }, // A minor pentatonic
            new[] { 62, 64, 65, 67, 69, 71, 72, 74, 76, 77, 81 }, // D dorian
            new[] { 53, 55, 57, 59, 60, 62, 64, 65, 67, 69, 72 }, // F lydian
            new[] { 52, 53, 55, 57, 59, 60, 62, 64, 65, 67, 71 }  // E phrygian
        };

        // 16-step bitmasks per groove: Kick, Snare, Hat, Bass.
        static readonly ushort[] KickPatterns  = { 0x1111, 0x1151, 0x0921, 0x0101 };
        static readonly ushort[] SnarePatterns = { 0x1010, 0x1010, 0x2010, 0x0010 };
        static readonly ushort[] HatPatterns   = { 0x4444, 0x5555, 0xFFFF, 0x2244 };
        static readonly ushort[] BassPatterns  = { 0x9249, 0xFFFF, 0x8925, 0x0501 };
        static readonly float[] GrooveBpms     = { 124f,   112f,   130f,   96f };
        static readonly int[] BassDegrees      = { 0, 0, 3, 2, 0, 4, 3, 1, 0, 0, 2, 3, 4, 3, 2, 1 };

        struct SynthVoice
        {
            public bool Active;
            public float Freq;
            public float PhaseA;
            public float PhaseB;
            public float ModPhase;
            public float Env;
            public float Decay;
            public float Velocity;
            public float FilterState;
            public float Cutoff;
            public float Pan;
            public bool Shimmer;
        }

        const int MaxVoices = 12;
        const int DelaySamples = 18000; // ~375 ms @ 48 kHz stereo ping-pong echo

        readonly int _sampleRate;
        readonly PcmRingBuffer _ring;
        readonly object _dspLock = new object();
        readonly SynthVoice[] _voices = new SynthVoice[MaxVoices];
        readonly float[] _delayL = new float[DelaySamples];
        readonly float[] _delayR = new float[DelaySamples];
        readonly float[] _monoScratch = new float[1024];
        int _delayPos;
        int _nextVoice;

        // Drum envelope states.
        float _kickEnv, _kickPhase;
        float _snareEnv, _snareTonePhase;
        float _hatEnv, _hatLp;
        float _clapEnv, _clapTime;
        float _bassEnv, _bassPhase, _bassFreq, _bassLp;

        // Continuous Air Harp (Dr. Strange gestural theremin-harp).
        bool _harpActive;
        float _harpPitch01 = 0.5f;
        float _harpFilter01 = 0.5f;
        float _harpCurrentFreq = 220f;
        float _harpEnv;
        float _harpPhaseA, _harpPhaseB, _harpLp;

        // 16-step sequencer state.
        bool _beatEnabled = true;
        int _grooveIndex = 1; // Synthwave default
        int _scaleIndex = 0;  // A Minor Pentatonic
        float _bpm = 112f;
        double _stepPhase;
        int _currentStep;
        ulong _rng = 0x9E3779B97F4A7C15UL;

        volatile bool _running;
        volatile float _volume = 0.72f;
        readonly bool _offline;
        double _lastClock;
#if UNITY_5_3_OR_NEWER
        AudioSource _audioSource;
        ArcaneSynthDriver _driver;
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float[] _recordInterleaved;
        int _recordWrite;
#endif

        public ArcaneSynthInput(int sampleRate = 48000) : this(sampleRate, false) { }

        ArcaneSynthInput(int sampleRate, bool offline)
        {
            _offline = offline;
            _sampleRate = Math.Max(22050, sampleRate);
            _ring = new PcmRingBuffer(Math.Max(16384, _sampleRate / 2));
        }

        public string DisplayName => "Arcane Synth";
        public bool IsAvailable => true;
        public bool IsRunning => _running;
        public int SampleRate => _sampleRate;
        public bool BeatEnabled => _beatEnabled;
        public int GrooveIndex => _grooveIndex;
        public string GrooveName => GrooveNames[_grooveIndex];
        public int ScaleIndex => _scaleIndex;
        public string ScaleName => ScaleNames[_scaleIndex];
        public float Bpm => _bpm;
        public int CurrentStep => _currentStep;

#if UNITY_5_3_OR_NEWER
        /// <summary>Attaches a live Unity AudioSource driver so pads and beats are heard through speakers/headset.</summary>
        public void AttachAudioOutput(Transform host)
        {
            if (_offline || host == null || _driver != null) return;
            var go = new GameObject("ArcaneSynthOutput");
            go.transform.SetParent(host, false);
            _audioSource = go.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = true;
            _audioSource.spatialBlend = 0f;
            _audioSource.volume = 1f; // Apply gain once to generated samples in the audio callback.
            // Silent looping clip wakes OnAudioFilterRead reliably across Unity platforms.
            var silent = AudioClip.Create("ArcaneSynthCarrier", _sampleRate, 2, _sampleRate, false);
            _audioSource.clip = silent;
            _driver = go.AddComponent<ArcaneSynthDriver>();
            _driver.Bind(this);
        }
#endif

        /// <summary>Speaker gain only. Muting the synth leaves analysis and offline export intact.</summary>
        public void SetVolume(float volume) => _volume = CoreMath.Clamp01(volume);

        public void Start()
        {
            _running = true;
            if (_offline) return;
            _lastClock = NowSeconds();
#if UNITY_5_3_OR_NEWER
            if (_audioSource != null && !_audioSource.isPlaying)
            {
                _audioSource.Play();
            }
#endif
        }

        public void Stop()
        {
            _running = false;
#if UNITY_5_3_OR_NEWER
            if (!_offline && _audioSource != null && _audioSource.isPlaying)
            {
                _audioSource.Stop();
            }
#endif
        }

        public void SetBeatEnabled(bool enabled)
        {
            lock (_dspLock) _beatEnabled = enabled;
        }

        public void ToggleBeat()
        {
            lock (_dspLock) _beatEnabled = !_beatEnabled;
        }

        public void CycleGroove()
        {
            lock (_dspLock)
            {
                _grooveIndex = (_grooveIndex + 1) % GrooveNames.Length;
                _bpm = GrooveBpms[_grooveIndex];
                _beatEnabled = true;
            }
        }

        public void SetGroove(GroovePreset preset)
        {
            lock (_dspLock)
            {
                _grooveIndex = (int)preset % GrooveNames.Length;
                _bpm = GrooveBpms[_grooveIndex];
            }
        }

        public void CycleScale()
        {
            lock (_dspLock)
            {
                _scaleIndex = (_scaleIndex + 1) % ScaleNames.Length;
            }
        }

        /// <summary>
        /// Triggers one of the 8 spatial pads:
        /// 0=Kick, 1=Snare, 2=Hi-Hat, 3=Clap, 4=Root chord, 5=3rd/5th chord, 6=7th shimmer, 7=Octave bell.
        /// </summary>
        public void TriggerPad(int padIndex, float velocity = 0.9f)
        {
            float vel = CoreMath.Clamp(velocity, 0.25f, 1.15f);
            lock (_dspLock)
            {
                switch (padIndex)
                {
                    case 0: TriggerKick(vel); break;
                    case 1: TriggerSnare(vel); break;
                    case 2: TriggerHat(vel); break;
                    case 3: TriggerClap(vel); break;
                    case 4: TriggerScaleChord(0, vel, false); break;
                    case 5: TriggerScaleChord(2, vel, false); break;
                    case 6: TriggerScaleChord(4, vel, true); break;
                    case 7: TriggerScaleChord(5, vel, true); break;
                }
            }
        }

        /// <summary>Drives the continuous scale-quantized Dr. Strange mid-air harp/theremin gesture.</summary>
        public void SetAirHarp(bool active, float pitch01, float filter01)
        {
            lock (_dspLock)
            {
                _harpActive = active;
                _harpPitch01 = CoreMath.Clamp01(pitch01);
                _harpFilter01 = CoreMath.Clamp01(filter01);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// One session per take. A fresh DSP owns its seed, envelopes, voices, delay,
        /// sequencer and input ring. Only the video frame loop can advance its clock.
        /// </summary>
        internal sealed class PromoTrack
        {
            public const int Fps = 30;
            public const int Rate = 48000;
            public const int FramesPerImage = Rate / Fps;
            public const float DeltaTime = 1f / Fps;
            const int Warmup = 12;

            public ArcaneSynthInput Synth { get; } = new ArcaneSynthInput(Rate, offline: true);
            readonly SpectrumAnalyzer _analyzer;
            readonly float[] _window;
            readonly int _totalImages;
            int _nextImage;

            public PromoTrack(int imageCount, GroovePreset groove, SpectrumAnalyzer analyzer, float[] window)
            {
                if (imageCount <= 0) throw new ArgumentOutOfRangeException(nameof(imageCount));
                if (window.Length != analyzer.FftSize) throw new ArgumentException("FFT window size mismatch", nameof(window));
                _totalImages = imageCount;
                _analyzer = analyzer;
                _window = window;
                Synth.SetGroove(groove);
            }

            public void Begin()
            {
                if (!Synth.IsRunning || Synth._recordInterleaved != null || _nextImage != 0)
                    throw new InvalidOperationException("Start a fresh offline synth for each promo take.");

                _analyzer.SetSampleRate(Rate);
                _analyzer.Reset();
                for (int i = 0; i < Warmup; i++) RenderAndAnalyze();
                // Keep the warmed-up oscillator and FFT history, but no pre-roll in the WAV.
                Synth._recordInterleaved = new float[checked(_totalImages * FramesPerImage * 2)];
            }

            public void Step(int imageIndex)
            {
                if (!Synth.IsRunning || Synth._recordInterleaved == null ||
                    imageIndex != _nextImage || imageIndex >= _totalImages)
                    throw new InvalidOperationException($"Expected promo frame {_nextImage} of {_totalImages}, got {imageIndex}.");

                RenderAndAnalyze();
                _nextImage++;
            }

            void RenderAndAnalyze()
            {
                Synth.RenderSamples(FramesPerImage);
                // Only the first warm-up frame has fewer samples than the 2,048-point FFT.
                if (!Synth.ReadLatest(_window)) Array.Clear(_window, 0, _window.Length);
                _analyzer.Process(_window, DeltaTime);
            }

            public void Save(string path)
            {
                if (_nextImage != _totalImages || Synth._recordWrite != _totalImages * FramesPerImage * 2)
                    throw new InvalidOperationException("Refusing to write an incomplete promo soundtrack.");
                Synth.EndRecordingToWav(path);
            }
        }

        /// <summary>Begins capturing rendered stereo audio in memory for synchronized video export.</summary>
        public void BeginRecording(float maxSeconds)
        {
            if (_offline) throw new InvalidOperationException("The promo clock owns this recording.");
            lock (_dspLock)
            {
                int frames = Math.Max(48000, (int)Math.Ceiling(maxSeconds * _sampleRate));
                _recordInterleaved = new float[frames * 2];
                _recordWrite = 0;
            }
        }

        /// <summary>Writes the recorded stereo audio buffer to a 16-bit PCM WAV file.</summary>
        public void EndRecordingToWav(string wavPath)
        {
            float[] data;
            int samples;
            lock (_dspLock)
            {
                data = _recordInterleaved;
                samples = _recordWrite;
                _recordInterleaved = null;
                _recordWrite = 0;
            }

            if (data == null || samples <= 0) return;
            Directory.CreateDirectory(Path.GetDirectoryName(wavPath) ?? ".");
            WritePcm16Wav(wavPath, data, samples, 2, _sampleRate);
        }
#endif

        /// <summary>Explicitly advance a standalone test synth without a hardware callback.</summary>
        public void StepDeterministic(float seconds)
        {
            if (_offline) throw new InvalidOperationException("Advance the promo clock by video frame.");
            RenderSamples(Math.Max(1, (int)Math.Round(seconds * _sampleRate)));
        }

        public bool ReadLatest(float[] destination)
        {
            if (!_running) return false;
            if (_offline) return _ring.TryReadLatest(destination);

            // Only live instances may fill a missing hardware callback from wall time.
#if UNITY_5_3_OR_NEWER
            if (_audioSource != null && _audioSource.isPlaying && _driver != null && _driver.RecentlyPumped)
            {
                _lastClock = NowSeconds();
                return _ring.TryReadLatest(destination);
            }
#endif
            double now = NowSeconds();
            double elapsed = Math.Max(0.0, Math.Min(0.1, now - _lastClock));
            _lastClock = now;
            if (elapsed > 0.0005) StepDeterministic((float)elapsed);
            return _ring.TryReadLatest(destination);
        }

        internal void RenderStereo(float[] data, int length, int channels)
        {
            if (_offline || !_running || channels < 1 || length <= 0) return;
            RenderSamples(length / channels, data, channels);
        }

        void RenderSamples(int frames, float[] data = null, int channels = 2)
        {
            float gain = _volume;
            int buffered = 0;
            float invSr = 1f / _sampleRate;
            float twoPi = Mathf.PI * 2f;

            lock (_dspLock)
            {
                double stepsPerSample = (_bpm / 60.0) * 4.0 * invSr; // 16th-note resolution
                int[] scale = Scales[_scaleIndex];

                // Target pitch for continuous Air Harp (quantized softly to scale notes).
                float scalePos = _harpPitch01 * (scale.Length - 1);
                int idxLow = CoreMath.Clamp((int)Math.Floor(scalePos), 0, scale.Length - 1);
                float targetHarpFreq = MidiToHz(scale[idxLow]);

                for (int f = 0; f < frames; f++)
                {
                    // 1. 16-step beat generator
                    if (_beatEnabled)
                    {
                        _stepPhase += stepsPerSample;
                        if (_stepPhase >= 1.0)
                        {
                            _stepPhase -= 1.0;
                            int step = _currentStep;
                            ushort mask = (ushort)(1 << step);
                            if ((KickPatterns[_grooveIndex] & mask) != 0) TriggerKick(0.95f);
                            if ((SnarePatterns[_grooveIndex] & mask) != 0) TriggerSnare(0.82f);
                            if ((HatPatterns[_grooveIndex] & mask) != 0) TriggerHat((step & 1) == 0 ? 0.52f : 0.34f);
                            if ((BassPatterns[_grooveIndex] & mask) != 0)
                            {
                                int deg = BassDegrees[step % BassDegrees.Length] % scale.Length;
                                _bassFreq = MidiToHz(scale[deg] - 24);
                                _bassEnv = 0.78f;
                            }

                            _currentStep = (step + 1) & 15;
                        }
                    }

                    // 2. Drum synthesis
                    float drum = 0f;
                    if (_kickEnv > 0.0005f)
                    {
                        float kFreq = 46f + 120f * _kickEnv * _kickEnv;
                        _kickPhase += twoPi * kFreq * invSr;
                        if (_kickPhase > twoPi) _kickPhase -= twoPi;
                        drum += Mathf.Sin(_kickPhase) * _kickEnv * 0.85f;
                        _kickEnv *= 1f - 9.5f * invSr;
                    }

                    if (_snareEnv > 0.0005f)
                    {
                        _snareTonePhase += twoPi * (195f + 45f * _snareEnv) * invSr;
                        if (_snareTonePhase > twoPi) _snareTonePhase -= twoPi;
                        float n = NextNoise();
                        drum += (Mathf.Sin(_snareTonePhase) * 0.38f + n * 0.62f) * _snareEnv * 0.58f;
                        _snareEnv *= 1f - 18f * invSr;
                    }

                    if (_hatEnv > 0.0005f)
                    {
                        float n = NextNoise();
                        _hatLp += (n - _hatLp) * 0.25f;
                        float hp = n - _hatLp;
                        drum += hp * _hatEnv * 0.32f;
                        _hatEnv *= 1f - 52f * invSr;
                    }

                    if (_clapEnv > 0.0005f)
                    {
                        _clapTime += invSr;
                        float burst = _clapTime < 0.028f ? (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(_clapTime * 420f))) : 1f;
                        drum += NextNoise() * _clapEnv * burst * 0.48f;
                        _clapEnv *= 1f - 15f * invSr;
                    }

                    // 3. Sub / Acid bass voice
                    float bass = 0f;
                    if (_bassEnv > 0.0005f)
                    {
                        _bassPhase += _bassFreq * invSr;
                        if (_bassPhase >= 1f) _bassPhase -= 1f;
                        float saw = (_bassPhase * 2f - 1f) * 0.55f + Mathf.Sin(_bassPhase * twoPi) * 0.65f;
                        float cut = 0.04f + _bassEnv * 0.16f;
                        _bassLp += (saw - _bassLp) * cut;
                        bass = _bassLp * _bassEnv * 0.55f;
                        _bassEnv *= 1f - 8.5f * invSr;
                    }

                    // 4. Polyphonic pad & shimmer chord voices
                    float synthL = 0f;
                    float synthR = 0f;
                    for (int v = 0; v < MaxVoices; v++)
                    {
                        ref SynthVoice voice = ref _voices[v];
                        if (!voice.Active) continue;

                        voice.PhaseA += voice.Freq * invSr;
                        if (voice.PhaseA >= 1f) voice.PhaseA -= 1f;
                        voice.PhaseB += voice.Freq * 1.0055f * invSr;
                        if (voice.PhaseB >= 1f) voice.PhaseB -= 1f;

                        float raw;
                        if (voice.Shimmer)
                        {
                            voice.ModPhase += voice.Freq * 2f * invSr;
                            if (voice.ModPhase >= 1f) voice.ModPhase -= 1f;
                            float fm = Mathf.Sin(voice.ModPhase * twoPi) * (1.2f * voice.Env);
                            raw = Mathf.Sin(voice.PhaseA * twoPi + fm) * 0.65f
                                + Mathf.Sin(voice.PhaseB * twoPi) * 0.35f;
                        }
                        else
                        {
                            float sawA = voice.PhaseA * 2f - 1f;
                            float sawB = voice.PhaseB * 2f - 1f;
                            raw = (sawA + sawB) * 0.4f + Mathf.Sin(voice.PhaseA * twoPi) * 0.35f;
                        }

                        voice.FilterState += (raw - voice.FilterState) * voice.Cutoff;
                        float s = voice.FilterState * voice.Env * voice.Velocity * 0.28f;
                        synthL += s * (1f - voice.Pan * 0.4f);
                        synthR += s * (0.6f + voice.Pan * 0.4f);

                        voice.Env *= 1f - voice.Decay * invSr;
                        if (voice.Env < 0.0008f) voice.Active = false;
                    }

                    // 5. Continuous Air Harp (Dr. Strange pinch-hold magic)
                    float targetHarpEnv = _harpActive ? 0.55f : 0f;
                    _harpEnv += (targetHarpEnv - _harpEnv) * (1f - Mathf.Exp(-(_harpActive ? 18f : 7f) * invSr));
                    if (_harpEnv > 0.001f)
                    {
                        _harpCurrentFreq += (targetHarpFreq - _harpCurrentFreq) * (1f - Mathf.Exp(-24f * invSr));
                        _harpPhaseA += _harpCurrentFreq * invSr;
                        if (_harpPhaseA >= 1f) _harpPhaseA -= 1f;
                        _harpPhaseB += _harpCurrentFreq * 2.003f * invSr;
                        if (_harpPhaseB >= 1f) _harpPhaseB -= 1f;
                        float tone = Mathf.Sin(_harpPhaseA * twoPi + Mathf.Sin(_harpPhaseB * twoPi) * (0.5f + _harpFilter01 * 1.4f)) * 0.65f
                                   + (_harpPhaseA * 2f - 1f) * 0.25f;
                        float cut = 0.08f + _harpFilter01 * 0.45f;
                        _harpLp += (tone - _harpLp) * cut;
                        float hs = _harpLp * _harpEnv * 0.45f;
                        synthL += hs * 0.9f;
                        synthR += hs * 1.1f;
                    }

                    // 6. Stereo ping-pong delay tail on melodic voices
                    float dL = _delayL[_delayPos];
                    float dR = _delayR[_delayPos];
                    _delayL[_delayPos] = synthL + dR * 0.36f;
                    _delayR[_delayPos] = synthR + dL * 0.36f;
                    _delayPos++;
                    if (_delayPos >= DelaySamples) _delayPos = 0;

                    float outL = SoftClip(drum + bass + synthL + dL * 0.35f);
                    float outR = SoftClip(drum + bass + synthR + dR * 0.35f);

                    float mono = (outL + outR) * 0.5f;
                    if (data != null)
                    {
                        int idx = f * channels;
                        data[idx] += (channels == 1 ? mono : outL) * gain;
                        if (channels > 1) data[idx + 1] += outR * gain;
                        for (int c = 2; c < channels; c++) data[idx + c] += mono * gain;
                    }

                    // Write exactly the samples rendered, including a short final block.
                    _monoScratch[buffered++] = mono;
                    if (buffered == _monoScratch.Length)
                    {
                        _ring.Write(_monoScratch);
                        buffered = 0;
                    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    if (_recordInterleaved != null && _recordWrite + 2 <= _recordInterleaved.Length)
                    {
                        _recordInterleaved[_recordWrite++] = outL;
                        _recordInterleaved[_recordWrite++] = outR;
                    }
#endif
                }
                if (buffered > 0) _ring.Write(_monoScratch, 0, buffered);
            }
        }

        void TriggerKick(float velocity)
        {
            _kickEnv = Mathf.Max(_kickEnv, velocity);
            _kickPhase = 0f;
        }

        void TriggerSnare(float velocity)
        {
            _snareEnv = Mathf.Max(_snareEnv, velocity);
            _snareTonePhase = 0f;
        }

        void TriggerHat(float velocity)
        {
            _hatEnv = Mathf.Max(_hatEnv, velocity);
        }

        void TriggerClap(float velocity)
        {
            _clapEnv = Mathf.Max(_clapEnv, velocity);
            _clapTime = 0f;
        }

        void TriggerScaleChord(int baseDegree, float velocity, bool shimmer)
        {
            int[] scale = Scales[_scaleIndex];
            // Three-note lush triad/open voicing in the active scale.
            int[] offsets = shimmer ? new[] { 0, 2, 5 } : new[] { 0, 2, 4 };
            for (int i = 0; i < offsets.Length; i++)
            {
                int deg = (baseDegree + offsets[i]) % scale.Length;
                int octaveBoost = (baseDegree + offsets[i]) >= scale.Length ? 12 : 0;
                float hz = MidiToHz(scale[deg] + octaveBoost);
                SpawnVoice(hz, velocity * (i == 0 ? 0.9f : 0.65f), shimmer, i / 2f);
            }
        }

        void SpawnVoice(float freq, float velocity, bool shimmer, float pan)
        {
            ref SynthVoice v = ref _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % MaxVoices;
            v.Active = true;
            v.Freq = freq;
            v.PhaseA = 0f;
            v.PhaseB = 0.25f;
            v.ModPhase = 0f;
            v.Env = 1f;
            v.Decay = shimmer ? 2.4f : 1.8f;
            v.Velocity = velocity;
            v.FilterState = 0f;
            v.Cutoff = shimmer ? 0.32f : 0.14f;
            v.Pan = pan;
            v.Shimmer = shimmer;
        }

        float NextNoise()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 7;
            _rng ^= _rng << 17;
            return ((_rng & 0xFFFFFFUL) / (float)0xFFFFFFUL) * 2f - 1f;
        }

        static float MidiToHz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        static float SoftClip(float x)
        {
            if (x > 1.5f) return 1f;
            if (x < -1.5f) return -1f;
            return x - (x * x * x) * (4f / 27f);
        }

        static double NowSeconds() => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        static void WritePcm16Wav(string path, float[] interleaved, int sampleCount, int channels, int sampleRate)
        {
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);
            int dataBytes = sampleCount * 2;
            bw.Write(new[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + dataBytes);
            bw.Write(new[] { 'W', 'A', 'V', 'E' });
            bw.Write(new[] { 'f', 'm', 't', ' ' });
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)channels);
            bw.Write(sampleRate);
            bw.Write(sampleRate * channels * 2);
            bw.Write((short)(channels * 2));
            bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' });
            bw.Write(dataBytes);
            for (int i = 0; i < sampleCount; i++)
            {
                float s = CoreMath.Clamp(interleaved[i], -1f, 1f);
                bw.Write((short)Math.Round(s * 32767f));
            }
        }
#endif
    }

#if UNITY_5_3_OR_NEWER
    /// <summary>Audio-thread bridge for <see cref="ArcaneSynthInput"/>.</summary>
    sealed class ArcaneSynthDriver : MonoBehaviour
    {
        ArcaneSynthInput _synth;
        volatile int _pumps;
        int _lastSeen;
        float _staleTimer;

        public bool RecentlyPumped => _staleTimer < 0.25f && _pumps > 0;

        public void Bind(ArcaneSynthInput synth) => _synth = synth;

        void Update()
        {
            int p = _pumps;
            if (p != _lastSeen)
            {
                _lastSeen = p;
                _staleTimer = 0f;
            }
            else
            {
                _staleTimer += Time.unscaledDeltaTime;
            }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (_synth == null || !_synth.IsRunning) return;
            _synth.RenderStereo(data, data.Length, channels);
            _pumps++;
        }
    }
#endif
}
