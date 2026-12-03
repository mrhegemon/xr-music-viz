using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Turns a mono window of audio into smoothed, log-spaced band levels plus loudness, onset (flux),
    /// bass/mid/treble, multi-range beats, spectral centroid and a downsampled waveform.
    /// Allocation-free per frame.
    /// </summary>
    public sealed class SpectrumAnalyzer
    {
        public const int DefaultWaveformSamples = 128;

        const float PowerFloorDb = -120f;
        const float FixedCeilingDb = -12f;
        const float FluxGain = 4f;

        readonly Fft _fft;
        readonly float[] _window;
        readonly float[] _re;
        readonly float[] _im;
        readonly float[] _power;      // amplitude squared per bin, bins 0 .. N/2 - 1
        readonly float[] _bandDb;
        readonly float[] _previousBands;
        readonly float[] _rawBandMeans;
        readonly int[] _bandFirstBin;
        readonly int[] _bandLastBin;
        readonly BeatDetector _bassBeat = new BeatDetector();
        readonly BeatDetector _midBeat = new BeatDetector();
        readonly BeatDetector _trebleBeat = new BeatDetector();

        readonly float _requestedMinHz;
        readonly float _requestedMaxHz;
        float _minHz;
        float _maxHz;
        int _bassBins;
        int _bassBandEnd;
        int _midBandEnd;
        float _ceilingDb = -36f;
        float _loudness;
        float _pulse;
        float _time;

        public SpectrumAnalyzer(int sampleRate, int fftSize = 2048, int bandCount = 48, float minHz = 40f, float maxHz = 16000f,
            int waveformSamples = DefaultWaveformSamples)
        {
            if (bandCount < 3) throw new ArgumentOutOfRangeException(nameof(bandCount));
            if (waveformSamples < 8) throw new ArgumentOutOfRangeException(nameof(waveformSamples));
            _fft = new Fft(fftSize);
            _window = HannWindow(fftSize);
            _re = new float[fftSize];
            _im = new float[fftSize];
            _power = new float[fftSize / 2];
            _bandDb = new float[bandCount];
            _previousBands = new float[bandCount];
            _rawBandMeans = new float[bandCount];
            _bandFirstBin = new int[bandCount];
            _bandLastBin = new int[bandCount];
            Features = new AudioFeatures(bandCount, waveformSamples);
            _requestedMinHz = minHz;
            _requestedMaxHz = maxHz;
            _midBeat.Threshold = 1.55f;
            _trebleBeat.Threshold = 1.65f;
            _midBeat.MinIntervalSeconds = 0.14f;
            _trebleBeat.MinIntervalSeconds = 0.12f;
            SetSampleRate(sampleRate);
        }

        public AudioFeatures Features { get; }
        public int FftSize => _fft.Size;
        public int BandCount => Features.BandCount;
        public int SampleRate { get; private set; }
        /// <summary>Lowest band edge in use: the requested minimum, raised to one FFT bin if needed.</summary>
        public float MinHz => _minHz;

        /// <summary>Highest band edge in use: the requested maximum, capped at 49% of the sample rate.</summary>
        public float MaxHz => _maxHz;

        // Tuning. Safe to change at runtime.
        public bool AutoGain { get; set; } = true;
        public float FloorDb { get; set; } = -72f;
        public float MinCeilingDb { get; set; } = -36f;
        public float AttackSeconds { get; set; } = 0.035f;
        public float ReleaseSeconds { get; set; } = 0.30f;
        public float PeakFallPerSecond { get; set; } = 0.8f;
        public float CeilingFallDbPerSecond { get; set; } = 8f;
        public float BassCutoffHz { get; set; } = 150f;
        public float PulseDecayPerSecond { get; set; } = 4f;

        /// <summary>
        /// Blends each band's mean toward its peak bin (0 = pure mean, 1 = pure peak).
        /// Mirrors third-octave peak-influence knobs without copying reference code.
        /// </summary>
        public float BandPeakInfluence { get; set; } = 0.35f;

        /// <summary>Minimum rise in normalized band level to mark <see cref="AudioFeatures.BandBeats"/>.</summary>
        public float BandBeatRise { get; set; } = 0.12f;

        /// <summary>Recomputes the band layout for a new sample rate. Cheap; call whenever the source changes.</summary>
        public void SetSampleRate(int sampleRate)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            if (sampleRate == SampleRate) return;
            SampleRate = sampleRate;

            float binHz = sampleRate / (float)_fft.Size;
            _minHz = Math.Max(_requestedMinHz, binHz);
            _maxHz = Math.Min(_requestedMaxHz, 0.49f * sampleRate);

            int bands = BandCount;
            int maxBin = _power.Length - 1;
            for (int b = 0; b < bands; b++)
            {
                double lo = LowerEdgeHz(b);
                double hi = LowerEdgeHz(b + 1);
                int first = (int)Math.Ceiling(lo / binHz);
                int last = (int)Math.Floor(hi / binHz);
                if (last < first)
                {
                    // Band narrower than one bin (typical at the bottom of the range): use the nearest bin.
                    first = last = (int)Math.Round(Math.Sqrt(lo * hi) / binHz);
                }
                _bandFirstBin[b] = CoreMath.Clamp(first, 1, maxBin);
                _bandLastBin[b] = CoreMath.Clamp(last, _bandFirstBin[b], maxBin);
            }

            _bassBins = (int)Math.Ceiling(BassCutoffHz / binHz);
            _bassBandEnd = FirstBandAtOrAbove(250f);
            _midBandEnd = FirstBandAtOrAbove(2000f);
        }

        /// <summary>Index of the log band that contains a frequency (clamped to the band range).</summary>
        public int BandIndexForFrequency(float hz)
        {
            if (hz <= MinHz) return 0;
            if (hz >= MaxHz) return BandCount - 1;
            double position = Math.Log(hz / MinHz) / Math.Log(MaxHz / MinHz) * BandCount;
            return CoreMath.Clamp((int)Math.Floor(position), 0, BandCount - 1);
        }

        /// <summary>Analyses one window of mono samples (length must equal FftSize) and updates <see cref="Features"/>.</summary>
        public void Process(float[] mono, float dt)
        {
            if (mono == null || mono.Length != _fft.Size)
                throw new ArgumentException("Window length must equal FftSize.", nameof(mono));

            dt = Math.Max(dt, 1e-4f);
            _time += dt;

            FillWaveform(mono);

            float sumSquares = 0f;
            for (int i = 0; i < _re.Length; i++)
            {
                float x = mono[i];
                sumSquares += x * x;
                _re[i] = x * _window[i];
                _im[i] = 0f;
            }
            _fft.Forward(_re, _im);

            // Hann coherent gain is 0.5, so amplitude = 4 |X| / N. A sine at a bin centre reads its true amplitude.
            float amplitudeScale = 4f / _fft.Size;
            amplitudeScale *= amplitudeScale;
            for (int k = 0; k < _power.Length; k++)
            {
                _power[k] = (_re[k] * _re[k] + _im[k] * _im[k]) * amplitudeScale;
            }

            float frameMaxDb = float.NegativeInfinity;
            float peakInfluence = CoreMath.Clamp01(BandPeakInfluence);
            for (int b = 0; b < _bandDb.Length; b++)
            {
                double sum = 0;
                float peak = 0f;
                int count = 0;
                for (int k = _bandFirstBin[b]; k <= _bandLastBin[b]; k++)
                {
                    float p = _power[k];
                    sum += p;
                    if (p > peak) peak = p;
                    count++;
                }
                float mean = count > 0 ? (float)(sum / count) : 0f;
                float blended = mean + (peak - mean) * peakInfluence;
                _rawBandMeans[b] = blended;
                float db = blended > 0f ? 10f * (float)Math.Log10(blended) : PowerFloorDb;
                db = Math.Max(db, PowerFloorDb);
                _bandDb[b] = db;
                if (db > frameMaxDb) frameMaxDb = db;
            }

            // Auto gain: follow the loudest band up quickly, release slowly.
            float target = Math.Max(MinCeilingDb, frameMaxDb);
            if (target > _ceilingDb) _ceilingDb = target;
            else _ceilingDb = Math.Max(target, _ceilingDb - CeilingFallDbPerSecond * dt);
            float ceiling = AutoGain ? _ceilingDb : FixedCeilingDb;
            float range = Math.Max(6f, ceiling - FloorDb);

            float fluxSum = 0f;
            for (int b = 0; b < _bandDb.Length; b++)
            {
                float normalized = CoreMath.Clamp01((_bandDb[b] - FloorDb) / range);
                float current = Features.Bands[b];
                float tau = normalized > current ? AttackSeconds : ReleaseSeconds;
                current += (normalized - current) * CoreMath.SmoothingFactor(dt, tau);
                Features.Bands[b] = current;

                float rise = current - _previousBands[b];
                Features.BandBeats[b] = rise >= BandBeatRise;
                if (rise > 0f) fluxSum += rise;
                _previousBands[b] = current;

                Features.Peaks[b] = Math.Max(current, Features.Peaks[b] - PeakFallPerSecond * dt);
            }
            Features.Flux = CoreMath.Clamp01(fluxSum / _bandDb.Length * FluxGain);

            float rms = (float)Math.Sqrt(sumSquares / mono.Length);
            Features.Rms = CoreMath.Clamp01(rms * 2.5f);
            float rmsDb = 20f * (float)Math.Log10(rms + 1e-9f);
            float loudnessTarget = CoreMath.Clamp01((rmsDb - FloorDb) / -FloorDb);
            _loudness += (loudnessTarget - _loudness)
                         * CoreMath.SmoothingFactor(dt, loudnessTarget > _loudness ? AttackSeconds : ReleaseSeconds);
            Features.Loudness = _loudness;

            Features.Bass = Average(Features.Bands, 0, _bassBandEnd);
            Features.Mid = Average(Features.Bands, _bassBandEnd, _midBandEnd);
            Features.Treble = Average(Features.Bands, _midBandEnd, Features.BandCount);
            Features.Centroid = ComputeCentroid();

            float bassEnergy = 0f;
            for (int k = 1; k < _bassBins && k < _power.Length; k++) bassEnergy += _power[k];
            bool beat = _bassBeat.Update(bassEnergy, dt, out float strength);

            float midEnergy = Average(_rawBandMeans, _bassBandEnd, _midBandEnd);
            float trebleEnergy = Average(_rawBandMeans, _midBandEnd, _rawBandMeans.Length);
            bool midBeat = _midBeat.Update(midEnergy, dt, out _);
            bool trebleBeat = _trebleBeat.Update(trebleEnergy, dt, out _);

            _pulse = Math.Max(0f, _pulse - PulseDecayPerSecond * dt);
            if (beat) _pulse = Math.Max(_pulse, strength);
            Features.Beat = beat;
            Features.MidBeat = midBeat;
            Features.TrebleBeat = trebleBeat;
            Features.BeatStrength = beat ? strength : 0f;
            Features.Pulse = _pulse;
            Features.Time = _time;
        }

        void FillWaveform(float[] mono)
        {
            float[] wave = Features.Waveform;
            int samples = wave.Length;
            float step = mono.Length / (float)samples;
            for (int i = 0; i < samples; i++)
            {
                int index = CoreMath.Clamp((int)(i * step), 0, mono.Length - 1);
                wave[i] = mono[index];
            }
        }

        float ComputeCentroid()
        {
            double weighted = 0;
            double total = 0;
            float binHz = SampleRate / (float)_fft.Size;
            for (int k = 1; k < _power.Length; k++)
            {
                float p = _power[k];
                weighted += p * (k * binHz);
                total += p;
            }

            if (total <= 1e-12) return 0f;
            double hz = weighted / total;
            double logMin = Math.Log(MinHz);
            double logMax = Math.Log(MaxHz);
            if (hz <= MinHz) return 0f;
            if (hz >= MaxHz) return 1f;
            return CoreMath.Clamp01((float)((Math.Log(hz) - logMin) / (logMax - logMin)));
        }

        double LowerEdgeHz(int band)
        {
            return MinHz * Math.Pow(MaxHz / MinHz, (double)band / BandCount);
        }

        int FirstBandAtOrAbove(float hz)
        {
            for (int b = 0; b < BandCount; b++)
            {
                if (LowerEdgeHz(b) >= hz) return b;
            }
            return BandCount;
        }

        static float Average(float[] values, int start, int end)
        {
            if (end <= start) return 0f;
            float sum = 0f;
            for (int i = start; i < end; i++) sum += values[i];
            return sum / (end - start);
        }

        static float[] HannWindow(int size)
        {
            var window = new float[size];
            for (int i = 0; i < size; i++)
            {
                window[i] = (float)(0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / size));
            }
            return window;
        }
    }
}
