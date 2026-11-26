namespace XrMusicViz.Core
{
    /// <summary>
    /// Energy-based beat detector. A beat fires when the energy is well above its recent average,
    /// with a refractory period so one kick does not fire many beats.
    /// </summary>
    public sealed class BeatDetector
    {
        readonly float[] _history;
        int _next;
        int _count;
        double _sum;
        float _sinceBeat = 1e6f;

        public BeatDetector(int historyFrames = 64)
        {
            if (historyFrames < 4) throw new System.ArgumentOutOfRangeException(nameof(historyFrames));
            _history = new float[historyFrames];
        }

        /// <summary>Energy ratio over the local average needed to count as a beat.</summary>
        public float Threshold { get; set; } = 1.4f;

        /// <summary>Refractory period in seconds: no second beat within this window.</summary>
        public float MinIntervalSeconds { get; set; } = 0.18f;

        /// <summary>Energies below this value never count as beats (silence gate).</summary>
        public float MinEnergy { get; set; } = 1e-5f;

        /// <summary>
        /// Feed one frame of band energy. Returns true when a beat fires; strength is 0..1 in that case.
        /// </summary>
        public bool Update(float energy, float dt, out float strength)
        {
            _sinceBeat += dt;
            float average = _count > 0 ? (float)(_sum / _count) : 0f;

            bool beat = _count >= _history.Length / 2
                        && energy > MinEnergy
                        && average > 0f
                        && energy > average * Threshold
                        && _sinceBeat >= MinIntervalSeconds;

            strength = 0f;
            if (beat)
            {
                float ratio = energy / average;
                strength = CoreMath.Clamp01(0.3f + (ratio - Threshold) / (2f * Threshold));
                _sinceBeat = 0f;
            }

            _sum -= _history[_next];
            _history[_next] = energy;
            _sum += energy;
            _next = (_next + 1) % _history.Length;
            if (_count < _history.Length) _count++;

            return beat;
        }
    }
}
