using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A hanging mobile of six real constellations on rods and threads, in front of drifting star dust and
    /// soft far-off lights. Orion and the Plough listen to the bass, the Swan and the Northern Crown to the
    /// mids, Cassiopeia and the Lyre to the highs. Each figure is drawn in neon on a soft glow of its own
    /// colour. Every hit in a range draws that figure's lines out from its first star, and every kick also
    /// rocks the figures from side to side and sends a ring of light out through the stars and the dust.
    /// In silence one figure at a time draws itself. It is a flat picture facing the viewer, so a headset
    /// wearer looking up at it sees the whole mobile, not its edge.
    /// </summary>
    public sealed class ConstellationMobileVisual : VisualBase
    {
        const int Figures = 6;
        const int Dust = 380;
        const int Orbs = 26;
        const int InkBins = 8;
        const int Shocks = 2;
        const int ShockPoints = 41;
        const float FigureScale = 1.2f;
        const float Tilt = -8f;           // the figures lean back a little so they have some depth
        const float DrawSeconds = 0.36f;  // first star to last
        const float Cooldown = 0.2f;      // under the 0.32 s the kick detector needs between two hits: every kick draws
        const float ShockSpeed = 3.4f;
        const float ShockLife = 0.7f;
        const float Turn = Mathf.PI * 2f;

        // x, y and brightness of every star, figure by figure.
        static readonly float[] Stars =
        {
            // Orion
            -0.015f, 0.29f, 0.5f, -0.14f, 0.19f, 1f, 0.12f, 0.17f, 0.75f, -0.055f, -0.015f, 0.85f,
            0f, 0.005f, 0.9f, 0.052f, 0.027f, 0.8f, -0.11f, -0.23f, 0.7f, 0.14f, -0.21f, 1f,
            // Plough
            -0.29f, -0.02f, 0.8f, -0.17f, 0.065f, 0.75f, -0.065f, 0.06f, 0.85f, 0.035f, 0.02f, 0.45f,
            0.055f, -0.1f, 0.65f, 0.215f, -0.12f, 0.7f, 0.24f, 0.035f, 0.95f,
            // Swan
            0f, 0.26f, 1f, 0f, 0.07f, 0.7f, 0.015f, -0.1f, 0.35f, 0.02f, -0.28f, 0.65f,
            -0.19f, 0.02f, 0.6f, -0.31f, -0.07f, 0.45f, 0.17f, 0.12f, 0.6f, 0.3f, 0.19f, 0.4f,
            // Northern Crown
            -0.241f, 0.038f, 0.45f, -0.192f, -0.039f, 0.55f, -0.106f, -0.091f, 1f, 0f, -0.11f, 0.6f,
            0.106f, -0.091f, 0.55f, 0.192f, -0.039f, 0.45f, 0.241f, 0.038f, 0.4f,
            // Cassiopeia
            -0.24f, 0.075f, 0.6f, -0.125f, -0.085f, 0.85f, 0f, 0.015f, 1f, 0.115f, -0.075f, 0.7f, 0.23f, 0.1f, 0.75f,
            // Lyre
            -0.045f, 0.2f, 1f, -0.14f, 0.215f, 0.35f, -0.025f, 0.08f, 0.45f, 0.085f, 0.055f, 0.45f,
            0.04f, -0.17f, 0.65f, -0.07f, -0.145f, 0.6f
        };

        // Lines between stars, numbered within their own figure.
        static readonly int[] Links =
        {
            0, 1, 0, 2, 1, 3, 2, 5, 3, 4, 4, 5, 3, 6, 5, 7,
            0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 3,
            0, 1, 1, 2, 2, 3, 1, 4, 4, 5, 1, 6, 6, 7,
            0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6,
            0, 1, 1, 2, 2, 3, 3, 4,
            0, 1, 0, 2, 2, 3, 3, 4, 4, 5, 5, 2
        };

        static readonly int[] FirstStar = { 0, 8, 15, 23, 30, 35, 41 };
        static readonly int[] FirstLink = { 0, 8, 15, 22, 28, 32, 38 };
        static readonly int[] StartStar = { 0, 0, 0, 2, 0, 0 };   // where each drawing starts
        static readonly int[] IdleOrder = { 0, 5, 2, 4, 1, 3 };
        static readonly float[] Hue = { 0.04f, 0.18f, 0.42f, 0.6f, 0.82f, 0.98f };
        static readonly float[] BandFrom = { 0f, 0.12f, 0.28f, 0.46f, 0.64f, 0.8f };
        static readonly float[] BandTo = { 0.16f, 0.28f, 0.48f, 0.64f, 0.84f, 1f };
        // How far each figure tilts about its own middle on a kick (radians), and which way on the first kick.
        // They tilt about their own middles, never swing sideways at different rates: the figures hang close
        // together, and a thread must never cut through a figure beside it.
        static readonly float[] Spin = { 0.09f, -0.08f, 0.065f, -0.055f, 0.055f, -0.055f };

        // Where each figure rests. The ones lower down sit further back, so they stay apart seen from the side.
        static readonly Vector3[] Rest =
        {
            new Vector3(-1.2f, 0.1f, -0.02f), new Vector3(1.22f, 0.17f, 0.04f), new Vector3(0f, 0.3f, 0.1f),
            new Vector3(0f, -0.43f, 0.15f), new Vector3(-0.76f, -0.58f, 0.2f), new Vector3(0.7f, -0.52f, 0.16f)
        };

        static readonly Vector3 Hook = new Vector3(0f, 1.14f, -0.1f);
        static readonly Vector3 MainRest = new Vector3(0f, 0.97f, -0.1f);
        static readonly Vector3 Hub = new Vector3(0f, 0.25f, 0.1f);   // where the rings of light start
        const float MainHalf = 0.92f;
        const float SideDrop = 0.25f;
        const float LeftHalf = 0.24f;
        const float RightHalf = 0.24f;

        readonly Vector3[] _at = new Vector3[41];
        readonly int[] _depth = new int[41];
        readonly float[] _starLight = new float[41];
        readonly float[] _twinkle = new float[41];
        readonly float[] _twinkleRate = new float[41];
        readonly float[] _linkLight = new float[38];

        readonly float[] _level = new float[Figures];
        readonly float[] _lv = new float[Figures];
        readonly float[] _hit = new float[Figures];
        readonly float[] _swing = new float[Figures];
        readonly float[] _swingSpeed = new float[Figures];
        readonly float[] _kickSpin = new float[Figures];
        readonly float[] _drawAge = new float[Figures];
        readonly float[] _drawPower = new float[Figures];
        readonly float[] _step = new float[Figures];
        readonly Color[] _ink = new Color[Figures];
        readonly Vector3[] _centreLocal = new Vector3[Figures];   // middle of each figure's stars, before scaling
        readonly float[] _reach = new float[Figures];             // distance from that middle to its furthest star
        readonly Vector3[] _centreAt = new Vector3[Figures];
        readonly Quaternion[] _turn = new Quaternion[Figures];
        readonly float[] _scaleNow = new float[Figures];

        readonly float[] _shockAge = new float[Shocks];
        readonly float[] _shockPower = new float[Shocks];

        readonly Vector3[] _dustAt = new Vector3[Dust];
        readonly float[] _dustSize = new float[Dust];
        readonly float[] _dustPhase = new float[Dust];
        readonly float[] _dustSpark = new float[Dust];
        readonly int[] _dustBin = new int[Dust];
        readonly Color[] _dustInk = new Color[InkBins];

        readonly Vector3[] _orbAt = new Vector3[Orbs];
        readonly float[] _orbSize = new float[Orbs];
        readonly float[] _orbPhase = new float[Orbs];
        readonly float[] _orbRate = new float[Orbs];
        readonly int[] _orbBin = new int[Orbs];

        FlockGlow _glow;
        FlockRandom _random;
        int _rods, _rodHalos, _threads, _lines, _hazes, _lit, _shocks;
        int _knots, _halos, _flares, _cores, _pens, _dust, _orbs, _auras;
        int _idleFigure, _midTurn, _trebleTurn, _shockNext, _dustParity;
        float _time, _idle, _energy, _leanSide;
        Vector3 _crownRest;

        public override string Name => "Constellation Mobile";

        // A picture facing the viewer, so a headset wearer looking up at it, or a phone held toward it, sees the
        // whole mobile instead of its edge. The box is what the flat camera fits: it is wider than it is tall.
        public override VisualFraming Framing =>
            new VisualFraming(1.55f, 0.21f, 8f, StagePlacement.Panel, 1.6f, 1.02f, 0.4f);

        protected override void OnBuild()
        {
            _random = new FlockRandom(38);
            _time = 0f;
            _idle = 0.4f;
            _energy = 0.2f;
            _leanSide = 1f;
            _idleFigure = _midTurn = _trebleTurn = _shockNext = _dustParity = 0;

            MeasureDepths();
            MeasureFigures();
            for (int i = 0; i < _at.Length; i++)
            {
                _starLight[i] = 0f;
                _twinkle[i] = _random.Range(0f, Turn);
                _twinkleRate[i] = _random.Range(1.1f, 2.8f);
            }

            for (int k = 0; k < _linkLight.Length; k++) _linkLight[k] = 0f;
            for (int f = 0; f < Figures; f++)
            {
                _level[f] = _lv[f] = _hit[f] = _swing[f] = _swingSpeed[f] = _kickSpin[f] = _drawPower[f] = 0f;
                _drawAge[f] = 10f;
                _turn[f] = Quaternion.identity;
                _scaleNow[f] = FigureScale;
            }

            for (int s = 0; s < Shocks; s++)
            {
                _shockAge[s] = ShockLife;
                _shockPower[s] = 0f;
            }

            // The Crown hangs from the Swan's foot: where that star rests.
            int foot = FirstStar[2] + 3;
            _crownRest = Rest[2] + Quaternion.Euler(Tilt, 0f, 0f) * new Vector3(Stars[foot * 3] * FigureScale, Stars[foot * 3 + 1] * FigureScale, 0f);

            for (int d = 0; d < Dust; d++)
            {
                _dustAt[d] = new Vector3(_random.Range(-1.95f, 1.95f), _random.Range(-1.0f, 1.5f), _random.Range(-0.3f, 1.2f));
                float size = _random.Next();
                _dustSize[d] = 0.007f + 0.017f * size * size * size;
                _dustPhase[d] = _random.Range(0f, Turn);
                _dustSpark[d] = 0f;
                _dustBin[d] = Mathf.Min(InkBins - 1, (int)((_dustAt[d].x + 1.95f) / 3.9f * InkBins));
            }

            // Big soft lights far behind the mobile. They fill the sides of the frame and give it depth.
            for (int o = 0; o < Orbs; o++)
            {
                float depth = _random.Range(0.6f, 2.4f);
                float across = _random.Range(-1f, 1f);
                _orbAt[o] = new Vector3(across * (1.5f + 0.55f * depth), _random.Range(-0.9f, 1.4f) + 0.35f * depth, depth);
                float size = _random.Next();
                _orbSize[o] = 0.09f + 0.17f * size * size;
                _orbPhase[o] = _random.Range(0f, Turn);
                _orbRate[o] = _random.Range(0.12f, 0.3f);
                _orbBin[o] = Mathf.Clamp((int)((across * 0.5f + 0.5f) * InkBins), 0, InkBins - 1);
            }

            _glow = new FlockGlow();
            _rods = _glow.Ribbons(3, 2);
            _rodHalos = _glow.Ribbons(3, 2);
            _threads = _glow.Ribbons(11, 2);
            _lines = _glow.Ribbons(FirstLink[Figures], 2);
            _hazes = _glow.Ribbons(FirstLink[Figures], 2);
            _lit = _glow.Ribbons(FirstLink[Figures], 2);
            _shocks = _glow.Ribbons(Shocks, ShockPoints);
            _auras = _glow.Quads(Figures);
            _orbs = _glow.Sprites(Orbs);
            _dust = _glow.Sprites(Dust);
            _knots = _glow.Sprites(7);
            _halos = _glow.Sprites(FirstStar[Figures]);
            _flares = _glow.Sprites(FirstStar[Figures]);
            _cores = _glow.Sprites(FirstStar[Figures]);
            _pens = _glow.Sprites(FirstLink[Figures]);
            _glow.Create("Constellation Mobile", Root, Context.BarMaterial,
                new Bounds(new Vector3(0f, 0.25f, 0.3f), new Vector3(3.0f, 2.0f, 0.8f)));
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_glow == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _time += dt;

            bool silent = features.Silent;
            _energy = FlockGlow.Follow(_energy, silent ? 0.1f : features.Energy, dt, 0.5f, 0.8f);
            for (int f = 0; f < Figures; f++)
            {
                float target = silent ? 0.12f : VisualUtil.BandRange(features, BandFrom[f], BandTo[f]);
                _level[f] = FlockGlow.Follow(_level[f], target, dt, 0.05f, 0.3f);
                _lv[f] = Mathf.Clamp01(0.12f + 1.25f * _level[f]);
                _hit[f] = silent ? 0f : f < 2 ? features.BassHit : f < 4 ? features.MidHit : features.TrebleHit;
                _ink[f] = FlockGlow.Ink(palette, Hue[f]);
            }

            for (int b = 0; b < InkBins; b++)
            {
                _dustInk[b] = FlockGlow.Whiten(FlockGlow.Ink(palette, b / (InkBins - 1f)), 0.35f);
            }

            Listen(features, silent, dt);
            Swing(features, silent, dt);
            PlaceFigures(features, silent, palette);
            DrawAuras();
            DrawStars(features, silent, dt);
            DrawLines(dt);
            DrawShocks(palette, dt);
            DrawDust(features, silent, dt);
            DrawOrbs(features, silent);
            _glow.Upload();
        }

        protected override void OnTeardown()
        {
            _glow?.Destroy();
            _glow = null;
        }

        // How many steps each star is from the first one of its figure, along the lines.
        void MeasureDepths()
        {
            for (int f = 0; f < Figures; f++)
            {
                int first = FirstStar[f];
                for (int i = first; i < FirstStar[f + 1]; i++) _depth[i] = 99;
                _depth[first + StartStar[f]] = 0;
                for (int pass = 0; pass < 8; pass++)
                {
                    for (int k = FirstLink[f]; k < FirstLink[f + 1]; k++)
                    {
                        int a = first + Links[k * 2];
                        int b = first + Links[k * 2 + 1];
                        if (_depth[a] + 1 < _depth[b]) _depth[b] = _depth[a] + 1;
                        if (_depth[b] + 1 < _depth[a]) _depth[a] = _depth[b] + 1;
                    }
                }

                int deepest = 1;
                for (int i = first; i < FirstStar[f + 1]; i++) deepest = Mathf.Max(deepest, _depth[i]);
                _step[f] = DrawSeconds / (deepest + 1);
            }
        }

        // The middle of each figure and how far its stars reach from it: the size of its glow.
        void MeasureFigures()
        {
            for (int f = 0; f < Figures; f++)
            {
                int first = FirstStar[f];
                int count = FirstStar[f + 1] - first;
                float sx = 0f, sy = 0f;
                for (int i = first; i < first + count; i++)
                {
                    sx += Stars[i * 3];
                    sy += Stars[i * 3 + 1];
                }

                sx /= count;
                sy /= count;
                float reach = 0f;
                for (int i = first; i < first + count; i++)
                {
                    float dx = Stars[i * 3] - sx;
                    float dy = Stars[i * 3 + 1] - sy;
                    reach = Mathf.Max(reach, Mathf.Sqrt(dx * dx + dy * dy));
                }

                _centreLocal[f] = new Vector3(sx, sy, 0f);
                _reach[f] = reach;
            }
        }

        void Listen(AudioFeatures features, bool silent, float dt)
        {
            if (silent)
            {
                _idle -= dt;
                if (_idle <= 0f)
                {
                    Begin(IdleOrder[_idleFigure], 0.55f);
                    _idleFigure = (_idleFigure + 1) % Figures;
                    _idle = 2.6f;
                }

                return;
            }

            _idle = 1f;
            if (features.Beat)
            {
                float power = 0.65f + 0.35f * Mathf.Clamp01(features.BeatStrength);
                // Every kick draws both bass figures again, however fast the tempo.
                Begin(0, power);
                Begin(1, power);
                _shockAge[_shockNext] = 0f;
                _shockPower[_shockNext] = power;
                _shockNext = 1 - _shockNext;
                _leanSide = -_leanSide;
                // The whole mobile rocks together, one way and then the other, so nothing swings into its neighbour.
                for (int f = 0; f < Figures; f++)
                {
                    _swingSpeed[f] = Mathf.Clamp(_swingSpeed[f] + 0.2f * power * _leanSide, -0.34f, 0.34f);
                }
            }

            if (features.MidBeat)
            {
                Begin(2 + _midTurn, 0.85f);
                _midTurn = 1 - _midTurn;
            }

            if (features.TrebleBeat)
            {
                Begin(4 + _trebleTurn, 0.85f);
                _trebleTurn = 1 - _trebleTurn;
                for (int n = 0; n < 26; n++) _dustSpark[_random.Index(Dust)] = 1f;
            }
        }

        void Begin(int figure, float power)
        {
            if (_drawAge[figure] < Cooldown) return;
            _drawAge[figure] = -0.0001f;
            _drawPower[figure] = power;
        }

        void Swing(AudioFeatures features, bool silent, float dt)
        {
            // A kick tips every figure one way about its own middle, the next kick the other way.
            float push = silent ? 0f : features.BassHit * _leanSide;
            for (int f = 0; f < Figures; f++)
            {
                _swingSpeed[f] += (-10.2f * _swing[f] - 1.1f * _swingSpeed[f]) * dt;
                _swing[f] = Mathf.Clamp(_swing[f] + _swingSpeed[f] * dt, -0.1f, 0.1f);
                _kickSpin[f] = FlockGlow.Follow(_kickSpin[f], Spin[f] * push, dt, 0.06f, 0.22f);
            }
        }

        // Hangs the rods from the hook and every figure from its rod, then ties the threads.
        void PlaceFigures(AudioFeatures features, bool silent, Palette palette)
        {
            float mainYaw = 15f * Mathf.Sin(_time * 0.11f);
            float leftYaw = 0.5f * mainYaw + 24f * Mathf.Sin(_time * 0.15f + 1.7f);
            float rightYaw = 0.5f * mainYaw + 24f * Mathf.Sin(_time * 0.13f + 4.2f);

            Vector3 mainArm = Quaternion.Euler(0f, mainYaw, 0f) * new Vector3(MainHalf, 0f, 0f);
            Vector3 left = MainRest - mainArm + new Vector3(0f, -SideDrop, 0f);
            Vector3 right = MainRest + mainArm + new Vector3(0f, -SideDrop, 0f);
            Vector3 leftArm = Quaternion.Euler(0f, leftYaw, 0f) * new Vector3(LeftHalf, 0f, 0f);
            Vector3 rightArm = Quaternion.Euler(0f, rightYaw, 0f) * new Vector3(RightHalf, 0f, 0f);

            float kick = silent ? 0f : features.BassHit;
            Color metal = FlockGlow.Whiten(FlockGlow.Ink(palette, 0.5f), 0.6f);
            Color rod = FlockGlow.Light(metal, 1.0f, 0.62f);
            Color rodHalo = FlockGlow.Light(metal, 1.0f, 0.08f + 0.1f * kick + 0.05f * _energy);
            Color thread = FlockGlow.Light(metal, 0.95f, 0.36f);
            _glow.Segment(_rods, MainRest - mainArm, MainRest + mainArm, 0.0085f, rod, FlockGlow.CoreRibbon);
            _glow.Segment(_rods + 1, left - leftArm, left + leftArm, 0.0075f, rod, FlockGlow.CoreRibbon);
            _glow.Segment(_rods + 2, right - rightArm, right + rightArm, 0.0075f, rod, FlockGlow.CoreRibbon);
            _glow.Segment(_rodHalos, MainRest - mainArm, MainRest + mainArm, 0.03f, rodHalo, FlockGlow.SoftRibbon);
            _glow.Segment(_rodHalos + 1, left - leftArm, left + leftArm, 0.026f, rodHalo, FlockGlow.SoftRibbon);
            _glow.Segment(_rodHalos + 2, right - rightArm, right + rightArm, 0.026f, rodHalo, FlockGlow.SoftRibbon);

            // Figures, each from its own anchor.
            PlaceFigure(0, left - leftArm, new Vector3(-MainHalf - LeftHalf, 0.72f, -0.1f), leftYaw);
            PlaceFigure(1, right + rightArm, new Vector3(MainHalf + RightHalf, 0.72f, -0.1f), rightYaw);
            PlaceFigure(2, MainRest, MainRest, mainYaw);
            Vector3 tail = _at[FirstStar[2] + 3]; // the Crown hangs from the Swan's foot
            PlaceFigure(3, tail, _crownRest, mainYaw);
            PlaceFigure(4, left + leftArm, new Vector3(-MainHalf + LeftHalf, 0.72f, -0.1f), leftYaw);
            PlaceFigure(5, right - rightArm, new Vector3(MainHalf - RightHalf, 0.72f, -0.1f), rightYaw);

            // The hook's thread runs up out of the frame and fades into the dark.
            Vector3 top = Hook + new Vector3(0f, 0.55f, 0f);
            Color faded = thread;
            faded.a = 0f;
            _glow.RibbonPoint(_threads, 0, top, Hook - top, 0.0032f, faded, FlockGlow.SoftRibbon);
            _glow.RibbonPoint(_threads, 1, Hook, Hook - top, 0.0032f, thread, FlockGlow.SoftRibbon);
            _glow.Segment(_threads + 1, Hook, MainRest, 0.003f, thread, FlockGlow.SoftRibbon);
            _glow.Segment(_threads + 2, MainRest - mainArm, left, 0.0028f, thread, FlockGlow.SoftRibbon);
            _glow.Segment(_threads + 3, MainRest + mainArm, right, 0.0028f, thread, FlockGlow.SoftRibbon);
            // Each figure hangs from one clear star, so no thread runs through a figure above it.
            Tie(4, left - leftArm, 0, 0, thread);
            Tie(5, right + rightArm, 1, 2, thread);
            Tie(6, MainRest, 2, 0, thread);
            Tie(7, tail, 3, 0, thread);
            Tie(8, tail, 3, 6, thread);
            Tie(9, left + leftArm, 4, 2, thread);
            Tie(10, right - rightArm, 5, 0, thread);

            Color knot = FlockGlow.Light(FlockGlow.Whiten(metal, 0.4f), 1.2f, 0.7f + 0.2f * kick);
            _glow.Sprite(_knots, Hook, 0.04f, knot, FlockGlow.SoftDot);
            _glow.Sprite(_knots + 1, MainRest - mainArm, 0.03f, knot, FlockGlow.SoftDot);
            _glow.Sprite(_knots + 2, MainRest + mainArm, 0.03f, knot, FlockGlow.SoftDot);
            _glow.Sprite(_knots + 3, left - leftArm, 0.026f, knot, FlockGlow.SoftDot);
            _glow.Sprite(_knots + 4, left + leftArm, 0.026f, knot, FlockGlow.SoftDot);
            _glow.Sprite(_knots + 5, right - rightArm, 0.026f, knot, FlockGlow.SoftDot);
            _glow.Sprite(_knots + 6, right + rightArm, 0.026f, knot, FlockGlow.SoftDot);
        }

        void Tie(int thread, Vector3 from, int figure, int star, Color color)
        {
            _glow.Segment(_threads + thread, from, _at[FirstStar[figure] + star], 0.0026f, color, FlockGlow.SoftRibbon);
        }

        void PlaceFigure(int f, Vector3 anchor, Vector3 restAnchor, float parentYaw)
        {
            float scale = FigureScale * (1f + (f < 2 ? 0.12f : 0.06f) * _hit[f]);
            float yaw = 0.45f * parentYaw + 11f * Mathf.Sin(_time * 0.17f + f * 1.3f);
            float sway = _swing[f] + 0.028f * Mathf.Sin(_time * 0.6f + f * 2.2f);
            Quaternion swing = Quaternion.AngleAxis(sway * Mathf.Rad2Deg, Vector3.forward);
            Quaternion turn = swing * Quaternion.Euler(Tilt, yaw, _kickSpin[f] * Mathf.Rad2Deg);
            Vector3 centre = anchor + swing * (Rest[f] - restAnchor);
            for (int i = FirstStar[f]; i < FirstStar[f + 1]; i++)
            {
                _at[i] = centre + turn * new Vector3(Stars[i * 3] * scale, Stars[i * 3 + 1] * scale, 0f);
            }

            _turn[f] = turn;
            _scaleNow[f] = scale;
            _centreAt[f] = centre + turn * (_centreLocal[f] * scale);
        }

        // A soft glow of the figure's own colour behind it, in the plane of the figure.
        void DrawAuras()
        {
            for (int f = 0; f < Figures; f++)
            {
                float alpha = 0.025f + 0.06f * _energy + 0.09f * _lv[f] + 0.1f * _hit[f];
                float half = 1.5f * _reach[f] * _scaleNow[f] * (1f + 0.12f * _hit[f]);
                Vector3 across = _turn[f] * new Vector3(half, 0f, 0f);
                Vector3 up = _turn[f] * new Vector3(0f, half, 0f);
                Vector3 c = _centreAt[f];
                _glow.Quad(_auras + f, c - across - up, c + across - up, c - across + up, c + across + up,
                    FlockGlow.Light(_ink[f], 1.1f, Mathf.Min(alpha, 0.4f)), FlockGlow.FlatPool);
            }
        }

        void DrawStars(AudioFeatures features, bool silent, float dt)
        {
            float treble = silent ? 0f : features.Treble;
            float fade = Mathf.Exp(-dt / 0.34f);
            for (int f = 0; f < Figures; f++)
            {
                float before = _drawAge[f];
                _drawAge[f] = Mathf.Min(10f, before + dt);
                float lv = _lv[f];
                float hit = _hit[f];
                Color ink = _ink[f];
                Color white = FlockGlow.Whiten(ink, 0.62f);

                for (int i = FirstStar[f]; i < FirstStar[f + 1]; i++)
                {
                    float when = _depth[i] * _step[f];
                    _starLight[i] *= fade;
                    if (before < when && _drawAge[f] >= when) _starLight[i] = Mathf.Max(_starLight[i], _drawPower[f]);

                    // A ring of light from the hub lights each star as it passes.
                    float light = Mathf.Min(1.2f, _starLight[i] + 0.4f * Ripple(_at[i], 0.28f));
                    float magnitude = Stars[i * 3 + 2];
                    _twinkle[i] = Mathf.Repeat(_twinkle[i] + _twinkleRate[i] * dt * (1f + treble), Turn);
                    float twinkle = 1f - (0.14f + 0.3f * treble) * (0.5f + 0.5f * Mathf.Sin(_twinkle[i]));

                    _glow.Sprite(_cores + i, _at[i], (0.046f + 0.046f * magnitude) * (1f + 0.25f * lv + 0.6f * light + 0.3f * hit),
                        FlockGlow.Light(white, 1.6f + 0.8f * light, Mathf.Min(1f, (0.7f + 0.3f * lv) * twinkle + light)),
                        FlockGlow.Star);
                    _glow.Sprite(_halos + i, _at[i], (0.075f + 0.07f * magnitude) * (1f + 0.6f * lv + 0.7f * light),
                        FlockGlow.Light(ink, 1.25f, (0.17f + 0.3f * lv) * twinkle + 0.4f * light), FlockGlow.SoftDot);
                    if (magnitude >= 0.84f)
                    {
                        _glow.Sprite(_flares + i, _at[i], (0.17f + 0.14f * (magnitude - 0.84f) / 0.16f) * (1f + 0.4f * lv + 0.6f * light),
                            FlockGlow.Light(white, 1.25f, (0.3f + 0.22f * lv) * twinkle + 0.5f * light), FlockGlow.Sparkle);
                    }
                    else
                    {
                        _glow.HideSprite(_flares + i);
                    }
                }
            }
        }

        // Lines with some body all the time, and a bright one that runs out along them when a figure is drawn.
        void DrawLines(float dt)
        {
            float fade = Mathf.Exp(-dt / 0.42f);
            for (int f = 0; f < Figures; f++)
            {
                int first = FirstStar[f];
                float age = _drawAge[f];
                float lv = _lv[f];
                float hit = _hit[f];
                Color faint = FlockGlow.Light(_ink[f], 1f, 0.26f + 0.22f * lv + 0.14f * hit);
                Color haze = FlockGlow.Light(_ink[f], 1f, 0.07f + 0.1f * lv + 0.12f * hit);
                Color bright = FlockGlow.Whiten(_ink[f], 0.5f);
                Color pen = FlockGlow.Light(FlockGlow.Whiten(_ink[f], 0.75f), 1.8f, _drawPower[f]);

                for (int k = FirstLink[f]; k < FirstLink[f + 1]; k++)
                {
                    int a = first + Links[k * 2];
                    int b = first + Links[k * 2 + 1];
                    if (_depth[b] < _depth[a])
                    {
                        int swap = a;
                        a = b;
                        b = swap;
                    }

                    _glow.Segment(_lines + k, _at[a], _at[b], 0.0075f, faint, FlockGlow.CoreRibbon);
                    _glow.Segment(_hazes + k, _at[a], _at[b], 0.03f, haze, FlockGlow.SoftRibbon);

                    float start = _depth[a] * _step[f];
                    float progress = (age - start) / _step[f];
                    _linkLight[k] *= fade;
                    float light = _linkLight[k];
                    float reach = 1f;
                    if (progress > 0f && progress < 1f)
                    {
                        light = Mathf.Max(light, _drawPower[f]);
                        if (_linkLight[k] < 0.25f) reach = progress;
                        // A spark leads the line while it is being drawn.
                        _glow.Sprite(_pens + k, Vector3.LerpUnclamped(_at[a], _at[b], progress), 0.13f, pen, FlockGlow.Sparkle);
                    }
                    else if (progress >= 1f && progress - dt / _step[f] < 1f)
                    {
                        light = _linkLight[k] = Mathf.Max(light, _drawPower[f]);
                    }

                    if (progress <= 0f || progress >= 1f) _glow.HideSprite(_pens + k);

                    if (light < 0.015f)
                    {
                        _glow.HideRibbon(_lit + k);
                        continue;
                    }

                    _glow.Segment(_lit + k, _at[a], Vector3.LerpUnclamped(_at[a], _at[b], reach),
                        0.011f + 0.012f * light, FlockGlow.Light(bright, 1.7f + 0.8f * light, light), FlockGlow.CoreRibbon);
                }
            }
        }

        // Rings of light that spread from the hub on every kick, through the figures and the dust.
        void DrawShocks(Palette palette, float dt)
        {
            Color ink = FlockGlow.Whiten(FlockGlow.Ink(palette, 0.5f), 0.25f);
            for (int s = 0; s < Shocks; s++)
            {
                _shockAge[s] = Mathf.Min(ShockLife, _shockAge[s] + dt);
                float age = _shockAge[s];
                if (age >= ShockLife)
                {
                    _glow.HideRibbon(_shocks + s);
                    continue;
                }

                float life = age / ShockLife;
                float strength = 0.5f * _shockPower[s] * (1f - life) * (1f - life);
                _glow.Ring(_shocks + s, Hub, 0.1f + age * ShockSpeed, 0.02f + 0.04f * life, FlockGlow.Light(ink, 1.5f, strength));
            }
        }

        // How strongly a ring of light is passing a point right now, 0..1.
        float Ripple(Vector3 point, float width)
        {
            float best = 0f;
            float distance = (point - Hub).magnitude;
            for (int s = 0; s < Shocks; s++)
            {
                float age = _shockAge[s];
                if (age >= ShockLife) continue;
                float off = (distance - age * ShockSpeed - 0.1f) / width;
                float v = 1f - off * off;
                if (v <= 0f) continue;
                v *= v * _shockPower[s] * (1f - age / ShockLife);
                if (v > best) best = v;
            }

            return best;
        }

        // Half of the dust each frame: it is slow, and every sprite costs a little.
        void DrawDust(AudioFeatures features, bool silent, float dt)
        {
            _dustParity ^= 1;
            float step = dt * 2f;
            float spark = Mathf.Exp(-step / 0.2f);
            float lift = (silent ? 0f : 0.14f * features.Treble) + 0.1f * _energy;
            for (int d = _dustParity; d < Dust; d += 2)
            {
                _dustPhase[d] = Mathf.Repeat(_dustPhase[d] + step * (0.5f + 0.9f * _dustSize[d] * 60f), Turn);
                _dustSpark[d] *= spark;

                float ripple = Ripple(_dustAt[d], 0.22f);
                float strength = 0.22f + 0.11f * Mathf.Sin(_dustPhase[d]) + lift + 0.7f * ripple + 0.8f * _dustSpark[d];
                _glow.Sprite(_dust + d, _dustAt[d], _dustSize[d] * (1f + 1.6f * ripple + 1.5f * _dustSpark[d]),
                    FlockGlow.Light(_dustInk[_dustBin[d]], 1.15f, Mathf.Clamp01(strength)), FlockGlow.SoftDot);
            }
        }

        void DrawOrbs(AudioFeatures features, bool silent)
        {
            float mid = silent ? 0f : features.Mid;
            for (int o = 0; o < Orbs; o++)
            {
                float drift = _time * _orbRate[o] + _orbPhase[o];
                Vector3 at = _orbAt[o];
                at.x += 0.08f * Mathf.Sin(drift);
                at.y += 0.06f * Mathf.Cos(drift * 0.8f);
                float breathe = 0.65f + 0.35f * Mathf.Sin(drift * 2.3f + 1f);
                float strength = (0.026f + 0.03f * _energy + 0.03f * mid) * breathe;
                _glow.Sprite(_orbs + o, at, _orbSize[o] * (1f + 0.1f * _energy),
                    FlockGlow.Light(_dustInk[_orbBin[o]], 1f, strength), FlockGlow.SoftDot);
            }
        }
    }
}
