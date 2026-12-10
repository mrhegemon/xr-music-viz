using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A canopy of light overhead: a shallow dome of cells that records the last couple of seconds of sound.
    /// Frequency runs round the dome (bass at the bottom, mirrored up both sides to the treble at the top) and
    /// time flows from the crown to the rim, so every note leaves a trail. Each bass beat also sends a full
    /// ring of light out across the dome. One mesh and one draw call; the GPU reads the history from a texture.
    /// </summary>
    public sealed class SpectrogramCanopyVisual : VisualBase
    {
        const int Columns = 32;       // CANOPY_COLUMNS in XrSpectrogramCanopy.shader
        const int Spokes = 64;        // CANOPY_SPOKES
        const int Kicks = 6;          // CANOPY_KICKS: a ring takes 2.3 s to cross, and beats can come twice a second
        const int Rings = 34;
        const float RowsPerSecond = 15f;
        const float Inner = 0.13f;
        const float Outer = 1.14f;
        const float Depth = 0.46f;
        const int Ribs = 16;
        const int RibSteps = 20;
        const int RimSteps = 96;
        const float KickSpeed = (Outer - Inner) / Rings * RowsPerSecond; // the speed the history flows at
        const float Span = 0.94f;     // share of the spectrum shown: the very top is almost always empty
        const float ClockWrap = 400f * Mathf.PI;   // every slow swing completes whole cycles, so nothing jumps

        static readonly int HistoryId = Shader.PropertyToID("_History");
        static readonly int DomeId = Shader.PropertyToID("_Dome");
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int LightId = Shader.PropertyToID("_Light");
        static readonly int KickId = Shader.PropertyToID("_Kick");
        static readonly int HueId = Shader.PropertyToID("_Hue");
        static readonly int FrameColorId = Shader.PropertyToID("_FrameColor");
        static readonly int KickColorId = Shader.PropertyToID("_KickColor");

        readonly Vector4[] _hue = new Vector4[Columns];
        readonly Vector4[] _kick = new Vector4[Kicks];
        readonly float[] _kickAge = new float[Kicks];
        readonly float[] _kickPeak = new float[Kicks];
        readonly float[] _heard = new float[Columns];
        readonly float[] _spark = new float[Columns];

        SpectrogramHistory _history;
        Material _material;
        Mesh _mesh;
        Transform _canopy;
        Palette _palette;
        float _time, _idle, _crown, _frame;
        int _nextKick;

        public override string Name => "Spectrogram Canopy";

        // Panel: the dome is turned to face the wearer even when the stage is overhead, which makes it a canopy.
        // A flat screen looks up into it by 22 degrees so its depth shows.
        public override VisualFraming Framing => new VisualFraming(1.28f, 0f, 22f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _idle = _crown = _frame = 0f;
            _nextKick = 0;
            _palette = null;
            System.Array.Clear(_heard, 0, _heard.Length);
            System.Array.Clear(_spark, 0, _spark.Length);
            System.Array.Clear(_kickPeak, 0, _kickPeak.Length);
            System.Array.Clear(_kickAge, 0, _kickAge.Length);
            System.Array.Clear(_kick, 0, _kick.Length);

            Shader shader = Shader.Find("XrMusicViz/SpectrogramCanopy");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/SpectrogramCanopy is missing.");
                return;
            }

            _history = new SpectrogramHistory("Spectrogram Canopy", Columns, Rings, RowsPerSecond);
            _material = new Material(shader) { name = "Spectrogram Canopy" };
            _material.SetTexture(HistoryId, _history.Texture);
            _material.SetVector(DomeId, new Vector4(Inner, Outer, Depth, Rings));
            _mesh = BuildMesh();
            _canopy = SpectrogramHistory.Attach(Root, "Canopy", _mesh, _material).transform;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time = Mathf.Repeat(_time + dt, ClockWrap);
            bool silent = features.Silent;
            _idle += ((silent ? 1f : 0f) - _idle) * (1f - Mathf.Exp(-dt * 1.5f));

            if (!ReferenceEquals(palette, _palette)) Recolor(palette);

            for (int c = 0; c < Columns; c++)
            {
                float u = (c + 0.5f) / Columns;
                // The top of the spectrum is quiet on most tracks, so it gets more gain and a lower floor.
                float high = Mathf.SmoothStep(0f, 1f, (u - 0.45f) / 0.55f);
                float level = silent ? 0f : VisualUtil.BandRange(features, c * Span / Columns, (c + 1) * Span / Columns) * (1f + 0.8f * high);
                float rise = level - _heard[c];
                _heard[c] = level;
                _spark[c] = Mathf.Max(Mathf.Clamp01(rise * 5f), _spark[c] - dt * 8f);
                float floor = Mathf.Lerp(0.22f, 0.07f, high);
                float shaped = Mathf.Pow(Mathf.Clamp01((level - floor) / 0.66f), 1.3f);
                _history.Frame[c] = new Color32(SpectrogramHistory.Byte(shaped), 0,
                    SpectrogramHistory.Byte(_spark[c] * shaped), 255);
            }

            _history.Advance(dt);
            UpdateKicks(features, silent, dt);

            float crown = silent
                ? 0.55f + 0.15f * Mathf.Sin(_time * 1.2f)
                : 0.45f + 0.55f * features.BassHit + 0.2f * features.Loudness;
            _crown += (crown - _crown) * (1f - Mathf.Exp(-dt * 25f));
            _frame += ((silent ? 0.25f : 0.2f * features.Mid + 0.45f * features.MidHit) - _frame) * (1f - Mathf.Exp(-dt * 18f));

            _material.SetVector(ClockId, new Vector4(_history.Phase, _time, _idle, features.Loudness));
            _material.SetVector(LightId, new Vector4(_crown, _frame, 0f, 0f));
            _material.SetVectorArray(KickId, _kick);

            // A very slow sway (under 1 degree a second) so the depth of the dome shows.
            _canopy.localRotation = Quaternion.Euler(Mathf.Sin(_time * 0.12f) * 3f, Mathf.Sin(_time * 0.085f) * 7f, 0f);
        }

        protected override void OnTeardown()
        {
            _history?.Destroy();
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _history = null;
            _mesh = null;
            _material = null;
            _canopy = null;
            _palette = null;
        }

        void UpdateKicks(AudioFeatures features, bool silent, float dt)
        {
            for (int k = 0; k < Kicks; k++) _kickAge[k] += dt;
            if (features.Beat && !silent)
            {
                _kickAge[_nextKick] = 0f;
                _kickPeak[_nextKick] = 0.42f + 0.4f * features.BeatStrength;
                _nextKick = (_nextKick + 1) % Kicks;
            }

            for (int k = 0; k < Kicks; k++)
            {
                float radius = Mathf.Min(Inner + _kickAge[k] * KickSpeed, Outer + 0.2f); // parked once it has left
                float x = (radius - Inner) / (Outer - Inner);
                float strength = x < 1f ? _kickPeak[k] * (1f - Mathf.SmoothStep(0f, 1f, (x - 0.55f) / 0.45f)) : 0f;
                _kick[k] = new Vector4(radius, strength, 0.008f + 0.007f * _kickPeak[k], 0f);
            }
        }

        void Recolor(Palette palette)
        {
            _palette = palette;
            for (int c = 0; c < Columns; c++) _hue[c] = CreatureDraw.ToVertex(Vivid(palette.Sample(c / (Columns - 1f))));
            _material.SetVectorArray(HueId, _hue);
            _material.SetVector(FrameColorId, CreatureDraw.ToVertex(Vivid(palette.Sample(0.72f))));
            _material.SetVector(KickColorId, CreatureDraw.ToVertex(Color.Lerp(Vivid(palette.Sample(0.08f)), Color.white, 0.3f)));
        }

        // Dim palette stops are brought up, so loudness alone decides how bright a cell is.
        static Color Vivid(Color c)
        {
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = peak > 0.01f ? Mathf.Min(2.4f, 1f / peak) : 1f;
            return new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
        }

        static Mesh BuildMesh()
        {
            var mesh = new SpectrogramMesh(Ribs * RibSteps + RimSteps + RimSteps / 2 + Spokes * Rings + Kicks * RimSteps + 1);
            const float start = -Mathf.PI * 0.5f; // the bottom of the dome
            const float turn = Mathf.PI * 2f;

            for (int k = 0; k < Ribs; k++)
            {
                var at = new Vector3(start + k * turn / Ribs, 0f, 1f);
                for (int s = 0; s < RibSteps; s++)
                {
                    float r0 = Mathf.Lerp(Inner * 0.95f, Outer + 0.045f, s / (float)RibSteps);
                    float r1 = Mathf.Lerp(Inner * 0.95f, Outer + 0.045f, (s + 1) / (float)RibSteps);
                    mesh.Quad(at, new Vector4(-1f, r0, 0f, 0f), at, new Vector4(1f, r0, 0f, 0f),
                        at, new Vector4(-1f, r1, 0f, 0f), at, new Vector4(1f, r1, 0f, 0f));
                }
            }

            AddHoop(mesh, RimSteps, 1f, Outer + 0.045f);
            AddHoop(mesh, RimSteps / 2, 1f, Inner * 0.9f);

            for (int ring = 0; ring < Rings; ring++)
            {
                for (int s = 0; s < Spokes; s++)
                {
                    var at = new Vector3(start + (s + 0.5f) * turn / Spokes, 0f, 0f);
                    // Spokes climb the right side from the bass and come down the left, so the dome is mirrored.
                    int column = s < Spokes / 2 ? s : Spokes - 1 - s;
                    mesh.Quad(at, new Vector4(-1f, -1f, column, ring), at, new Vector4(1f, -1f, column, ring),
                        at, new Vector4(-1f, 1f, column, ring), at, new Vector4(1f, 1f, column, ring));
                }
            }

            for (int k = 0; k < Kicks; k++)
            {
                for (int s = 0; s < RimSteps; s++)
                {
                    var a0 = new Vector3(s * turn / RimSteps, 0f, 2f);
                    var a1 = new Vector3((s + 1) * turn / RimSteps, 0f, 2f);
                    mesh.Quad(a0, new Vector4(-1f, 0f, k, 0f), a0, new Vector4(1f, 0f, k, 0f),
                        a1, new Vector4(-1f, 0f, k, 0f), a1, new Vector4(1f, 0f, k, 0f));
                }
            }

            var lamp = new Vector3(0f, 0f, 3f);
            mesh.Quad(lamp, new Vector4(-1f, -1f, 0f, 0f), lamp, new Vector4(1f, -1f, 0f, 0f),
                lamp, new Vector4(-1f, 1f, 0f, 0f), lamp, new Vector4(1f, 1f, 0f, 0f));

            return mesh.Build("Spectrogram Canopy", new Bounds(Vector3.zero, new Vector3(2.42f, 2.42f, 0.66f)));
        }

        static void AddHoop(SpectrogramMesh mesh, int steps, float isRing, float radius)
        {
            for (int s = 0; s < steps; s++)
            {
                var a0 = new Vector3(s * Mathf.PI * 2f / steps, 0f, 1f);
                var a1 = new Vector3((s + 1) * Mathf.PI * 2f / steps, 0f, 1f);
                mesh.Quad(a0, new Vector4(-1f, radius, isRing, 0f), a0, new Vector4(1f, radius, isRing, 0f),
                    a1, new Vector4(-1f, radius, isRing, 0f), a1, new Vector4(1f, radius, isRing, 0f));
            }
        }
    }
}
