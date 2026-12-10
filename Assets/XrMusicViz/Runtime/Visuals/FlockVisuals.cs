using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Shared body of the four flock visuals: a <see cref="CreatureFlockSim"/> moves the creatures and one
    /// glow mesh (one draw call) draws them. Each subclass is one flock style in the catalog.
    /// </summary>
    public abstract class FlockVisualBase : VisualBase
    {
        private protected CreatureFlockSim Sim;
        private protected FlockRandom Dice;
        private protected float Clock;
        private protected float Bass;
        private protected float Mid;
        private protected float Quiet;
        private protected readonly Color Species;

        readonly FlockStyle _style;
        FlockGlow _glow;

        protected FlockVisualBase(FlockStyle style, Color color)
        {
            _style = style;
            Species = color;
            Sim = new CreatureFlockSim(style);
        }

        public float SpectrumResponse => Sim.SpectrumResponse;
        public float HandResponse => Sim.HandResponse;
        public float Alignment => Sim.Alignment;
        public int AgentCount => Sim.Count;
        public Vector3 AgentPosition(int i) => CreatureDraw.Point(Sim.Points, i * Sim.Tail);

        private protected abstract Bounds MeshBounds { get; }

        /// <summary>Reserve the pieces of the mesh and reset the drawing state.</summary>
        private protected abstract void Reserve(FlockGlow glow);

        private protected abstract void Draw(FlockGlow glow, AudioFeatures features, Palette palette, float dt);

        private protected Vector3 Velocity(int i) => CreatureDraw.Point(Sim.Velocity, i);

        protected override void OnBuild()
        {
            Sim = new CreatureFlockSim(_style);
            Dice = new FlockRandom(41u + (uint)_style);
            Clock = Bass = Mid = Quiet = 0f;
            _glow = new FlockGlow();
            Reserve(_glow);
            _glow.Create(Name, Root, Context.BarMaterial, MeshBounds);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_glow == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            Clock += dt;
            bool silent = features.Silent;
            Bass = FlockGlow.Follow(Bass, silent ? 0f : features.Bass, dt, 0.06f, 0.3f);
            Mid = FlockGlow.Follow(Mid, silent ? 0f : features.Mid, dt, 0.08f, 0.35f);
            Quiet = FlockGlow.Follow(Quiet, silent ? 1f : 0f, dt, 1.2f, 0.3f);
            Sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            Draw(_glow, features, palette, dt);
            _glow.Upload();
        }

        protected override void OnTeardown()
        {
            _glow?.Destroy();
            _glow = null;
        }
    }

    // Spore Flock lives in its own file now (SporeFlockVisual.cs): its cells need a shader of their own.

    /// <summary>
    /// Paper lanterns that swim one after another round a slow figure of eight, each leaving a ribbon of light.
    /// Every lantern listens to its own note, a kick swells and lifts the whole school, a mid hit runs a glow
    /// from the leader to the tail and the highs shake loose rising embers. The school is spread over the whole
    /// loop, so the figure of eight is drawn in every frame, and a few dim lanterns drift far behind it.
    /// </summary>
    public sealed class LanternSchoolVisual : FlockVisualBase
    {
        const int Trail = 12;
        const float SampleEvery = 0.085f; // a trail a second long, so every lantern draws the loop behind it
        const int Embers = 140;
        const int Waves = 5;              // mid hits come up to three a second and a wave runs 1.6 s
        const int Families = 3;
        const int Far = 16;               // dim lanterns drifting far behind the school

        static readonly Color[] Paper =
        {
            new Color(1f, 0.66f, 0.2f), new Color(1f, 0.36f, 0.18f), new Color(1f, 0.4f, 0.55f)
        };

        readonly Color[] _ink = new Color[Families];
        readonly float[] _waveAge = new float[Waves];
        readonly Vector3[] _emberAt = new Vector3[Embers];
        readonly Vector3[] _emberVelocity = new Vector3[Embers];
        readonly float[] _emberAge = new float[Embers];
        readonly float[] _emberLife = new float[Embers];
        readonly int[] _emberFamily = new int[Embers];
        Vector3[] _history;
        Material _shapes;
        int _newest, _nextWave, _nextEmber;
        int _trails, _lanterns, _halos, _emberSprites, _farLanterns;
        float _since, _shed, _sinceWave;

        public LanternSchoolVisual() : base(FlockStyle.School, new Color(1f, 0.78f, 0.35f)) { }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.LanternSchool);

        // A picture that faces the viewer: the figure of eight is wide and low, so the flat camera fits its box.
        public override VisualFraming Framing =>
            new VisualFraming(1.5f, 0.1f, 8f, StagePlacement.Panel, 1.5f, 0.9f, 0.3f);

        private protected override Bounds MeshBounds => new Bounds(Vector3.zero, new Vector3(3.2f, 2f, 1.6f));

        protected override void OnBuild()
        {
            base.OnBuild();
            _shapes = FlockShapes.Apply(Root, Name);
        }

        protected override void OnTeardown()
        {
            base.OnTeardown();
            CreatureDraw.DestroyOwned(_shapes);
            _shapes = null;
        }

        private protected override void Reserve(FlockGlow glow)
        {
            _history = new Vector3[Sim.Count * Trail];
            for (int i = 0; i < _history.Length; i++) _history[i] = AgentPosition(i / Trail);
            for (int w = 0; w < Waves; w++) _waveAge[w] = 10f;
            for (int e = 0; e < Embers; e++) _emberAge[e] = _emberLife[e] = 0f;
            _newest = _nextWave = _nextEmber = 0;
            _since = _shed = 0f;
            _sinceWave = 10f;

            _trails = glow.Ribbons(Sim.Count, Trail + 1);
            _halos = glow.Sprites(Sim.Count);
            _lanterns = glow.Sprites(Sim.Count);
            _emberSprites = glow.Sprites(Embers);
            _farLanterns = glow.Sprites(Far);
        }

        private protected override void Draw(FlockGlow glow, AudioFeatures features, Palette palette, float dt)
        {
            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            for (int f = 0; f < Families; f++) _ink[f] = FlockGlow.Ink(palette, 0.02f + 0.16f * f, Paper[f], 0.55f);

            // A wave of glow runs down the school on a mid hit, never more than three times a second.
            _sinceWave += dt;
            if (!silent && features.MidBeat && _sinceWave >= 0.34f)
            {
                _sinceWave = 0f;
                _waveAge[_nextWave] = 0f;
                _nextWave = (_nextWave + 1) % Waves;
            }

            if (!silent && features.TrebleBeat)
            {
                for (int n = 0; n < 22; n++) Shed();
            }

            _shed += dt * (silent ? 3f : 5f + 36f * features.Treble);
            while (_shed >= 1f)
            {
                _shed -= 1f;
                Shed();
            }

            // The school idles slowly in silence, so sample further apart to keep a trail behind each lantern.
            float every = Mathf.Lerp(SampleEvery, 2.6f * SampleEvery, Quiet);
            _since += dt;
            if (_since >= every)
            {
                _since = Mathf.Min(_since - every, every);
                _newest = (_newest + Trail - 1) % Trail;
                for (int i = 0; i < Sim.Count; i++) _history[i * Trail + _newest] = AgentPosition(i);
            }

            float dim = Mathf.Lerp(1f, 0.75f, Quiet);
            var lift = new Vector3(0f, 0.065f * bassHit, 0f);
            for (int i = 0; i < Sim.Count; i++)
            {
                float wave = 0f;
                for (int w = 0; w < Waves; w++)
                {
                    if (_waveAge[w] > 1.6f) continue;
                    float off = (_waveAge[w] - 0.08f - 0.03f * i) / 0.09f;
                    wave = Mathf.Max(wave, Mathf.Exp(-off * off));
                }

                Color ink = _ink[i % Families];
                Vector3 at = AgentPosition(i) + lift;
                Vector3 drift = Velocity(i);
                float level = Sim.Level[i];
                float candle = 1f + 0.07f * Mathf.Sin(Clock * 5.3f + i * 1.7f) * Mathf.Sin(Clock * 3.1f + i);
                // Lanterns come in different sizes, and the far side of the loop is a little hazier (z grows away
                // from the viewer), so the school has a body and not one size on one plane.
                float grain = 0.84f + 0.36f * Mathf.Repeat(i * 0.7548777f, 1f);
                float haze = 1f - 0.22f * Mathf.Clamp01((at.z + 0.8f) / 1.6f);
                // Each lantern hangs from its top and swings back as it speeds up, with a slow sway of its own.
                float roll = Mathf.Clamp(-0.45f * drift.x + 0.07f * Mathf.Sin(Clock * 1.9f + i * 2.3f), -0.44f, 0.44f);

                glow.Sprite(_lanterns + i, at, 0.108f * grain * (1f + 0.22f * bassHit + 0.2f * wave + 0.14f * level),
                    FlockGlow.Light(FlockGlow.Whiten(ink, 0.22f * wave),
                        (0.82f + 0.38f * level + 0.65f * wave) * candle * haze,
                        Mathf.Min(1f, (0.72f + 0.28f * level) * dim + wave)), FlockGlow.Lantern + roll);
                glow.Sprite(_halos + i, at, 0.19f * grain * (1f + 0.22f * bassHit + 0.3f * wave),
                    FlockGlow.Light(ink, 1.05f * candle,
                        ((0.08f + 0.14f * level) * dim + 0.26f * wave + 0.1f * bassHit) * haze),
                    FlockGlow.SoftDot);

                Vector3 previous = at;
                Vector3 heading = drift;
                for (int k = 0; k <= Trail; k++)
                {
                    float u = k / (float)Trail;
                    Vector3 point = k == 0 ? at : _history[i * Trail + (_newest + k - 1) % Trail] + lift * (1f - u);
                    Vector3 along = k == 0 ? at - (_history[i * Trail + _newest] + lift) : previous - point;
                    // On the frame a sample is taken (and while the school has not yet moved) two points coincide;
                    // keep the last direction so the head of the ribbon does not pinch to nothing.
                    if (along.sqrMagnitude > 1e-10f) heading = along;
                    else along = heading;
                    previous = point;
                    glow.RibbonPoint(_trails + i, k, point, along, 0.030f * (1f - u) + 0.003f,
                        FlockGlow.Light(ink, 1.15f, (0.36f + 0.3f * level + 0.35f * wave) * (1f - u) * dim * haze),
                        FlockGlow.SoftRibbon);
                }
            }

            for (int w = 0; w < Waves; w++) _waveAge[w] += dt;
            DrawFar(glow, dim);
            DrawEmbers(glow, dt);
        }

        // Small dim lanterns far behind the school rise slowly and fade in and out, so the corners of the frame
        // are never empty and the school has something to be in front of. They hold no state: each one is placed
        // from the clock alone, and they drift the same in silence.
        void DrawFar(FlockGlow glow, float dim)
        {
            for (int k = 0; k < Far; k++)
            {
                float rate = 0.02f + 0.018f * Mathf.Repeat(k * 0.37f, 1f);
                float rise = Mathf.Repeat(Clock * rate + k * 0.618034f, 1f);
                float fade = Mathf.Clamp01(rise / 0.12f) * Mathf.Clamp01((1f - rise) / 0.2f);
                var at = new Vector3(
                    (Mathf.Repeat(k * 0.7548777f, 1f) * 2f - 1f) * 2.1f + 0.12f * Mathf.Sin(Clock * 0.31f + k * 1.9f),
                    Mathf.Lerp(-1.35f, 1.5f, rise),
                    0.8f + 0.7f * Mathf.Repeat(k * 0.5698403f, 1f));
                float size = 0.07f + 0.025f * Mathf.Repeat(k * 0.3247f, 1f);
                float roll = 0.12f * Mathf.Sin(Clock * 0.8f + k * 2.3f);
                glow.Sprite(_farLanterns + k, at, size,
                    FlockGlow.Light(FlockGlow.Whiten(_ink[k % Families], 0.12f), 0.68f + 0.25f * Mid, 0.62f * fade * dim),
                    FlockGlow.Lantern + roll);
            }
        }

        void Shed()
        {
            int e = _nextEmber;
            _nextEmber = (_nextEmber + 1) % Embers;
            int lantern = Dice.Index(Sim.Count);
            _emberAt[e] = AgentPosition(lantern) + new Vector3(Dice.Range(-0.04f, 0.04f), 0.04f, Dice.Range(-0.04f, 0.04f));
            _emberVelocity[e] = new Vector3(Dice.Range(-0.07f, 0.07f), Dice.Range(0.1f, 0.34f), Dice.Range(-0.07f, 0.07f));
            _emberAge[e] = 0f;
            _emberLife[e] = Dice.Range(0.8f, 1.7f);
            _emberFamily[e] = lantern % Families;
        }

        void DrawEmbers(FlockGlow glow, float dt)
        {
            for (int e = 0; e < Embers; e++)
            {
                if (_emberAge[e] >= _emberLife[e])
                {
                    glow.HideSprite(_emberSprites + e);
                    continue;
                }

                _emberAge[e] += dt;
                _emberAt[e] += _emberVelocity[e] * dt;
                float left = Mathf.Clamp01(1f - _emberAge[e] / _emberLife[e]);
                glow.Sprite(_emberSprites + e, _emberAt[e], 0.017f + 0.022f * left,
                    FlockGlow.Light(FlockGlow.Whiten(_ink[_emberFamily[e]], 0.3f), 1.6f, left), FlockGlow.Star);
            }
        }
    }

    /// <summary>
    /// Eight two-tone diamond kites on strings of different length from one anchor, fanned out like a hand of
    /// cards: the bass kites at the top and nearest the viewer, the highs on the low wings and further away,
    /// with a back rank of six small dim kites behind them. Loud passages blow harder, a kick is a gust that
    /// lifts them and whips the tails, the mids flutter the ribbons and the highs flash the bows.
    /// </summary>
    public sealed class KiteSwarmVisual : FlockVisualBase
    {
        const int Links = 16;
        const float LinkLength = 0.068f;
        const int Bows = 4;
        const int StringPoints = 9;
        const int FarKites = 6;           // the back rank
        const int FarPoints = 9;          // tail points of a back-rank kite
        const int FarBows = 2;

        static readonly Vector3 Anchor = new Vector3(0f, -1.45f, -0.15f);
        static readonly Vector3 FarAnchor = new Vector3(0f, -1.6f, 0.6f);
        static readonly Color Coral = new Color(1f, 0.4f, 0.3f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.3f);

        // Where the back rank hangs, 1.3 to 1.5 m behind the front kites: four between them on screen and one
        // out past each end of the fan, so the sides of the frame are not empty.
        static readonly Vector3[] FarHome =
        {
            new Vector3(-2.8f, 0.7f, 1.3f), new Vector3(-1.2f, 1f, 1.4f), new Vector3(-0.45f, 1.3f, 1.5f),
            new Vector3(0.4f, 1.25f, 1.5f), new Vector3(1.2f, 0.95f, 1.4f), new Vector3(2.9f, 0.75f, 1.3f)
        };

        Vector3[] _tail;
        Vector3[] _follow;
        float[] _bank;
        Material _shapes;
        int _sails, _frames, _tails, _strings, _halos, _bows, _glints, _knot;
        int _farSails, _farTails, _farHalos;
        float _ripple, _whipAge, _whipPower;
        bool _hung;

        public KiteSwarmVisual() : base(FlockStyle.Kite, new Color(1f, 0.45f, 0.32f)) { }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.KiteSwarm);

        // A picture that faces the viewer: the fan is taller than the screen is wide, so the flat camera fits its box.
        public override VisualFraming Framing =>
            new VisualFraming(2f, 0.15f, 16f, StagePlacement.Panel, 1.95f, 1.65f, 0.3f);

        private protected override Bounds MeshBounds =>
            new Bounds(new Vector3(0f, 0.05f, 0.3f), new Vector3(4.2f, 3.3f, 2.2f));

        protected override void OnBuild()
        {
            base.OnBuild();
            _shapes = FlockShapes.Apply(Root, Name);
        }

        protected override void OnTeardown()
        {
            base.OnTeardown();
            CreatureDraw.DestroyOwned(_shapes);
            _shapes = null;
        }

        private protected override void Reserve(FlockGlow glow)
        {
            _tail = new Vector3[Sim.Count * Links];
            _follow = new Vector3[Sim.Count * Links];
            _bank = new float[Sim.Count];
            _ripple = _whipPower = 0f;
            _whipAge = 10f;
            _hung = false;

            _strings = glow.Ribbons(Sim.Count, StringPoints);
            _halos = glow.Sprites(Sim.Count);
            _tails = glow.Ribbons(Sim.Count, Links);
            _sails = glow.Quads(Sim.Count * (Bows + 1));
            _bows = _sails + Sim.Count;
            _frames = glow.Ribbons(Sim.Count * 4, 2);
            _glints = glow.Sprites(Sim.Count * Bows);
            _knot = glow.Sprites(1);
            _farHalos = glow.Sprites(FarKites);
            _farTails = glow.Ribbons(FarKites, FarPoints);
            _farSails = glow.Quads(FarKites * (1 + FarBows));
        }

        private protected override void Draw(FlockGlow glow, AudioFeatures features, Palette palette, float dt)
        {
            bool silent = features.Silent;
            _ripple = (_ripple + dt * (3.5f + 5f * Mid)) % 628.318f;
            _whipAge += dt;
            // No tail whips more than three times a second, however fast the beat.
            if (!silent && features.Beat && _whipAge > 0.34f)
            {
                _whipAge = 0f;
                _whipPower = 0.65f + 0.35f * Mathf.Clamp01(features.BeatStrength);
            }

            float trebleHit = silent ? 0f : features.TrebleHit;
            Color coral = FlockGlow.Ink(palette, 0.3f, Coral, 0.65f);
            Color gold = FlockGlow.Ink(palette, 0.04f, Gold, 0.65f);
            Color twine = FlockGlow.Whiten(gold, 0.55f);

            float levels = 0f;
            for (int i = 0; i < Sim.Count; i++)
            {
                Vector3 at = AgentPosition(i);
                // Kites further from the viewer (z grows away from it) are a little smaller and hazier.
                float far = Mathf.InverseLerp(-0.5f, 0.6f, at.z);
                float size = Mathf.Lerp(1.2f, 0.9f, far);
                float haze = Mathf.Lerp(1f, 0.85f, far);
                float level = Sim.Level[i];
                float flash = Sim.Flash[i];
                float pop = flash * flash; // sharp: the kite swells and lights on the kick, then settles at once
                levels += level;

                float lean = -Mathf.Clamp(0.9f * Velocity(i).x, -0.45f, 0.45f); // into the turn
                _bank[i] = FlockGlow.Follow(_bank[i], lean, dt, 0.12f, 0.12f);
                // The fan: kites away from the middle lean outward from the anchor, as kites on strings do.
                float fan = 0.5f * Mathf.Atan2(at.x - Anchor.x, at.y - Anchor.y);
                Quaternion turn = Quaternion.Euler(0f, 14f * Mathf.Sin(Clock * 0.7f + i * 1.3f), 0f)
                                  * Quaternion.AngleAxis((_bank[i] + fan) * Mathf.Rad2Deg, Vector3.forward)
                                  * Quaternion.Euler(-30f, 0f, 0f);
                Vector3 nose = turn * Vector3.up;
                Vector3 side = turn * Vector3.right;
                float scale = size * (1f + 0.08f * pop + 0.05f * level);
                Vector3 top = at + nose * (0.23f * scale);
                Vector3 cross = at + nose * (0.047f * scale);
                Vector3 foot = at - nose * (0.3f * scale);
                Vector3 left = cross - side * (0.2f * scale);
                Vector3 right = cross + side * (0.2f * scale);

                bool even = (i & 1) == 0;
                Color first = even ? coral : gold;
                Color second = even ? gold : coral;
                float bright = (0.58f + 0.62f * level + 0.3f * pop) * haze;

                glow.Diamond(_sails + i, foot, left, right, top, 0.31f,
                    FlockGlow.Light(first, bright, 1f), FlockGlow.Light(second, bright * 0.72f, 1f));

                Color edge = FlockGlow.Light(FlockGlow.Whiten(first, 0.35f), 1.1f + 0.4f * level,
                    (0.55f + 0.4f * level) * haze);
                float stroke = (0.0065f + 0.004f * pop) * size;
                glow.Segment(_frames + i * 4, foot, left, stroke, edge, FlockGlow.SoftRibbon);
                glow.Segment(_frames + i * 4 + 1, left, top, stroke, edge, FlockGlow.SoftRibbon);
                glow.Segment(_frames + i * 4 + 2, top, right, stroke, edge, FlockGlow.SoftRibbon);
                glow.Segment(_frames + i * 4 + 3, right, foot, stroke, edge, FlockGlow.SoftRibbon);
                glow.Sprite(_halos + i, at, size * (0.22f + 0.22f * level + 0.08f * pop),
                    FlockGlow.Light(first, 1f, (0.12f + 0.3f * level + 0.45f * pop) * haze), FlockGlow.SoftDot);

                // Strings of different length mean tails of different length too.
                MoveTail(i, foot, LinkLength * Mathf.Lerp(0.72f, 1.08f, Mathf.Repeat(i * 0.618034f + 0.2f, 1f)), dt);
                DrawTail(glow, i, side, first, second, trebleHit, size, haze);

                // The string is faint where it crosses the kite and gathers toward the anchor.
                float sag = Mathf.Lerp(0.14f, 0.04f, Bass);
                Vector3 previous = cross;
                for (int k = 0; k < StringPoints; k++)
                {
                    float u = k / (StringPoints - 1f);
                    Vector3 point = Vector3.LerpUnclamped(cross, Anchor, u);
                    point.y -= sag * 4f * u * (1f - u);
                    Vector3 along = k == 0 ? Anchor - cross : point - previous;
                    previous = point;
                    glow.RibbonPoint(_strings + i, k, point, along, 0.0028f,
                        FlockGlow.Light(twine, 1f, (0.25f + 0.1f * level + 0.3f * flash) * haze * Mathf.Min(1f, u / 0.3f)),
                        FlockGlow.SoftRibbon);
                }
            }

            _hung = true;
            glow.Sprite(_knot, Anchor, 0.065f, FlockGlow.Light(twine, 1.3f, 0.8f), FlockGlow.SoftDot);
            DrawFarKites(glow, palette, levels / Sim.Count);
        }

        // The back rank: six small dim kites in a cool tint of the palette, far behind the others. They hold no
        // state, each one is placed from the clock, and a gust lifts them with the rest. They have no strings, so
        // the picture stays clear, but they do lean away from where theirs would hang.
        void DrawFarKites(FlockGlow glow, Palette palette, float level)
        {
            const float size = 0.55f;
            const float haze = 0.5f;
            Color tint = FlockGlow.Ink(palette, 0.75f, Coral, 0.2f);
            Color pale = FlockGlow.Whiten(tint, 0.25f);
            float lift = 0.6f * Sim.Gust;
            Vector3 hang = new Vector3(0.45f, -1f, 0f).normalized;
            var across = new Vector3(-hang.y, hang.x, 0f);
            float bright = (0.58f + 0.5f * level) * haze;

            for (int j = 0; j < FarKites; j++)
            {
                Vector3 home = FarHome[j];
                float phase = Clock * 0.55f + j * 1.7f;
                var at = new Vector3(home.x + 0.12f * Mathf.Sin(phase),
                    home.y + 0.07f * Mathf.Sin(2f * phase + 0.7f) + lift,
                    home.z + 0.1f * Mathf.Sin(phase + 1.3f));
                float bank = -0.25f * Mathf.Cos(phase) + 0.5f * Mathf.Atan2(at.x - FarAnchor.x, at.y - FarAnchor.y);
                Quaternion turn = Quaternion.Euler(0f, 14f * Mathf.Sin(Clock * 0.7f + j * 1.3f), 0f)
                                  * Quaternion.AngleAxis(bank * Mathf.Rad2Deg, Vector3.forward)
                                  * Quaternion.Euler(-30f, 0f, 0f);
                Vector3 nose = turn * Vector3.up;
                Vector3 side = turn * Vector3.right;
                Vector3 top = at + nose * (0.23f * size);
                Vector3 cross = at + nose * (0.047f * size);
                Vector3 foot = at - nose * (0.3f * size);
                Vector3 left = cross - side * (0.2f * size);
                Vector3 right = cross + side * (0.2f * size);

                bool even = (j & 1) == 0;
                Color first = even ? tint : pale;
                Color second = even ? pale : tint;
                glow.Diamond(_farSails + j * (1 + FarBows), foot, left, right, top, 0.31f,
                    FlockGlow.Light(first, bright, 1f), FlockGlow.Light(second, bright * 0.72f, 1f));
                glow.Sprite(_farHalos + j, at, 0.2f, FlockGlow.Light(tint, 1f, 0.08f), FlockGlow.SoftDot);

                Vector3 previous = foot;
                for (int k = 0; k < FarPoints; k++)
                {
                    float u = k / (FarPoints - 1f);
                    Vector3 point = foot + hang * (0.045f * k)
                                    + across * (Mathf.Sin(Clock * 3.5f + j * 1.9f - k * 0.6f) * 0.04f * u);
                    Vector3 along = k == 0 ? hang : point - previous;
                    previous = point;
                    glow.RibbonPoint(_farTails + j, k, point, along, (0.014f - 0.009f * u) * size,
                        FlockGlow.Light(pale, 1.2f, (0.85f - 0.4f * u) * haze), FlockGlow.SoftRibbon);
                }

                for (int b = 0; b < FarBows; b++)
                {
                    int k = 3 + b * 3;
                    Vector3 centre = foot + hang * (0.045f * k)
                                     + across * (Mathf.Sin(Clock * 3.5f + j * 1.9f - k * 0.6f) * 0.04f * (k / (FarPoints - 1f)));
                    float bow = 1.4f - 0.16f * b;
                    glow.Diamond(_farSails + j * (1 + FarBows) + 1 + b,
                        centre - hang * (0.02f * bow), centre - across * (0.052f * bow),
                        centre + across * (0.052f * bow), centre + hang * (0.02f * bow), 0f,
                        FlockGlow.Light(first, 1.1f * haze, 1f), FlockGlow.Light(first, 0.8f * haze, 1f));
                }
            }
        }

        // The tail trails after the foot: each knot follows the one above a moment later and hangs in the
        // breeze, with a ripple running down it. A kick sends one sharp wave from the sail to the tip.
        void MoveTail(int i, Vector3 foot, float linkLength, float dt)
        {
            int first = i * Links;
            if (!_hung)
            {
                for (int j = 0; j < Links; j++) _follow[first + j] = foot;
            }

            _follow[first] = foot;
            _tail[first] = foot;
            float catchUp = 1f - Mathf.Exp(-dt / 0.032f);
            Vector3 hang = new Vector3(0.34f + 0.34f * Bass, -1f, 0f).normalized; // downwind is to the right
            var across = new Vector3(-hang.y, hang.x, 0f);
            float swing = 0.03f + 0.075f * Mid;
            float whip = _whipPower * ((i & 1) == 0 ? 0.13f : -0.13f);
            for (int j = 1; j < Links; j++)
            {
                float u = j / (Links - 1f);
                _follow[first + j] = Vector3.LerpUnclamped(_follow[first + j], _follow[first + j - 1], catchUp);
                float off = (u - _whipAge * 2.4f) / 0.17f;
                float bend = Mathf.Sin(_ripple + i * 1.9f - j * 0.55f) * swing * u + Mathf.Exp(-off * off) * whip;
                _tail[first + j] = _follow[first + j] + hang * (linkLength * j) + across * bend;
            }
        }

        void DrawTail(FlockGlow glow, int i, Vector3 side, Color first, Color second, float trebleHit, float size,
            float haze)
        {
            int start = i * Links;
            for (int j = 0; j < Links; j++)
            {
                float u = j / (Links - 1f);
                Vector3 point = _tail[start + j];
                Vector3 along = j == 0 ? _tail[start + 1] - point : point - _tail[start + j - 1];
                glow.RibbonPoint(_tails + i, j, point, along, (0.014f - 0.009f * u) * size,
                    FlockGlow.Light(second, 1.2f, (0.85f - 0.4f * u) * haze), FlockGlow.SoftRibbon);
            }

            for (int b = 0; b < Bows; b++)
            {
                int j = 3 + b * 4;
                Vector3 centre = _tail[start + j];
                Vector3 run = (centre - _tail[start + j - 1]).normalized;
                Vector3 across = Vector3.Cross(run, Vector3.back);
                across = across.sqrMagnitude > 1e-4f ? across.normalized : side;
                Color own = (b & 1) == 0 ? first : second;
                float bow = (1.4f - 0.16f * b) * size;
                glow.Diamond(_bows + i * Bows + b,
                    centre - run * (0.02f * bow), centre - across * (0.07f * bow),
                    centre + across * (0.07f * bow), centre + run * (0.02f * bow), 0f,
                    FlockGlow.Light(own, (1.2f + 0.8f * trebleHit) * haze, 1f),
                    FlockGlow.Light(own, (0.8f + 0.8f * trebleHit) * haze, 1f));

                // The bows catch the light in turn when the highs hit.
                float catches = ((b + i) & 1) == 0 ? trebleHit : trebleHit * 0.35f;
                glow.Sprite(_glints + i * Bows + b, centre, 0.03f + 0.06f * catches,
                    FlockGlow.Light(FlockGlow.Whiten(own, 0.5f), 1.5f, 0.12f + 0.75f * catches), FlockGlow.Sparkle);
            }
        }
    }

    // Firefly Drift lives in its own file now (FireflyDriftVisual.cs): the swarms, the rings of the kicks and the
    // meadow around them are drawn there.
}
