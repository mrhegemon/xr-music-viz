using System;

namespace XrMusicViz.Core
{
    /// <summary>
    /// In-place radix-2 complex FFT with precomputed twiddles and bit-reversal table.
    /// No allocations after construction. Not thread-safe per instance.
    /// </summary>
    public sealed class Fft
    {
        readonly int[] _bitReverse;
        readonly float[] _cos;
        readonly float[] _sin;

        public Fft(int size)
        {
            if (size < 2 || (size & (size - 1)) != 0)
                throw new ArgumentException("FFT size must be a power of two and at least 2.", nameof(size));

            Size = size;
            int bits = 0;
            while ((1 << bits) < size) bits++;

            _bitReverse = new int[size];
            for (int i = 0; i < size; i++)
            {
                int reversed = 0;
                for (int b = 0; b < bits; b++)
                {
                    if ((i & (1 << b)) != 0) reversed |= 1 << (bits - 1 - b);
                }
                _bitReverse[i] = reversed;
            }

            int half = size / 2;
            _cos = new float[half];
            _sin = new float[half];
            for (int k = 0; k < half; k++)
            {
                double angle = -2.0 * Math.PI * k / size;
                _cos[k] = (float)Math.Cos(angle);
                _sin[k] = (float)Math.Sin(angle);
            }
        }

        public int Size { get; }

        /// <summary>Forward transform in place. Both arrays must have length <see cref="Size"/>.</summary>
        public void Forward(float[] real, float[] imag)
        {
            if (real == null || imag == null || real.Length != Size || imag.Length != Size)
                throw new ArgumentException("Arrays must have length equal to the FFT size.");

            int n = Size;
            for (int i = 0; i < n; i++)
            {
                int j = _bitReverse[i];
                if (j > i)
                {
                    (real[i], real[j]) = (real[j], real[i]);
                    (imag[i], imag[j]) = (imag[j], imag[i]);
                }
            }

            for (int length = 2; length <= n; length <<= 1)
            {
                int halfLength = length >> 1;
                int step = n / length;
                for (int start = 0; start < n; start += length)
                {
                    for (int k = 0; k < halfLength; k++)
                    {
                        int twiddle = k * step;
                        float wr = _cos[twiddle];
                        float wi = _sin[twiddle];
                        int a = start + k;
                        int b = a + halfLength;

                        float br = real[b];
                        float bi = imag[b];
                        float tr = br * wr - bi * wi;
                        float ti = br * wi + bi * wr;

                        float ar = real[a];
                        float ai = imag[a];
                        real[a] = ar + tr;
                        imag[a] = ai + ti;
                        real[b] = ar - tr;
                        imag[b] = ai - ti;
                    }
                }
            }
        }
    }
}
