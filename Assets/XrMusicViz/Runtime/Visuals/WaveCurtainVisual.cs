using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A beaded curtain of light hanging from a rail. The top of each strand is shaken by the waveform and
    /// the spectrum (bass in the middle, mirrored out to the highs at the sides), and the movement takes about
    /// a second to travel down, so every sound falls through the curtain as a ripple. A bass beat drops one
    /// bright crest across its whole width; hi-hats make beads twinkle. One mesh and one draw call.
    /// </summary>
    public sealed class WaveCurtainVisual : VisualBase
    {
        const int Columns = 32;          // CURTAIN_COLUMNS in XrWaveCurtain.shader
        const int Rows = 64;             // CURTAIN_ROWS
        const int Crests = 4;            // CURTAIN_CRESTS
        const float RowsPerSecond = 40f;
        const int Strands = 60;
        const int Beads = 40;
        const int RailSteps = 64;
        const float HalfWidth = 1.15f;
        const float Top = 0.74f;
        const float Height = 1.5f;
        const float FallSeconds = 1.35f;
        const float Span = 0.93f;        // share of the spectrum used: the very top is almost always empty
        const float ClockWrap = 400f * Mathf.PI;   // every slow swing completes whole cycles, so nothing jumps

        static readonly int HistoryId = Shader.PropertyToID("_History");
        static readonly int CurtainId = Shader.PropertyToID("_Curtain");
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int DriveId = Shader.PropertyToID("_Drive");
        static readonly int CrestId = Shader.PropertyToID("_Crest");
        static readonly int Tone0Id = Shader.PropertyToID("_Tone0");
        static readonly int Tone1Id = Shader.PropertyToID("_Tone1");
        static readonly int Tone2Id = Shader.PropertyToID("_Tone2");

        readonly float[] _wave = new float[Columns];
        readonly Vector4[] _crest = new Vector4[Crests];
        readonly float[] _crestAge = new float[Crests];
        readonly float[] _crestPeak = new float[Crests];

        SpectrogramHistory _history;
        Material _material;
        Mesh _mesh;
        Transform _curtain;
        Palette _palette;
        float _time, _idle, _wavePeak, _energy, _sparkle, _bass;
        int _nextCrest;

        public override string Name => "Wave Curtain";

        public override VisualFraming Framing => new VisualFraming(1.22f, 0f, 6f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _idle = _wavePeak = _energy = _sparkle = _bass = 0f;
            _nextCrest = 0;
            _palette = null;
            System.Array.Clear(_wave, 0, _wave.Length);
            System.Array.Clear(_crest, 0, _crest.Length);
            System.Array.Clear(_crestAge, 0, _crestAge.Length);
            System.Array.Clear(_crestPeak, 0, _crestPeak.Length);

            Shader shader = Shader.Find("XrMusicViz/WaveCurtain");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/WaveCurtain is missing.");
                return;
            }

            _history = new SpectrogramHistory("Wave Curtain", Columns, Rows, RowsPerSecond);
            _material = new Material(shader) { name = "Wave Curtain" };
            _material.SetTexture(HistoryId, _history.Texture);
            _material.SetVector(CurtainId, new Vector4(HalfWidth, Top, Height, FallSeconds));
            _material.SetVector(ClockId, new Vector4(0f, RowsPerSecond, 0f, 0f));
            _mesh = BuildMesh();
            _curtain = SpectrogramHistory.Attach(Root, "Curtain", _mesh, _material).transform;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time = Mathf.Repeat(_time + dt, ClockWrap);
            bool silent = features.Silent;
            _idle += ((silent ? 1f : 0f) - _idle) * (1f - Mathf.Exp(-dt * 1.5f));
            _energy += ((silent ? 0f : features.Energy) - _energy) * (1f - Mathf.Exp(-dt * 1.5f));
            _bass = silent ? _bass * Mathf.Exp(-dt * 8f) : features.BassHit;
            float sparkle = silent ? 0f : Mathf.Clamp01(features.TrebleHit + 0.3f * features.Treble);
            _sparkle += (sparkle - _sparkle) * (1f - Mathf.Exp(-dt * 12f));

            if (!ReferenceEquals(palette, _palette)) Recolor(palette);
            WriteFrame(features, silent, dt);
            _history.Advance(dt);
            UpdateCrests(features, silent, dt);

            _material.SetVector(ClockId, new Vector4(_history.Phase, RowsPerSecond, _time, _energy));
            _material.SetVector(DriveId, new Vector4(_bass, _sparkle, _idle, silent ? 0f : features.Loudness));
            _material.SetVectorArray(CrestId, _crest);

            // The rail turns a few degrees, very slowly, so the folds show their depth.
            _curtain.localRotation = Quaternion.Euler(0f, Mathf.Sin(_time * 0.11f) * 7f, 0f);
        }

        protected override void OnTeardown()
        {
            _history?.Destroy();
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _history = null;
            _mesh = null;
            _material = null;
            _curtain = null;
            _palette = null;
        }

        // Red: how loud each part of the spectrum is. Green and blue: the waveform, brought up to a usable size,
        // as its upward and downward parts (the history keeps the highest of each).
        void WriteFrame(AudioFeatures features, bool silent, float dt)
        {
            float[] samples = features.Waveform;
            int count = samples.Length;
            float peak = 0f;
            float amplitude = silent ? 0f : 0.35f + 0.65f * features.Loudness;
            float ease = 1f - Mathf.Exp(-dt * 22f);
            for (int c = 0; c < Columns; c++)
            {
                int from = c * count / Columns;
                int to = Mathf.Min(count, Mathf.Max(from + 1, (c + 1) * count / Columns));
                float sum = 0f;
                for (int s = from; s < to; s++) sum += samples[s];
                float sample = to > from ? sum / (to - from) : 0f;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                float target = silent ? 0f : Mathf.Clamp(sample / Mathf.Max(_wavePeak, 0.15f), -1f, 1f);
                _wave[c] += (target - _wave[c]) * ease;

                float u = (c + 0.5f) / Columns;
                float treble = Mathf.SmoothStep(0f, 1f, (u - 0.45f) / 0.55f);
                float level = silent ? 0f : VisualUtil.BandRange(features, c * Span / Columns, (c + 1) * Span / Columns);
                float shaped = Mathf.Pow(Mathf.Clamp01((level * (1f + 0.55f * treble) - Mathf.Lerp(0.2f, 0.07f, treble)) / 0.7f), 1.3f);

                float swing = _wave[c] * amplitude;
                _history.Frame[c] = new Color32(SpectrogramHistory.Byte(shaped),
                    SpectrogramHistory.Byte(swing), SpectrogramHistory.Byte(-swing), 255);
            }

            _wavePeak = Mathf.Max(peak, _wavePeak - dt * 0.4f);
        }

        void UpdateCrests(AudioFeatures features, bool silent, float dt)
        {
            for (int k = 0; k < Crests; k++) _crestAge[k] += dt;
            if (features.Beat && !silent)
            {
                _crestAge[_nextCrest] = 0f;
                _crestPeak[_nextCrest] = 0.6f + 0.4f * features.BeatStrength;
                _nextCrest = (_nextCrest + 1) % Crests;
            }

            for (int k = 0; k < Crests; k++)
            {
                float fade = 1f - Mathf.SmoothStep(0f, 1f, (_crestAge[k] - FallSeconds * 0.75f) / (FallSeconds * 0.3f));
                _crest[k] = new Vector4(_crestAge[k], _crestPeak[k] * fade, 0f, 0f);
            }
        }

        void Recolor(Palette palette)
        {
            _palette = palette;
            _material.SetVector(Tone0Id, CreatureDraw.ToVertex(Vivid(palette.Sample(1f))));
            _material.SetVector(Tone1Id, CreatureDraw.ToVertex(Vivid(palette.Sample(0.667f))));
            _material.SetVector(Tone2Id, CreatureDraw.ToVertex(Vivid(palette.Sample(0.333f))));
        }

        static Color Vivid(Color c)
        {
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = peak > 0.01f ? Mathf.Min(2.2f, 1f / peak) : 1f;
            return new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
        }

        static Mesh BuildMesh()
        {
            var mesh = new SpectrogramMesh(Strands * (Beads - 1) + Strands * Beads + RailSteps + 2);

            for (int s = 0; s < Strands; s++)
            {
                float across = Across(s);
                for (int b = 0; b < Beads - 1; b++)
                {
                    float d0 = b / (Beads - 1f);
                    float d1 = (b + 1) / (Beads - 1f);
                    mesh.Quad(new Vector3(across, d0, 0f), new Vector4(-1f, 0f, 0f, 0f), new Vector3(across, d0, 0f), new Vector4(1f, 0f, 0f, 0f),
                        new Vector3(across, d1, 0f), new Vector4(-1f, 0f, 0f, 0f), new Vector3(across, d1, 0f), new Vector4(1f, 0f, 0f, 0f));
                }
            }

            for (int s = 0; s < Strands; s++)
            {
                float across = Across(s);
                for (int b = 0; b < Beads; b++)
                {
                    // The first bead hangs just under the rail.
                    var at = new Vector3(across, Mathf.Lerp(0.012f, 1f, b / (Beads - 1f)), 1f);
                    float seed = Mathf.Repeat(Mathf.Sin(s * 127.1f + b * 311.7f) * 4375.85f, 1f);
                    mesh.Quad(at, new Vector4(-1f, -1f, seed, 0f), at, new Vector4(1f, -1f, seed, 0f),
                        at, new Vector4(-1f, 1f, seed, 0f), at, new Vector4(1f, 1f, seed, 0f));
                }
            }

            for (int i = 0; i < RailSteps; i++)
            {
                float a0 = Mathf.Lerp(-1.035f, 1.035f, i / (float)RailSteps);
                float a1 = Mathf.Lerp(-1.035f, 1.035f, (i + 1) / (float)RailSteps);
                mesh.Quad(new Vector3(a0, 0f, 2f), new Vector4(-1f, 0f, 0f, 0f), new Vector3(a0, 0f, 2f), new Vector4(1f, 0f, 0f, 0f),
                    new Vector3(a1, 0f, 2f), new Vector4(-1f, 0f, 0f, 0f), new Vector3(a1, 0f, 2f), new Vector4(1f, 0f, 0f, 0f));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var at = new Vector3(side * 1.045f, 0f, 3f);
                mesh.Quad(at, new Vector4(-1f, -1f, 0f, 0f), at, new Vector4(1f, -1f, 0f, 0f),
                    at, new Vector4(-1f, 1f, 0f, 0f), at, new Vector4(1f, 1f, 0f, 0f));
            }

            // The shader moves the beads forward by up to about 0.6 m on a strong beat.
            return mesh.Build("Wave Curtain",
                new Bounds(new Vector3(0f, 0f, -0.2f), new Vector3(2.6f, 1.72f, 0.84f)));
        }

        static float Across(int strand) => (strand + 0.5f) / Strands * 2f - 1f;
    }
}
