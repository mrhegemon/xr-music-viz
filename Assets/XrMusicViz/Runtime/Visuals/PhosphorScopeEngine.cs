using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using XrMusicViz.Core;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// One vertex of the scope's line mesh: twelve floats, laid out as Position, Normal, TexCoord0, TexCoord1.
    /// Strand points come as pairs (Side -1 and +1) that the shader pulls apart into a camera-facing ribbon.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    struct PhosphorVertex
    {
        public float X, Y, Z;                    // place on the flat glass, metres; Z is the slot of a ring-buffer copy
        public float IntoX, IntoY, Weight;       // direction arriving at the point; brightness weight (the beam's dwell)
        public float AwayX, AwayY, Side, Along;  // direction leaving it; edge of the ribbon; position along the strand 0..1
        public float Kind, Param;                // what it is (see PhosphorScopeEngine.Kind*) and a parameter
    }

    /// <summary>One vertex of the glass mesh (the dark tube behind the scope): seven floats, Position then TexCoord0.</summary>
    [StructLayout(LayoutKind.Sequential)]
    struct PhosphorGlassVertex
    {
        public float X, Y, Z;          // place on the glass plane (metres) and how far behind the front glass
        public float U, V, Kind, W;    // the same place scaled to the graticule; 0 face, 1 wall, 2 aura; depth or reach 0..1
    }

    /// <summary>
    /// Everything the Phosphor Scope computes, without a single Unity type, so it can be run and checked offline.
    /// It owns the vertex array of the whole line mesh (graticule, the copies of the trace and of the rose, the
    /// spectrum bars and the dust), the static mesh of the glass, and the numbers the two shaders need each frame.
    /// Each frame it rewrites only the newest copy of each ring buffer, the bars and the dust; the shader ages
    /// the older copies from the head slot of the ring, so the CPU never moves old data.
    /// </summary>
    sealed class PhosphorScopeEngine
    {
        // ------------------------------------------------------------------ the glass, in metres
        // The graticule is ten divisions of 0.32 m across and six up.
        public const float GridHalfWidth = 1.6f;
        public const float GridHalfHeight = 0.96f;
        public const float RimHalfWidth = 1.665f;     // the lit edge of the glass
        public const float RimHalfHeight = 1.025f;
        public const float RimCorner = 0.17f;
        public const float GlassDepth = 0.44f;        // how far behind the front glass the back of the tube is
        public const float AuraWidth = 0.10f;         // light the bezel throws outside the glass
        public const float Baseline = 0.32f;          // the channel's zero: one division above the centre line
        public const float TraceReach = 0.42f;        // furthest the trace may leave its baseline (it spans -0.10 .. 0.74)
        public const float LoopCentreY = -0.55f;      // the rose and its round graticule
        public const float LoopGridRadius = 0.385f;
        public const float LoopRadius = 0.30f;
        public const float BarBase = -0.905f;         // the floor of the spectrum bars
        public const float BarHeight = 0.60f;
        public const float BarPitch = 0.0368f;
        public const float BarHalfWidth = 0.0128f;
        public const float WingLeftX = -1.52f;        // first bar of the left wing; the right wing mirrors it
        public const float WingRightX = 0.674f;

        public const int Source = 128;                          // samples the analyser delivers
        public const int Samples = 104;                         // samples drawn: the stretch of them that lines up with the last frame
        const int MaxShift = Source - Samples;
        public const int TracePoints = (Samples - 1) * 2 + 1;   // every sample and a spline point between
        public const int TraceCopies = 20;                      // the live trace and 19 ghosts
        public const int LoopSegments = 240;
        public const int LoopPoints = LoopSegments + 1;         // the rose, closed by repeating its first point
        public const int LoopCopies = 7;                        // the live rose and 6 ghosts
        public const int Bars = 48;
        public const int Dust = 40;
        public const int Waves = 4;                             // kick rings in flight at once

        // What a vertex is (PhosphorVertex.Kind).
        public const float KindTrace = 0f;
        public const float KindLoop = 1f;
        public const float KindGrid = 2f;
        public const float KindMarker = 3f;
        public const float KindRim = 4f;
        public const float KindDust = 5f;
        public const float KindBar = 7f;

        // The numbers the shaders read, in the order the visual hands them over as vectors of four.
        public const int UTrace = 0;      // head slot, phase, slots written, copies
        public const int ULoop = 4;       // the same for the rose
        public const int UBeam = 8;       // core half width (m), mid swell, graticule glow, kick swell
        public const int UGain = 12;      // light of the live trace, of its ghosts, of the live rose, of its ghosts
        public const int ULook = 16;      // tone of the live beam, of the oldest ghost, ghost falloff, dust light
        public const int URose = 20;      // size of the rose (m), centre x, centre y, -
        public const int UClock = 24;     // seconds (wrapped), colour phase of the rose, silence, -
        public const int UWave = 28;      // four rings: radius (m), light, -, -
        public const int UWaveC = 44;     // ring centre x, y; two widths squared
        public const int UBars = 48;      // height of a cell (m), how dark the gap between cells is, glow, -
        public const int UHaze = 52;      // phosphor haze behind the trace, behind the rose, the trace's height, the rose's height
        public const int UTint = 56;      // tint of the face at the middle and at the edge, of the walls, light of the aura
        public const int UCount = 60;

        public readonly PhosphorVertex[] Vertices;
        public readonly int[] Triangles;
        public readonly PhosphorGlassVertex[] GlassVertices;
        public readonly int[] GlassTriangles;
        public readonly int TraceStart, LoopStart, BarStart, DustStart;

        /// <summary>The numbers the shaders read (see the U* indices).</summary>
        public readonly float[] U = new float[UCount];

        // The parts of Vertices that changed in the last Step.
        public int TraceDirtyStart, TraceDirtyCount;
        public int LoopDirtyStart, LoopDirtyCount;
        public int BarDirtyStart => BarStart;
        public int BarDirtyCount => Bars * 4;
        public int DustDirtyStart => DustStart;
        public int DustDirtyCount => Dust * 4;

        // State the shader needs (ring buffers) and the smooth envelopes the visual turns into light.
        public int TraceHead, TraceFilled, LoopHead, LoopFilled;
        public float TracePhase, LoopPhase;
        public float Bass, Mid, Loud, Treble, Energy, Silence;
        public int Shift => _shift;
        public float RoseCurl => _rho;        // how far the petals of the rose are opened, for the checks
        public float RoseSpread => _spread;   // which rose it is: 0 three petals, 1 five, 2 seven

        // Seconds since the scope was built. Kept as a double: a float stops resolving a 60 Hz step after a few hours
        // (at 12 hours it moves in 4 ms steps, and after three days it stops), which would make the idle breathing
        // stutter and finally freeze. The float is only for display and is wrapped.
        double _clock;
        public float Time => (float)(_clock % 1024.0);

        readonly float[] _src = new float[Source];        // the analyser's waveform, 128 samples whatever its length
        readonly float[] _raw = new float[Samples];       // the stretch of it that is drawn, eased from frame to frame
        readonly float[] _norm = new float[Samples];      // ... with the auto-gain applied, and blended toward the idle ripple in silence
        readonly float[] _soft = new float[Samples];      // ... and rounded off a little along its length
        readonly float[] _rippleSin = new float[Samples]; // the idle ripple's phase along the line
        readonly float[] _rippleCos = new float[Samples];
        readonly float[] _refined = new float[TracePoints];
        readonly float[] _defl = new float[TracePoints];  // the trace's height above its baseline
        readonly float[] _weight = new float[TracePoints];
        readonly float[] _tx = new float[TracePoints];    // the trace's place on the glass
        readonly float[] _ty = new float[TracePoints];
        readonly float[] _tp = new float[TracePoints];    // the trace's height as a share of its reach, -1..1
        readonly float[] _turnTemp = new float[TracePoints];
        readonly float[] _turnAngle = new float[TracePoints];

        // The rose: z(t) = e^{it} + rho e^{-i(N-1)t} + c e^{i(N+1)t}, for N = 3, 5 and 7, blended by the pitch of the sound.
        static readonly int[] RosePetals = { 3, 5, 7 };
        readonly float[][] _roseCos = new float[9][];     // cos and sin of (m t) for the three arms of each of the three roses
        readonly float[][] _roseSin = new float[9][];
        readonly float[] _lx = new float[LoopPoints];
        readonly float[] _ly = new float[LoopPoints];
        readonly float[] _loopWeight = new float[LoopPoints];
        readonly float[] _ghostX = new float[LoopPoints];
        readonly float[] _ghostY = new float[LoopPoints];

        // Bars: how high each one stands, and the peak it holds.
        readonly float[] _barLevel = new float[Bars];
        readonly float[] _barPeak = new float[Bars];
        readonly float[] _barHold = new float[Bars];

        // Dust.
        readonly float[] _dx = new float[Dust];
        readonly float[] _dy = new float[Dust];
        readonly float[] _dvx = new float[Dust];
        readonly float[] _dvy = new float[Dust];
        readonly float[] _dAge = new float[Dust];
        readonly float[] _dLife = new float[Dust];
        readonly float[] _dSize = new float[Dust];
        readonly float[] _dPhase = new float[Dust];
        float _dustCarry;
        uint _rng = 2463534242u;

        // Kick rings.
        readonly float[] _waveAge = new float[Waves];
        readonly float[] _waveStrength = new float[Waves];
        float _sinceWave = 10f;

        const float EaseRate = 15f;         // per second: how fast the trace follows the waveform
        const float TraceGainBoost = 1.1f;  // a typical peak is a little past the soft limit's knee
        const float TraceRelease = 1.2f;    // seconds the auto-gain takes to open up after a loud passage
        const float WaveLife = 1.25f;       // seconds a kick ring lives
        const float WaveStart = 0.43f;      // radius it is born at: just outside the rose's round graticule
        const float WaveEnd = 2.35f;

        float _stepDt;
        int _shift = MaxShift / 2;
        float _peak = 0.3f;
        float _traceClock, _loopClock;

        // The rose's own state.
        float _rho = 0.4f, _spread = 1f;
        float _roseMid, _roseKick, _roseTreble, _centroid = 0.55f;
        float _turn, _treblePhase, _colourPhase;

        public PhosphorScopeEngine()
        {
            var vertices = new List<PhosphorVertex>(8192);
            var triangles = new List<int>(60000);
            BuildGraticule(vertices, triangles);

            TraceStart = vertices.Count;
            LoopStart = TraceStart + TraceCopies * TracePoints * 2;
            BarStart = LoopStart + LoopCopies * LoopPoints * 2;
            DustStart = BarStart + Bars * 4;
            int total = DustStart + Dust * 4;
            Vertices = new PhosphorVertex[total];
            vertices.CopyTo(Vertices);

            for (int c = 0; c < TraceCopies; c++)
            {
                Prepare(TraceStart + c * TracePoints * 2, TracePoints, c, KindTrace);
                Strip(triangles, TraceStart + c * TracePoints * 2, TracePoints);
            }

            for (int c = 0; c < LoopCopies; c++)
            {
                Prepare(LoopStart + c * LoopPoints * 2, LoopPoints, c, KindLoop);
                Strip(triangles, LoopStart + c * LoopPoints * 2, LoopPoints);
            }

            // Bars and dust are quads: the corners are numbered 0..3, left to right and bottom to top.
            for (int b = 0; b < Bars; b++)
            {
                int v = BarStart + b * 4;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vertices[v + corner].Side = (corner & 1) * 2 - 1;
                    Vertices[v + corner].Kind = KindBar;
                    Vertices[v + corner].Along = b / (float)(Bars - 1);
                    Vertices[v + corner].Weight = b / (float)(Bars - 1);   // where on the palette this bar sits
                    Vertices[v + corner].Param = 1f;
                }

                Quad(triangles, v);
            }

            for (int s = 0; s < Dust; s++)
            {
                int v = DustStart + s * 4;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vertices[v + corner].AwayX = corner & 1;
                    Vertices[v + corner].AwayY = corner >> 1;
                    Vertices[v + corner].Kind = KindDust;
                }

                Quad(triangles, v);
                _dAge[s] = 1f;
                _dLife[s] = 1f;
            }

            Triangles = triangles.ToArray();

            var glassVertices = new List<PhosphorGlassVertex>(1024);
            var glassTriangles = new List<int>(4096);
            BuildGlass(glassVertices, glassTriangles);
            GlassVertices = glassVertices.ToArray();
            GlassTriangles = glassTriangles.ToArray();

            for (int i = 0; i < Samples; i++)
            {
                float a = 6.2831853f * 1.5f * i / (Samples - 1);
                _rippleSin[i] = Sin(a);
                _rippleCos[i] = Cos(a);
            }

            // cos and sin of (m t) along the rose: m = 1, 1 - N and 1 + N for N = 3, 5 and 7.
            for (int r = 0; r < 3; r++)
            {
                int n = RosePetals[r];
                int[] arms = { 1, 1 - n, 1 + n };
                for (int a = 0; a < 3; a++)
                {
                    var cs = new float[LoopPoints];
                    var sn = new float[LoopPoints];
                    for (int k = 0; k < LoopPoints; k++)
                    {
                        double t = 6.283185307179586 * k / LoopSegments;
                        cs[k] = Cos(arms[a] * t);
                        sn[k] = Sin(arms[a] * t);
                    }

                    _roseCos[r * 3 + a] = cs;
                    _roseSin[r * 3 + a] = sn;
                }
            }

            // Nothing has been heard yet: every copy lies flat on the baseline, and none of the ghosts is shown.
            for (int k = 0; k < TracePoints; k++) _weight[k] = 1f;
            for (int k = 0; k < LoopPoints; k++) _loopWeight[k] = 0.8f;
            for (int w = 0; w < Waves; w++) _waveAge[w] = -1f;
            Step(new AudioFeatures(48, Source) { Silent = true }, 0f);
        }

        /// <summary>Advances the scope by one frame and rewrites the newest copy of the trace and of the rose, the bars and the dust.</summary>
        public void Step(AudioFeatures f, float dt)
        {
            dt = Clamp(dt, 0f, 0.1f);   // also turns a NaN into 0
            _stepDt = dt;
            _clock += dt;
            bool silent = f.Silent;

            // Every input is made finite first: one NaN in a feature or a sample would otherwise stay in the smoothed
            // state (and so in the vertex data) for good, and the scope would stay blank until the scene is rebuilt.
            Bass = Follow(Bass, silent ? 0f : Clamp01(f.BassHit), dt, 0.05f, 0.22f);
            Mid = Follow(Mid, silent ? 0f : 0.45f * Clamp01(f.Mid) + 0.95f * Clamp01(f.MidHit), dt, 0.06f, 0.30f);
            Loud = Follow(Loud, silent ? 0f : Clamp01(f.Loudness), dt, 0.08f, 0.40f);
            Treble = Follow(Treble, silent ? 0f : 0.55f * Clamp01(f.Treble) + 0.85f * Clamp01(f.TrebleHit), dt, 0.07f, 0.40f);
            Energy = Follow(Energy, silent ? 0f : Clamp01(f.Energy), dt, 0.35f, 0.90f);
            Silence = Follow(Silence, silent ? 1f : 0f, dt, 0.7f, 0.12f);

            // The analyser triggers on a rising zero crossing, but a busy mix has many of them and the pick jumps about.
            // So the stretch of the waveform that is drawn is the one that lines up best with what is on the glass:
            // a steady tone stands still, as on a scope with a good trigger, and the ghosts pile up on it.
            Resample(f.Waveform);
            if (!silent)
            {
                float refEnergy = 0f;
                for (int i = 0; i < Samples; i++) refEnergy += _raw[i] * _raw[i];
                if (refEnergy > 1e-4f)
                {
                    float bestScore = -1e9f, current = -1e9f;
                    int best = _shift;
                    for (int s = 0; s <= MaxShift; s++)
                    {
                        float dot = 0f, energy = 1e-9f;
                        for (int i = 0; i < Samples; i++)
                        {
                            float a = _src[s + i];
                            dot += a * _raw[i];
                            energy += a * a;
                        }

                        float score = dot / Sqrt(energy);
                        if (s == _shift) current = score;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = s;
                        }
                    }

                    // Only a clearly better fit moves it, so near ties do not make the picture hop.
                    if (bestScore > current + 0.03f * Sqrt(refEnergy)) _shift = best;
                }
            }

            // The drawn trace, eased a little so small shifts do not make it shiver.
            float ease = 1f - Exp(-dt * EaseRate);
            float peak = 0f;
            for (int i = 0; i < Samples; i++)
            {
                float target = silent ? 0f : _src[_shift + i];
                _raw[i] += (target - _raw[i]) * ease;
                peak = Math.Max(peak, Math.Abs(_raw[i]));
            }

            // Auto-gain: a slow follower of the peak, so the trace keeps its dynamics but always fills the glass.
            // A hit is never more than about 1.8 times over-gained, and the soft limit catches the rest.
            _peak = Math.Max(_peak, peak * 0.55f);
            _peak = Follow(_peak, peak, dt, 0.12f, TraceRelease);
            float gain = TraceGainBoost / Math.Max(_peak, 0.04f);

            if (Silence < 0.002f)
            {
                for (int i = 0; i < Samples; i++) _norm[i] = _raw[i] * gain;
            }
            else
            {
                // Silence: a flat line that breathes, with a slow ripple running along it.
                float breathe = 0.11f * (0.55f + 0.45f * Sin(_clock * 0.9));
                float rc = Cos(_clock * 0.8);
                float rs = Sin(_clock * 0.8);
                for (int i = 0; i < Samples; i++)
                {
                    float idle = breathe * (_rippleSin[i] * rc - _rippleCos[i] * rs);
                    _norm[i] = Lerp(_raw[i] * gain, idle, Silence);
                }
            }

            // Rounded off along its length, so a sharp crest is a curve with a radius and not a fold in the ribbon.
            for (int i = 0; i < Samples; i++)
            {
                float before = _norm[i > 0 ? i - 1 : 0];
                float after = _norm[i < Samples - 1 ? i + 1 : Samples - 1];
                _soft[i] = 0.6f * _norm[i] + 0.2f * (before + after);
            }

            // Energy lengthens the persistence; a ghost is never closer than one frame to the one before it.
            float persistence = 0.50f + 0.40f * Clamp01(Energy);
            Advance(ref _traceClock, ref TraceHead, ref TraceFilled, TraceCopies, persistence, dt, out TracePhase);
            Advance(ref _loopClock, ref LoopHead, ref LoopFilled, LoopCopies, 1.0f + 0.5f * Clamp01(Energy), dt, out LoopPhase);

            BuildTrace();
            WriteStrand(TraceStart + TraceHead * TracePoints * 2, TracePoints, false, _tx, _ty, _weight, _tp);
            TraceDirtyStart = TraceStart + TraceHead * TracePoints * 2;
            TraceDirtyCount = TracePoints * 2;

            BuildRose(f, silent);
            WriteStrand(LoopStart + LoopHead * LoopPoints * 2, LoopPoints, true, _lx, _ly, _loopWeight, null);
            LoopDirtyStart = LoopStart + LoopHead * LoopPoints * 2;
            LoopDirtyCount = LoopPoints * 2;

            WriteBars(f, dt);
            StepDust(f, dt, silent);
            StepWaves(f, dt, silent);
            FillUniforms();
        }

        // The analyser's waveform as exactly 128 samples.
        void Resample(float[] source)
        {
            int n = source.Length;
            for (int i = 0; i < Source; i++) _src[i] = n < 1 ? 0f : Unit(n == Source ? source[i] : source[i * n / Source]);
        }

        // ------------------------------------------------------------------ the trace

        void BuildTrace()
        {
            // A spline point between every two samples, so the curve is smooth and not a polygon.
            for (int i = 0; i < Samples - 1; i++)
            {
                float p0 = _soft[i > 0 ? i - 1 : 0];
                float p1 = _soft[i];
                float p2 = _soft[i + 1];
                float p3 = _soft[i + 2 < Samples ? i + 2 : Samples - 1];
                _refined[2 * i] = p1;
                _refined[2 * i + 1] = (-p0 + 9f * p1 + 9f * p2 - p3) * 0.0625f;
            }

            _refined[TracePoints - 1] = _soft[Samples - 1];
            for (int k = 0; k < TracePoints; k++) _defl[k] = TraceReach * SoftUnit(_refined[k]);
            LimitTurns(_defl);
            for (int k = 0; k < TracePoints; k++)
            {
                _tp[k] = _defl[k] * (1f / TraceReach);
                _tx[k] = TraceX(k);
                _ty[k] = Baseline + _defl[k];
            }

            // The beam dwells where it moves slowly: bright on peaks and flats, dim on the steep flanks.
            const float step = 2f * GridHalfWidth / (TracePoints - 1);
            for (int k = 0; k < TracePoints; k++)
            {
                int a = k > 0 ? k - 1 : 0;
                int b = k < TracePoints - 1 ? k + 1 : TracePoints - 1;
                float slope = (_defl[b] - _defl[a]) / (step * (b - a));
                float dwell = 1f / Sqrt(1f + slope * slope);
                _weight[k] = 0.26f + 0.74f * dwell * Sqrt(Sqrt(dwell));
            }
        }

        static float TraceX(int k) => -GridHalfWidth + k * (2f * GridHalfWidth / (TracePoints - 1));

        // A beam has a width, so the trace may not turn tighter than the ribbon is wide: on the inside of a sharper turn the
        // ribbon folds over itself and shows as a small bright cross. A corner that turns by more than 35 degrees at one point
        // is spread over its neighbours (three passes, the ends stay put). Only a spike a sample or two wide is blunted.
        void LimitTurns(float[] y)
        {
            const float step = 2f * GridHalfWidth / (TracePoints - 1);
            const float maxTurn = 0.61f;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < TracePoints - 1; i++) _turnAngle[i] = (float)Math.Atan2(y[i + 1] - y[i], step);
                for (int k = 1; k < TracePoints - 1; k++)
                {
                    float turn = Math.Abs(_turnAngle[k] - _turnAngle[k - 1]);
                    float excess = turn > maxTurn ? (turn - maxTurn) / turn : 0f;
                    _turnTemp[k] = y[k] + (0.5f * (y[k - 1] + y[k + 1]) - y[k]) * excess;
                }

                for (int k = 1; k < TracePoints - 1; k++) y[k] = _turnTemp[k];
            }
        }

        // ------------------------------------------------------------------ the rose

        // The kick, the mids and the highs each own a part of one closed curve and the curve is never bigger than its
        // frame: the mids open the petals (from a rounded star to a full rose), a kick closes them for a moment, the highs
        // add a fine ripple that crawls round the edge, and brighter sounds give more petals. Its size does not move.
        void BuildRose(AudioFeatures f, bool silent)
        {
            float dt = _stepDt;
            _roseMid = Follow(_roseMid, Clamp01(1.25f * Mid), dt, 0.22f, 0.70f);
            _roseKick = Follow(_roseKick, silent ? 0f : Clamp01(f.BassHit), dt, 0.04f, 0.30f);
            _roseTreble = Follow(_roseTreble, Clamp01(Treble), dt, 0.15f, 0.50f);
            _centroid = Follow(_centroid, silent ? 0.55f : Clamp01(f.Centroid), dt, 1.5f, 1.5f);

            // Silence leaves a small, rounded five-petal star turning slowly.
            float calm = Silence;
            float rho = Lerp(0.22f, 0.93f, SmoothStep(0.05f, 0.75f, _roseMid)) * (1f - 0.45f * _roseKick);
            rho = Lerp(rho, 0.36f, calm);
            float ripple = Lerp(0.05f + 0.42f * _roseTreble, 0.10f, calm);
            _rho = rho;

            // Which rose: three petals for a dark sound, seven for a bright one, the two next to each other blended.
            float where = Clamp((_centroid - 0.22f) / 0.36f, 0f, 1f) * 2f;
            where = Lerp(where, 1f, calm);
            _spread = where;
            int low = where < 1f ? 0 : 1;
            float mix = SmoothStep(0f, 1f, where - low);

            // It turns slowly (never more than 17 degrees a second), and the ripple crawls round it.
            // The angles are wrapped, so they keep their precision however long the scene runs.
            _turn = (_turn + dt * (0.10f + 0.20f * _roseMid * (1f - calm))) % 6.2831853f;
            _treblePhase = (_treblePhase + dt * (0.6f + 1.2f * _roseTreble)) % 6.2831853f;
            // The colour runs round the rose a little faster while the mids are strong (at most once in 6.7 s).
            _colourPhase = (_colourPhase + dt * (0.05f + 0.10f * _roseMid)) % 1f;
            float turnCos = Cos(_turn), turnSin = Sin(_turn);
            double rippleAngle = _turn + _treblePhase;
            float rippleCos = Cos(rippleAngle), rippleSin = Sin(rippleAngle);

            for (int k = 0; k < LoopPoints; k++) { _lx[k] = 0f; _ly[k] = 0f; }
            for (int pass = 0; pass < 2; pass++)
            {
                int rose = low + pass;
                float share = pass == 0 ? 1f - mix : mix;
                if (share < 0.001f) continue;
                int n = RosePetals[rose];
                float a1 = 1f;
                float a2 = rho;
                float a3 = ripple / (n + 1);
                // One size for every rose: the middle of its widest reach and its rms radius is one unit.
                float norm = share / (0.5f * (a1 + a2 + a3) + 0.5f * Sqrt(a1 * a1 + a2 * a2 + a3 * a3));
                float[] c1 = _roseCos[rose * 3], s1 = _roseSin[rose * 3];
                float[] c2 = _roseCos[rose * 3 + 1], s2 = _roseSin[rose * 3 + 1];
                float[] c3 = _roseCos[rose * 3 + 2], s3 = _roseSin[rose * 3 + 2];
                for (int k = 0; k < LoopPoints; k++)
                {
                    // Each arm is a unit phasor turned by the rose's own turn; the ripple's turns a little faster.
                    float x = a1 * (c1[k] * turnCos - s1[k] * turnSin)
                            + a2 * (c2[k] * turnCos - s2[k] * turnSin)
                            + a3 * (c3[k] * rippleCos - s3[k] * rippleSin);
                    float y = a1 * (c1[k] * turnSin + s1[k] * turnCos)
                            + a2 * (c2[k] * turnSin + s2[k] * turnCos)
                            + a3 * (c3[k] * rippleSin + s3[k] * rippleCos);
                    _lx[k] += x * norm;
                    _ly[k] += y * norm;
                }
            }

            // A hard stop for anything that would leave the round graticule (never reached by the roses above).
            const float reach = 1.22f;
            for (int k = 0; k < LoopPoints; k++)
            {
                float radius = Sqrt(_lx[k] * _lx[k] + _ly[k] * _ly[k]);
                if (radius > reach)
                {
                    float scale = reach / radius;
                    _lx[k] *= scale;
                    _ly[k] *= scale;
                }
            }

            _lx[LoopPoints - 1] = _lx[0];
            _ly[LoopPoints - 1] = _ly[0];

            // The beam is brightest where the curve turns slowly, but only a little: the rose is one even line of light.
            float total = 0f;
            for (int k = 0; k < LoopSegments; k++)
            {
                float dx = _lx[k + 1] - _lx[k], dy = _ly[k + 1] - _ly[k];
                total += Sqrt(dx * dx + dy * dy);
            }

            float mean = Math.Max(total / LoopSegments, 1e-4f);
            for (int k = 0; k < LoopPoints; k++)
            {
                int a = k > 0 ? k - 1 : LoopPoints - 2;
                int b = k < LoopPoints - 1 ? k + 1 : 1;
                float dx = _lx[b] - _lx[a];
                float dy = _ly[b] - _ly[a];
                float speed = 0.5f * Sqrt(dx * dx + dy * dy);
                float dwell = Clamp(mean / Math.Max(speed, 1e-4f), 0.45f, 1.6f) / 1.6f;
                _loopWeight[k] = 0.62f + 0.38f * dwell;
            }
        }

        // ------------------------------------------------------------------ bars

        void WriteBars(AudioFeatures f, float dt)
        {
            float[] bands = f.Bands;
            int n = bands == null ? 0 : bands.Length;
            for (int b = 0; b < Bars; b++)
            {
                float raw = n > 0 ? Clamp01(bands[b * n / Bars]) : 0f;
                // Music lies lower the higher it goes: a gentle tilt lifts the upper bands, so the right wing lives too.
                float t = b / (float)(Bars - 1);
                float level = Clamp01(raw * (1f + 1.6f * SmoothStep(0.4f, 1f, t)));
                // Silence: the bars sink to a low breathing swell, so the floor of the glass is never dead.
                float idle = 0.045f + 0.030f * (0.5f + 0.5f * Sin(_clock * 0.7 + b * 0.31));
                level = Lerp(level, idle, Silence);

                // The cap rides the bar, waits a moment, then falls under gravity.
                if (level >= _barPeak[b])
                {
                    _barPeak[b] = level;
                    _barHold[b] = 0.10f;
                }
                else if (_barHold[b] > 0f)
                {
                    _barHold[b] -= dt;
                }
                else
                {
                    _barPeak[b] = Math.Max(level, _barPeak[b] - dt * 1.8f);
                }

                float hold = _barPeak[b];
                _barLevel[b] = level;

                float x = b < Bars / 2 ? WingLeftX + b * BarPitch : WingRightX + (b - Bars / 2) * BarPitch;
                float levelHeight = BarHeight * level;
                float peakHeight = BarHeight * hold;
                float top = Math.Max(levelHeight, peakHeight) + 0.04f;
                int v = BarStart + b * 4;
                for (int corner = 0; corner < 4; corner++)
                {
                    bool upper = corner >= 2;
                    Vertices[v + corner].X = x + ((corner & 1) * 2 - 1) * BarHalfWidth;
                    Vertices[v + corner].Y = BarBase + (upper ? top : 0f);
                    Vertices[v + corner].AwayY = upper ? top : 0f;
                    Vertices[v + corner].IntoX = levelHeight;
                    Vertices[v + corner].IntoY = peakHeight;
                }
            }
        }

        // ------------------------------------------------------------------ dust

        // Fine points of light thrown off the trace by the highs: a few now and then, a fountain on a hi-hat roll.
        void StepDust(AudioFeatures f, float dt, bool silent)
        {
            float rate = silent ? 0f : 140f * Treble * Treble;
            _dustCarry += rate * dt;
            if (!silent && f.TrebleBeat) _dustCarry += 5f;
            if (_dustCarry > 6f) _dustCarry = 6f;
            while (_dustCarry >= 1f)
            {
                _dustCarry -= 1f;
                SpawnDust();
            }

            float drag = Exp(-1.6f * dt);
            for (int s = 0; s < Dust; s++)
            {
                int v = DustStart + s * 4;
                float lit = 0f, size = 0f;
                if (_dAge[s] < _dLife[s])
                {
                    _dAge[s] += dt;
                    _dx[s] += _dvx[s] * dt;
                    _dy[s] += _dvy[s] * dt;
                    _dvx[s] *= drag;
                    _dvy[s] *= drag;
                    float life = _dAge[s] / _dLife[s];
                    if (life < 1f)
                    {
                        // Fades in over a few frames, then out; and glints slowly (never faster than three times a second).
                        float shimmer = 0.72f + 0.28f * Sin(_clock * 15.0 + _dPhase[s]);
                        lit = SmoothStep(0f, 0.08f, life) * (1f - life) * (1f - life) * shimmer;
                        size = _dSize[s] * (1f - 0.35f * life);
                    }
                }

                for (int corner = 0; corner < 4; corner++)
                {
                    Vertices[v + corner].X = _dx[s];
                    Vertices[v + corner].Y = _dy[s];
                    Vertices[v + corner].Weight = lit;
                    Vertices[v + corner].Param = lit < 0.004f ? 0f : size;
                }
            }
        }

        void SpawnDust()
        {
            // The oldest one is reused.
            int slot = 0;
            float oldest = -1f;
            for (int s = 0; s < Dust; s++)
            {
                float age = _dAge[s] >= _dLife[s] ? 10f + s * 1e-3f : _dAge[s] / _dLife[s];
                if (age > oldest)
                {
                    oldest = age;
                    slot = s;
                }
            }

            // Anywhere on the trace, not only on the crests, so it never reads as a glint on a peak.
            int k = (int)(Rand() * (TracePoints - 1));
            float away = _defl[k] >= 0f ? 1f : -1f;
            _dx[slot] = _tx[k] + (Rand() - 0.5f) * 0.02f;
            _dy[slot] = _ty[k] + away * Rand() * 0.015f;
            _dvx[slot] = (Rand() - 0.5f) * 0.14f;
            _dvy[slot] = away * (0.08f + 0.24f * Rand());
            _dAge[slot] = 0f;
            _dLife[slot] = 0.55f + 0.55f * Rand();
            _dSize[slot] = 0.012f + 0.010f * Rand();
            _dPhase[slot] = Rand() * 6.2831853f;
        }

        // A small, fixed pseudo-random generator: nothing here allocates and every run is the same.
        float Rand()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFFF) / 16777216f;
        }

        // ------------------------------------------------------------------ kick rings

        void StepWaves(AudioFeatures f, float dt, bool silent)
        {
            _sinceWave += dt;
            for (int w = 0; w < Waves; w++)
            {
                if (_waveAge[w] < 0f) continue;
                _waveAge[w] += dt;
                if (_waveAge[w] > WaveLife) _waveAge[w] = -1f;
            }

            // A ring is only born on a kick (the one-frame flag is for exactly this), and never closer than a third of a second to the last (so never more than three a second).
            if (!silent && f.Beat && _sinceWave > 0.33f)
            {
                int slot = 0;
                float oldest = -1f;
                for (int w = 0; w < Waves; w++)
                {
                    float age = _waveAge[w] < 0f ? 100f : _waveAge[w];
                    if (age > oldest)
                    {
                        oldest = age;
                        slot = w;
                    }
                }

                _waveAge[slot] = 0f;
                _waveStrength[slot] = 0.55f + 0.45f * Clamp01(f.BeatStrength);
                _sinceWave = 0f;
            }
        }

        // ------------------------------------------------------------------ what the shaders read

        void FillUniforms()
        {
            float calm = 1f - 0.72f * Silence;   // a held line would add its ghosts up, so they are turned down
            float mid = Clamp01(Mid);
            float roseMid = Clamp01(_roseMid);

            Set(UTrace, TraceHead, TracePhase, TraceFilled, TraceCopies);
            Set(ULoop, LoopHead, LoopPhase, LoopFilled, LoopCopies);
            // Core half width; the mids swell the rose a little, the kick swells the glow round the trace (never the core by
            // more than 28 percent), the graticule lights with the kick and the loudness.
            Set(UBeam, 0.0066f, mid, 0.15f + 0.60f * Bass + 0.12f * Loud, Bass);
            Set(UGain, 1.0f + 0.30f * Bass + 0.10f * Loud,
                0.60f * (0.85f + 0.30f * Energy) * calm,
                0.92f + 0.30f * roseMid,
                0.46f * calm);
            Set(ULook, 0.88f, 0.10f, 1.25f, 1.0f);
            Set(URose, LoopRadius * (1f + 0.05f * Loud) * (1f - 0.42f * Silence), 0f, LoopCentreY, 0f);
            Set(UClock, Time, _colourPhase, Silence, 0f);

            for (int w = 0; w < Waves; w++)
            {
                float radius = 0f, light = 0f;
                if (_waveAge[w] >= 0f)
                {
                    float a = _waveAge[w] / WaveLife;
                    float run = 1f - (1f - a) * (1f - a);
                    radius = Lerp(WaveStart, WaveEnd, run);
                    light = _waveStrength[w] * SmoothStep(0f, 0.06f, a) * (float)Math.Pow(1f - a, 1.4);
                }

                Set(UWave + w * 4, radius, light, 0f, 0f);
            }

            Set(UWaveC, 0f, LoopCentreY, 2f * 0.011f * 0.011f, 2f * 0.075f * 0.075f);
            Set(UBars, 0.030f, 0.62f, 0.30f, 0f);
            Set(UHaze, (0.040f + 0.060f * Loud + 0.100f * Bass) * calm, (0.030f + 0.110f * roseMid) * calm, Baseline, LoopCentreY);
            Set(UTint, 0.16f, 0.38f, 0.44f, (0.06f + 0.08f * Loud + 0.16f * Bass) * (1f - 0.4f * Silence));
        }

        void Set(int at, float a, float b, float c, float d)
        {
            U[at] = a;
            U[at + 1] = b;
            U[at + 2] = c;
            U[at + 3] = d;
        }

        // ------------------------------------------------------------------ ring buffers

        static void Advance(ref float clock, ref int head, ref int filled, int copies, float persistence, float dt, out float phase)
        {
            float interval = Math.Max(persistence / (copies - 1), dt);
            interval = Math.Max(interval, 1e-4f);
            clock += dt;
            if (clock >= interval)
            {
                clock -= interval;
                if (clock >= interval) clock = 0f;
                head = (head + 1) % copies;
                if (filled < copies - 1) filled++;
            }

            phase = Math.Min(clock / interval, 0.999f);
        }

        // Rewrites the positions and directions of the copy that starts at vertex first. Param carries a share, if there is one.
        void WriteStrand(int first, int points, bool closed, float[] xs, float[] ys, float[] weight, float[] param)
        {
            for (int k = 0; k < points; k++)
            {
                float x = xs[k];
                float y = ys[k];
                int prev = k > 0 ? k - 1 : (closed ? points - 2 : 0);
                int next = k < points - 1 ? k + 1 : (closed ? 1 : points - 1);
                float inX = x - xs[prev];
                float inY = y - ys[prev];
                float awayX = xs[next] - x;
                float awayY = ys[next] - y;
                if (!closed && k == 0)
                {
                    inX = awayX;
                    inY = awayY;
                }

                if (!closed && k == points - 1)
                {
                    awayX = inX;
                    awayY = inY;
                }

                int v = first + k * 2;
                for (int s = 0; s < 2; s++)
                {
                    Vertices[v + s].X = x;
                    Vertices[v + s].Y = y;
                    Vertices[v + s].IntoX = inX;
                    Vertices[v + s].IntoY = inY;
                    Vertices[v + s].AwayX = awayX;
                    Vertices[v + s].AwayY = awayY;
                    Vertices[v + s].Weight = weight[k];
                    if (param != null) Vertices[v + s].Param = param[k];
                }
            }
        }

        // The fixed parts of a ribbon: its slot, edges and place along it.
        void Prepare(int first, int points, int slot, float kind)
        {
            for (int k = 0; k < points; k++)
            {
                for (int s = 0; s < 2; s++)
                {
                    int v = first + k * 2 + s;
                    Vertices[v].Z = slot;
                    Vertices[v].Side = s * 2 - 1;
                    Vertices[v].Along = k / (float)(points - 1);
                    Vertices[v].Kind = kind;
                    Vertices[v].Param = 0f;
                }
            }
        }

        static void Strip(List<int> triangles, int first, int points)
        {
            for (int k = 1; k < points; k++)
            {
                int v = first + k * 2;
                triangles.Add(v - 2);
                triangles.Add(v);
                triangles.Add(v - 1);
                triangles.Add(v - 1);
                triangles.Add(v);
                triangles.Add(v + 1);
            }
        }

        static void Quad(List<int> triangles, int v)
        {
            triangles.Add(v);
            triangles.Add(v + 2);
            triangles.Add(v + 1);
            triangles.Add(v + 1);
            triangles.Add(v + 2);
            triangles.Add(v + 3);
        }

        // ------------------------------------------------------------------ the graticule and the rim

        void BuildGraticule(List<PhosphorVertex> v, List<int> t)
        {
            var px = new float[256];
            var py = new float[256];
            const float W = GridHalfWidth;
            const float H = GridHalfHeight;
            const float dx = W / 5f;   // a division across: 0.32 m
            const float dy = H / 3f;   // a division up: 0.32 m

            // The frame of the graticule, the division lines and the two centre axes.
            Line(v, t, KindGrid, 0.0042f, 0.90f, -W, -H, W, -H, 41, px, py);
            Line(v, t, KindGrid, 0.0042f, 0.90f, -W, H, W, H, 41, px, py);
            Line(v, t, KindGrid, 0.0042f, 0.90f, -W, -H, -W, H, 25, px, py);
            Line(v, t, KindGrid, 0.0042f, 0.90f, W, -H, W, H, 25, px, py);
            for (int k = -4; k <= 4; k++)
            {
                if (k != 0) Line(v, t, KindGrid, 0.0032f, 0.58f, k * dx, -H, k * dx, H, 25, px, py);
            }

            for (int j = -2; j <= 2; j++)
            {
                if (j != 0) Line(v, t, KindGrid, 0.0032f, 0.58f, -W, j * dy, W, j * dy, 41, px, py);
            }

            Line(v, t, KindGrid, 0.0050f, 1.00f, 0f, -H, 0f, H, 25, px, py);
            Line(v, t, KindGrid, 0.0050f, 1.00f, -W, 0f, W, 0f, 41, px, py);

            // Fine ticks along the centre axes: five to a division, a longer one at each division line.
            for (int i = -24; i <= 24; i++)
            {
                if (i == 0) continue;
                bool major = i % 5 == 0;
                float h = major ? 0.034f : 0.015f;
                Line(v, t, KindGrid, 0.0032f, major ? 1f : 0.86f, i * (dx / 5f), -h, i * (dx / 5f), h, 2, px, py);
            }

            for (int j = -14; j <= 14; j++)
            {
                if (j == 0) continue;
                bool major = j % 5 == 0;
                float h = major ? 0.034f : 0.015f;
                Line(v, t, KindGrid, 0.0032f, major ? 1f : 0.86f, -h, j * (dy / 5f), h, j * (dy / 5f), 2, px, py);
            }

            // A small cross where the division lines meet.
            for (int k = -4; k <= 4; k++)
            {
                for (int j = -2; j <= 2; j++)
                {
                    if (k == 0 || j == 0) continue;
                    Line(v, t, KindGrid, 0.0032f, 0.80f, k * dx - 0.02f, j * dy, k * dx + 0.02f, j * dy, 2, px, py);
                    Line(v, t, KindGrid, 0.0032f, 0.80f, k * dx, j * dy - 0.02f, k * dx, j * dy + 0.02f, 2, px, py);
                }
            }

            // The rim of the glass: a soft light along the inside of a rounded edge.
            int n = RoundedRect(px, py, RimHalfWidth, RimHalfHeight, RimCorner);
            Strand(v, t, KindRim, 0.060f, 0.30f, px, py, n, true);

            // The channel's zero on the left and its trigger level on the right, as on a real scope.
            px[0] = -RimHalfWidth; py[0] = Baseline + 0.032f;
            px[1] = -RimHalfWidth + 0.057f; py[1] = Baseline;
            px[2] = -RimHalfWidth; py[2] = Baseline - 0.032f;
            Strand(v, t, KindMarker, 0.0065f, 1.00f, px, py, 3, false);
            px[0] = RimHalfWidth; py[0] = Baseline + 0.032f;
            px[1] = RimHalfWidth - 0.057f; py[1] = Baseline;
            px[2] = RimHalfWidth; py[2] = Baseline - 0.032f;
            Strand(v, t, KindMarker, 0.0065f, 0.80f, px, py, 3, false);

            // A round graticule for the rose, as on a vectorscope: two rings, a crosshair and a tick every 10 degrees.
            const float R = LoopGridRadius;
            for (int ring = 0; ring < 2; ring++)
            {
                float radius = ring == 0 ? R : R * 0.5f;
                int count = ring == 0 ? 97 : 65;
                for (int i = 0; i < count; i++)
                {
                    float a = 6.2831853f * i / (count - 1);
                    px[i] = Cos(a) * radius;
                    py[i] = LoopCentreY + Sin(a) * radius;
                }

                Strand(v, t, KindGrid, 0.0034f, ring == 0 ? 0.85f : 0.55f, px, py, count, true);
            }

            Line(v, t, KindGrid, 0.0032f, 0.62f, -R, LoopCentreY, R, LoopCentreY, 25, px, py);
            Line(v, t, KindGrid, 0.0032f, 0.62f, 0f, LoopCentreY - R, 0f, LoopCentreY + R, 25, px, py);
            for (int i = 0; i < 36; i++)
            {
                float a = 6.2831853f * i / 36f;
                float inner = R - (i % 3 == 0 ? 0.05f : 0.026f);
                Line(v, t, KindGrid, 0.0030f, i % 3 == 0 ? 0.9f : 0.7f,
                    Cos(a) * inner, LoopCentreY + Sin(a) * inner, Cos(a) * R, LoopCentreY + Sin(a) * R, 2, px, py);
            }

            // The floor of each wing of bars, with a tick at the bands that are worth naming (low, mid, high).
            float floor = BarBase - 0.016f;
            float leftEnd = WingLeftX + (Bars / 2 - 1) * BarPitch;
            float rightEnd = WingRightX + (Bars / 2 - 1) * BarPitch;
            Line(v, t, KindGrid, 0.0032f, 0.80f, WingLeftX - 0.02f, floor, leftEnd + 0.02f, floor, 17, px, py);
            Line(v, t, KindGrid, 0.0032f, 0.80f, WingRightX - 0.02f, floor, rightEnd + 0.02f, floor, 17, px, py);
            for (int b = 0; b < Bars; b += 6)
            {
                float x = b < Bars / 2 ? WingLeftX + b * BarPitch : WingRightX + (b - Bars / 2) * BarPitch;
                Line(v, t, KindGrid, 0.0032f, 1.0f, x, floor, x, floor - 0.03f, 2, px, py);
            }
        }

        static void Line(List<PhosphorVertex> v, List<int> t, float kind, float halfWidth, float weight,
            float x0, float y0, float x1, float y1, int points, float[] px, float[] py)
        {
            for (int i = 0; i < points; i++)
            {
                float u = i / (float)(points - 1);
                px[i] = x0 + (x1 - x0) * u;
                py[i] = y0 + (y1 - y0) * u;
            }

            Strand(v, t, kind, halfWidth, weight, px, py, points, false);
        }

        // A static strand. A closed one repeats its first point as its last.
        static void Strand(List<PhosphorVertex> v, List<int> t, float kind, float halfWidth, float weight,
            float[] px, float[] py, int count, bool closed)
        {
            int first = v.Count;
            for (int i = 0; i < count; i++)
            {
                int prev = i > 0 ? i - 1 : (closed ? count - 2 : 0);
                int next = i < count - 1 ? i + 1 : (closed ? 1 : count - 1);
                float inX = px[i] - px[prev];
                float inY = py[i] - py[prev];
                float awayX = px[next] - px[i];
                float awayY = py[next] - py[i];
                if (!closed && i == 0)
                {
                    inX = awayX;
                    inY = awayY;
                }

                if (!closed && i == count - 1)
                {
                    awayX = inX;
                    awayY = inY;
                }

                for (int s = 0; s < 2; s++)
                {
                    v.Add(new PhosphorVertex
                    {
                        X = px[i], Y = py[i], Z = 0f,
                        IntoX = inX, IntoY = inY, Weight = weight,
                        AwayX = awayX, AwayY = awayY, Side = s * 2 - 1, Along = i / (float)(count - 1),
                        Kind = kind, Param = halfWidth
                    });
                }
            }

            Strip(t, first, count);
        }

        // A rounded rectangle, counter-clockwise (the inside is on the left), closed by repeating the first point.
        static int RoundedRect(float[] px, float[] py, float a, float b, float r)
        {
            int n = 0;
            float ia = a - r;
            float ib = b - r;
            for (int i = 0; i < 40; i++) { px[n] = -ia + 2f * ia * i / 40f; py[n++] = -b; }
            for (int i = 0; i < 8; i++) { float th = -1.5707963f + 1.5707963f * i / 8f; px[n] = ia + r * Cos(th); py[n++] = -ib + r * Sin(th); }
            for (int i = 0; i < 24; i++) { px[n] = a; py[n++] = -ib + 2f * ib * i / 24f; }
            for (int i = 0; i < 8; i++) { float th = 1.5707963f * i / 8f; px[n] = ia + r * Cos(th); py[n++] = ib + r * Sin(th); }
            for (int i = 0; i < 40; i++) { px[n] = ia - 2f * ia * i / 40f; py[n++] = b; }
            for (int i = 0; i < 8; i++) { float th = 1.5707963f + 1.5707963f * i / 8f; px[n] = -ia + r * Cos(th); py[n++] = ib + r * Sin(th); }
            for (int i = 0; i < 24; i++) { px[n] = -a; py[n++] = ib - 2f * ib * i / 24f; }
            for (int i = 0; i < 8; i++) { float th = 3.1415927f + 1.5707963f * i / 8f; px[n] = -ia + r * Cos(th); py[n++] = -ib + r * Sin(th); }
            px[n] = px[0];
            py[n++] = py[0];
            return n;
        }

        // ------------------------------------------------------------------ the glass: a dark tube behind the scope

        // The face at the back, the four walls that join it to the rim, and a soft aura outside the rim. It is all one mesh
        // and one draw call, drawn before the lines; the shader makes the face a faint dark tint with a haze of phosphor in it.
        static void BuildGlass(List<PhosphorGlassVertex> v, List<int> t)
        {
            var px = new float[256];
            var py = new float[256];
            int count = RoundedRect(px, py, RimHalfWidth, RimHalfHeight, RimCorner);
            int n = count - 1;   // the last point repeats the first

            // The face: a fan from the middle to the outline, GlassDepth behind the front glass.
            int centre = v.Count;
            v.Add(new PhosphorGlassVertex { X = 0f, Y = 0f, Z = GlassDepth, U = 0f, V = 0f, Kind = 0f, W = 1f });
            for (int i = 0; i < n; i++)
            {
                v.Add(new PhosphorGlassVertex
                {
                    X = px[i], Y = py[i], Z = GlassDepth,
                    U = px[i] / GridHalfWidth, V = py[i] / GridHalfHeight, Kind = 0f, W = 1f
                });
            }

            for (int i = 0; i < n; i++)
            {
                t.Add(centre);
                t.Add(centre + 1 + i);
                t.Add(centre + 1 + (i + 1) % n);
            }

            // The walls: from the rim at the front glass to the outline at the back.
            int wall = v.Count;
            for (int i = 0; i < n; i++)
            {
                for (int s = 0; s < 2; s++)
                {
                    v.Add(new PhosphorGlassVertex
                    {
                        X = px[i], Y = py[i], Z = s * GlassDepth,
                        U = px[i] / GridHalfWidth, V = py[i] / GridHalfHeight, Kind = 1f, W = s
                    });
                }
            }

            for (int i = 0; i < n; i++)
            {
                int a = wall + i * 2, b = wall + ((i + 1) % n) * 2;
                t.Add(a);
                t.Add(b);
                t.Add(a + 1);
                t.Add(a + 1);
                t.Add(b);
                t.Add(b + 1);
            }

            // The aura: from the rim outward along the normal of the outline.
            int aura = v.Count;
            for (int i = 0; i < n; i++)
            {
                int before = (i + n - 1) % n, after = (i + 1) % n;
                float tx = px[after] - px[before];
                float ty = py[after] - py[before];
                float len = Sqrt(tx * tx + ty * ty);
                float nx = len > 1e-6f ? ty / len : 0f;      // the outline runs counter-clockwise: outward is to its right
                float ny = len > 1e-6f ? -tx / len : 0f;
                for (int s = 0; s < 2; s++)
                {
                    float reach = s * AuraWidth;
                    float x = px[i] + nx * reach;
                    float y = py[i] + ny * reach;
                    v.Add(new PhosphorGlassVertex { X = x, Y = y, Z = 0f, U = x / GridHalfWidth, V = y / GridHalfHeight, Kind = 2f, W = s });
                }
            }

            for (int i = 0; i < n; i++)
            {
                int a = aura + i * 2, b = aura + ((i + 1) % n) * 2;
                t.Add(a);
                t.Add(b);
                t.Add(a + 1);
                t.Add(a + 1);
                t.Add(b);
                t.Add(b + 1);
            }
        }

        // ------------------------------------------------------------------ maths

        // Odd, the identity up to 0.75, then easing into 1: the trace never leaves the graticule.
        public static float SoftUnit(float u)
        {
            float a = Math.Abs(u);
            if (a <= 0.75f) return u;
            float s = 0.75f + 0.25f * Tanh((a - 0.75f) / 0.25f);
            return u < 0f ? -s : s;
        }

        static float Follow(float current, float target, float dt, float attack, float release)
        {
            float tau = target > current ? attack : release;
            return current + (target - current) * (1f - Exp(-dt / tau));
        }

        static float SmoothStep(float a, float b, float x)
        {
            float t = Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        // The clamps send a NaN to the lower bound, so nothing that is not a number gets into the smoothed state.
        static float Clamp01(float x) => x > 0f ? (x < 1f ? x : 1f) : 0f;
        static float Clamp(float x, float lo, float hi) => x >= lo ? (x < hi ? x : hi) : lo;

        // A waveform sample: -1..1, and 0 for a NaN.
        static float Unit(float x) => x > 1f ? 1f : x < -1f ? -1f : float.IsNaN(x) ? 0f : x;

        // Sine and cosine take a double so that the clock (a double) keeps its precision in the argument.
        static float Sin(double x) => (float)Math.Sin(x);
        static float Cos(double x) => (float)Math.Cos(x);
        static float Exp(float x) => (float)Math.Exp(x);
        static float Sqrt(float x) => (float)Math.Sqrt(x);
        static float Tanh(float x) => (float)Math.Tanh(x);
    }
}
