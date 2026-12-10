using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A classic equaliser seen head-on, built as a skyline of LED cells: 48 columns across three metres (bass at
    /// the left, treble at the right), each a stack of 32 rounded cells that light from the bottom up as its band
    /// rises. Every column is lifted toward its own recent peak and gated by its own noise floor, so each stands
    /// at its own honest height (a band with nothing in it simply stays dark), and when a track has nothing
    /// above some frequency the display widens its axis a little so the columns are not left dead. Colour climbs
    /// the palette up each column and drifts slowly across the wall, a kick pushes it toward the hot end for a
    /// moment, a white-hot cap hangs over each column and falls, and the lower rows are mirrored in the floor with
    /// a pool of light under the lit columns. Behind the wall stands a second, dimmer, softer skyline of towers
    /// that follows the music slowly; over it hang a few stars that glitter with the highs. A kick sends a swell
    /// up all the columns, the mids send a ring out from the middle, and in silence the columns settle into a
    /// low, slow wave.
    /// One mesh and one draw call (XrMusicViz/SkylineEqualizer): nothing in the mesh is ever rewritten, the
    /// levels, caps and colours reach the shader as arrays.
    /// </summary>
    public sealed class SkylineEqualizerVisual : VisualBase
    {
        // Layout in metres. The shader knows the same numbers (CELL_HX, PITCH_Y, FLOOR_Y and the others).
        const int Columns = 48;
        const int Rows = 32;
        const int Mirrors = 12;              // rows reflected in the floor (MIRROR_ROWS in the shader)
        const int Towers = 24;               // the back skyline, two columns to a tower
        const int Stars = 96;
        const int RampSize = 24;
        const float CellHalfH = 0.015f;      // cells are 0.056 x 0.030 with 0.008 gaps (CELL_HX, CELL_HY in the shader)
        const float PitchX = 0.064f;
        const float PitchY = 0.039f;
        const float FloorY = -0.40f;         // the floor line
        const float RowZero = FloorY + 0.018f;   // bottom edge of the first row
        const float FloorExtra = 0.09f;      // the floor line runs this far past the outer columns
        const float BackScale = 1.3f;        // the towers behind are this much larger
        const float TowerPitch = 2f * PitchX * BackScale;
        const float WashY = 0.22f;
        const float StarSpread = 2.55f;      // stars hang over this width, and from StarBase upward
        const float StarBase = 0.45f;
        const float StarRise = 1.2f;

        // The column model: how a band becomes a height.
        const float ReferenceFall = 0.07f;   // the per-column peak that a band is measured against falls this fast (per second)
        const float ReferenceStart = 0.30f;
        const float ReferenceMin = 0.12f;    // never measured against less than this, so noise is not blown up
        const float GateFrom = 0.03f;        // a column whose own peak stays below this has no signal and idles
        const float GateTo = 0.09f;
        // Spectral tilt in how hard the range is stretched: the bass columns keep the bottom fifth of their own range dark
        // and are expanded (so the beat punches), the treble, which is noise-like and sparse, is stretched much less, so it
        // reads as a busy sparkle instead of a few lone spikes.
        const float Contrast = 0.2f;
        const float ContrastEnd = 0.03f;
        const float Expo = 1.25f;
        const float ExpoEnd = 1.0f;
        const float TargetTop = 0.92f;       // the tallest a column goes: a little less toward the treble end
        const float TargetEnd = 0.84f;
        const float CeilingLow = 0.90f;      // and each column's ceiling is a fixed few percent apart from its neighbours', like the
        const float CeilingSpan = 0.12f;     // roofs of a skyline, so a clipped bass plateau does not read as one flat block
        const float PeakFall = 0.03f;        // the slow band peaks that tell how far up the spectrum a track reaches
        const float LiveThreshold = 0.12f;
        const float LearnTime = 1.2f;        // seconds of music before the axis may widen
        const float MinZoom = 0.78f;         // the axis never shows less than this much of the spectrum
        const float ZoomUp = 0.6f;           // seconds to give the spectrum back (the track grew brighter)
        const float ZoomDown = 2.2f;         // seconds to narrow the axis (the track lost its top)

        // Motion.
        const int Waves = 4;
        const int Rings = 2;
        const float WaveLife = 0.34f;        // a swell crosses the display in about a quarter second
        const float WaveSpeed = 4.8f;        // display heights per second
        const float RingLife = 0.55f;        // a ring of the mids spreads from the middle to the ends in about half a second
        const float RingSpeed = 2.0f;
        const float CapHold = 0.28f;         // seconds a cap hangs before it falls
        const float CapGravity = 3.0f;       // then falls faster and faster
        const float TrailFall = 1.6f;        // the afterglow lingers a moment behind the column, a bit differently in each
        const float TowerLift = 0.12f;
        const float TowerBoost = 1.1f;
        const float TowerRelease = 1.2f;
        // The clock is wrapped so its precision never degrades in a long session. Every rate that reads it (the idle
        // wave, the colour drift, the glitter in the shader) is a multiple of 0.01 rad/s, so each completes whole turns
        // in 200 pi seconds and the wrap is seamless.
        const float ClockWrap = 628.31853f;

        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int WaveAtId = Shader.PropertyToID("_WaveAt");
        static readonly int WaveAmpId = Shader.PropertyToID("_WaveAmp");
        static readonly int RingAtId = Shader.PropertyToID("_RingAt");
        static readonly int MiscId = Shader.PropertyToID("_Misc");
        static readonly int TintCapId = Shader.PropertyToID("_TintCap");
        static readonly int TintWashId = Shader.PropertyToID("_TintWash");
        static readonly int TintFloorId = Shader.PropertyToID("_TintFloor");
        static readonly int RampId = Shader.PropertyToID("_Ramp");
        static readonly int ColId = Shader.PropertyToID("_Col");
        static readonly int BackId = Shader.PropertyToID("_Back");

        // Arrays that go to the shader as they are.
        readonly Vector4[] _col = new Vector4[Columns];            // level, trail, cap, hue phase
        readonly Vector4[] _back = new Vector4[Towers / 4];        // tower heights, four to a vector
        readonly Vector4[] _ramp = new Vector4[RampSize];

        // Private state.
        readonly float[] _level = new float[Columns];
        readonly float[] _hold = new float[Columns];
        readonly float[] _trail = new float[Columns];
        readonly float[] _raw = new float[Columns];
        readonly float[] _peak = new float[Columns];
        readonly float[] _reference = new float[Columns];
        readonly float[] _trailRate = new float[Columns];
        readonly float[] _ceiling = new float[Columns];
        readonly float[] _contrast = new float[Columns];
        readonly float[] _expo = new float[Columns];
        readonly float[] _capTime = new float[Columns];
        readonly float[] _capSpeed = new float[Columns];
        readonly float[] _tower = new float[Towers];
        readonly float[] _waveAge = new float[Waves];
        readonly float[] _waveStrength = new float[Waves];
        readonly float[] _ringAge = new float[Rings];
        readonly float[] _ringStrength = new float[Rings];

        GameObject _holder;
        Mesh _mesh;
        Material _material;
        Renderer _renderer;
        int _nextWave;
        int _nextRing;
        float _clock;
        float _idle;
        float _kick;
        float _mids;
        float _treble;
        float _wash;
        float _starLevel;
        float _lastKick;
        float _lastMid;
        float _sinceWave;
        float _sinceRing;
        float _idleSwellIn;
        float _zoom;
        float _heard;

        public override string Name => "Skyline Equalizer";

        // A flat, wide picture, tall enough for the skyline behind it: the flat camera fits the box, the sphere only has to hold it.
        public override VisualFraming Framing => new VisualFraming(1.95f, 0.30f, 3f, StagePlacement.Panel, 1.72f, 1.05f, 0.12f);

        protected override void OnBuild()
        {
            _clock = 0f;
            _idle = 0f;
            _kick = _mids = _treble = 0f;
            _wash = 0.05f;
            _starLevel = 0f;
            _lastKick = 0f;
            _lastMid = 0f;
            _sinceWave = 1f;
            _sinceRing = 1f;
            _idleSwellIn = 1.5f;
            _nextWave = 0;
            _nextRing = 0;
            _zoom = 1f;
            _heard = 0f;
            for (int c = 0; c < Columns; c++)
            {
                _level[c] = 0f;
                _hold[c] = 0f;
                _trail[c] = 0f;
                _raw[c] = 0f;
                _peak[c] = 0f;
                _reference[c] = ReferenceStart;
                _trailRate[c] = TrailFall * (0.7f + 0.6f * Hash(c * 7 + 3));
                float along = c / (Columns - 1f);
                _ceiling[c] = (TargetTop + (TargetEnd - TargetTop) * along) * (CeilingLow + CeilingSpan * Hash(c * 11 + 5));
                _contrast[c] = Mathf.Lerp(Contrast, ContrastEnd, along);
                _expo[c] = Mathf.Lerp(Expo, ExpoEnd, along);
                _capTime[c] = 0f;
                _capSpeed[c] = 0f;
                _col[c] = Vector4.zero;
            }

            for (int j = 0; j < Towers; j++) _tower[j] = 0f;
            for (int j = 0; j < _back.Length; j++) _back[j] = Vector4.zero;
            for (int w = 0; w < Waves; w++)
            {
                _waveAge[w] = WaveLife;
                _waveStrength[w] = 0f;
            }

            for (int r = 0; r < Rings; r++)
            {
                _ringAge[r] = RingLife;
                _ringStrength[r] = 0f;
            }

            Shader shader = Shader.Find("XrMusicViz/SkylineEqualizer");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/SkylineEqualizer is missing.");
                return;
            }

            _material = new Material(shader) { name = "Skyline Equalizer" };
            _mesh = BuildMesh();
            _holder = new GameObject("Skyline Equalizer");
            _holder.transform.SetParent(Root, false);
            _holder.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _holder.AddComponent<MeshRenderer>();
            _renderer = VisualUtil.PrepRenderer(_holder, _material);
            _renderer.enabled = false; // the first Tick gives the shader its levels and colours
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = dt > 0f ? Mathf.Min(dt, 0.1f) : 0f; // also turns a NaN step into none, which would poison the clock for good
            _clock = Mathf.Repeat(_clock + dt, ClockWrap);
            bool silent = features.Silent;
            _idle = Mathf.MoveTowards(_idle, silent ? 1f : 0f, dt / (silent ? 1.2f : 0.25f));
            float live = 1f - _idle;

            TickColumns(features, silent, dt);
            TickTowers(dt);
            TickSwells(features, silent, dt);

            // The hit envelopes jump; the light follows them a little behind, so a kick swells instead of flashing.
            _kick = Follow(_kick, Mathf.Clamp01(features.BassHit) * live, 28f, 8f, dt);
            _mids = Follow(_mids, Mathf.Clamp01(features.MidHit) * live, 20f, 6f, dt);
            _treble = Follow(_treble, Mathf.Clamp01(features.TrebleHit) * live, 30f, 8f, dt);

            float liveWash = 0.05f + 0.22f * Mathf.Clamp01(features.Mid) + 0.30f * _mids;
            float idleWash = 0.06f + 0.03f * Mathf.Sin(_clock * 0.7f);
            _wash = Mathf.Clamp(Mathf.Lerp(liveWash, idleWash, _idle), 0f, 0.5f);

            float high = 0f;
            for (int c = 32; c < Columns; c++) high += _level[c];
            _starLevel = Mathf.Min(1f, 0.85f * _treble + 0.8f * high * (1f / (Columns - 32)) * live);

            Paint(palette);
            _material.SetVector(PulseId, new Vector4(_kick, _mids, _treble, _clock));
            _material.SetVector(MiscId, new Vector4(_wash, _starLevel, 0f, 0f));

            Vector4 at = default;
            Vector4 strength = default;
            for (int w = 0; w < Waves; w++)
            {
                float age = _waveAge[w];
                at[w] = -0.15f + age * WaveSpeed;
                // Rises in a twentieth of a second, holds, then lets go: smooth, never a flash.
                strength[w] = _waveStrength[w] * Smooth(age / 0.05f) * (1f - Smooth((age - 0.16f) / 0.18f));
            }

            Vector4 ring = default;
            for (int r = 0; r < Rings; r++)
            {
                float age = _ringAge[r];
                ring[r] = -0.2f + age * RingSpeed;
                ring[r + 2] = _ringStrength[r] * Smooth(age / 0.05f) * (1f - Smooth((age - 0.18f) / 0.3f));
            }

            _material.SetVector(WaveAtId, at);
            _material.SetVector(WaveAmpId, strength);
            _material.SetVector(RingAtId, ring);
            _material.SetVectorArray(ColId, _col);
            _material.SetVectorArray(BackId, _back);
            _material.SetVectorArray(RampId, _ramp);
            _renderer.enabled = true;
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_holder);
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _holder = null;
            _mesh = null;
            _material = null;
            _renderer = null;
        }

        // Band values become column heights: first the axis (how much of the spectrum the columns show), then each
        // column measured against its own recent peak and gated by its own floor; then levels, caps and the slow trail.
        void TickColumns(AudioFeatures features, bool silent, float dt)
        {
            int bands = Mathf.Min(Columns, features.BandCount);
            for (int i = 0; i < Columns; i++) _raw[i] = i < bands ? Mathf.Clamp01(features.Bands[i]) : 0f;

            if (!silent)
            {
                // Some tracks have nothing above a few kHz; then the columns spread over the part that is alive, a
                // re-scaled axis and nothing made up. The slow band peaks tell how far up the music reaches.
                _heard += dt;
                int top = 0;
                for (int i = 0; i < Columns; i++)
                {
                    _peak[i] = Mathf.Max(_raw[i], _peak[i] - PeakFall * dt);
                    if (_peak[i] >= LiveThreshold) top = i;
                }

                float want = _heard > LearnTime ? Mathf.Clamp((top + 1.5f) / (Columns - 1f), MinZoom, 1f) : 1f;
                _zoom += (want - _zoom) * (1f - Mathf.Exp(-dt / (want > _zoom ? ZoomUp : ZoomDown)));
            }

            for (int c = 0; c < Columns; c++)
            {
                float pos = c * _zoom;
                int i0 = (int)pos;
                int i1 = Mathf.Min(i0 + 1, Columns - 1);
                float x = Mathf.Lerp(_raw[i0], _raw[i1], pos - i0);

                // Each column is lifted toward its own recent peak, so a quiet end of the spectrum still stands up,
                // and a column with no signal at all (its peak below the gate) stays dark and idles.
                _reference[c] = Mathf.Max(x, _reference[c] - ReferenceFall * dt);
                float gate = Smooth((_reference[c] - GateFrom) / (GateTo - GateFrom));
                float rel = Mathf.Clamp01((x / Mathf.Max(_reference[c], ReferenceMin) - _contrast[c]) / (1f - _contrast[c]));
                float music = Mathf.Pow(rel, _expo[c]) * _ceiling[c] * gate;
                // A column that only just stirs stays dark instead of lighting a lone bottom cell: quiet columns look quiet.
                music *= Smooth((music - 0.025f) * (1f / 0.035f));

                // Without sound the columns roll in a low, slow wave.
                float rest = 0.17f + 0.10f * Mathf.Sin(_clock * 0.8f - c * 0.3f) + 0.05f * Mathf.Sin(_clock * 0.47f + c * 0.19f + 1.3f);
                float level = Mathf.Lerp(music, rest, _idle);
                _level[c] = level;
                _trail[c] = Mathf.Max(level, _trail[c] - _trailRate[c] * dt);

                // The cap rides up with the column, hangs a moment, then falls faster and faster.
                if (level >= _hold[c])
                {
                    _hold[c] = level;
                    _capTime[c] = CapHold;
                    _capSpeed[c] = 0f;
                }
                else if (_capTime[c] > 0f)
                {
                    _capTime[c] -= dt;
                }
                else
                {
                    _capSpeed[c] += CapGravity * dt;
                    _hold[c] = Mathf.Max(level, _hold[c] - _capSpeed[c] * dt);
                }

                // A slow wave of hue runs across the wall.
                float phase = 0.5f + 0.35f * Mathf.Sin(c * 0.12f - _clock * 0.05f) + 0.15f * Mathf.Sin(c * 0.31f + _clock * 0.03f + 1f);
                _col[c] = new Vector4(level, _trail[c], _hold[c], phase);
            }
        }

        // The skyline behind follows the front, two columns to a tower, slowly: it rises quickly and lets go slowly.
        void TickTowers(float dt)
        {
            for (int j = 0; j < Towers; j++)
            {
                float target = 0.5f * (_level[2 * j] + _level[2 * j + 1]);
                // a slow breath keeps the skyline alive over the ends of the spectrum that have nothing in them
                target = Mathf.Min(TowerLift + TowerBoost * target + 0.07f * _kick + 0.05f * Mathf.Sin(_clock * 0.5f + j * 0.7f), 1.05f);
                _tower[j] = Follow(_tower[j], target, 5f, TowerRelease, dt);
                _back[j >> 2][j & 3] = _tower[j];
            }
        }

        // A kick starts a swell that climbs all the columns, the mids send a ring out from the middle; in silence a
        // faint swell rises now and then.
        void TickSwells(AudioFeatures features, bool silent, float dt)
        {
            for (int w = 0; w < Waves; w++)
            {
                if (_waveStrength[w] <= 0f) continue;
                _waveAge[w] += dt;
                if (_waveAge[w] > WaveLife) _waveStrength[w] = 0f;
            }

            for (int r = 0; r < Rings; r++)
            {
                if (_ringStrength[r] <= 0f) continue;
                _ringAge[r] += dt;
                if (_ringAge[r] > RingLife) _ringStrength[r] = 0f;
            }

            // The rise of the hit envelope marks the hit (the one-frame flag is dropped in calm).
            float hit = Mathf.Clamp01(features.BassHit);
            _sinceWave += dt;
            if (!silent && hit > _lastKick + 0.12f && _sinceWave > WaveLife)
            {
                StartSwell(Mathf.Clamp(hit, 0.5f, 1f));
                _sinceWave = 0f;
            }

            _lastKick = hit;

            float mid = Mathf.Clamp01(features.MidHit);
            _sinceRing += dt;
            if (!silent && mid > _lastMid + 0.12f && _sinceRing > 0.34f)
            {
                StartRing(Mathf.Clamp(mid, 0.5f, 1f));
                _sinceRing = 0f;
            }

            _lastMid = mid;

            if (_idle >= 0.99f)
            {
                _idleSwellIn -= dt;
                if (_idleSwellIn <= 0f)
                {
                    StartSwell(0.3f);
                    _idleSwellIn = 3.6f;
                }
            }
            else
            {
                _idleSwellIn = 1.5f;
            }
        }

        void StartSwell(float strength)
        {
            _waveAge[_nextWave] = 0f;
            _waveStrength[_nextWave] = strength;
            _nextWave = (_nextWave + 1) % Waves;
        }

        void StartRing(float strength)
        {
            _ringAge[_nextRing] = 0f;
            _ringStrength[_nextRing] = strength;
            _nextRing = (_nextRing + 1) % Rings;
        }

        // Colours run along the palette; the caps, glints and stars are a paler tint of its hot end.
        void Paint(Palette palette)
        {
            for (int i = 0; i < RampSize; i++) _ramp[i] = Light(Lift(palette.Sample(i / (RampSize - 1f))));
            Color hot = palette.Sample(0.85f);
            _material.SetVector(TintCapId, Light(Lift(Color.Lerp(hot, Color.white, 0.75f))));
            _material.SetVector(TintWashId, Light(Lift(palette.Sample(0.5f))));
            _material.SetVector(TintFloorId, Light(Color.Lerp(Lift(palette.Sample(0f)), Color.white, 0.35f)));
        }

        // Raises a dark stop (deep red, navy, the greys of Mono) until it reads as light, keeping its hue.
        static Color Lift(Color c)
        {
            const float floor = 0.62f;
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (max < 0.001f) return new Color(floor, floor, floor, 1f);
            float k = (floor + (1f - floor) * Mathf.Min(max, 1f)) / max;
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }

        // Arrays and vectors reach the shader unconverted, like vertex colours.
        static Vector4 Light(Color c)
        {
            Color linear = CreatureDraw.ToVertex(c);
            return new Vector4(linear.r, linear.g, linear.b, 1f);
        }

        static float Follow(float now, float target, float rise, float fall, float dt)
        {
            return now + (target - now) * (1f - Mathf.Exp(-(target > now ? rise : fall) * dt));
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float Hash(int a)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static float ColumnX(int c) => (c - (Columns - 1) * 0.5f) * PitchX;

        // --- The mesh: built once, never written again ---

        static readonly Vector2[] Corners = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };

        sealed class QuadWriter
        {
            public readonly Vector3[] Position;
            public readonly Vector4[] Uv0;
            public readonly Vector4[] Uv1;
            public readonly int[] Triangles;
            int _quad;

            public QuadWriter(int quads)
            {
                Position = new Vector3[quads * 4];
                Uv0 = new Vector4[quads * 4];
                Uv1 = new Vector4[quads * 4];
                Triangles = new int[quads * 6];
            }

            public int Count => _quad;

            // A quad is its middle and four corners (-1 or 1); the vertex shader sizes and places it.
            public void Quad(float x, float y, float kind, float rnd, float a, float b)
            {
                int v = _quad * 4;
                for (int k = 0; k < 4; k++)
                {
                    Position[v + k] = new Vector3(x, y, 0f);
                    Uv0[v + k] = new Vector4(Corners[k].x, Corners[k].y, kind, rnd);
                    Uv1[v + k] = new Vector4(a, b, 0f, 0f);
                }

                int t = _quad * 6;
                Triangles[t] = v;
                Triangles[t + 1] = v + 1;
                Triangles[t + 2] = v + 2;
                Triangles[t + 3] = v;
                Triangles[t + 4] = v + 2;
                Triangles[t + 5] = v + 3;
                _quad++;
            }
        }

        static Mesh BuildMesh()
        {
            int quads = 1 + Towers + Stars + Columns * (Rows + Mirrors + 4);
            var w = new QuadWriter(quads);

            // The wash behind the middle columns, a long way back.
            w.Quad(0f, WashY, 4f, 0f, Columns / 2f, 0f);

            // The towers of the skyline behind, and the stars over it.
            for (int j = 0; j < Towers; j++) w.Quad((j - (Towers - 1) * 0.5f) * TowerPitch, 0f, 7f, Hash(j * 3 + 101), j, 0f);
            for (int k = 0; k < Stars; k++)
            {
                float x = (Hash(k * 5 + 11) * 2f - 1f) * StarSpread;
                float y = StarBase + StarRise * Mathf.Pow(Hash(k * 5 + 12), 0.8f);
                w.Quad(x, y, 8f, Hash(k * 5 + 13), 0f, 0f);
            }

            for (int c = 0; c < Columns; c++)
            {
                float x = ColumnX(c);
                float rnd = Hash(c);

                // The glow behind the column; its height is worked out in the vertex shader.
                w.Quad(x, 0f, 2f, rnd, c, 0f);

                // The cells.
                for (int r = 0; r < Rows; r++) w.Quad(x, RowZero + CellHalfH + r * PitchY, 0f, rnd, c, r);

                // The lower rows again, upside down under the floor line.
                for (int r = 0; r < Mirrors; r++) w.Quad(x, FloorY - (RowZero - FloorY) - CellHalfH - r * PitchY, 1f, rnd, c, r);

                // A piece of the floor line, joined to its neighbours; the end pieces run on past the columns.
                float left = x - PitchX * 0.5f - (c == 0 ? FloorExtra : 0f);
                float right = x + PitchX * 0.5f + (c == Columns - 1 ? FloorExtra : 0f);
                w.Quad(0.5f * (left + right), 0f, 3f, rnd, c, 0.5f * (right - left));

                // The peak cap and its glint, placed in the vertex shader on the row slot the cap hangs in.
                w.Quad(x, 0f, 5f, rnd, c, 0f);
                w.Quad(x, 0f, 6f, rnd, c, 0f);
            }

            var mesh = new Mesh { name = "Skyline Equalizer" };
            mesh.SetVertices(w.Position);
            mesh.SetUVs(0, w.Uv0);
            mesh.SetUVs(1, w.Uv1);
            mesh.SetTriangles(w.Triangles, 0);
            // The wall and its reflection fill this box (the lit cells and their halos reach about a hand past its sides);
            // the towers and stars the vertex shader places may stand a little outside it, which is harmless (the wall is
            // always on screen whenever they are).
            mesh.bounds = new Bounds(new Vector3(0f, 0.02f, 0.1f), new Vector3(3.0f, 1.7f, 0.4f));
            return mesh;
        }
    }
}
