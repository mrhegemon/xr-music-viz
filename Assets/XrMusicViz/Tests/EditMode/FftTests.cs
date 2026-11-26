using System;
using NUnit.Framework;
using XrMusicViz.Core;

namespace XrMusicViz.Tests
{
    public sealed class FftTests
    {
        [Test]
        public void Impulse_ProducesAFlatSpectrum()
        {
            var fft = new Fft(64);
            var re = new float[64];
            var im = new float[64];
            re[0] = 1f;

            fft.Forward(re, im);

            for (int k = 0; k < 64; k++)
            {
                Assert.That(re[k], Is.EqualTo(1f).Within(1e-5f), $"real part of bin {k}");
                Assert.That(im[k], Is.EqualTo(0f).Within(1e-5f), $"imaginary part of bin {k}");
            }
        }

        [Test]
        public void CosineOnAnExactBin_PeaksOnlyAtThatBin()
        {
            const int n = 256;
            const int k0 = 16;
            var fft = new Fft(n);
            var re = new float[n];
            var im = new float[n];
            for (int i = 0; i < n; i++)
            {
                re[i] = (float)Math.Cos(2.0 * Math.PI * k0 * i / n);
            }

            fft.Forward(re, im);

            for (int k = 0; k < n; k++)
            {
                float magnitude = (float)Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                float expected = k == k0 || k == n - k0 ? n / 2f : 0f;
                Assert.That(magnitude, Is.EqualTo(expected).Within(1e-2f), $"magnitude of bin {k}");
            }
        }

        [Test]
        public void RejectsSizesThatArePotPowersOfTwo()
        {
            Assert.Throws<ArgumentException>(() => new Fft(100));
            Assert.Throws<ArgumentException>(() => new Fft(1));
        }
    }
}
