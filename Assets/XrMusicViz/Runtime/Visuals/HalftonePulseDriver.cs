using XrMusicViz.Core;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Everything Halftone Pulse works out on the CPU, with no engine types so that it can be run offline against
    /// recorded features. It turns the analyzer's features into the few numbers the shader needs: the height of the
    /// skyline in each column, the treble level along the top row, the radii of the kick rings, the positions of the
    /// treble flicks, the sun's size, the wave phases and the two inks. Nothing is allocated after construction.
    /// </summary>
    internal sealed class HalftonePulseDriver
    {
        // The layout, declared again at the top of XrHalftonePulse.shader.
        public const int Columns = 45;              // mirrored columns of the fine grid, each Step wide, counted from the middle line
        public const int ColumnVectors = 24;        // _Cols: 12 vectors of skyline heights, then 12 of treble levels
        public const int Slots = 48;                // spectrum values the skyline is built from
        public const int Rings = 4;
        public const int Flicks = 4;
        public const float Step = 0.04f;            // metres between the rows and columns of the fine grid
        public const float HalfWidth = 1.8f;        // the field of dots: 3.6 m by 2.24 m
        public const float HalfHeight = 1.12f;
        public const int InkSamples = 17;           // palette ramp samples, three floats each

        const float RingSeconds = 1.3f;
        const float RingReach = 1.14f;              // metres a crest travels from the sun along the short axis
        const float RingGap = 0.34f;                // never more than three rings a second
        const float FlickSeconds = 0.9f;
        const float FlickSpeed = 3.4f;              // metres a second along the top row
        const float FlickGap = 0.34f;
        const float ClockWrap = 1024f;              // the shader keeps whole sparkle cycles per wrap
        const float PeakFall = 0.03f;               // per second: how slowly a band forgets its loudest recent level
        const float EvenFloor = 0.2f;               // a band is never boosted by more than 1 / EvenFloor
        const float EvenMix = 0.8f;
        const float HitAttack = 0.035f;             // seconds: hit envelopes jump in one frame, the shader gets them with this attack
        const float TipMin = 0.15f;                 // metres: the skyline never sinks lower than this
        const float TipSpan = 1.6f;                 // and at full level stands this much higher
        const float MaxDrop = 0.05f;                // metres a flank may fall from one column to the next, on average: the mountains stay mountains
        const float DropLow = 0.35f;                // each column's own limit is MaxDrop times DropLow up to DropLow + DropSpan, fixed and smooth along the ridge:
        const float DropSpan = 1.4f;                // steep faces and shelves, so the flanks are rocky, not ruled
        const float RidgeDepth = 0.14f;             // fixed serration of the ridge: a column stands at 1 - this to 1 times its level
        const float HoldShare = 0.5f;               // between hits a column relaxes to this share of its recent height
        const float BandsForColumns = 40f;          // the skyline reads the lowest 40 bands (to about 8 kHz); the top row reads the highs
        const float MidPop = 0.2f;                  // metres a mid hit lifts the shoulders of the skyline
        const float SunHome = 0.3f;                 // metres above the middle of the poster
        const float Tau = 6.2831853f;

        // ---- outputs, read by the visual and copied into the material
        public readonly float[] Cols = new float[ColumnVectors * 4];
        public readonly float[] RingRadius = new float[Rings];
        public readonly float[] RingStrength = new float[Rings];
        public readonly float[] RingStretch = new float[Rings];
        public readonly float[] FlickX = new float[Flicks];
        public readonly float[] FlickStrength = new float[Flicks];
        public float SunY, SunRadius, SunCorona, SunPop;
        public float Phase1, Phase2, Phase3, WaveStrength;
        public float Idle, Breath, Treble, TrebleHit;
        public float Kick, MidHit, MidLevel, Clock;
        public float Slit;                          // phase of the stripes that run down the sun, in whole stripes
        public readonly float[] InkA0 = new float[3];   // first ink: the bright end, on the skyline and low in the sky
        public readonly float[] InkA1 = new float[3];   // first ink: the deeper end, high in the sky
        public readonly float[] InkB0 = new float[3];   // second ink low on the poster
        public readonly float[] InkB1 = new float[3];   // second ink high on the poster
        public readonly float[] Paper = new float[3];   // the tint of the sheet

        // ---- state
        readonly float[] _peak = new float[Slots];
        readonly float[] _slot = new float[Slots];
        readonly float[] _level = new float[Columns + 4];
        readonly float[] _tip = new float[Columns];
        readonly float[] _hold = new float[Columns];
        readonly float[] _top = new float[Columns];
        readonly float[] _shoulder = new float[Columns];
        readonly float[] _drop = new float[Columns];    // how far a flank may fall into each column
        readonly float[] _ridge = new float[Columns];   // the fixed serration of the ridge
        readonly float[] _ringAge = new float[Rings];
        readonly float[] _ringForce = new float[Rings];
        readonly float[] _flickAge = new float[Flicks];
        readonly float[] _flickForce = new float[Flicks];
        readonly float[] _flickFrom = new float[Flicks];
        readonly float[] _flickDir = new float[Flicks];
        readonly float[] _tA0 = new float[3], _tA1 = new float[3], _tB0 = new float[3], _tB1 = new float[3], _tPaper = new float[3];
        float _roll1, _roll2, _roll3;
        float _sinceRing, _idleRingIn, _sinceFlick, _idleFlickIn;
        float _sunLift, _energy;
        int _nextRing, _nextFlick, _flickCount;
        bool _inksSet;

        public HalftonePulseDriver()
        {
            for (int k = 0; k < Columns; k++)
            {
                float across = (k + 0.5f) * Step;
                _shoulder[k] = Ease(0.35f, 0.7f, across) * (1f - Ease(1.25f, 1.65f, across));
                _drop[k] = MaxDrop * (DropLow + DropSpan * RidgeNoise(k * 0.2f + 5.1f));
                _ridge[k] = 1f - RidgeDepth * RidgeNoise(k * 0.45f + 1.3f);
            }

            Reset();
        }

        public void Reset()
        {
            Clock = 0f;
            Slit = 0f;
            Idle = 1f;
            Phase1 = 0.6f;
            Phase2 = 2.1f;
            Phase3 = 0f;
            _roll1 = 0f;
            _roll2 = 0f;
            _roll3 = 0f;
            Breath = 0f;
            WaveStrength = 0.05f;
            Treble = 0f;
            TrebleHit = 0f;
            Kick = 0f;
            MidHit = 0f;
            MidLevel = 0f;
            _sinceRing = 10f;
            _idleRingIn = 0.8f;
            _sinceFlick = 10f;
            _idleFlickIn = 1.4f;
            _sunLift = 0f;
            _energy = 0f;
            _nextRing = 0;
            _nextFlick = 0;
            _flickCount = 0;
            _inksSet = false;
            for (int i = 0; i < Rings; i++)
            {
                _ringAge[i] = RingSeconds;
                _ringForce[i] = 0f;
                RingRadius[i] = 0f;
                RingStrength[i] = 0f;
                RingStretch[i] = 1f;
            }

            for (int i = 0; i < Flicks; i++)
            {
                _flickAge[i] = FlickSeconds;
                _flickForce[i] = 0f;
                FlickX[i] = 0f;
                FlickStrength[i] = 0f;
            }

            for (int b = 0; b < Slots; b++)
            {
                _peak[b] = 0f;
                _slot[b] = 0f;
            }

            for (int k = 0; k < Columns; k++)
            {
                _tip[k] = TipMin;
                _hold[k] = 0f;
                _top[k] = 0f;
            }

            for (int i = 0; i < Cols.Length; i++) Cols[i] = 0f;
            SunY = SunHome;
            SunRadius = 0.6f;
            SunCorona = 1f;
            SunPop = 0f;
        }

        /// <summary>One frame. Call SetRamp first (and whenever the palette changes).</summary>
        public void Tick(AudioFeatures f, float dt)
        {
            if (dt < 0f) dt = 0f;
            if (dt > 0.1f) dt = 0.1f;
            Clock += dt;
            if (Clock >= ClockWrap) Clock -= ClockWrap;

            // Settle into the idle breathing gently, wake from it quickly.
            Idle += ((f.Silent ? 1f : 0f) - Idle) * CoreMath.SmoothingFactor(dt, f.Silent ? 1f : 0.25f);
            float live = 1f - Idle;

            UpdateWaves(f, live, dt);
            UpdateHits(f, live, dt);
            UpdateBands(f, dt);
            UpdateRings(f, dt);
            UpdateFlicks(f, dt);
            UpdateSun(dt);
            UpdateInks(dt);
        }

        // ------------------------------------------------------------------------------------------ waves and hits

        // Two diagonal waves drift slowly; the energy of the track sets how fast and how far they move the dot sizes.
        // Phases wrap at one turn, which is seamless.
        void UpdateWaves(AudioFeatures f, float live, float dt)
        {
            float energy = CoreMath.Clamp01(f.Energy) * live;
            _energy += (energy - _energy) * CoreMath.SmoothingFactor(dt, 0.6f);
            float speed = CoreMath.Lerp(0.34f + 0.9f * energy, 0.3f, Idle);
            Phase1 = Wrap(Phase1 + speed * dt);
            Phase2 = Wrap(Phase2 + 0.75f * speed * dt);
            Phase3 = Wrap(Phase3 + 0.5f * speed * dt);
            Slit += 0.3f * dt;
            if (Slit >= 1f) Slit -= 1f;
            Breath = Wrap(Breath + 0.9f * dt);
            _roll1 = Wrap(_roll1 + 0.55f * dt);
            _roll2 = Wrap(_roll2 + 0.31f * dt);
            _roll3 = Wrap(_roll3 + 0.7f * dt);
            float strength = CoreMath.Lerp(0.05f + 0.06f * energy, 0.06f, Idle);
            WaveStrength += (strength - WaveStrength) * CoreMath.SmoothingFactor(dt, 0.5f);
        }

        // The hit envelopes jump to full in one frame. Rising through a short attack keeps the dots from popping;
        // falling follows the envelope exactly. All of them are zero when the poster is idle.
        void UpdateHits(AudioFeatures f, float live, float dt)
        {
            float k = CoreMath.SmoothingFactor(dt, HitAttack);
            float kick = CoreMath.Clamp01(f.BassHit) * live;
            float mid = CoreMath.Clamp01(f.MidHit) * live;
            float high = CoreMath.Clamp01(f.TrebleHit) * live;
            Kick = kick > Kick ? Kick + (kick - Kick) * k : kick;
            MidHit = mid > MidHit ? MidHit + (mid - MidHit) * k : mid;
            TrebleHit = high > TrebleHit ? TrebleHit + (high - TrebleHit) * k : high;
        }

        // ------------------------------------------------------------------------------------------ spectrum

        // The 48 spectrum levels. Each band is evened out against its own recent peak, so the quiet treble of a dull
        // mix still lifts a column at the sides of the poster, then pressed a little (level ^ 1.25) so the columns
        // keep some contrast between loud and soft bands. The columns read them from the middle line outward, lows in
        // the middle and highs at the sides, and a light blur gives the skyline slopes rather than cliffs.
        void UpdateBands(AudioFeatures f, float dt)
        {
            int n = f.BandCount;
            float trebleSum = 0f;
            for (int b = 0; b < Slots; b++)
            {
                float raw = 0f;
                if (n > 0)
                {
                    float at = n > 1 ? b * (n - 1) / (float)(Slots - 1) : 0f;
                    int low = (int)at;
                    if (low > n - 1) low = n - 1;
                    int high = low + 1;
                    if (high > n - 1) high = n - 1;
                    raw = CoreMath.Clamp01(CoreMath.Lerp(f.Bands[low], f.Bands[high], at - low));
                }

                float fall = _peak[b] - PeakFall * dt;
                _peak[b] = raw > fall ? raw : fall;
                float even = raw / (_peak[b] > EvenFloor ? _peak[b] : EvenFloor);
                float level = CoreMath.Clamp01(CoreMath.Lerp(raw, even, EvenMix));
                level *= Sqrt(Sqrt(level)); // level ^ 1.25
                if (b >= Slots * 2 / 3) trebleSum += level;
                _slot[b] = CoreMath.Lerp(level, IdleLevel(b), Idle);
            }

            float treble = trebleSum / (Slots - Slots * 2 / 3);
            float target = CoreMath.Lerp(treble, 0.2f + 0.05f * Sin(_roll3), Idle);
            float tau = target > Treble ? 0.05f : 0.35f; // slow fall, so the sparkles never flicker
            Treble += (target - Treble) * CoreMath.SmoothingFactor(dt, tau);
            float mid = 0f;
            for (int b = 14; b < 30; b++) mid += _slot[b];
            MidLevel = mid / 16f;

            // Column levels, middle line outward.
            for (int k = 0; k < Columns; k++)
            {
                float position = (k + 0.5f) * (BandsForColumns / Columns);
                int low = (int)position;
                int high = low + 1 > Slots - 1 ? Slots - 1 : low + 1;
                _level[k + 2] = CoreMath.Lerp(_slot[low], _slot[high], position - low);
            }

            _level[0] = _level[3];       // mirror across the middle line
            _level[1] = _level[2];
            _level[Columns + 2] = _level[Columns + 1];
            _level[Columns + 3] = _level[Columns + 1];

            float rise = CoreMath.SmoothingFactor(dt, 0.03f);
            float release = CoreMath.SmoothingFactor(dt, 0.14f);
            float holdRise = CoreMath.SmoothingFactor(dt, 0.12f);
            float holdFall = CoreMath.SmoothingFactor(dt, 0.9f);
            float topRise = CoreMath.SmoothingFactor(dt, 0.03f);
            float topFall = CoreMath.SmoothingFactor(dt, 0.2f);
            for (int k = 0; k < Columns; k++)
            {
                float blurred = (_level[k] + 2f * _level[k + 1] + 4f * _level[k + 2] + 2f * _level[k + 3] + _level[k + 4]) * 0.1f;
                if (blurred < 0f) blurred = 0f;
                float shaped = blurred * blurred; // squared: the quiet columns stay low and the loud ones get the height
                _hold[k] += (shaped - _hold[k]) * (shaped > _hold[k] ? holdRise : holdFall);
                float held = HoldShare * _hold[k];
                float goal = shaped > held ? shaped : held;
                float tipTarget = TipMin + TipSpan * goal * _ridge[k];
                _tip[k] += (tipTarget - _tip[k]) * (tipTarget > _tip[k] ? rise : release);

                float treblePosition = 24f + 23f * ((k + 0.5f) / Columns);
                int tl = (int)treblePosition;
                int th = tl + 1 > Slots - 1 ? Slots - 1 : tl + 1;
                float topTarget = CoreMath.Lerp(_slot[tl], _slot[th], treblePosition - tl);
                _top[k] += (topTarget - _top[k]) * (topTarget > _top[k] ? topRise : topFall);
                Cols[48 + k] = _top[k];
            }

            // Flanks no steeper than MaxDrop a column: every peak carries a mountain, two sweeps.
            for (int k = 0; k < Columns; k++) Cols[k] = _tip[k];
            for (int k = 1; k < Columns; k++)
            {
                float floor = Cols[k - 1] - _drop[k];
                if (Cols[k] < floor) Cols[k] = floor;
            }

            for (int k = Columns - 2; k >= 0; k--)
            {
                float floor = Cols[k + 1] - _drop[k + 1];
                if (Cols[k] < floor) Cols[k] = floor;
            }

            for (int k = 0; k < Columns; k++) Cols[k] += MidPop * MidHit * _shoulder[k];

            for (int k = Columns; k < 48; k++)
            {
                Cols[k] = Cols[Columns - 1];
                Cols[48 + k] = 0f;
            }
        }

        // A low, slow roll along the bottom edge for when there is no sound. It runs on phases that wrap at one turn,
        // not on the shader's clock, so nothing jumps when that clock wraps.
        float IdleLevel(int band)
        {
            float level = 0.05f + 0.04f * Sin(_roll1 - band * 0.3f) + 0.025f * Sin(_roll2 + band * 0.13f + 1.3f);
            return level > 0.01f ? level : 0.01f;
        }

        // ------------------------------------------------------------------------------------------ kick rings

        // Each bass beat sends a ring out from the sun. In silence a faint one leaves now and then.
        void UpdateRings(AudioFeatures f, float dt)
        {
            _sinceRing += dt;
            for (int i = 0; i < Rings; i++)
            {
                _ringAge[i] += dt;
                if (_ringAge[i] > RingSeconds) _ringAge[i] = RingSeconds;
            }

            if (f.Beat && !f.Silent)
            {
                if (_sinceRing >= RingGap) SendRing(0.62f + 0.38f * CoreMath.Clamp01(f.BeatStrength));
            }
            else if (Idle > 0.95f)
            {
                _idleRingIn -= dt;
                if (_idleRingIn <= 0f)
                {
                    SendRing(0.4f);
                    _idleRingIn = 4.6f;
                }
            }

            for (int i = 0; i < Rings; i++)
            {
                float age = _ringAge[i];
                float along = age / RingSeconds;
                float remain = 1f - along;
                float radius = RingReach * (1f - Pow(remain, 1.4f));
                RingRadius[i] = radius;
                // The ring starts round and settles into the proportions of the poster as it grows.
                RingStretch[i] = 1f + 0.8f * Ease(0.25f, 1f, radius / RingReach);
                float rise = Ease(0f, 0.07f, age);
                float fall = 1f - Ease(0.5f, 1f, along);
                RingStrength[i] = _ringForce[i] * rise * fall;
            }
        }

        void SendRing(float force)
        {
            _ringAge[_nextRing] = 0f;
            _ringForce[_nextRing] = force;
            _nextRing = (_nextRing + 1) % Rings;
            _sinceRing = 0f;
        }

        // ------------------------------------------------------------------------------------------ treble flicks

        // Each treble onset sends a short bright run of larger dots along the top row, from somewhere along it,
        // alternately to the left and to the right. The shader smooths them into a hump, so they never flash.
        void UpdateFlicks(AudioFeatures f, float dt)
        {
            _sinceFlick += dt;
            for (int i = 0; i < Flicks; i++)
            {
                _flickAge[i] += dt;
                if (_flickAge[i] > FlickSeconds) _flickAge[i] = FlickSeconds;
            }

            if (f.TrebleBeat && !f.Silent)
            {
                if (_sinceFlick >= FlickGap) SendFlick(0.6f + 0.4f * CoreMath.Clamp01(f.TrebleHit));
            }
            else if (Idle > 0.95f)
            {
                _idleFlickIn -= dt;
                if (_idleFlickIn <= 0f)
                {
                    SendFlick(0.35f);
                    _idleFlickIn = 2.6f;
                }
            }

            for (int i = 0; i < Flicks; i++)
            {
                float age = _flickAge[i];
                float along = age / FlickSeconds;
                FlickX[i] = _flickFrom[i] + _flickDir[i] * FlickSpeed * age;
                FlickStrength[i] = _flickForce[i] * Ease(0f, 0.06f, age) * (1f - Ease(0.4f, 1f, along));
            }
        }

        void SendFlick(float force)
        {
            _flickCount++;
            float h = Frac(Sin(_flickCount * 12.9898f) * 43758.547f);
            _flickAge[_nextFlick] = 0f;
            _flickForce[_nextFlick] = force;
            _flickDir[_nextFlick] = (_flickCount & 1) == 0 ? 1f : -1f;
            _flickFrom[_nextFlick] = (h - 0.5f) * 2f * 1.1f - _flickDir[_nextFlick] * 0.3f;
            _nextFlick = (_nextFlick + 1) % Flicks;
            _sinceFlick = 0f;
        }

        // ------------------------------------------------------------------------------------------ the sun

        // The sun breathes with the slow loudness trend: it rises a little and grows as a track builds. The kick
        // swells its dots and the mids swell its halo.
        void UpdateSun(float dt)
        {
            float breath = Sin(Breath);
            _sunLift += ((0.07f * _energy) - _sunLift) * CoreMath.SmoothingFactor(dt, 0.8f);
            SunY = SunHome + _sunLift + 0.012f * Idle * breath;
            SunPop = Kick;
            SunRadius = 0.6f * (1f + 0.05f * _energy + 0.02f * Idle * breath) * (1f + 0.045f * Kick);
            SunCorona = SunRadius * (1.5f + 0.35f * MidLevel + 0.3f * MidHit + 0.06f * Idle * breath);
        }

        // ------------------------------------------------------------------------------------------ inks

        /// <summary>
        /// Picks the two inks from the palette's ramp (<see cref="InkSamples"/> evenly spaced samples, three floats
        /// each). The first ink is the ramp's brightest saturated colour, its deeper end the neighbouring colour of
        /// lower luma; the second is the colour farthest from it, with a neighbour on the ramp for the other end of
        /// its gradient. A palette of greys has no hue to part them by, so it takes light greys and white.
        /// </summary>
        public void SetRamp(float[] ramp)
        {
            const int S = InkSamples;
            int best = S - 1;
            float bestScore = -1f;
            float chroma = 0f;
            for (int k = 0; k < S; k++)
            {
                float t = k / (float)(S - 1);
                float r = ramp[k * 3], g = ramp[k * 3 + 1], b = ramp[k * 3 + 2];
                float sat = Saturation(r, g, b);
                if (sat > chroma) chroma = sat;
                float score = Luma(r, g, b) * (0.55f + 0.45f * sat) * (0.85f + 0.15f * t);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = k;
                }
            }

            if (chroma < 0.12f)
            {
                Pick(_tA0, ramp, 0.6f, 0f);
                Pick(_tA1, ramp, 0.36f, 0.35f);
                Pick(_tB0, ramp, 0.88f, 0f);
                Pick(_tB1, ramp, 1f, 0f);
                for (int c = 0; c < 3; c++) _tPaper[c] = 0.82f;
                return;
            }

            Pick(_tA0, ramp, best / (float)(S - 1), 0.82f);

            // The second ink: the lifted colour farthest from the first (in OKLab, so that hue and lightness both
            // count), brighter ones preferred.
            Lab(_tA0[0], _tA0[1], _tA0[2], _labA);
            int far = best;
            float apart = -1f;
            for (int k = 0; k < S; k++)
            {
                LiftInto(ramp[k * 3], ramp[k * 3 + 1], ramp[k * 3 + 2], 0.9f, _scratch);
                Lab(_scratch[0], _scratch[1], _scratch[2], _labB);
                float score = LabDistance(_labA, _labB) * (0.45f + 0.55f * _labB[0]);
                if (score > apart)
                {
                    apart = score;
                    far = k;
                }
            }

            float tB = far / (float)(S - 1);
            Pick(_tB1, ramp, tB, 0.9f);

            // The deeper end of the first ink: the neighbour on the ramp, a third of its length away, that is darker.
            float tA = best / (float)(S - 1);
            float lo = CoreMath.Clamp01(tA - 0.34f);
            float hi = CoreMath.Clamp01(tA + 0.34f);
            Pick(_scratch2, ramp, lo, 0.7f);
            Pick(_scratch3, ramp, hi, 0.7f);
            bool useLo = Luma(_scratch2[0], _scratch2[1], _scratch2[2]) <= Luma(_scratch3[0], _scratch3[1], _scratch3[2]);
            if (Abs(lo - tA) < 1e-3f) useLo = false;
            if (Abs(hi - tA) < 1e-3f) useLo = true;
            for (int c = 0; c < 3; c++) _tA1[c] = useLo ? _scratch2[c] : _scratch3[c];

            // The other end of the second ink's gradient: the neighbour on the ramp that is lighter, so that the
            // ink grades from its own colour to a lighter cousin, like light on a sun.
            float blo = CoreMath.Clamp01(tB - 0.16f);
            float bhi = CoreMath.Clamp01(tB + 0.16f);
            Pick(_scratch2, ramp, blo, 0.9f);
            Pick(_scratch3, ramp, bhi, 0.9f);
            bool towardLo = Luma(_scratch2[0], _scratch2[1], _scratch2[2]) >= Luma(_scratch3[0], _scratch3[1], _scratch3[2]);
            if (Abs(blo - tB) < 1e-3f) towardLo = false;
            if (Abs(bhi - tB) < 1e-3f) towardLo = true;
            for (int c = 0; c < 3; c++) _tB0[c] = _tB1[c];
            for (int c = 0; c < 3; c++) _tB1[c] = towardLo ? _scratch2[c] : _scratch3[c];

            for (int c = 0; c < 3; c++) _tPaper[c] = CoreMath.Lerp(_tA0[c], 1f, 0.75f);
        }

        readonly float[] _labA = new float[3];
        readonly float[] _labB = new float[3];
        readonly float[] _scratch = new float[3];
        readonly float[] _scratch2 = new float[3];
        readonly float[] _scratch3 = new float[3];

        // Samples the ramp at t (linear between samples) into target, raised until its brightest channel reaches floor.
        void Pick(float[] target, float[] ramp, float t, float floor)
        {
            float position = CoreMath.Clamp01(t) * (InkSamples - 1);
            int i0 = (int)position;
            if (i0 > InkSamples - 2) i0 = InkSamples - 2;
            float u = position - i0;
            float r = CoreMath.Lerp(ramp[i0 * 3], ramp[i0 * 3 + 3], u);
            float g = CoreMath.Lerp(ramp[i0 * 3 + 1], ramp[i0 * 3 + 4], u);
            float b = CoreMath.Lerp(ramp[i0 * 3 + 2], ramp[i0 * 3 + 5], u);
            LiftInto(r, g, b, floor, target);
        }

        static void LiftInto(float r, float g, float b, float floor, float[] target)
        {
            float max = r > g ? (r > b ? r : b) : (g > b ? g : b);
            float gain = max < floor && max > 1e-3f ? floor / max : 1f;
            target[0] = r * gain;
            target[1] = g * gain;
            target[2] = b * gain;
        }

        // A palette change settles over a moment instead of snapping.
        void UpdateInks(float dt)
        {
            float k = _inksSet ? CoreMath.SmoothingFactor(dt, 0.25f) : 1f;
            _inksSet = true;
            for (int c = 0; c < 3; c++)
            {
                InkA0[c] += (_tA0[c] - InkA0[c]) * k;
                InkA1[c] += (_tA1[c] - InkA1[c]) * k;
                InkB0[c] += (_tB0[c] - InkB0[c]) * k;
                InkB1[c] += (_tB1[c] - InkB1[c]) * k;
                Paper[c] += (_tPaper[c] - Paper[c]) * k;
            }
        }

        // ------------------------------------------------------------------------------------------ small maths

        static float Luma(float r, float g, float b) => 0.299f * r + 0.587f * g + 0.114f * b;

        static float Saturation(float r, float g, float b)
        {
            float hi = r > g ? (r > b ? r : b) : (g > b ? g : b);
            float lo = r < g ? (r < b ? r : b) : (g < b ? g : b);
            return hi > 1e-3f ? (hi - lo) / hi : 0f;
        }

        // OKLab of a colour given as authored (display-referred) RGB.
        static void Lab(float r, float g, float b, float[] lab)
        {
            r = ToLinear(r);
            g = ToLinear(g);
            b = ToLinear(b);
            float l = Cbrt(0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b);
            float m = Cbrt(0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b);
            float s = Cbrt(0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b);
            lab[0] = 0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s;
            lab[1] = 1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s;
            lab[2] = 0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s;
        }

        // Distance between two OKLab colours, with lightness counting a little less than hue and chroma.
        static float LabDistance(float[] a, float[] b)
        {
            float dl = 0.8f * (a[0] - b[0]);
            float da = a[1] - b[1];
            float db = a[2] - b[2];
            return Sqrt(dl * dl + da * da + db * db);
        }

        static float ToLinear(float c) => c <= 0.04045f ? c / 12.92f : Pow((c + 0.055f) / 1.055f, 2.4f);
        static float Cbrt(float x) => x > 0f ? Pow(x, 1f / 3f) : 0f;

        // Hermite ease between two edges, as the shader's smoothstep does it.
        static float Ease(float edge0, float edge1, float x)
        {
            float t = CoreMath.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float Wrap(float phase)
        {
            while (phase >= Tau) phase -= Tau;
            while (phase < 0f) phase += Tau;
            return phase;
        }

        static float Frac(float x) => x - (float)System.Math.Floor(x);

        // Smooth one-dimensional value noise, 0..1, from the same hash the sparkles use: a fixed ragged profile.
        static float RidgeNoise(float x)
        {
            float cell = (float)System.Math.Floor(x);
            float u = x - cell;
            u = u * u * (3f - 2f * u);
            float a = Frac(Sin(cell * 12.9898f + 78.233f) * 43758.547f);
            float b = Frac(Sin((cell + 1f) * 12.9898f + 78.233f) * 43758.547f);
            return a + (b - a) * u;
        }
        static float Sin(float x) => (float)System.Math.Sin(x);
        static float Sqrt(float x) => (float)System.Math.Sqrt(x);
        static float Pow(float x, float p) => (float)System.Math.Pow(x, p);

        static float Abs(float x) => x < 0f ? -x : x;
    }
}
