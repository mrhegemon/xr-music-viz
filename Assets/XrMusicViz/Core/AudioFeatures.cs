namespace XrMusicViz.Core
{
    /// <summary>
    /// Per-frame features shared by every visualization. Written by <see cref="SpectrumAnalyzer"/>;
    /// visuals only read it. Arrays are allocated once and reused.
    /// </summary>
    public sealed class AudioFeatures
    {
        public AudioFeatures(int bandCount)
        {
            BandCount = bandCount;
            Bands = new float[bandCount];
            Peaks = new float[bandCount];
        }

        public int BandCount { get; }

        /// <summary>Log-spaced band levels, 0..1, smoothed with attack and release.</summary>
        public float[] Bands { get; }

        /// <summary>Peak hold of <see cref="Bands"/> with a slow fall.</summary>
        public float[] Peaks { get; }

        /// <summary>Overall loudness, 0..1, smoothed.</summary>
        public float Loudness;

        /// <summary>Mean of the low, mid and high bands, 0..1.</summary>
        public float Bass;
        public float Mid;
        public float Treble;

        /// <summary>Spectral flux (onset strength), 0..1.</summary>
        public float Flux;

        /// <summary>True only on the frame a beat was detected.</summary>
        public bool Beat;

        /// <summary>Strength of the detected beat, 0..1. Zero when <see cref="Beat"/> is false.</summary>
        public float BeatStrength;

        /// <summary>Decaying beat envelope, 0..1. Use this for smooth reactions.</summary>
        public float Pulse;

        /// <summary>Seconds since the analyzer started.</summary>
        public float Time;
    }
}
