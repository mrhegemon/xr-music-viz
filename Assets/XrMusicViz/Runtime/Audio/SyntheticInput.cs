using System;
using System.Diagnostics;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Deterministic demo signal (kick, hats, detuned pad and a sweeping tone). Used when no microphone is
    /// available, in the editor, and in tests. Samples are rendered analytically for any time, so output is repeatable.
    /// </summary>
    public sealed class SyntheticInput : IAudioInput
    {
        public const double Bpm = 120.0;

        static readonly double[] Partials = { 110.0, 165.0, 220.0, 277.18 };

        readonly int _sampleRate;
        readonly Func<double> _clock;
        double _startSeconds;
        bool _running;

        /// <param name="clock">Seconds clock. Defaults to a monotonic stopwatch; tests can inject their own.</param>
        public SyntheticInput(int sampleRate = 48000, Func<double> clock = null)
        {
            _sampleRate = sampleRate;
            _clock = clock ?? (() => StopwatchSeconds());
        }

        public string DisplayName => "Demo signal";
        public bool IsAvailable => true;
        public bool IsRunning => _running;
        public int SampleRate => _sampleRate;

        public void Start()
        {
            _startSeconds = _clock();
            _running = true;
        }

        public void Stop()
        {
            _running = false;
        }

        public bool ReadLatest(float[] destination)
        {
            if (!_running) return false;
            // The +0.5 s offset keeps the first windows at non-negative time.
            Render(destination, _clock() - _startSeconds + 0.5);
            return true;
        }

        /// <summary>Renders destination.Length samples that end at endTimeSeconds.</summary>
        public void Render(float[] destination, double endTimeSeconds)
        {
            double step = 1.0 / _sampleRate;
            int n = destination.Length;
            for (int i = 0; i < n; i++)
            {
                double t = endTimeSeconds - (n - 1 - i) * step;
                long index = (long)Math.Round(t * _sampleRate);
                double value = Sample(t, index);
                destination[i] = (float)Math.Max(-1.0, Math.Min(1.0, value));
            }
        }

        static double Sample(double t, long index)
        {
            double beat = 60.0 / Bpm;

            // Kick on every beat: a decaying low sine.
            double kickT = Mod(t, beat);
            double kick = Math.Sin(2.0 * Math.PI * 50.0 * kickT) * Math.Exp(-kickT * 9.0) * 0.9;

            // Hi-hat on the off-beat: decaying noise.
            double hatT = Mod(t + beat * 0.5, beat);
            double hat = Noise(index) * Math.Exp(-hatT * 60.0) * 0.25;

            // Detuned pad (A2, E3, A3, C#4) with a slow swell.
            double pad = 0.0;
            for (int p = 0; p < Partials.Length; p++)
            {
                pad += Math.Sin(2.0 * Math.PI * Partials[p] * t) * (0.12 / (p + 1));
            }
            pad *= 0.6 + 0.4 * Math.Sin(2.0 * Math.PI * 0.05 * t);

            // A tone that sweeps through the mids so the spectrum visibly moves.
            double sweepHz = 500.0 + 350.0 * Math.Sin(2.0 * Math.PI * 0.1 * t);
            double sweep = Math.Sin(2.0 * Math.PI * sweepHz * t) * 0.05;

            return kick + hat + pad + sweep;
        }

        static double Mod(double value, double modulus)
        {
            double r = value % modulus;
            return r < 0 ? r + modulus : r;
        }

        static double Noise(long index)
        {
            ulong x = unchecked((ulong)index * 0x9E3779B97F4A7C15UL);
            x ^= x >> 31;
            x = unchecked(x * 0xBF58476D1CE4E5B9UL);
            x ^= x >> 29;
            return (x & 0xFFFFFFUL) / (double)0xFFFFFFUL * 2.0 - 1.0;
        }

        static double StopwatchSeconds()
        {
            return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        }
    }
}
