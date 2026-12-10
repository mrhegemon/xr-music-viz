using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Turns a mono window of audio into log-spaced band levels, loudness, onsets and a waveform.
    /// All smoothing state is private: <see cref="Features"/> is rewritten from it every frame, so callers
    /// may scale the features. Levels adapt separately for lows, mids and highs, so quiet treble still moves.
    /// Onsets are measured over a fixed time hop, not per frame, so they behave the same at 30 and 120 Hz.
    /// Allocation-free per frame.
    /// </summary>
    public sealed class SpectrumAnalyzer
    {
        public const int DefaultWaveformSamples = 128;

        const float PowerFloorDb = -120f;
        const float FixedCeilingDb = -12f;
        const float HopSeconds = 0.022f;
        const float RangeDb = 36f;
        const float Contrast = 1.35f;
        const float RangeLinkDb = 24f;
        const float FluxGain = 2.5f;
        const float SilenceDb = -58f;
        const float LoudSpanMinDb = 12f;
        const float LoudSpanMaxDb = 28f;
        const float HitDecaySeconds = 0.18f;
        const int Snapshots = 12;

        readonly Fft _fft;
        readonly float[] _window;
        readonly float[] _re;
        readonly float[] _im;
        readonly float[] _power;      // amplitude squared per bin, bins 0 .. N/2 - 1
        readonly float[] _bandDb;
        readonly float[] _smoothed;
        readonly float[] _peaks;
        readonly int[] _bandFirstBin;
        readonly int[] _bandLastBin;
        readonly float[] _bandCentreBin;   // for bands narrower than a bin, else -1

        // Ring of recent spectra, so differences can be taken a fixed time apart.
        readonly float[][] _logHistory = new float[Snapshots][];
        readonly float[][] _levelHistory = new float[Snapshots][];
        readonly float[] _historyTime = new float[Snapshots];
        int _historyNext;
        int _historyCount;

        // MinEnergy is the smallest onset worth a beat. A held chord ripples by about 0.03 to 0.07 in the bass and
        // mid ranges at some frame rates, a kick or snare by 0.5 or more, so those two sit well above the ripple;
        // treble onsets are weaker and need less (measured on the seven bundled tracks at 30 to 120 fps).
        readonly BeatDetector _bassBeat = new BeatDetector { Threshold = 2.0f, MinIntervalSeconds = 0.32f, MinEnergy = 0.1f, HistorySeconds = 1.2f };
        readonly BeatDetector _midBeat = new BeatDetector { Threshold = 2.0f, MinIntervalSeconds = 0.32f, MinEnergy = 0.1f, HistorySeconds = 1.2f };
        readonly BeatDetector _trebleBeat = new BeatDetector { Threshold = 2.0f, MinIntervalSeconds = 0.32f, MinEnergy = 0.05f, HistorySeconds = 1.2f };

        readonly float[] _ceilingDb = new float[3];
        readonly float _requestedMinHz;
        readonly float _requestedMaxHz;
        float _minHz;
        float _maxHz;
        int _bassBins;
        int _midFirstBin;
        int _trebleFirstBin;
        int _trebleLastBin;
        int _bassBandEnd;
        int _midBandEnd;
        float _loudPeakDb = -30f;
        float _loudFloorDb = -50f;
        float _loudness;
        float _rms;
        float _centroid;
        float _energy;
        float _pulse;
        float _bassHit;
        float _midHit;
        float _trebleHit;
        float _silentFor;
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
            _smoothed = new float[bandCount];
            _peaks = new float[bandCount];
            _bandFirstBin = new int[bandCount];
            _bandLastBin = new int[bandCount];
            _bandCentreBin = new float[bandCount];
            for (int i = 0; i < Snapshots; i++)
            {
                _logHistory[i] = new float[fftSize / 2];
                _levelHistory[i] = new float[bandCount];
            }

            Features = new AudioFeatures(bandCount, waveformSamples);
            _requestedMinHz = minHz;
            _requestedMaxHz = maxHz;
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
        public float AttackSeconds { get; set; } = 0.03f;
        public float ReleaseSeconds { get; set; } = 0.22f;
        public float PeakFallPerSecond { get; set; } = 0.8f;
        public float CeilingFallDbPerSecond { get; set; } = 6f;
        public float BassCutoffHz { get; set; } = 130f;
        public float PulseDecayPerSecond { get; set; } = 4f;

        /// <summary>
        /// Blends each band's mean toward its peak bin (0 = pure mean, 1 = pure peak).
        /// Mirrors third-octave peak-influence knobs without copying reference code.
        /// </summary>
        public float BandPeakInfluence { get; set; } = 0.35f;

        /// <summary>Minimum rise in normalized band level within one hop to mark <see cref="AudioFeatures.BandBeats"/>.</summary>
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
                _bandCentreBin[b] = -1f;
                if (hi - lo < binHz * 1.5)
                {
                    // Narrow bands at the bottom of the range would share bins and move as clumps:
                    // read the spectrum between bins at the band's own centre instead.
                    double centre = Math.Sqrt(lo * hi) / binHz;
                    _bandCentreBin[b] = (float)Math.Max(1.0, Math.Min(maxBin - 1, centre));
                    first = last = (int)Math.Round(centre);
                }
                else if (last < first)
                {
                    first = last = (int)Math.Round(Math.Sqrt(lo * hi) / binHz);
                }
                _bandFirstBin[b] = CoreMath.Clamp(first, 1, maxBin);
                _bandLastBin[b] = CoreMath.Clamp(last, _bandFirstBin[b], maxBin);
            }

            _bassBins = CoreMath.Clamp((int)Math.Ceiling(BassCutoffHz / binHz), 2, maxBin);
            _midFirstBin = CoreMath.Clamp((int)Math.Ceiling(250f / binHz), _bassBins, maxBin);
            _trebleFirstBin = CoreMath.Clamp((int)Math.Ceiling(2000f / binHz), _midFirstBin, maxBin);
            _trebleLastBin = CoreMath.Clamp((int)Math.Ceiling(Math.Min(12000f, _maxHz) / binHz), _trebleFirstBin, maxBin);
            _bassBandEnd = Math.Max(1, FirstBandAtOrAbove(250f));
            _midBandEnd = Math.Max(_bassBandEnd + 1, FirstBandAtOrAbove(2000f));
            Reset();
        }

        /// <summary>Forgets everything heard so far. Call when switching to a different source.</summary>
        public void Reset()
        {
            Array.Clear(_smoothed, 0, _smoothed.Length);
            Array.Clear(_peaks, 0, _peaks.Length);
            _historyNext = 0;
            _historyCount = 0;
            _bassBeat.Reset();
            _midBeat.Reset();
            _trebleBeat.Reset();
            _ceilingDb[0] = -34f;
            _ceilingDb[1] = -40f;
            _ceilingDb[2] = -50f;
            _loudPeakDb = -30f;
            _loudFloorDb = -50f;
            _loudness = _rms = _centroid = _energy = 0f;
            _pulse = _bassHit = _midHit = _trebleHit = 0f;
            _silentFor = 0f;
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

            float rms = (float)Math.Sqrt(sumSquares / mono.Length);
            float rmsDb = 20f * (float)Math.Log10(rms + 1e-9f);
            _silentFor = rmsDb < SilenceDb ? _silentFor + dt : 0f;

            ComputeBandDb();
            UpdateCeilings(dt);

            int then = SnapshotBefore(_time - HopSeconds);
            int now = _historyNext;
            float[] level = _levelHistory[now];
            float flux = 0f;
            for (int b = 0; b < _bandDb.Length; b++)
            {
                float ceiling = AutoGain ? CeilingForBand(b) : FixedCeilingDb;
                float range = AutoGain ? RangeDb : FixedCeilingDb - FloorDb;
                float normalized = _bandDb[b] <= FloorDb
                    ? 0f
                    : (float)Math.Pow(CoreMath.Clamp01((_bandDb[b] - (ceiling - range)) / range), Contrast);
                level[b] = normalized;

                float current = _smoothed[b];
                float tau = normalized > current ? AttackSeconds : ReleaseSeconds;
                current += (normalized - current) * CoreMath.SmoothingFactor(dt, tau);
                _smoothed[b] = current;
                _peaks[b] = Math.Max(current, _peaks[b] - PeakFallPerSecond * dt);
                Features.Bands[b] = current;
                Features.Peaks[b] = _peaks[b];

                float rise = then >= 0 ? normalized - _levelHistory[then][b] : 0f;
                Features.BandBeats[b] = rise >= BandBeatRise;
                if (rise > 0f) flux += rise;
            }
            Features.Flux = CoreMath.Clamp01(flux / _bandDb.Length * FluxGain);

            float[] log = _logHistory[now];
            for (int k = 1; k <= _trebleLastBin; k++)
            {
                log[k] = (float)Math.Log(1.0 + 1000.0 * Math.Sqrt(_power[k]));
            }

            bool audible = rmsDb > SilenceDb;
            // Gate the input, not the answer: a beat found in audio too quiet to count must not start the
            // refractory period that would hide the first audible one after it.
            bool beat = _bassBeat.Update(audible ? Onset(now, then, 1, _bassBins) : 0f, dt, out float strength);
            bool midBeat = _midBeat.Update(audible ? Onset(now, then, _midFirstBin, _trebleFirstBin) : 0f, dt, out float midStrength);
            bool trebleBeat = _trebleBeat.Update(audible ? Onset(now, then, _trebleFirstBin, _trebleLastBin) : 0f, dt, out float trebleStrength);

            _historyTime[now] = _time;
            _historyNext = (_historyNext + 1) % Snapshots;
            if (_historyCount < Snapshots) _historyCount++;

            float loudnessTarget = 0f;
            // Measured between a slowly falling peak and a slowly rising floor, so a mastered track
            // that sits near full scale still has quiet and loud moments.
            _loudPeakDb = Math.Max(-30f, Math.Max(rmsDb, _loudPeakDb - 2.5f * dt));
            if (rmsDb > FloorDb)
            {
                _loudFloorDb = rmsDb < _loudFloorDb
                    ? Follow(_loudFloorDb, rmsDb, dt, 0.4f, 0.4f)
                    : Math.Min(rmsDb, _loudFloorDb + 1.5f * dt);
                float span = Math.Max(LoudSpanMinDb, Math.Min(LoudSpanMaxDb, _loudPeakDb - _loudFloorDb));
                loudnessTarget = CoreMath.Clamp01((rmsDb - (_loudPeakDb - span)) / span);
            }
            _loudness = Follow(_loudness, loudnessTarget, dt, 0.04f, 0.28f);
            _rms = Follow(_rms, CoreMath.Clamp01(rms * 2.5f), dt, 0.02f, 0.15f);
            _centroid = Follow(_centroid, ComputeCentroid(), dt, 0.08f, 0.08f);
            _energy = Follow(_energy, _loudness, dt, 2.5f, 2.5f);

            float hitDecay = (float)Math.Exp(-dt / HitDecaySeconds);
            _bassHit = Math.Max(_bassHit * hitDecay, beat ? 0.55f + 0.45f * strength : 0f);
            _midHit = Math.Max(_midHit * hitDecay, midBeat ? 0.55f + 0.45f * midStrength : 0f);
            _trebleHit = Math.Max(_trebleHit * hitDecay, trebleBeat ? 0.55f + 0.45f * trebleStrength : 0f);
            _pulse = Math.Max(0f, _pulse - PulseDecayPerSecond * dt);
            if (beat) _pulse = Math.Max(_pulse, 0.4f + 0.6f * strength);

            Features.Loudness = _loudness;
            Features.Rms = _rms;
            Features.Bass = Average(_smoothed, 0, _bassBandEnd);
            Features.Mid = Average(_smoothed, _bassBandEnd, _midBandEnd);
            Features.Treble = Average(_smoothed, _midBandEnd, Features.BandCount);
            Features.Centroid = _centroid;
            Features.Energy = _energy;
            Features.Silent = _silentFor > 0.7f;
            Features.Beat = beat;
            Features.MidBeat = midBeat;
            Features.TrebleBeat = trebleBeat;
            Features.BeatStrength = beat ? strength : 0f;
            Features.Pulse = _pulse;
            Features.BassHit = _bassHit;
            Features.MidHit = _midHit;
            Features.TrebleHit = _trebleHit;
            Features.Time = _time;
        }

        void ComputeBandDb()
        {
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
                float centre = _bandCentreBin[b];
                if (centre >= 0f)
                {
                    int k0 = (int)centre;
                    blended = CoreMath.Lerp(_power[k0], _power[Math.Min(k0 + 1, _power.Length - 1)], centre - k0);
                }
                float db = blended > 0f ? 10f * (float)Math.Log10(blended) : PowerFloorDb;
                _bandDb[b] = Math.Max(db, PowerFloorDb);
            }
        }

        // One ceiling each for lows, mids and highs: follow the loudest band up at once, release slowly.
        void UpdateCeilings(float dt)
        {
            float fall = CeilingFallDbPerSecond * dt;
            float top = float.NegativeInfinity;
            for (int r = 0; r < 3; r++)
            {
                int start = r == 0 ? 0 : r == 1 ? _bassBandEnd : _midBandEnd;
                int end = r == 0 ? _bassBandEnd : r == 1 ? _midBandEnd : _bandDb.Length;
                float max = float.NegativeInfinity;
                for (int b = start; b < end && b < _bandDb.Length; b++) max = Math.Max(max, _bandDb[b]);
                float minimum = r == 0 ? -34f : r == 1 ? -40f : -50f;
                float target = Math.Max(minimum, max);
                _ceilingDb[r] = target > _ceilingDb[r] ? target : Math.Max(target, _ceilingDb[r] - fall);
                top = Math.Max(top, _ceilingDb[r]);
            }

            // A range with nothing in it must not turn its noise floor into a full-scale signal.
            for (int r = 0; r < 3; r++) _ceilingDb[r] = Math.Max(_ceilingDb[r], top - RangeLinkDb);
        }

        // A louder neighbouring range shades into this one, so there is no step at the range edges and
        // a band is never boosted past its own range's ceiling.
        float CeilingForBand(int band)
        {
            const float ShadeDbPerBand = 3.5f;
            float ceiling = float.NegativeInfinity;
            for (int r = 0; r < 3; r++)
            {
                int start = r == 0 ? 0 : r == 1 ? _bassBandEnd : _midBandEnd;
                int end = r == 0 ? _bassBandEnd : r == 1 ? _midBandEnd : _bandDb.Length;
                int distance = band < start ? start - band : band >= end ? band - end + 1 : 0;
                ceiling = Math.Max(ceiling, _ceilingDb[r] - ShadeDbPerBand * distance);
            }

            return ceiling;
        }

        int SnapshotBefore(float time)
        {
            for (int back = 1; back <= _historyCount; back++)
            {
                int slot = (_historyNext - back + Snapshots) % Snapshots;
                if (_historyTime[slot] <= time + 1e-4f || back == _historyCount || back == Snapshots - 1) return slot;
            }

            return -1;
        }

        float Onset(int now, int then, int firstBin, int endBin)
        {
            if (then < 0 || endBin <= firstBin) return 0f;
            float[] a = _logHistory[now];
            float[] b = _logHistory[then];
            float sum = 0f;
            for (int k = firstBin; k < endBin; k++)
            {
                float d = a[k] - b[k];
                if (d > 0f) sum += d;
            }

            return sum / (endBin - firstBin);
        }

        // Half the window, starting at the first rising zero crossing, each point the mean of its slice.
        void FillWaveform(float[] mono)
        {
            float[] wave = Features.Waveform;
            int span = mono.Length / 2;
            int start = 0;
            for (int i = 1; i < span; i++)
            {
                if (mono[i - 1] <= 0f && mono[i] > 0f)
                {
                    start = i;
                    break;
                }
            }

            float step = span / (float)wave.Length;
            for (int i = 0; i < wave.Length; i++)
            {
                int from = start + (int)(i * step);
                int to = Math.Min(mono.Length, Math.Max(from + 1, start + (int)((i + 1) * step)));
                float sum = 0f;
                for (int s = from; s < to; s++) sum += mono[s];
                wave[i] = sum / (to - from);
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

            if (total <= 1e-9) return 0f;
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

        static float Follow(float current, float target, float dt, float attack, float release)
        {
            return current + (target - current) * CoreMath.SmoothingFactor(dt, target > current ? attack : release);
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
