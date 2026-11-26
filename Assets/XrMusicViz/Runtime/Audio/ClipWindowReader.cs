using System;
using UnityEngine;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Reads the newest mono window that ends at a frame index of an AudioClip that may loop
    /// (a microphone ring buffer or a looped music clip). Handles wrap-around and multi-channel clips.
    /// Scratch arrays are reused; only wrap-around frames whose size changes allocate.
    /// </summary>
    public sealed class ClipWindowReader
    {
        float[] _interleaved;
        float[] _head;
        float[] _tail;

        public bool ReadWindow(AudioClip clip, int endFrame, float[] mono)
        {
            if (clip == null || mono == null || mono.Length == 0) return false;

            int frames = clip.samples;              // frames per channel
            int channels = Mathf.Max(1, clip.channels);
            int n = mono.Length;
            if (frames < n) return false;

            int end = endFrame % frames;
            if (end < 0) end += frames;
            int start = end - n;
            if (start < 0) start += frames;

            float[] buffer = Exact(ref _interleaved, n * channels);
            if (start + n <= frames)
            {
                clip.GetData(buffer, start);
            }
            else
            {
                int headFrames = frames - start;
                int tailFrames = n - headFrames;
                float[] head = Exact(ref _head, headFrames * channels);
                float[] tail = Exact(ref _tail, tailFrames * channels);
                clip.GetData(head, start);
                clip.GetData(tail, 0);
                Array.Copy(head, 0, buffer, 0, head.Length);
                Array.Copy(tail, 0, buffer, head.Length, tail.Length);
            }

            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                int baseIndex = i * channels;
                for (int c = 0; c < channels; c++) sum += buffer[baseIndex + c];
                mono[i] = sum / channels;
            }
            return true;
        }

        static float[] Exact(ref float[] cache, int length)
        {
            if (cache == null || cache.Length != length) cache = new float[length];
            return cache;
        }
    }
}
