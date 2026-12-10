using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A synthwave landscape: neon-grid mountains either side of a road that runs to a striped sun, under a
    /// canopy of glowing arcs and stars. The spectrum is mirrored outward from the road, so treble raises
    /// foothills at the kerb and bass raises the far-out peaks; both ranges read the same spectrum, and the land
    /// flows away from the viewer, a few seconds of music on its way to the horizon. A bass beat swells the sun,
    /// throws an arc across the sky and sends a ring of light over the ground; mids light the standing arcs and
    /// hi-hats make the stars glint. One draw call.
    /// </summary>
    public sealed class SynthwaveCanopyVisual : VisualBase
    {
        const int SideCells = 26;
        const int RoadCells = 4;
        const int Columns = SideCells * 2 + RoadCells + 1;
        const int Rows = 40;
        const int KickArcs = 4;                              // LAND_KICKS in XrSynthwaveCanopy.shader
        const int Arcs = 8;                                  // LAND_ARCS: the kick arcs, then the standing ones
        const int ArcSteps = 64;
        const int Stars = 230;
        const float RowsPerSecond = 13f;
        const float HalfWidth = 1.5f;
        const float Road = 0.22f;
        const float NearZ = -1.5f;
        const float Depth = 2.6f;
        const float GroundY = -0.34f;
        const float MountainHeight = 0.62f;
        const float SunRadius = 0.78f;
        const float SunZ = 1.2f;
        const float SpectrumReach = 0.84f;                   // the spectrum spans this much of each side; the rest slopes away
        const float DashPeriod = 0.24f;                      // the road's dashes, as in the shader
        const float ClockWrap = 400f * Mathf.PI;             // every slow swing completes whole cycles, so nothing jumps

        static readonly int HistoryId = Shader.PropertyToID("_History");
        static readonly int LandId = Shader.PropertyToID("_Land");
        static readonly int Land2Id = Shader.PropertyToID("_Land2");
        static readonly int DriveId = Shader.PropertyToID("_Drive");
        static readonly int FlowId = Shader.PropertyToID("_Flow");
        static readonly int ArcId = Shader.PropertyToID("_Arc");
        static readonly int ShockId = Shader.PropertyToID("_Shock");
        static readonly int NearId = Shader.PropertyToID("_Near");
        static readonly int FarId = Shader.PropertyToID("_Far");
        static readonly int SunLowId = Shader.PropertyToID("_SunLow");
        static readonly int SunHighId = Shader.PropertyToID("_SunHigh");
        static readonly int SkyId = Shader.PropertyToID("_Sky");

        readonly float[] _raw = new float[Columns];
        readonly float[] _held = new float[Columns];
        readonly Vector4[] _arc = new Vector4[Arcs];
        readonly Vector4[] _shock = new Vector4[KickArcs];
        readonly float[] _arcAge = new float[KickArcs];
        readonly float[] _arcPeak = new float[KickArcs];

        SpectrogramHistory _history;
        Material _material;
        Mesh _mesh;
        Transform _land;
        Palette _palette;
        float _time, _dash, _stripes, _sparkle, _mids, _bass, _pump, _loud;

        public override string Name => "Synthwave Canopy";

        // Ground: it has a floor, so it hangs below the eyes and is looked down on. The box is what the flat screen
        // fits: the land and the canopy over it, which is wider than it is tall and deep.
        public override VisualFraming Framing => new VisualFraming(2.1f, 0.28f, -17f, StagePlacement.Ground, 1.7f, 1.45f, 0.5f);

        protected override void OnBuild()
        {
            _time = _dash = _stripes = _sparkle = _mids = _bass = _pump = _loud = 0f;
            _palette = null;
            System.Array.Clear(_raw, 0, _raw.Length);
            System.Array.Clear(_held, 0, _held.Length);
            System.Array.Clear(_arc, 0, _arc.Length);
            System.Array.Clear(_shock, 0, _shock.Length);
            System.Array.Clear(_arcPeak, 0, _arcPeak.Length);
            for (int k = 0; k < KickArcs; k++) _arcAge[k] = 10f;

            Shader shader = Shader.Find("XrMusicViz/SynthwaveCanopy");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/SynthwaveCanopy is missing.");
                return;
            }

            _history = new SpectrogramHistory("Synthwave Canopy", Columns, Rows, RowsPerSecond);
            // Start with rolling country rather than a flat plain.
            for (int row = 0; row < Rows; row++)
            {
                WriteLand(null, true, 0f);
                _history.Advance(1.001f / RowsPerSecond);
            }

            _material = new Material(shader) { name = "Synthwave Canopy" };
            _material.SetTexture(HistoryId, _history.Texture);
            _material.SetVector(LandId, new Vector4(HalfWidth, Road, NearZ, Depth));
            _material.SetVector(Land2Id, new Vector4(GroundY, Rows, 0f, MountainHeight));
            _mesh = BuildMesh();
            _land = SpectrogramHistory.Attach(Root, "Synthwave", _mesh, _material).transform;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time = Mathf.Repeat(_time + dt, ClockWrap);
            bool silent = features.Silent;
            _bass = silent ? _bass * Mathf.Exp(-dt * 8f) : features.BassHit;
            // The sun swells over a few frames rather than in one, then eases back with the kick.
            _pump += (_bass - _pump) * (1f - Mathf.Exp(-dt * 40f));
            _loud += ((silent ? 0f : features.Loudness) - _loud) * (1f - Mathf.Exp(-dt * 10f));
            float sparkle = silent ? 0f : Mathf.Clamp01(features.TrebleHit + 0.35f * features.Treble);
            _sparkle += (sparkle - _sparkle) * (1f - Mathf.Exp(-dt * 14f));
            float mids = silent ? 0.12f : Mathf.Clamp01(0.5f * features.Mid + 0.7f * features.MidHit);
            _mids += (mids - _mids) * (1f - Mathf.Exp(-dt * 14f));

            if (!ReferenceEquals(palette, _palette)) Recolor(palette);

            // The land drifts away; livelier music drifts it faster.
            float speed = silent ? 0.45f : 0.8f + 0.4f * features.Energy;
            WriteLand(features, silent, dt);
            _history.Advance(dt * speed);
            _dash = Mathf.Repeat(_dash + dt * speed * RowsPerSecond * Depth / (Rows - 1), DashPeriod);
            _stripes = Mathf.Repeat(_stripes + dt * 0.35f, 1f);
            UpdateArcs(features, silent, dt);

            float swell = SunRadius * (1f + 0.15f * _pump + 0.02f * _loud + 0.012f * Mathf.Sin(_time * 0.7f));
            _material.SetVector(Land2Id, new Vector4(GroundY, Rows, _history.Phase, MountainHeight));
            _material.SetVector(DriveId, new Vector4(_bass, _sparkle, _loud, _time));
            _material.SetVector(FlowId, new Vector4(_dash, swell, SunZ, _stripes));
            _material.SetVectorArray(ArcId, _arc);
            _material.SetVectorArray(ShockId, _shock);

            // A slow turn of a few degrees for parallax.
            _land.localRotation = Quaternion.Euler(0f, Mathf.Sin(_time * 0.09f) * 5f, 0f);
        }

        protected override void OnTeardown()
        {
            _history?.Destroy();
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _history = null;
            _mesh = null;
            _material = null;
            _land = null;
            _palette = null;
        }

        // One row of mountains. Red: height. Green: a beat. Both ranges read the same spectrum and the same slow
        // sculpting, so they mirror each other across the road, and each column eases toward its height rather than
        // jumping to it, so a ridge has slopes instead of spikes.
        void WriteLand(AudioFeatures features, bool silent, float dt)
        {
            int row = _history.Pushed;
            bool snap = features == null;
            float attack = snap ? 1f : 1f - Mathf.Exp(-dt * 30f);
            float release = snap ? 1f : 1f - Mathf.Exp(-dt * 7f);
            for (int c = 0; c < Columns; c++)
            {
                float side = Mathf.Abs(ColumnX(c)) - Road;
                if (side <= 0.001f)
                {
                    _raw[c] = 0f;
                    _held[c] = 0f;
                    continue;
                }

                int mirror = Mathf.Min(c, Columns - 1 - c);
                float out01 = side / (HalfWidth - Road);       // 0 at the kerb, 1 at the outer edge
                float foot = Mathf.SmoothStep(0f, 1f, out01 * 5f);
                // Slow, smooth variation from ridge to ridge: no grain, so the spectrum stays readable.
                float sculpt = 0.82f + 0.36f * Noise(mirror * 0.27f, row * 0.085f);
                float goal;
                if (silent)
                {
                    float roll = Mathf.Sin(mirror * 0.46f + row * 0.19f) * Mathf.Sin(mirror * 0.19f - row * 0.11f);
                    goal = out01 * (0.1f + 0.09f * roll) * sculpt;
                }
                else
                {
                    float span = Mathf.Clamp01(out01 / SpectrumReach);
                    float u = (1f - span) * 0.86f;             // treble by the road, bass far out
                    float treble = Mathf.SmoothStep(0f, 1f, (u - 0.45f) / 0.45f);
                    float level = VisualUtil.BandRange(features, u - 0.04f, u + 0.04f) * (1f + 0.55f * treble);
                    float shaped = Mathf.Pow(Mathf.Clamp01((level - Mathf.Lerp(0.2f, 0.07f, treble)) / 0.68f), 1.5f);
                    float tall = Mathf.Lerp(0.16f, 0.5f, span);
                    goal = tall * shaped * sculpt;
                }

                // Past the spectrum's reach the land slopes down to the floor, so the ranges end in a slope, not a cliff.
                goal *= foot * (1f - Smooth(SpectrumReach, 1f, out01));
                _held[c] += (goal - _held[c]) * (goal > _held[c] ? attack : release);
                _raw[c] = _held[c];
            }

            byte beat = !silent && features != null && features.Beat
                ? SpectrogramHistory.Byte(0.7f + 0.3f * features.BeatStrength)
                : (byte)0;
            for (int c = 0; c < Columns; c++)
            {
                float height = _raw[c];
                if (height > 0f)
                {
                    int left = c > 0 ? c - 1 : c;
                    int right = c < Columns - 1 ? c + 1 : c;
                    height = 0.2f * _raw[left] + 0.6f * height + 0.2f * _raw[right];
                }

                _history.Frame[c] = new Color32(SpectrogramHistory.Byte(height / MountainHeight), beat, 0, 255);
            }
        }

        void UpdateArcs(AudioFeatures features, bool silent, float dt)
        {
            for (int k = 0; k < KickArcs; k++) _arcAge[k] += dt;
            if (features.Beat && !silent)
            {
                // The faintest arc is the one that gives way, so a close pair of kicks never cuts a bright one off.
                int slot = 0;
                float weakest = float.MaxValue;
                for (int k = 0; k < KickArcs; k++)
                {
                    float left = KickStrength(k);
                    if (left >= weakest) continue;
                    weakest = left;
                    slot = k;
                }

                _arcAge[slot] = 0f;
                _arcPeak[slot] = 0.6f + 0.4f * features.BeatStrength;
            }

            for (int k = 0; k < KickArcs; k++)
            {
                float age = _arcAge[k];
                float strength = KickStrength(k);
                float radius = SunRadius + 0.07f + 1.2f * (1f - Mathf.Exp(-age * 2.2f));
                float core = 0.007f + 0.011f * strength;
                _arc[k] = new Vector4(radius, strength, core * 7f, core);

                // The same kick runs over the ground, from under the sun toward the viewer.
                float ground = 0.15f + 2.9f * (1f - Mathf.Exp(-age * 1.3f));
                float fade = 1f - Smooth(0.05f, 1.3f, age);
                _shock[k] = new Vector4(ground, _arcPeak[k] * fade, 0.07f + 0.1f * age, 0f);
            }

            // Standing arcs make the canopy of the sky; they light with the mids, one after another.
            for (int k = 0; k < Arcs - KickArcs; k++)
            {
                float breathe = 0.5f + 0.5f * Mathf.Sin(_time * 0.9f - k * 1.6f);
                float strength = 0.15f + 0.09f * breathe + _mids * (0.52f - 0.08f * k);
                _arc[KickArcs + k] = new Vector4(SunRadius + 0.3f + 0.31f * k, strength, 0.04f, 0.0055f + 0.0015f * k);
            }
        }

        // The arc holds its full light for a moment, then fades out over most of a second.
        float KickStrength(int k) => _arcPeak[k] * (1f - Mathf.SmoothStep(0f, 1f, (_arcAge[k] - 0.3f) / 0.85f));

        void Recolor(Palette palette)
        {
            _palette = palette;
            _material.SetVector(NearId, CreatureDraw.ToVertex(Vivid(palette.Sample(1f))));
            _material.SetVector(FarId, CreatureDraw.ToVertex(Vivid(palette.Sample(0.333f))));
            _material.SetVector(SunLowId, CreatureDraw.ToVertex(Vivid(palette.Sample(0.333f))));
            _material.SetVector(SunHighId, CreatureDraw.ToVertex(Vivid(palette.Sample(0f))));
            _material.SetVector(SkyId, CreatureDraw.ToVertex(Vivid(palette.Sample(0.667f))));
        }

        // A palette stop at full strength: a dark first stop (Mono's) still has to shine as the sun and the peaks.
        static Color Vivid(Color c)
        {
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = peak > 0.01f ? Mathf.Min(6f, 1f / peak) : 1f;
            return new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
        }

        // The shader's smoothstep: 0 below the first edge, 1 above the second, eased between them. (Mathf.SmoothStep
        // is something else: it eases a lerp between its first two arguments.)
        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float ColumnX(int c)
        {
            if (c <= SideCells) return -HalfWidth + (HalfWidth - Road) * c / SideCells;
            if (c < SideCells + RoadCells) return -Road + 2f * Road * (c - SideCells) / RoadCells;
            return Road + (HalfWidth - Road) * (c - SideCells - RoadCells) / SideCells;
        }

        static float Hash(int a, int b)
        {
            uint h = unchecked((uint)(a * 374761393 + b * 668265263));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h >> 8) & 0xffff) / 65535f;
        }

        // Smooth value noise, 0..1: a hash on a lattice with the corners blended.
        static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float low = Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx);
            float high = Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx);
            return Mathf.Lerp(low, high, fy);
        }

        static Mesh BuildMesh()
        {
            var mesh = new SpectrogramMesh(Stars + Arcs * ArcSteps + 1 + 1 + (Columns - 1) * (Rows - 1));

            // Painted from the back: the sun and its glow, stars, arcs, horizon, then the land from the far row to the
            // near one.
            var sun = new Vector3(0f, 0f, 1f);
            mesh.Quad(sun, new Vector4(-1f, 0f, 0f, 0f), sun, new Vector4(1f, 0f, 0f, 0f),
                sun, new Vector4(-1f, 1f, 0f, 0f), sun, new Vector4(1f, 1f, 0f, 0f));

            // A wide dome of stars over the sun and the land, the middle of it kept clear of the sun and its glow.
            var random = new System.Random(41);
            for (int s = 0; s < Stars; )
            {
                float x = (float)random.NextDouble() * 6.4f - 3.2f;
                float y = (float)random.NextDouble() * 2.0f + 0.1f;
                if (x * x + y * y < 1.15f * 1.15f) continue;
                float seed = (float)random.NextDouble();
                float size = (float)random.NextDouble();
                var at = new Vector3(x, GroundY + y, 4f);
                mesh.Quad(at, new Vector4(-1f, -1f, seed, size), at, new Vector4(1f, -1f, seed, size),
                    at, new Vector4(-1f, 1f, seed, size), at, new Vector4(1f, 1f, seed, size));
                s++;
            }

            var arc = new Vector3(0f, 0f, 3f);
            for (int k = 0; k < Arcs; k++)
            {
                for (int i = 0; i < ArcSteps; i++)
                {
                    float a0 = Mathf.PI * i / ArcSteps;
                    float a1 = Mathf.PI * (i + 1) / ArcSteps;
                    mesh.Quad(arc, new Vector4(-1f, a0, k, 0f), arc, new Vector4(1f, a0, k, 0f),
                        arc, new Vector4(-1f, a1, k, 0f), arc, new Vector4(1f, a1, k, 0f));
                }
            }

            mesh.Quad(new Vector3(-1f, 0f, 2f), new Vector4(-1f, 0f, 0f, 0f), new Vector3(1f, 0f, 2f), new Vector4(-1f, 0f, 0f, 0f),
                new Vector3(-1f, 0f, 2f), new Vector4(1f, 0f, 0f, 0f), new Vector3(1f, 0f, 2f), new Vector4(1f, 0f, 0f, 0f));

            // Each row from the horizon to the viewer, and within it each side from its outer edge towards the
            // road (the mountains nearer the road stand in front), then the road itself.
            for (int row = Rows - 2; row >= 0; row--)
            {
                for (int i = 0; i < Columns - 1; i++)
                {
                    int c = i < SideCells ? i
                        : i < SideCells * 2 ? Columns - 2 - (i - SideCells)
                        : SideCells + (i - SideCells * 2);
                    float x0 = ColumnX(c);
                    float x1 = ColumnX(c + 1);
                    mesh.Quad(new Vector3(x0, 0f, 0f), new Vector4(c, row, 0f, 0f), new Vector3(x1, 0f, 0f), new Vector4(c + 1, row, 0f, 0f),
                        new Vector3(x0, 0f, 0f), new Vector4(c, row + 1, 0f, 0f), new Vector3(x1, 0f, 0f), new Vector4(c + 1, row + 1, 0f, 0f));
                }
            }

            // The land and the sun. The wide dome of stars and the arcs over the sun reach past this: the box only has
            // to overlap the view for the mesh to draw, and a tight one lets a camera framing it come in close.
            return mesh.Build("Synthwave Canopy",
                new Bounds(new Vector3(0f, 0.1f, 0.0f), new Vector3(2.8f, 1.2f, 2.6f)));
        }
    }
}
