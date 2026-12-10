using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A feedback zoom as an object you look into: six spiral arms record the music at the mouth of a funnel and
    /// carry it inward and away, with echoes of the live waveform following them down. Arms come in bass, mid and
    /// treble pairs, each wobbling at its own pace and each starting in a bead of light. The funnel is a little wider
    /// than it is tall and runs down and away, so it reads as a funnel face on: its throat sits under the middle of
    /// its mouth, its rings shrink geometrically and their glow runs together into a lit wall. A kick is felt four
    /// ways at once: a bright swelling travels down every arm, a bright ring travels down the funnel, a ring of the
    /// loop's own shape opens outward across the picture, and the throat flares as the swelling reaches it (with a
    /// softer flare when the swelling reaches the end of the arms). Round dots of light wind in along the wall with
    /// the treble, and a sparse dust drifts at the sides. The CPU writes only the six arms; the loop, its echoes, the
    /// dots, the dust and the beads are one static mesh that a shader places from a few uniforms.
    /// No fullscreen buffer. Two draw calls.
    /// </summary>
    public sealed class FeedbackTrailVortexVisual : VisualBase
    {
        const int Arms = 6;
        const int Registers = 3;
        const int History = 104;
        const int ArmPoints = History + 1; // the live head, then the recorded samples
        const float Step = 1f / 48f;
        const int Echoes = 14;             // FUN_RINGS in XrVortexFunnel.shader is the live ring, these, and the shocks
        const int Shocks = 2;
        const int RingSlots = 1 + Echoes + Shocks;
        const int FirstShock = 1 + Echoes;
        const int Harmonics = 16;          // cosine terms of a ring's wave
        const int HalfPoints = 49;         // the wave from the top of the ring to the bottom (the other half mirrors it)
        const int RingSegments = 72;
        const int Motes = 48;
        const int Dust = 36;
        const int Sprites = 8;             // six beads, the throat and its halo
        const int RampSize = 33;
        const float EchoStep = 0.16f;
        const float BulgeGap = 0.34f;      // at most 2.9 kicks a second, under the three-flashes limit
        const float RingWave = 0.13f;      // metres a full-scale waveform moves the loop
        const float HeadSamples = 5f;      // samples a new arm takes to narrow to its round nose
        const float KickLevel = 0.16f;     // the bass onset envelope rising through this is a kick (the Calm feel has no flags)
        const float ShockLife = 0.55f;
        const float ShockReach = 0.7f;     // the ring that opens outward ends this much wider than the loop
        const float ClockWrap = 3600f;

        const float MouthZ = -0.18f;
        const float Depth = 1.5f;
        const float Mouth = 0.76f;
        const float Lift = -0.1f;          // the funnel runs down as it goes in, so the throat sits under the mouth's middle
        const float Shrink = 0.95f;        // how fast a ring narrows as it goes in (per second)
        const float Recede = 0.95f;        // and how fast it goes back along the funnel
        const float Twist = 2f;            // radians a second along a trail
        const float Stretch = 1.22f;       // the funnel is wider than it is tall, to use a wide screen
        const float Life = History * Step;
        const float EchoLife = Echoes * EchoStep;

        // A swelling's shape over the samples after a kick: it rises over four and dies away over ten more, long enough
        // that it travels down an arm as a lump of light and not as a kink.
        static readonly float[] Swelling = { 0.2f, 0.5f, 0.8f, 1f, 0.96f, 0.86f, 0.72f, 0.58f, 0.45f, 0.34f, 0.24f, 0.16f, 0.09f, 0.04f };

        // Bass swings slowly and treble quickly, but none so fast that a trail zigzags.
        static readonly float[] WobbleRate = { 6f, 14f, 30f };
        static readonly float[] WobbleSize = { 0.07f, 0.034f, 0.016f };
        static readonly float[] ArmFrom = { 0.04f, 0.44f, 0.9f };
        static readonly float[] ArmTo = { 0.46f, 0.86f, 0.38f };

        static readonly int RingAId = Shader.PropertyToID("_RingA");
        static readonly int RingBId = Shader.PropertyToID("_RingB");
        static readonly int RingCId = Shader.PropertyToID("_RingC");
        static readonly int SpriteId = Shader.PropertyToID("_Sprite");
        static readonly int SpriteColorId = Shader.PropertyToID("_SpriteColor");
        static readonly int MotionId = Shader.PropertyToID("_Motion");
        static readonly int FrameId = Shader.PropertyToID("_Frame");
        static readonly int LookId = Shader.PropertyToID("_Look");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int DotDeepId = Shader.PropertyToID("_DotDeep");
        static readonly int DotPaleId = Shader.PropertyToID("_DotPale");

        // The cosine series of a ring: one row of weights per term, over the points of half a ring. The weights fold in
        // the trapezoid rule and the rounding of a ring's corners (six 1-2-1 passes over 96 points, as a taper).
        static readonly float[] Series = BuildSeries();

        readonly float[] _level = new float[Registers * History];
        readonly float[] _wobble = new float[Registers * History];
        readonly float[] _kick = new float[History];
        readonly Vector2[] _spinAt = new Vector2[History]; // the spin as a unit vector
        readonly float[] _now = new float[Registers];
        readonly float[] _wobbleNow = new float[Registers];
        readonly Vector2[] _turn = new Vector2[ArmPoints];  // direction of each arm point before its arm's offset
        readonly Vector2[] _twist = new Vector2[History];   // the twist at whole steps
        readonly Vector2[] _armAngle = new Vector2[Arms];
        readonly float[] _shrink = new float[History];      // exp(-Shrink age) at whole steps
        readonly float[] _recede = new float[History];
        readonly float[] _armFade = new float[ArmPoints];   // how much of each arm point survives its age
        readonly float[] _armOld = new float[ArmPoints];    // its age as a fraction of an arm's life
        readonly float[] _armWidth = new float[ArmPoints];  // the round nose: width
        readonly float[] _armGlow = new float[ArmPoints];   // and opacity
        readonly Color[] _shade = new Color[Registers * ArmPoints];
        readonly Color[] _ramp = new Color[RampSize];
        readonly Color[] _bead = new Color[Registers];
        readonly float[] _echoAge = new float[Echoes];
        readonly float[] _echoSpin = new float[Echoes];
        readonly float[] _echoKick = new float[Echoes];     // how hard the kick was when each ring was born
        readonly float[] _shockAge = new float[Shocks];
        readonly float[] _shockSpin = new float[Shocks];
        readonly float[] _shockPeak = new float[Shocks];
        readonly float[] _points = new float[HalfPoints];
        readonly float[] _coef = new float[Harmonics];
        readonly Vector4[] _ringA = new Vector4[RingSlots];
        readonly Vector4[] _ringB = new Vector4[RingSlots];
        readonly Vector4[] _ringC = new Vector4[RingSlots * 4];
        readonly Vector4[] _sprite = new Vector4[Sprites];
        readonly Vector4[] _spriteColor = new Vector4[Sprites];

        StemBandStrands _strands;
        Material _material;
        Mesh _mesh;
        Palette _palette;
        float _clock;
        float _spin;
        float _sinceSample;
        float _sinceEcho;
        float _sinceBulge;
        float _sinceShade;
        float _bulge;
        float _bulgeNow;
        float _hitSinceEcho;
        float _flare;
        float _throat;
        float _prevHit;
        float _prevTreble;
        int _bulgeSample;
        int _head;
        int _echoHead;
        int _nextShock;
        int _trebleCount;

        public override string Name => "Feedback Trail Vortex";

        // Seen from a little below, so the funnel reads as a funnel instead of a flat target: the throat sits
        // under the middle of the mouth. This turns only the flat-screen camera.
        public override VisualFraming Framing => new VisualFraming(1.12f, 0.02f, 12f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _clock = 0f;
            _spin = 0f;
            _sinceSample = 0f;
            _sinceEcho = 0f;
            _sinceBulge = 1f;
            _sinceShade = 10f;
            _bulge = 0f;
            _bulgeNow = 0f;
            _hitSinceEcho = 0f;
            _bulgeSample = Swelling.Length;
            _flare = 0f;
            _throat = 0f;
            _prevHit = 0f;
            _prevTreble = 0f;
            _head = 0;
            _echoHead = 0;
            _nextShock = 0;
            _trebleCount = 0;
            _palette = null;
            for (int i = 0; i < _now.Length; i++) _now[i] = _wobbleNow[i] = 0f;
            for (int j = 0; j < History; j++)
            {
                // A quiet history, so the arms are complete from the first frame.
                int slot = (History - j) % History;
                _kick[slot] = 0f;
                _spinAt[slot] = new Vector2(1f, 0f);
                for (int r = 0; r < Registers; r++) _level[r * History + slot] = _wobble[r * History + slot] = 0f;
                _shrink[j] = Mathf.Exp(-Shrink * j * Step);
                _recede[j] = Mathf.Exp(-Recede * j * Step);
                _twist[j] = Unit(Twist * j * Step);
            }

            for (int arm = 0; arm < Arms; arm++) _armAngle[arm] = Unit(arm * Mathf.PI * 2f / Arms);
            for (int j = 0; j < ArmPoints; j++)
            {
                float age = j == 0 ? 0f : (j - 0.5f) * Step;
                float old = age / (Life + Step);
                _armOld[j] = old;
                _armFade[j] = Mathf.Clamp01(1f - old * old);
                // The live end of an arm is a round, soft nose, not a cut: the strand narrows along a circle to a point
                // and fades in over the first samples, and the bead of light at its head covers the rest.
                float tip = Mathf.Min(1f, j * (1f / HeadSamples));
                _armWidth[j] = Mathf.Sqrt(tip * (2f - tip));
                _armGlow[j] = 0.08f + 0.92f * tip * tip * (3f - 2f * tip);
            }

            for (int e = 0; e < Echoes; e++)
            {
                // The head is the newest, and the slot after it (the next to be recycled) the oldest.
                _echoAge[e] = ((Echoes - e) % Echoes) * EchoStep;
                _echoSpin[e] = 0f;
                _echoKick[e] = 0f;
            }

            for (int s = 0; s < Shocks; s++)
            {
                _shockAge[s] = 10f;
                _shockSpin[s] = 0f;
                _shockPeak[s] = 0f;
            }

            System.Array.Clear(_points, 0, _points.Length);
            System.Array.Clear(_coef, 0, _coef.Length);
            System.Array.Clear(_ringA, 0, _ringA.Length);
            System.Array.Clear(_ringB, 0, _ringB.Length);
            System.Array.Clear(_ringC, 0, _ringC.Length);
            System.Array.Clear(_sprite, 0, _sprite.Length);
            System.Array.Clear(_spriteColor, 0, _spriteColor.Length);

            var counts = new int[Arms];
            var closed = new bool[Arms];
            for (int i = 0; i < Arms; i++) counts[i] = ArmPoints;

            // Out to 1.1 m across the mouth (a strand's own width included, and the funnel stretched), from the mouth to
            // the throat. Dust drifts beyond this, which is fine: it only has to be drawn when the funnel is.
            var bounds = new Bounds(new Vector3(0f, -0.03f, 0.47f), new Vector3(2.8f, 2.2f, 1.5f));
            _strands = new StemBandStrands("Vortex Arms", counts, closed, Root, Context.BarMaterial, bounds,
                "XrMusicViz/FeedbackTrailVortex");

            _material = OrbitalRamp.Create("XrMusicViz/VortexFunnel", Context.BarMaterial);
            _mesh = BuildMesh(bounds);
            OrbitalRamp.Renderer("Vortex Funnel", Root, _mesh, _material);
            _material.SetVector(MotionId, new Vector4(Shrink, Recede, Depth, Lift));
            _material.SetVector(FrameId, new Vector4(MouthZ, RingWave, Mouth, Stretch));
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null || _strands == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            bool silent = features.Silent;
            _clock = Mathf.Repeat(_clock + dt, ClockWrap);
            _spin = Mathf.Repeat(_spin + dt * (4f + 11f * features.Energy) * Mathf.Deg2Rad, Mathf.PI * 2f);

            // Levels follow the music quickly up and a little slower down, so an arm swells with a hit and does not
            // chatter with every frame of noise.
            Level(0, Register(features.Bands, 0f, 0.28f), dt);
            Level(1, Register(features.Bands, 0.3f, 0.64f), dt);
            Level(2, Mathf.Sqrt(Register(features.Bands, 0.66f, 1f)), dt); // highs carry little energy: lift them
            for (int r = 0; r < Registers; r++) _wobbleNow[r] = Mathf.Sin(_clock * WobbleRate[r]) * _now[r] * WobbleSize[r];

            // A kick is a beat flag, or the bass onset envelope rising through a low level (the Calm feel switches the
            // flags off). It restarts the swelling, but never twice within BulgeGap, so the heads, the funnel and the
            // throat cannot flash more than three times a second even when the detector double-triggers.
            _sinceBulge += dt;
            float hit = silent ? 0f : features.BassHit;
            bool rising = hit >= KickLevel && _prevHit < KickLevel;
            _prevHit = hit;
            if (!silent && (features.Beat || rising) && _sinceBulge >= BulgeGap)
            {
                float strength = Mathf.Min(1f, Mathf.Max(features.BeatStrength, hit));
                _bulge = 0.6f + 0.4f * strength;
                _bulgeSample = 0;
                _sinceBulge = 0f;
                LaunchShock(0.55f + 0.45f * strength);
            }

            float treble = silent ? 0f : features.TrebleHit;
            if (features.TrebleBeat || (treble >= 0.2f && _prevTreble < 0.2f)) _trebleCount = (_trebleCount + 1) % 1024;
            _prevTreble = treble;

            Record(dt);
            Colours(palette, dt);
            Aim();
            for (int arm = 0; arm < Arms; arm++) DrawArm(arm);
            _strands.Upload();

            Rings(features, dt, silent);
            Glows(features, dt, silent);

            _material.SetVectorArray(RingAId, _ringA);
            _material.SetVectorArray(RingBId, _ringB);
            _material.SetVectorArray(RingCId, _ringC);
            _material.SetVectorArray(SpriteId, _sprite);
            _material.SetVectorArray(SpriteColorId, _spriteColor);
            _material.SetVector(LookId, new Vector4(_clock, _spin, silent ? 0f : features.Treble, _trebleCount));
            _material.SetVector(FlashId, new Vector4(treble, silent ? 0.34f : 0.42f + 0.3f * features.Treble, 0f, 0f));
        }

        protected override void OnTeardown()
        {
            _strands?.Destroy();
            _strands = null;
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
            _palette = null;
        }

        static float Register(float[] bands, float from, float to)
        {
            int n = bands.Length;
            if (n == 0) return 0f;
            int first = Mathf.Clamp((int)(from * n), 0, n - 1);
            int last = Mathf.Clamp(Mathf.CeilToInt(to * n), first + 1, n);
            float sum = 0f;
            float peak = 0f;
            for (int i = first; i < last; i++)
            {
                sum += bands[i];
                peak = Mathf.Max(peak, bands[i]);
            }

            return Mathf.Clamp01(0.55f * sum / (last - first) + 0.45f * peak);
        }

        void Level(int register, float target, float dt)
        {
            float k = 1f - Mathf.Exp(-dt * (target > _now[register] ? 45f : 12f));
            _now[register] += (target - _now[register]) * k;
        }

        void LaunchShock(float peak)
        {
            _shockAge[_nextShock] = 0f;
            _shockPeak[_nextShock] = peak;
            _shockSpin[_nextShock] = _spin;
            // The ring that opens outward has the loop's shape at the moment of the kick.
            Copy(FirstShock + _nextShock);
            _nextShock = (_nextShock + 1) % Shocks;
        }

        void Record(float dt)
        {
            _sinceSample += dt;
            while (_sinceSample >= Step)
            {
                _sinceSample -= Step;
                _head = (_head + 1) % History;
                float stamp = _clock - _sinceSample;
                for (int r = 0; r < Registers; r++)
                {
                    _level[r * History + _head] = _now[r];
                    _wobble[r * History + _head] = Mathf.Sin(stamp * WobbleRate[r]) * _now[r] * WobbleSize[r];
                }

                _bulgeNow = _bulgeSample < Swelling.Length ? _bulge * Swelling[_bulgeSample++] : 0f;
                _kick[_head] = _bulgeNow;
                _spinAt[_head] = Unit(_spin);
            }
        }

        /// <summary>
        /// A ramp of the palette, and from it the colour along every arm (each register has its own hue at the mouth and
        /// drifts to another as it recedes), the beads and the dust. Rebuilt when the palette changes, and now and then in
        /// case the palette was edited in place.
        /// </summary>
        void Colours(Palette palette, float dt)
        {
            _sinceShade += dt;
            if (ReferenceEquals(palette, _palette) && _sinceShade < 0.25f) return;
            _palette = palette;
            _sinceShade = 0f;
            for (int i = 0; i < RampSize; i++) _ramp[i] = CreatureDraw.ToVertex(OrbitalRamp.Sample(palette, i / (float)(RampSize - 1)));
            for (int r = 0; r < Registers; r++)
            {
                for (int j = 0; j < ArmPoints; j++) _shade[r * ArmPoints + j] = RampAt(Mathf.Lerp(ArmFrom[r], ArmTo[r], _armOld[j]));
                _bead[r] = RampAt(ArmFrom[r]);
            }

            _material.SetVector(DotDeepId, ColorVector(RampAt(0.55f)));
            _material.SetVector(DotPaleId, ColorVector(RampAt(0.96f)));
        }

        Color RampAt(float t)
        {
            float x = Mathf.Clamp01(t) * (RampSize - 1);
            int i = Mathf.Min((int)x, RampSize - 2);
            return Color.Lerp(_ramp[i], _ramp[i + 1], x - i);
        }

        static Vector4 ColorVector(Color c) => new Vector4(c.r, c.g, c.b, 1f);

        /// <summary>The direction of every arm point, shared by all six arms before each adds its own offset.</summary>
        void Aim()
        {
            _turn[0] = Unit(_spin);
            Vector2 since = Unit(Twist * _sinceSample);
            int slot = _head;
            for (int j = 1; j < ArmPoints; j++)
            {
                _turn[j] = Rotate(Rotate(_spinAt[slot], _twist[j - 1]), since);
                slot = slot == 0 ? History - 1 : slot - 1;
            }
        }

        void DrawArm(int arm)
        {
            int register = arm % Registers;
            Vector2 offset = _armAngle[arm];
            float shrinkNow = Mathf.Exp(-Shrink * _sinceSample);
            float recedeNow = Mathf.Exp(-Recede * _sinceSample);
            Color white = Color.white;
            int slot = _head;
            int tone = register * ArmPoints;
            for (int j = 0; j < ArmPoints; j++)
            {
                float level = _now[register];
                float kick = _bulgeNow;
                float wobble = _wobbleNow[register];
                float shrink = 1f;
                float recede = 1f;
                if (j > 0)
                {
                    level = _level[register * History + slot];
                    kick = _kick[slot];
                    wobble = _wobble[register * History + slot];
                    shrink = shrinkNow * _shrink[j - 1];
                    recede = recedeNow * _recede[j - 1];
                    slot = slot == 0 ? History - 1 : slot - 1;
                }

                float radius = (Mouth + 0.17f * level + 0.055f * kick + wobble) * shrink + 0.025f;
                Vector2 at = Rotate(_turn[j], offset);
                var position = new Vector3(at.x * radius * Stretch, at.y * radius + Lift * (1f - recede),
                    MouthZ + Depth * (1f - recede));

                Color color = _shade[tone + j];
                if (kick > 0.002f) color = Color.Lerp(color, white, kick * 0.3f);
                color.a = Mathf.Clamp01(_armFade[j] * (0.42f + 0.52f * level + 0.5f * kick)) * _armGlow[j];
                float width = (0.03f + 0.045f * level + 0.044f * kick) * (0.26f + 0.74f * shrink) * _armWidth[j];
                _strands.SetVertexColor(arm, j, position, color, width);
            }
        }

        /// <summary>
        /// The live waveform ring at the mouth and its echoes going down, as a few numbers per ring: the shader builds the
        /// ring from them. The wave is mirrored so the ring closes, so it is a cosine series.
        /// </summary>
        void Rings(AudioFeatures features, float dt, bool silent)
        {
            float[] wave = features.Waveform;
            float scale = 0f;
            if (wave != null && wave.Length > 2 && !silent)
            {
                float peak = 0.12f;
                for (int i = 0; i < wave.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(wave[i]));
                scale = (0.3f + 0.7f * features.Loudness) / peak;
            }

            for (int m = 0; m < HalfPoints; m++)
            {
                float mirrored = m / (float)(HalfPoints - 1);
                float value = 0f;
                if (scale > 0f)
                {
                    // A tent filter wide enough that hiss does not turn the ring into a saw blade.
                    int middle = (int)(mirrored * (wave.Length - 1));
                    float sum = 0f;
                    for (int k = -4; k <= 4; k++) sum += wave[Mathf.Clamp(middle + k, 0, wave.Length - 1)] * (5 - Mathf.Abs(k));
                    value = sum * 0.04f * scale;
                }

                _points[m] = value + (silent ? 0.12f * Mathf.Sin(mirrored * Mathf.PI * 6f + _clock * 1.4f) : 0f);
            }

            // Settle between frames so the ring ripples instead of buzzing (the same ripple at any frame rate).
            float settle = 1f - Mathf.Pow(0.55f, dt * 72f);
            for (int k = 0; k < Harmonics; k++)
            {
                float target = 0f;
                int row = k * HalfPoints;
                for (int m = 0; m < HalfPoints; m++) target += Series[row + m] * _points[m];
                _coef[k] += (target - _coef[k]) * settle;
            }

            Copy(0);

            _sinceEcho += dt;
            _hitSinceEcho = Mathf.Max(_hitSinceEcho, _bulgeNow);
            for (int e = 0; e < Echoes; e++) _echoAge[e] = Mathf.Min(10f, _echoAge[e] + dt);
            if (_sinceEcho >= EchoStep)
            {
                _sinceEcho = Mathf.Min(_sinceEcho - EchoStep, EchoStep);
                _echoHead = (_echoHead + 1) % Echoes;
                Copy(1 + _echoHead);
                _echoAge[_echoHead] = 0f;
                _echoSpin[_echoHead] = _spin;
                // The ring born during a kick carries it down the funnel.
                _echoKick[_echoHead] = _hitSinceEcho;
                _hitSinceEcho = 0f;
            }

            float loud = silent ? 0f : features.Loudness;
            float swell = silent ? 0f : 0.05f * features.BassHit;
            Color loop = Color.Lerp(RampAt(0.62f), Color.white, 0.25f);
            _ringA[0] = new Vector4(0f, _spin, 0.042f + 0.012f * loud, 0.46f + 0.3f * loud);
            _ringB[0] = new Vector4(loop.r, loop.g, loop.b, Mouth + 0.2f + swell);

            Color white = Color.white;
            for (int e = 0; e < Echoes; e++)
            {
                float age = _echoAge[e];
                int slot = 1 + e;
                if (age >= EchoLife)
                {
                    _ringA[slot] = new Vector4(age, 0f, 0f, 0f);
                    continue;
                }

                float shrink = Mathf.Exp(-Shrink * age);
                float boost = _echoKick[e];
                Color color = RampAt(Mathf.PingPong(0.62f + age * 0.34f, 1f));
                color = Color.Lerp(color, white, 0.3f * boost);
                float opacity = (0.5f + 0.3f * boost) * Mathf.Min(1f, age * 6f) * Mathf.Pow(1f - age / EchoLife, 1.2f);
                float width = (0.075f + 0.02f * boost) * (0.3f + 0.7f * shrink);
                _ringA[slot] = new Vector4(age, _echoSpin[e], width, opacity);
                _ringB[slot] = new Vector4(color.r, color.g, color.b, Mouth + 0.2f);
            }

            Color shock = Color.Lerp(RampAt(0.7f), white, 0.25f);
            for (int s = 0; s < Shocks; s++)
            {
                float age = _shockAge[s];
                int slot = FirstShock + s;
                if (age >= ShockLife)
                {
                    _ringA[slot] = new Vector4(1f, 0f, 0f, 0f);
                }
                else
                {
                    float life = age / ShockLife;
                    float reach = 1f + ShockReach * (1f - Mathf.Exp(-age * 4.5f));
                    float fade = (1f - Mathf.SmoothStep(0f, 1f, life)) * Mathf.Min(1f, age * 30f);
                    _ringA[slot] = new Vector4(reach, _shockSpin[s], 0.065f * (1f - 0.4f * life), 0.95f * _shockPeak[s] * fade);
                    _ringB[slot] = new Vector4(shock.r, shock.g, shock.b, Mouth + 0.2f);
                }

                _shockAge[s] = Mathf.Min(10f, age + dt);
            }
        }

        /// <summary>The beads on the head of every arm and the glow in the throat.</summary>
        void Glows(AudioFeatures features, float dt, bool silent)
        {
            // The throat flares as a kick's swelling reaches the end of the arms ...
            float arriving = 0f;
            for (int j = 66; j < 90; j++) arriving = Mathf.Max(arriving, _kick[(_head - j + History) % History]);
            _flare = Mathf.Lerp(_flare, arriving, 1f - Mathf.Exp(-dt * (arriving > _flare ? 12f : 4f)));
            // ... and answers the kick itself the moment it lands, so the centre carries the beat, not only the rim.
            _throat = Mathf.Lerp(_throat, _bulgeNow, 1f - Mathf.Exp(-dt * (_bulgeNow > _throat ? 30f : 10f)));

            float loud = silent ? 0f : features.Loudness;
            float far = Mathf.Exp(-Recede * Life);
            var throat = new Vector3(0f, Lift * (1f - far), MouthZ + Depth * (1f - far));
            Color core = RampAt(0.7f);
            Color bloom = RampAt(0.6f);
            _sprite[6] = new Vector4(throat.x, throat.y, throat.z, 0.17f + 0.07f * loud + 0.1f * _flare + 0.24f * _throat);
            _spriteColor[6] = new Vector4(core.r, core.g, core.b, 0.8f + 0.2f * _throat);
            _sprite[7] = new Vector4(throat.x, throat.y, throat.z, 0.8f + 0.15f * loud + 0.2f * _flare + 0.24f * _throat);
            _spriteColor[7] = new Vector4(bloom.r, bloom.g, bloom.b, 0.34f + 0.14f * loud + 0.22f * _flare + 0.26f * _throat);

            for (int arm = 0; arm < Arms; arm++)
            {
                int register = arm % Registers;
                float level = _now[register];
                float radius = Mouth + 0.17f * level + 0.055f * _bulgeNow + _wobbleNow[register] + 0.025f;
                float angle = arm * Mathf.PI * 2f / Arms + _spin;
                float hit = silent ? 0f : register == 0 ? features.BassHit : register == 1 ? features.MidHit : features.TrebleHit;
                Color tone = _bead[register];
                _sprite[arm] = new Vector4(Mathf.Cos(angle) * radius * Stretch, Mathf.Sin(angle) * radius, MouthZ,
                    0.13f + 0.1f * level + 0.08f * hit);
                _spriteColor[arm] = new Vector4(tone.r, tone.g, tone.b, 0.8f + 0.2f * level);
            }
        }

        /// <summary>Writes the current wave's cosine terms to a ring slot's uniforms.</summary>
        void Copy(int slot)
        {
            int at = slot * 4;
            for (int q = 0; q < 4; q++)
                _ringC[at + q] = new Vector4(_coef[q * 4], _coef[q * 4 + 1], _coef[q * 4 + 2], _coef[q * 4 + 3]);
        }

        static float[] BuildSeries()
        {
            var table = new float[Harmonics * HalfPoints];
            int last = HalfPoints - 1;
            for (int k = 0; k < Harmonics; k++)
            {
                // Six passes of 1-2-1 smoothing over a ring of 96 points scale term k by cos(pi k / 96) each.
                float taper = Mathf.Pow(Mathf.Cos(Mathf.PI * k / 96f), 12f);
                float norm = (k == 0 ? 1f : 2f) / last;
                for (int m = 0; m < HalfPoints; m++)
                {
                    float weight = m == 0 || m == last ? 0.5f : 1f;
                    table[k * HalfPoints + m] = weight * norm * taper * Mathf.Cos(Mathf.PI * k * m / last);
                }
            }

            return table;
        }

        static Mesh BuildMesh(Bounds bounds)
        {
            var mesh = new SpectrogramMesh(RingSlots * RingSegments + Motes + Sprites + Dust);

            // Layer 0: the loop, its echoes and the shock rings, as ribbons turned to face the viewer by the shader.
            var ring = new Vector3(0f, 0f, 0f);
            for (int slot = 0; slot < RingSlots; slot++)
            {
                for (int s = 0; s < RingSegments; s++)
                {
                    float a0 = s / (float)RingSegments;
                    float a1 = (s + 1) / (float)RingSegments;
                    mesh.Quad(ring, new Vector4(a0, -1f, slot, 0f), ring, new Vector4(a0, 1f, slot, 0f),
                        ring, new Vector4(a1, -1f, slot, 0f), ring, new Vector4(a1, 1f, slot, 0f));
                }
            }

            var random = new System.Random(1999);

            // Layer 1: the dots that wind in along the wall.
            for (int m = 0; m < Motes; m++)
            {
                var at = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), 1f);
                float seed = (float)random.NextDouble();
                mesh.Quad(at, new Vector4(-1f, -1f, seed, m), at, new Vector4(1f, -1f, seed, m),
                    at, new Vector4(-1f, 1f, seed, m), at, new Vector4(1f, 1f, seed, m));
            }

            // Layer 2: the beads, the throat and its halo.
            var sprite = new Vector3(0f, 0f, 2f);
            for (int i = 0; i < Sprites; i++)
            {
                mesh.Quad(sprite, new Vector4(-1f, -1f, i, 0f), sprite, new Vector4(1f, -1f, i, 0f),
                    sprite, new Vector4(-1f, 1f, i, 0f), sprite, new Vector4(1f, 1f, i, 0f));
            }

            // Layer 3: the dust, half on each side.
            for (int d = 0; d < Dust; d++)
            {
                var at = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), 3f);
                float seed = (float)random.NextDouble();
                mesh.Quad(at, new Vector4(-1f, -1f, seed, d), at, new Vector4(1f, -1f, seed, d),
                    at, new Vector4(-1f, 1f, seed, d), at, new Vector4(1f, 1f, seed, d));
            }

            return mesh.Build("Vortex Funnel", bounds);
        }

        static Vector2 Unit(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

        /// <summary>The unit vector at the sum of two angles given as unit vectors.</summary>
        static Vector2 Rotate(Vector2 a, Vector2 b) => new Vector2(a.x * b.x - a.y * b.y, a.y * b.x + a.x * b.y);
    }
}
