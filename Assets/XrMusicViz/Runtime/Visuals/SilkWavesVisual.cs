using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A flowing fabric of light: 36 silk strands side by side in depth, a thin weave stretched between them
    /// and motes that lift off it, all one mesh bent on the GPU (one draw call). Mids deepen and quicken the
    /// big folds, treble adds a fine ripple, running glints and motes, the waveform and spectrum bend the
    /// strands, and every bass hit sends a pulse of light travelling along all of them. The palette runs from
    /// the front strand to the back one.
    /// </summary>
    public sealed class SilkWavesVisual : VisualBase
    {
        const int Strands = 36;          // SILK_STRANDS in XrSilkWaves.shader
        const int StrandPoints = 160;
        const int WeaveColumns = 96;
        const int WeaveRows = 18;
        const int Motes = 220;
        const int Controls = 32;         // shape control points along the cloth
        const int ShapeSlots = 36;       // SILK_SHAPE: the controls plus what the spline reads past the ends
        const int PulseSlots = 4;        // SILK_PULSES

        const float Length = 3.4f;
        const float Spread = 1.38f;
        const float StrandRadius = 0.0075f;
        const float Lean = 0.92f;        // radians: front strands hang higher, so a viewer below sees every one
        const float PulseSpeed = 1.15f;  // cloth lengths per second
        const float Turn = Mathf.PI * 2f;

        static readonly int ShapeId = Shader.PropertyToID("_SilkShape");
        static readonly int StrandId = Shader.PropertyToID("_SilkStrand");
        static readonly int PulseId = Shader.PropertyToID("_SilkPulse");
        static readonly int PhaseId = Shader.PropertyToID("_SilkPhase");
        static readonly int ClockId = Shader.PropertyToID("_SilkClock");
        static readonly int DriveId = Shader.PropertyToID("_SilkDrive");
        static readonly int ToneId = Shader.PropertyToID("_SilkTone");
        static readonly int SizeId = Shader.PropertyToID("_SilkSize");

        readonly Vector4[] _shape = new Vector4[ShapeSlots];
        readonly Vector4[] _strand = new Vector4[Strands];
        readonly Vector4[] _pulse = new Vector4[PulseSlots];
        readonly float[] _raw = new float[Controls];
        readonly float[] _waveStage = new float[Controls];
        readonly float[] _wave = new float[Controls];
        readonly float[] _ridge = new float[Controls];
        readonly float[] _level = new float[Strands];
        readonly float[] _pulseHead = new float[PulseSlots];
        readonly float[] _pulsePeak = new float[PulseSlots];
        readonly float[] _pulseAge = new float[PulseSlots];

        Mesh _mesh;
        Material _material;
        Transform _cloth;

        float _time, _mid, _midSlow, _treble, _shimmer, _bass, _loud, _energy, _wavePeak, _idleWait;
        float _foldA, _foldB, _roll, _gather, _ripple, _glintClock, _driftClock, _lifeClock;

        public override string Name => "Silk Waves";

        // The cloth is 3.4 m long and up to about 1.8 m tall, with the faint tails fading out at both ends: a flat
        // screen fits that box (the bright part then spans about 80% of a landscape window), not the sphere round it.
        public override VisualFraming Framing => new VisualFraming(1.6f, 0f, 10f, StagePlacement.Floating, 1.7f, 0.9f, 0.2f);

        protected override void OnBuild()
        {
            _time = _mid = _midSlow = _treble = _shimmer = _bass = _loud = _energy = _wavePeak = 0f;
            _foldA = _foldB = _roll = _gather = _ripple = _glintClock = _driftClock = _lifeClock = 0f;
            _idleWait = 1f;
            System.Array.Clear(_waveStage, 0, _waveStage.Length);
            System.Array.Clear(_wave, 0, _wave.Length);
            System.Array.Clear(_ridge, 0, _ridge.Length);
            System.Array.Clear(_level, 0, _level.Length);
            System.Array.Clear(_pulsePeak, 0, _pulsePeak.Length);
            System.Array.Clear(_pulse, 0, _pulse.Length);

            Shader shader = Shader.Find("XrMusicViz/SilkWaves");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/SilkWaves is missing.");
                return;
            }

            _material = new Material(shader) { name = "Silk Waves" };
            _mesh = BuildMesh();

            var go = new GameObject("Silk Cloth");
            _cloth = go.transform;
            _cloth.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;

            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;

            _mid = Follow(_mid, silent ? 0f : Mathf.Clamp01(features.Mid * 1.4f + midHit * 0.35f), dt, 0.08f, 0.35f);
            _treble = Follow(_treble, silent ? 0f : Mathf.Clamp01(features.Treble * 1.7f), dt, 0.05f, 0.2f);
            _bass = Follow(_bass, silent ? 0f : Mathf.Clamp01(features.Bass), dt, 0.08f, 0.3f);
            _loud = Follow(_loud, silent ? 0f : Mathf.Clamp01(features.Loudness), dt, 0.08f, 0.4f);
            _energy = Follow(_energy, silent ? 0f : Mathf.Clamp01(features.Energy), dt, 0.5f, 0.8f);

            // The twist of the whole cloth is a big movement, so it follows the mids slowly: under 20 degrees a second,
            // also when music starts out of silence.
            _midSlow = Follow(_midSlow, _mid, dt, 1.4f, 1.4f);
            // Depth of the fine ripple (m). Eased, so a hit swells it instead of popping the strands.
            _shimmer = Follow(_shimmer, 0.0015f + 0.008f * _treble + 0.007f * trebleHit, dt, 0.04f, 0.15f);

            // Speeds change, phases only ever advance, so nothing jumps when the music does.
            _foldA = Mathf.Repeat(_foldA + dt * (0.55f + 1.3f * _mid + 0.25f * _energy), Turn);
            _foldB = Mathf.Repeat(_foldB + dt * (0.4f + 0.85f * _mid), Turn);
            _roll = Mathf.Repeat(_roll + dt * (0.18f + 0.16f * _midSlow), Turn);
            _gather = Mathf.Repeat(_gather + dt * (0.33f + 0.35f * _energy), Turn);
            _ripple = Mathf.Repeat(_ripple + dt * (5f + 7f * _treble), Turn);
            _glintClock = Mathf.Repeat(_glintClock + dt * (0.5f + 0.7f * _treble), 1000f);
            _driftClock = Mathf.Repeat(_driftClock + dt, 1000f);
            _lifeClock = Mathf.Repeat(_lifeClock + dt * (0.8f + 0.9f * _treble), 1000f);

            UpdateShape(features, silent, dt);
            UpdateStrands(features, palette, silent, dt);
            UpdatePulses(features, silent, dt);

            float breathe = 0.5f + 0.5f * Mathf.Sin(_time * 0.55f);
            var drive = new Vector4(
                0.09f + 0.025f * breathe + 0.13f * _mid,                     // fold depth (m)
                0.42f + 0.55f * _midSlow,                                    // roll depth (radians)
                _shimmer,                                                    // ripple depth (m)
                0.72f + 0.34f * _loud + 0.22f * _energy);                    // brightness
            var tone = new Vector4(
                0.2f + 0.75f * _treble + 0.9f * trebleHit,                   // glints
                0.2f + 0.7f * _treble + 0.7f * trebleHit,                    // motes
                bassHit,
                silent ? 0.045f : 0.05f + 0.12f * _loud);                    // waveform depth (m)
            var size = new Vector4(Length, Spread * (0.92f + 0.2f * _bass + 0.06f * _energy), StrandRadius, Lean);

            _material.SetVectorArray(ShapeId, _shape);
            _material.SetVectorArray(StrandId, _strand);
            _material.SetVectorArray(PulseId, _pulse);
            _material.SetVector(PhaseId, new Vector4(_foldA, _foldB, _roll, _gather));
            _material.SetVector(ClockId, new Vector4(_ripple, _glintClock, _driftClock, _lifeClock));
            _material.SetVector(DriveId, drive);
            _material.SetVector(ToneId, tone);
            _material.SetVector(SizeId, size);

            // A very slow sway (under 2 degrees a second) for parallax.
            _cloth.localRotation = Quaternion.Euler(0f, Mathf.Sin(_time * 0.13f) * 8f, Mathf.Sin(_time * 0.097f) * 2.5f);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
            _cloth = null;
        }

        // Waveform and spectrum as 32 control points each, eased in time so the cloth flows instead of jittering.
        // The waveform is a new shape every frame, so it is also averaged along its length and eased twice:
        // eased once, it still made the whole cloth shiver at frame rate.
        void UpdateShape(AudioFeatures features, bool silent, float dt)
        {
            float[] samples = features.Waveform;
            int count = samples.Length;
            int reach = Mathf.Max(1, count / Controls); // each control averages two control spacings
            float peak = 0f;
            for (int i = 0; i < Controls; i++)
            {
                int centre = (i * count + count / 2) / Controls;
                int from = Mathf.Max(0, centre - reach);
                int to = Mathf.Min(count, centre + reach);
                float sum = 0f;
                for (int s = from; s < to; s++) sum += samples[s];
                _raw[i] = to > from ? sum / (to - from) : 0f;
                peak = Mathf.Max(peak, Mathf.Abs(_raw[i]));
            }

            _wavePeak = Mathf.Max(peak, _wavePeak - dt * 0.35f);
            float gain = 1f / Mathf.Max(_wavePeak, 0.14f);
            float waveEase = 1f - Mathf.Exp(-dt * 10f);
            float ridgeEase = 1f - Mathf.Exp(-dt * 14f);
            int bands = features.BandCount;
            for (int i = 0; i < Controls; i++)
            {
                float wave = silent ? 0.6f * Mathf.Sin(i * 0.27f - _time * 0.9f) : _raw[i] * gain;
                _waveStage[i] += (wave - _waveStage[i]) * waveEase;
                _wave[i] += (_waveStage[i] - _wave[i]) * waveEase;
                float ridge = silent ? 0.3f : BandAround(features, i * (bands - 1) / (Controls - 1));
                _ridge[i] += (ridge - _ridge[i]) * ridgeEase;
            }

            // Slot 0 repeats the first control and the last slots repeat the final one.
            for (int slot = 0; slot < ShapeSlots; slot++)
            {
                int i = Mathf.Clamp(slot - 1, 0, Controls - 1);
                _shape[slot].x = _wave[i];
                _shape[slot].y = _ridge[i];
            }
        }

        void UpdateStrands(AudioFeatures features, Palette palette, bool silent, float dt)
        {
            float ease = 1f - Mathf.Exp(-dt * 18f);
            int bands = features.BandCount;
            for (int k = 0; k < Strands; k++)
            {
                float lane = k / (float)(Strands - 1);
                float target = silent
                    ? 0.46f + 0.24f * Mathf.Sin(_time * 0.8f - lane * 7f)
                    : BandAround(features, k * (bands - 1) / (Strands - 1));
                _level[k] += (target - _level[k]) * ease;

                Color tint = CreatureDraw.ToVertex(Lift(palette.Sample(lane)));
                _strand[k] = new Vector4(tint.r, tint.g, tint.b, _level[k]);
            }
        }

        void UpdatePulses(AudioFeatures features, bool silent, float dt)
        {
            if (!silent)
            {
                _idleWait = 1f;
                if (features.Beat) Spawn(0.45f + 0.55f * Mathf.InverseLerp(0.35f, 1f, features.BeatStrength));
            }
            else
            {
                _idleWait -= dt;
                if (_idleWait <= 0f)
                {
                    Spawn(0.28f);
                    _idleWait = 3.5f;
                }
            }

            for (int n = 0; n < PulseSlots; n++)
            {
                if (_pulsePeak[n] <= 0f)
                {
                    _pulse[n] = Vector4.zero;
                    continue;
                }

                _pulseAge[n] += dt;
                _pulseHead[n] += dt * PulseSpeed;
                if (_pulseHead[n] > 1.4f) _pulsePeak[n] = 0f;
                float attack = Mathf.Clamp01(_pulseAge[n] / 0.07f);
                _pulse[n] = new Vector4(_pulseHead[n], _pulsePeak[n] * attack, 0f, 0f);
            }
        }

        // Takes a free slot, or the pulse that has travelled furthest.
        void Spawn(float strength)
        {
            int slot = 0;
            for (int n = 0; n < PulseSlots; n++)
            {
                if (_pulsePeak[n] <= 0f)
                {
                    slot = n;
                    break;
                }

                if (_pulseHead[n] > _pulseHead[slot]) slot = n;
            }

            _pulseHead[slot] = 0.06f;
            _pulsePeak[slot] = strength;
            _pulseAge[slot] = 0f;
        }

        static float BandAround(AudioFeatures features, int centre)
        {
            int n = features.BandCount;
            float sum = 0f;
            float weight = 0f;
            for (int d = -2; d <= 2; d++)
            {
                int b = centre + d;
                if (b < 0 || b >= n) continue;
                float w = 3 - Mathf.Abs(d);
                sum += features.Bands[b] * w;
                weight += w;
            }

            return weight > 0f ? sum / weight : 0f;
        }

        // Keeps the hue of a palette stop and lifts the dark ones, so that every strand reads as light.
        static Color Lift(Color c)
        {
            float value = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = (0.5f + 0.5f * value) / Mathf.Max(value, 0.05f);
            return new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
        }

        static float Follow(float current, float target, float dt, float attack, float release)
        {
            float tau = target > current ? attack : release;
            return current + (target - current) * (1f - Mathf.Exp(-dt / tau));
        }

        // Positions hold (along, across, layer); XrSilkWaves.shader turns them into the cloth.
        static Mesh BuildMesh()
        {
            const int strandVertices = Strands * StrandPoints * 2;
            const int weaveVertices = (WeaveColumns + 1) * (WeaveRows + 1);
            const int moteVertices = Motes * 4;
            const int total = strandVertices + weaveVertices + moteVertices;

            var positions = new Vector3[total];
            var data = new Vector4[total];
            var extra = new Vector4[total];
            var triangles = new int[(Strands * (StrandPoints - 1) + WeaveColumns * WeaveRows + Motes) * 6];
            var random = new System.Random(7);
            int v = 0;
            int t = 0;

            for (int r = 0; r <= WeaveRows; r++)
            {
                for (int c = 0; c <= WeaveColumns; c++)
                {
                    positions[v++] = new Vector3(c / (float)WeaveColumns, r / (float)WeaveRows, 1f);
                }
            }

            for (int r = 0; r < WeaveRows; r++)
            {
                for (int c = 0; c < WeaveColumns; c++)
                {
                    int i = r * (WeaveColumns + 1) + c;
                    Quad(triangles, ref t, i, i + 1, i + WeaveColumns + 1, i + WeaveColumns + 2);
                }
            }

            for (int k = 0; k < Strands; k++)
            {
                float lane = k / (float)(Strands - 1);
                // Every sixth thread is a heavier one; the rest vary a little, as in a real weave.
                // Glint and mote speeds come in whole steps, so their clocks can wrap without anything jumping.
                var thread = new Vector4(
                    6f + 6f * (float)random.NextDouble(),
                    0.125f * random.Next(7, 19),
                    (float)random.NextDouble(),
                    k % 6 == 2 ? 1.45f : 0.7f + 0.35f * (float)random.NextDouble());
                for (int p = 0; p < StrandPoints; p++)
                {
                    float along = p / (float)(StrandPoints - 1);
                    for (int edge = 0; edge < 2; edge++)
                    {
                        positions[v] = new Vector3(along, lane, 0f);
                        data[v] = new Vector4(edge == 0 ? -1f : 1f, 0f, 0f, 0f);
                        extra[v] = thread;
                        v++;
                    }

                    if (p == 0) continue;
                    Quad(triangles, ref t, v - 4, v - 3, v - 2, v - 1);
                }
            }

            for (int m = 0; m < Motes; m++)
            {
                float start = (float)random.NextDouble();
                float lane = random.Next(Strands) / (float)(Strands - 1);
                float speed = random.Next(21) / 20f; // steps of 0.05: see the note on the threads
                float life = (float)random.NextDouble();
                for (int corner = 0; corner < 4; corner++)
                {
                    positions[v + corner] = new Vector3(start, lane, 2f);
                    data[v + corner] = new Vector4((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, speed, life);
                }

                Quad(triangles, ref t, v, v + 1, v + 2, v + 3);
                v += 4;
            }

            var mesh = new Mesh { name = "Silk Cloth", indexFormat = IndexFormat.UInt16 };
            mesh.vertices = positions;
            mesh.SetUVs(0, data);
            mesh.SetUVs(1, extra);
            mesh.triangles = triangles;
            // The real shape only exists on the GPU: a box that holds the cloth through loud music (its folds reach
            // about +-1.1 high and +-0.85 deep at the extreme) and the motes that drift around it.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(Length + 0.2f, 2.2f, 1.7f));
            return mesh;
        }

        static void Quad(int[] triangles, ref int t, int a, int b, int c, int d)
        {
            triangles[t++] = a;
            triangles[t++] = c;
            triangles[t++] = b;
            triangles[t++] = b;
            triangles[t++] = c;
            triangles[t++] = d;
        }
    }
}
