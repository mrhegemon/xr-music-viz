using System;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Northern lights: three translucent curtains arcing round the viewer, drawn as one mesh. The spectrum
    /// runs along the arc (bass in the middle, mirrored outward) and lifts and lights the columns. Each bass
    /// hit sends a swell of light outward, the mids shiver the lower edge and hurry the folds, and the treble
    /// strikes sparks along it. XrAuroraVeil.shader folds the sheets; this class only feeds it a few numbers.
    /// </summary>
    public sealed class AuroraVeilVisual : VisualBase
    {
        static readonly int RayTexId = Shader.PropertyToID("_RayTex");
        static readonly int ArcId = Shader.PropertyToID("_Arc");
        static readonly int LayersId = Shader.PropertyToID("_Layers");
        static readonly int ProfileId = Shader.PropertyToID("_Profile");
        static readonly int RampId = Shader.PropertyToID("_Ramp");
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int DriveId = Shader.PropertyToID("_Drive");

        readonly AuroraVeilSim _sim = new AuroraVeilSim();
        readonly Vector4[] _profile = new Vector4[AuroraVeilSim.ProfileSize];
        readonly Vector4[] _ramp = new Vector4[AuroraVeilSim.Layers * AuroraVeilSim.RampStops];
        GameObject _curtains;
        Mesh _mesh;
        Material _material;
        Texture2D _rays;

        public override string Name => "Aurora Veil";

        // Panel, because a headset hangs the stage almost overhead: left upright there, the curtains are seen
        // from underneath as a few thin lines. The shallow look up keeps the arch on flat screens.
        public override VisualFraming Framing => new VisualFraming(1.7f, 0.1f, 4f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _sim.Reset();
            Shader shader = Shader.Find("XrMusicViz/AuroraVeil");
            if (shader == null)
            {
                // The mesh holds parameters, not positions, so no other shader can stand in.
                Debug.LogError("XrMusicViz: shader XrMusicViz/AuroraVeil is missing.");
                return;
            }

            _rays = BuildRayTexture();
            _mesh = BuildMesh();
            _material = new Material(shader) { name = "Aurora Veil" };
            _material.SetTexture(RayTexId, _rays);
            _material.SetVector(ArcId, new Vector4(AuroraVeilSim.HalfAngle, AuroraVeilSim.CentreZ, AuroraVeilSim.Arch, AuroraVeilSim.EndFade));

            var layers = new Vector4[AuroraVeilSim.Layers];
            for (int i = 0; i < layers.Length; i++)
            {
                float[] d = AuroraVeilSim.LayerData;
                layers[i] = new Vector4(d[i * 4], d[i * 4 + 1], d[i * 4 + 2], d[i * 4 + 3]);
            }

            _material.SetVectorArray(LayersId, layers);

            _curtains = new GameObject("Aurora Curtains");
            _curtains.transform.SetParent(Root, false);
            _curtains.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _curtains.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            _sim.Tick(features, dt);

            for (int i = 0; i < _profile.Length; i++)
            {
                _profile[i] = new Vector4(_sim.Level[i], _sim.Linger[i], _sim.Swell[i], 0f);
            }

            WriteRamp(palette);
            _material.SetVectorArray(ProfileId, _profile);
            _material.SetVectorArray(RampId, _ramp);
            _material.SetVector(ClockId, new Vector4(_sim.FoldClock, _sim.RayClock, _sim.SparkClock, _sim.RippleClock));
            _material.SetVector(DriveId, new Vector4(_sim.Ripple, _sim.Mid, _sim.Sparkle, _sim.Gain));
        }

        // Colour up the curtain: a fringe under the edge, the bright edge, then body, upper and tips.
        void WriteRamp(Palette palette)
        {
            // Palettes that climb from dark to light (Ocean, Ember, Mono) are read backwards, so the
            // lower edge is always the brightest part and the tips fade into the deep colour.
            bool rising = Luminance(palette.Sample(1f)) - Luminance(palette.Sample(0f)) > 0.35f;
            for (int layer = 0; layer < AuroraVeilSim.Layers; layer++)
            {
                for (int stop = 0; stop < AuroraVeilSim.RampStops; stop++)
                {
                    Color c = CreatureDraw.ToVertex(palette.Sample(AuroraVeilSim.RampPosition(rising, layer, stop)));
                    float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    float least = AuroraVeilSim.RampFloor(stop);
                    float gain = peak > 1e-4f && peak < least ? least / peak : 1f;
                    _ramp[layer * AuroraVeilSim.RampStops + stop] = new Vector4(c.r * gain, c.g * gain, c.b * gain, 1f);
                }
            }
        }

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        static Mesh BuildMesh()
        {
            int vertices = AuroraVeilSim.VertexCount;
            var grid = new float[vertices * 3];
            var spark = new float[vertices * 4];
            var twinkle = new float[vertices * 4];
            var triangles = new int[AuroraVeilSim.IndexCount];
            AuroraVeilSim.BuildGeometry(grid, spark, twinkle, triangles);

            var positions = new Vector3[vertices];
            var uv0 = new Vector4[vertices];
            var uv1 = new Vector4[vertices];
            for (int i = 0; i < vertices; i++)
            {
                positions[i] = new Vector3(grid[i * 3], grid[i * 3 + 1], grid[i * 3 + 2]);
                uv0[i] = new Vector4(spark[i * 4], spark[i * 4 + 1], spark[i * 4 + 2], spark[i * 4 + 3]);
                uv1[i] = new Vector4(twinkle[i * 4], twinkle[i * 4 + 1], twinkle[i * 4 + 2], twinkle[i * 4 + 3]);
            }

            var mesh = new Mesh { name = "Aurora Veil" };
            mesh.indexFormat = vertices > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = positions;
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.triangles = triangles;
            // Set by hand: the vertex positions are parameters, the shader places them. The box holds the
            // widest folds and the tallest columns at full level and swell.
            mesh.bounds = new Bounds(new Vector3(0f, 0.35f, -0.35f), new Vector3(4.5f, 2.3f, 1.8f));
            return mesh;
        }

        static Texture2D BuildRayTexture()
        {
            byte[] data = AuroraVeilSim.BuildRays();
            var pixels = new Color32[AuroraVeilSim.RayTexels];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(data[i * 4], data[i * 4 + 1], data[i * 4 + 2], data[i * 4 + 3]);
            }

            var texture = new Texture2D(AuroraVeilSim.RayTexels, 1, TextureFormat.RGBA32, true, true)
            {
                name = "Aurora Rays",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_curtains);
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            CreatureDraw.DestroyOwned(_rays);
            _curtains = null;
            _mesh = null;
            _material = null;
            _rays = null;
        }
    }

    /// <summary>
    /// The engine-free half of <see cref="AuroraVeilVisual"/>: the curtain geometry, the ray texture, and each
    /// frame's spectrum profile along the arc, travelling swells and animation clocks. Tick does not allocate.
    /// </summary>
    sealed class AuroraVeilSim
    {
        public const int Layers = 3;
        public const int RampStops = 5;
        public const int ProfileSize = 64;      // matches _Profile[64] in the shader
        public const int Columns = 240;
        public const int Rows = 22;             // two under the lower edge, the edge, 19 up the column
        public const int SparkCount = 440;
        public const int RayTexels = 512;

        public const float HalfAngle = 0.959931f;   // 55 degrees: a 110 degree arc, 3.6 m across
        public const float CentreZ = -2.18f;        // the arc curves round a point near the viewer
        public const float Arch = 0.18f;            // the middle rides higher than the ends
        public const float EndFade = 0.13f;         // share of the arc over which each end dissolves

        // Per sheet, front to back: radius, height of the lower edge, full column height, strength of light.
        public static readonly float[] LayerData =
        {
            1.96f, -0.56f, 0.94f, 0.78f,
            2.18f, -0.46f, 1.14f, 0.64f,
            2.42f, -0.36f, 1.26f, 0.54f
        };

        const float FoldPeriod = 628.318531f;   // 200 pi: every fold rate in the shader has two decimals
        const float SwellSpeed = 1.3f;          // arc halves per second
        const int MaxSwells = 4;

        // Palette positions for fringe, edge, body, upper and tips.
        static readonly float[] Falling = { 0.95f, 0.00f, 0.14f, 0.45f, 0.68f };
        static readonly float[] Rising = { 0.34f, 0.82f, 0.60f, 0.38f, 0.16f };

        public readonly float[] Level = new float[ProfileSize];     // column level, middle (0) to end (63)
        public readonly float[] Linger = new float[ProfileSize];    // the same with a long tail, for the back sheet
        public readonly float[] Swell = new float[ProfileSize];     // light travelling outward from bass hits

        public float FoldClock { get; private set; }
        public float RayClock { get; private set; }
        public float SparkClock { get; private set; }
        public float RippleClock { get; private set; }
        public float Ripple { get; private set; }
        public float Mid { get; private set; }
        public float Sparkle { get; private set; }
        public float Gain { get; private set; }

        readonly float[] _raw = new float[ProfileSize];
        readonly float[] _swellAge = new float[MaxSwells];
        readonly float[] _swellStrength = new float[MaxSwells];
        int _nextSwell;
        float _time;
        float _awake;
        float _mid;
        float _loudness;

        public static int VertexCount => Layers * Columns * Rows + SparkCount * 4;
        public static int IndexCount => Layers * (Columns - 1) * (Rows - 1) * 6 + SparkCount * 6;

        public void Reset()
        {
            _nextSwell = 0;
            _time = 0f;
            _awake = 0f;
            _mid = 0f;
            _loudness = 0f;
            FoldClock = RayClock = SparkClock = RippleClock = 0f;
            Ripple = Mid = 0f;
            Sparkle = 0.2f;
            Gain = 0.85f;
            Array.Clear(_swellAge, 0, MaxSwells);
            Array.Clear(_swellStrength, 0, MaxSwells);
            Array.Clear(Swell, 0, ProfileSize);
            for (int i = 0; i < ProfileSize; i++) Level[i] = Linger[i] = Idle(i / (ProfileSize - 1f), 0f);
        }

        public void Tick(AudioFeatures features, float dt)
        {
            dt = CoreMath.Clamp(dt, 0f, 0.1f);
            _time = Wrap(_time + dt, FoldPeriod);   // the idle waves repeat exactly over this period too
            _awake += ((features.Silent ? 0f : 1f) - _awake) * CoreMath.SmoothingFactor(dt, 0.8f);

            _mid = Follow(_mid, features.Mid, dt, 0.06f, 0.4f);
            _loudness = Follow(_loudness, features.Loudness, dt, 0.25f, 0.25f);
            Mid = _mid * _awake;
            Ripple = Follow(Ripple, features.MidHit * _awake, dt, 0.03f, 0.12f);
            float sparks = CoreMath.Lerp(0.24f, 0.2f + 0.9f * features.Treble + 0.8f * features.TrebleHit, _awake);
            Sparkle = Follow(Sparkle, CoreMath.Clamp01(sparks), dt, 0.03f, 0.2f);
            Gain = CoreMath.Lerp(0.9f, 0.82f + 0.2f * _loudness, _awake);

            FoldClock = Wrap(FoldClock + dt * (0.8f + 1.6f * Mid + 0.8f * Ripple), FoldPeriod);
            RayClock = Wrap(RayClock + dt * (0.7f + 2f * Mid + 1.2f * Ripple), 1000f);
            SparkClock = Wrap(SparkClock + dt * (1f + 0.6f * Sparkle), 100f);
            RippleClock = Wrap(RippleClock + dt, FoldPeriod);

            UpdateColumns(features, dt);
            UpdateSwells(features, dt);
        }

        // The spectrum along half the arc; the shader mirrors it about the middle.
        void UpdateColumns(AudioFeatures features, float dt)
        {
            float[] bands = features.Bands;
            int last = bands.Length - 1;
            for (int i = 0; i < ProfileSize; i++)
            {
                float at = i / (ProfileSize - 1f) * last;
                int b = (int)at;
                _raw[i] = CoreMath.Lerp(bands[b], bands[Math.Min(b + 1, last)], at - b);
            }

            float attack = CoreMath.SmoothingFactor(dt, 0.045f);
            float release = CoreMath.SmoothingFactor(dt, 0.3f);
            float tail = CoreMath.SmoothingFactor(dt, 1.4f);
            for (int i = 0; i < ProfileSize; i++)
            {
                float d = i / (ProfileSize - 1f);
                float v = 0.25f * _raw[Math.Max(i - 1, 0)] + 0.5f * _raw[i] + 0.25f * _raw[Math.Min(i + 1, ProfileSize - 1)];
                float music = CoreMath.Clamp01(MathF.Pow(CoreMath.Clamp01(v), 1.1f) * (1f + 0.5f * d));
                float least = 0.1f + 0.14f * d;   // the quiet top of the spectrum keeps the ends alive
                float target = CoreMath.Lerp(Idle(d, _time), least + (1f - least) * music, _awake);
                Level[i] += (target - Level[i]) * (target > Level[i] ? attack : release);
                Linger[i] += (Level[i] - Linger[i]) * (Level[i] > Linger[i] ? attack : tail);
            }
        }

        // A bass hit starts a band of light in the middle that runs out to both ends.
        void UpdateSwells(AudioFeatures features, float dt)
        {
            for (int s = 0; s < MaxSwells; s++)
            {
                if (_swellStrength[s] <= 0f) continue;
                _swellAge[s] += dt;
                if (_swellAge[s] * SwellSpeed > 1.4f) _swellStrength[s] = 0f;
            }

            if (features.Beat && !features.Silent)
            {
                _swellAge[_nextSwell] = 0f;
                _swellStrength[_nextSwell] = 0.55f + 0.45f * CoreMath.Clamp01(features.BeatStrength);
                _nextSwell = (_nextSwell + 1) % MaxSwells;
            }

            for (int i = 0; i < ProfileSize; i++)
            {
                float d = i / (ProfileSize - 1f);
                // the kick also lands in the middle at once, on its envelope
                float light = 0.32f * features.BassHit * _awake * MathF.Exp(-d * d * 16f);
                for (int s = 0; s < MaxSwells; s++)
                {
                    if (_swellStrength[s] <= 0f) continue;
                    float front = _swellAge[s] * SwellSpeed - 0.03f;
                    float x = (d - front) / (d > front ? 0.06f : 0.17f);   // sharp ahead, long tail behind
                    float life = CoreMath.Clamp01(_swellAge[s] / 0.05f) * CoreMath.Clamp01((1.3f - front) / 0.65f);
                    light += _swellStrength[s] * life * MathF.Exp(-x * x);
                }

                Swell[i] = MathF.Min(light, 1.2f);
            }
        }

        // Silence: slow, low waves of light.
        static float Idle(float d, float time)
        {
            return 0.36f + 0.14f * MathF.Sin(d * 7f - time * 0.7f) + 0.09f * MathF.Sin(d * 17f + time * 0.43f);
        }

        static float Follow(float current, float target, float dt, float attack, float release)
        {
            return current + (target - current) * CoreMath.SmoothingFactor(dt, target > current ? attack : release);
        }

        static float Wrap(float value, float period) => value >= period ? value - period : value;

        public static float RampPosition(bool rising, int layer, int stop)
        {
            float t = rising ? Rising[stop] : Falling[stop];
            if (stop > 0) t += (rising ? -0.09f : 0.09f) * layer;   // farther sheets lean toward the tip colours
            return CoreMath.Clamp01(t);
        }

        /// <summary>Least brightness (linear, largest channel) per ramp stop, so dim palettes still glow.</summary>
        public static float RampFloor(int stop)
        {
            switch (stop)
            {
                case 1: return 0.85f;
                case 2: return 0.62f;
                case 3: return 0.55f;
                case 4: return 0.45f;
                default: return 0.5f;
            }
        }

        /// <summary>
        /// Curtain vertices carry parameters: grid = (along the arc 0..1, height, sheet), where height is metres
        /// under the lower edge when negative and a share of the column when positive; spark stays zero. Each
        /// spark is a quad: grid = (along, metres above the edge, sheet), spark = (corner x, corner y, 1, half
        /// size), twinkle = (phase, rate, the treble level that wakes it, 0).
        /// </summary>
        public static void BuildGeometry(float[] grid, float[] spark, float[] twinkle, int[] triangles)
        {
            int v = 0;
            int t = 0;
            for (int layer = 0; layer < Layers; layer++)
            {
                int first = v;
                for (int row = 0; row < Rows; row++)
                {
                    float height = row == 0 ? -0.07f : row == 1 ? -0.032f : MathF.Pow((row - 2) / (Rows - 3f), 1.35f);
                    for (int column = 0; column < Columns; column++)
                    {
                        grid[v * 3] = column / (Columns - 1f);
                        grid[v * 3 + 1] = height;
                        grid[v * 3 + 2] = layer;
                        v++;
                    }
                }

                for (int row = 0; row < Rows - 1; row++)
                {
                    for (int column = 0; column < Columns - 1; column++)
                    {
                        int i = first + row * Columns + column;
                        triangles[t++] = i;
                        triangles[t++] = i + Columns;
                        triangles[t++] = i + 1;
                        triangles[t++] = i + 1;
                        triangles[t++] = i + Columns;
                        triangles[t++] = i + Columns + 1;
                    }
                }
            }

            uint seed = 0x2F6E2B1u;
            for (int n = 0; n < SparkCount; n++)
            {
                float pick = Next(ref seed);
                int layer = pick < 0.5f ? 0 : pick < 0.8f ? 1 : 2;
                float along = 0.03f + 0.94f * Next(ref seed);
                float lift = -0.012f + 0.05f * Next(ref seed);
                if (Next(ref seed) < 0.18f) lift += 0.24f * Next(ref seed);     // a few drift up into the drape
                float size = Next(ref seed);
                size = 0.022f + 0.03f * size * size;
                float phase = Next(ref seed);
                float rate = MathF.Round(35f + 85f * Next(ref seed)) / 100f;    // two decimals, so the clock can wrap
                float wakes = 0.04f + 0.9f * Next(ref seed);

                for (int corner = 0; corner < 4; corner++)
                {
                    int i = v + corner;
                    grid[i * 3] = along;
                    grid[i * 3 + 1] = lift;
                    grid[i * 3 + 2] = layer;
                    spark[i * 4] = (corner & 1) == 0 ? -1f : 1f;
                    spark[i * 4 + 1] = (corner & 2) == 0 ? -1f : 1f;
                    spark[i * 4 + 2] = 1f;
                    spark[i * 4 + 3] = size;
                    twinkle[i * 4] = phase;
                    twinkle[i * 4 + 1] = rate;
                    twinkle[i * 4 + 2] = wakes;
                }

                triangles[t++] = v;
                triangles[t++] = v + 2;
                triangles[t++] = v + 1;
                triangles[t++] = v + 1;
                triangles[t++] = v + 2;
                triangles[t++] = v + 3;
                v += 4;
            }
        }

        /// <summary>
        /// One row of tiling noise, RGBA: r fine rays, g how high each ray reaches, b broad patches.
        /// Sampled with mipmaps, so the rays stay calm at a distance.
        /// </summary>
        public static byte[] BuildRays()
        {
            var data = new byte[RayTexels * 4];
            uint seed = 0x9E3779B9u;
            float[] fine = Lattice(96, ref seed);
            float[] finer = Lattice(192, ref seed);
            float[] reach = Lattice(44, ref seed);
            float[] reachFine = Lattice(120, ref seed);
            float[] broad = Lattice(9, ref seed);
            float[] broadFine = Lattice(23, ref seed);
            for (int i = 0; i < RayTexels; i++)
            {
                float at = i / (float)RayTexels;
                float r = 0.55f * Value(fine, at) + 0.45f * Value(finer, at);
                float g = 0.6f * Value(reach, at) + 0.4f * Value(reachFine, at);
                float b = 0.65f * Value(broad, at) + 0.35f * Value(broadFine, at);
                float sharp = CoreMath.Clamp01((r - 0.28f) / 0.5f);
                data[i * 4] = ToByte(sharp * sharp * (3f - 2f * sharp));
                data[i * 4 + 1] = ToByte((g - 0.5f) * 1.8f + 0.5f);
                data[i * 4 + 2] = ToByte((b - 0.5f) * 1.7f + 0.5f);
                data[i * 4 + 3] = 255;
            }

            return data;
        }

        static float[] Lattice(int cells, ref uint seed)
        {
            var values = new float[cells];
            for (int i = 0; i < cells; i++) values[i] = Next(ref seed);
            return values;
        }

        // Smooth value noise that repeats once over 0..1.
        static float Value(float[] lattice, float at)
        {
            float x = at * lattice.Length;
            int i = (int)x;
            float f = x - i;
            f = f * f * (3f - 2f * f);
            return CoreMath.Lerp(lattice[i % lattice.Length], lattice[(i + 1) % lattice.Length], f);
        }

        static byte ToByte(float value) => (byte)(CoreMath.Clamp01(value) * 255f + 0.5f);

        // xorshift: repeatable, and leaves UnityEngine.Random alone.
        static float Next(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (seed >> 8) * (1f / 16777216f);
        }
    }
}
