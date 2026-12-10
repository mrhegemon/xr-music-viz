using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Peak picker for an onset function (positive spectral flux, or any energy). A beat fires when the value
    /// is rising and stands clear of its recent mean by a number of standard deviations, with a refractory
    /// period so one kick does not fire twice. The history is measured in seconds, so it behaves the same
    /// at 30, 72 or 120 frames per second.
    /// </summary>
    public sealed class BeatDetector
    {
        const int Capacity = 512;

        readonly float[] _values = new float[Capacity];
        readonly float[] _spans = new float[Capacity];
        int _start;
        int _count;
        double _sum;
        double _sumSquares;
        double _seconds;
        float _previous;
        float _sinceBeat = 1e6f;

        /// <summary>How many standard deviations above the recent mean a value must be.</summary>
        public float Threshold { get; set; } = 1.4f;

        /// <summary>Refractory period in seconds: no second beat within this window.</summary>
        public float MinIntervalSeconds { get; set; } = 0.18f;

        /// <summary>Values below this never count as beats (silence gate).</summary>
        public float MinEnergy { get; set; } = 1e-5f;

        /// <summary>Length of the history the threshold adapts over.</summary>
        public float HistorySeconds { get; set; } = 1.5f;

        /// <summary>
        /// Feed one frame. Returns true when a beat fires; strength is 0..1 in that case.
        /// </summary>
        public bool Update(float value, float dt, out float strength)
        {
            dt = Math.Max(dt, 1e-4f);
            _sinceBeat += dt;
            double mean = _count > 0 ? _sum / _count : 0.0;
            double variance = _count > 0 ? Math.Max(0.0, _sumSquares / _count - mean * mean) : 0.0;
            double deviation = Math.Sqrt(variance);
            double bar = mean + Threshold * deviation;

            bool beat = _seconds >= HistorySeconds * 0.4f
                        && value > MinEnergy
                        && value > bar
                        && value > mean * 1.25
                        && value >= _previous
                        && _sinceBeat >= MinIntervalSeconds;

            strength = 0f;
            if (beat)
            {
                double headroom = (value - bar) / (3.0 * deviation + 0.25 * mean + 1e-9);
                strength = CoreMath.Clamp01(0.35f + (float)headroom * 0.65f);
                _sinceBeat = 0f;
            }

            Push(value, dt);
            _previous = value;
            return beat;
        }

        public void Reset()
        {
            _start = 0;
            _count = 0;
            _sum = 0;
            _sumSquares = 0;
            _seconds = 0;
            _previous = 0f;
            _sinceBeat = 1e6f;
        }

        void Push(float value, float dt)
        {
            while (_count > 0 && (_count >= Capacity || _seconds + dt > HistorySeconds))
            {
                float old = _values[_start];
                _sum -= old;
                _sumSquares -= (double)old * old;
                _seconds -= _spans[_start];
                _start = (_start + 1) % Capacity;
                _count--;
            }

            int at = (_start + _count) % Capacity;
            _values[at] = value;
            _spans[at] = dt;
            _sum += value;
            _sumSquares += (double)value * value;
            _seconds += dt;
            _count++;
        }
    }
}
