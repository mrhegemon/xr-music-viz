using System;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Lock-friendly mono PCM ring. Writers push interleaved or mono floats; readers take the newest window.
    /// Allocation-free after construction (aside from optional grow on EnsureCapacity).
    /// </summary>
    public sealed class PcmRingBuffer
    {
        float[] _buffer;
        int _write;
        int _count;
        readonly object _gate = new object();

        public PcmRingBuffer(int capacitySamples)
        {
            if (capacitySamples < 64) throw new ArgumentOutOfRangeException(nameof(capacitySamples));
            _buffer = new float[capacitySamples];
        }

        public int Capacity => _buffer.Length;
        public int Count
        {
            get { lock (_gate) return _count; }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _write = 0;
                _count = 0;
                Array.Clear(_buffer, 0, _buffer.Length);
            }
        }

        public void EnsureCapacity(int capacitySamples)
        {
            if (capacitySamples <= Capacity) return;
            lock (_gate)
            {
                if (capacitySamples <= _buffer.Length) return;
                var next = new float[capacitySamples];
                ReadNewestUnlocked(next, Math.Min(_count, next.Length));
                _count = Math.Min(_count, next.Length);
                _write = _count % next.Length;
                _buffer = next;
            }
        }

        /// <summary>Pushes mono samples. Overflow drops the oldest samples.</summary>
        public void Write(float[] samples, int offset, int length)
        {
            if (samples == null || length <= 0) return;
            if (offset < 0 || offset + length > samples.Length) throw new ArgumentOutOfRangeException(nameof(offset));

            lock (_gate)
            {
                for (int i = 0; i < length; i++)
                {
                    _buffer[_write] = samples[offset + i];
                    _write++;
                    if (_write >= _buffer.Length) _write = 0;
                    if (_count < _buffer.Length) _count++;
                }
            }
        }

        public void Write(float[] samples) => Write(samples, 0, samples != null ? samples.Length : 0);

        /// <summary>
        /// Downmixes interleaved multi-channel PCM to mono and writes it.
        /// </summary>
        public void WriteInterleaved(float[] interleaved, int channels)
        {
            if (interleaved == null || interleaved.Length == 0) return;
            channels = Math.Max(1, channels);
            int frames = interleaved.Length / channels;
            if (frames <= 0) return;

            lock (_gate)
            {
                for (int f = 0; f < frames; f++)
                {
                    float sum = 0f;
                    int baseIndex = f * channels;
                    for (int c = 0; c < channels; c++) sum += interleaved[baseIndex + c];
                    _buffer[_write] = sum / channels;
                    _write++;
                    if (_write >= _buffer.Length) _write = 0;
                    if (_count < _buffer.Length) _count++;
                }
            }
        }

        /// <summary>Fills destination with the newest samples. Returns false if fewer than destination.Length samples are buffered.</summary>
        public bool TryReadLatest(float[] destination)
        {
            if (destination == null || destination.Length == 0) return false;
            lock (_gate)
            {
                if (_count < destination.Length) return false;
                ReadNewestUnlocked(destination, destination.Length);
                return true;
            }
        }

        void ReadNewestUnlocked(float[] destination, int length)
        {
            int start = _write - length;
            while (start < 0) start += _buffer.Length;
            for (int i = 0; i < length; i++)
            {
                int index = start + i;
                if (index >= _buffer.Length) index -= _buffer.Length;
                destination[i] = _buffer[index];
            }
        }
    }
}
