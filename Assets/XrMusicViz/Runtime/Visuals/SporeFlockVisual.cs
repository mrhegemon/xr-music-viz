using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A colony of living cells drifting as a loose cloud: eight big warm mother cells, each with five small
    /// daughters circling her. Every cell is a wobbling membrane round a body, a drifting nucleus and a few
    /// organelles (all drawn in XrSporeCell.shader), trailing a little spore dust. The mothers are the bass
    /// group and the daughters follow the other five parts of the spectrum, so each family is a small
    /// spectrum of its own. A kick is a pressure wave that rings out through the colony: a thin ring crosses
    /// it, every cell swells and flares as the shell passes and the mothers shed a ripple of membrane. The
    /// mids make the membranes wobble and puff the dust, the highs run glints round them.
    /// </summary>
    public sealed class SporeFlockVisual : VisualBase
    {
        const int Groups = 6;          // the bass mother and five daughters, so cell i listens to part i % 6 of the spectrum
        const int MotherMotes = 6;
        const int DaughterMotes = 3;

        // Pulls every ink a little toward a cool cyan, the colour of the old spores.
        static readonly Color Species = new Color(0.35f, 0.95f, 1f);

        readonly Color[] _ink = new Color[Groups];
        CreatureFlockSim _sim;
        FlockRandom _dice;
        SporeGlow _glow;
        float[] _grain;     // size of each cell: mothers 1.4 to 2.6, daughters 0.62 to 1.22
        float[] _seed;      // makes each cell's wobble, nucleus and organelles its own
        float[] _wobble;    // how loose each membrane is
        float[] _glint;     // a glint running round the membrane, fading
        int[] _moteFirst;   // first mote of each cell (and one past the last at the end)
        Vector3[] _rate;
        Vector3[] _phase;
        float[] _reach;
        float[] _size;
        float[] _spark;
        int _halos, _motes, _cells, _echoes, _ring;
        float _bass, _mid, _quiet, _stir;

        public SporeFlockVisual()
        {
            _sim = new CreatureFlockSim(FlockStyle.Spore);
        }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.SporeFlock);

        // The flat camera fits the colony itself (about 3.1 m by 2.1 m), not the sphere round it.
        public override VisualFraming Framing =>
            new VisualFraming(1.4f, 0f, 8f, StagePlacement.Floating, 1.6f, 1.16f, 0.7f);

        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;
        public float Alignment => _sim.Alignment;
        public int AgentCount => _sim.Count;
        public Vector3 AgentPosition(int i) => CreatureDraw.Point(_sim.Points, i * _sim.Tail);

        static Bounds MeshBounds => new Bounds(Vector3.zero, new Vector3(3.4f, 2.4f, 2.6f));

        protected override void OnBuild()
        {
            _sim = new CreatureFlockSim(FlockStyle.Spore);
            _dice = new FlockRandom(41u + (uint)FlockStyle.Spore);
            _bass = _mid = _quiet = _stir = 0f;

            int count = _sim.Count;
            _grain = new float[count];
            _seed = new float[count];
            _wobble = new float[count];
            _glint = new float[count];
            _moteFirst = new int[count + 1];
            int total = 0;
            for (int i = 0; i < count; i++)
            {
                bool mother = i % Groups == 0;
                _moteFirst[i] = total;
                total += mother ? MotherMotes : DaughterMotes;
                _seed[i] = Mathf.Repeat(i * 0.381966f + 0.11f, 1f) * 0.97f;
                _wobble[i] = 0.7f + 0.6f * Mathf.Repeat(i * 0.618034f, 1f);
                _grain[i] = mother
                    ? 1.4f + 1.2f * Mathf.Repeat(i / Groups * 0.618034f + 0.31f, 1f)
                    : 0.62f + 0.6f * Mathf.Repeat(i * 0.7548f, 1f);
            }

            _moteFirst[count] = total;
            _rate = new Vector3[total];
            _phase = new Vector3[total];
            _reach = new float[total];
            _size = new float[total];
            _spark = new float[total];
            for (int c = 0; c < total; c++)
            {
                _rate[c] = new Vector3(Rate(), Rate(), Rate());
                _phase[c] = new Vector3(_dice.Range(0f, 6.28f), _dice.Range(0f, 6.28f), _dice.Range(0f, 6.28f));
                _reach[c] = _dice.Range(0.06f, 0.2f);
                _size[c] = _dice.Range(0.013f, 0.029f);
            }

            _glow = new SporeGlow();
            _halos = _glow.Sprites(count);
            _motes = _glow.Sprites(total);
            _cells = _glow.Sprites(count);
            _echoes = _glow.Sprites(count / Groups);
            _ring = _glow.Rings(1, 64);
            // Cells on the near side of the colony are brighter than those on the far side.
            _glow.Create(Name, Root, MeshBounds, 1.2f, 0.5f, 1.3f);
        }

        // Whole hundredths, so the stirring clock can wrap without any mote jumping.
        float Rate() => Mathf.Round(_dice.Range(60f, 170f)) * 0.01f;

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_glow == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            bool silent = features.Silent;
            _bass = FlockGlow.Follow(_bass, silent ? 0f : features.Bass, dt, 0.06f, 0.3f);
            _mid = FlockGlow.Follow(_mid, silent ? 0f : features.Mid, dt, 0.08f, 0.35f);
            _quiet = FlockGlow.Follow(_quiet, silent ? 1f : 0f, dt, 1.2f, 0.3f);
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            Draw(features, palette, dt);
            _glow.Upload();
        }

        protected override void OnTeardown()
        {
            _glow?.Destroy();
            _glow = null;
        }

        void Draw(AudioFeatures features, Palette palette, float dt)
        {
            int count = _sim.Count;
            bool silent = features.Silent;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _stir = (_stir + dt * (0.5f + 1.8f * _mid)) % (Mathf.PI * 200f);

            // The highs run a glint round a few membranes and light a few motes.
            if (!silent && features.TrebleBeat)
            {
                for (int n = 0; n < 6; n++) _glint[_dice.Index(count)] = 1f;
                for (int n = 0; n < _spark.Length / 18; n++) _spark[_dice.Index(_spark.Length)] = 1f;
            }

            // The mothers are the warm end of the palette, untinted; the daughters sweep the rest of it.
            _ink[0] = HeroInk(palette);
            for (int g = 1; g < Groups; g++) _ink[g] = FlockGlow.Ink(palette, 1f - 0.155f * (g - 1), Species, 0.12f);

            float dim = Mathf.Lerp(1f, 0.65f, _quiet);
            float fade = Mathf.Exp(-dt / 0.16f);
            for (int i = 0; i < count; i++)
            {
                int group = i % Groups;
                bool mother = group == 0;
                Vector3 at = AgentPosition(i);
                float level = _sim.Level[i];
                float flash = _sim.Flash[i];
                float grain = _grain[i];
                Color ink = _ink[group];
                float glint = _glint[i];
                _glint[i] = glint * fade;

                // The cell swells with its band, with the pressure wave and, a little, with the mids.
                float baseRadius = 0.105f * grain * (1f + 0.2f * level);
                float radius = Mathf.Min(baseRadius * (1f + 0.3f * flash + 0.1f * midHit), 0.34f);
                float wobble = (0.035f + 0.05f * _mid + 0.11f * midHit) * _wobble[i];
                float bright = (mother ? 1.15f : 1f) + 0.35f * level + 0.4f * flash;
                float strength = Mathf.Min(1.1f, (0.85f + 0.15f * level) * dim + 0.3f * flash);
                _glow.Cell(_cells + i, at, radius,
                    FlockGlow.Light(FlockGlow.Whiten(ink, 0.06f + 0.45f * flash), bright, strength),
                    _seed[i], wobble, glint, flash);
                _glow.Sprite(_halos + i, at, Mathf.Min(radius * (1.55f + 0.6f * flash), 0.4f),
                    FlockGlow.Light(ink, 1.2f, (0.09f + 0.2f * level) * dim + 0.35f * flash), SporeGlow.SoftDot);

                if (mother)
                {
                    // A ripple of membrane leaves the mother as the wave passes, widening as it fades.
                    int echo = _echoes + i / Groups;
                    float ripple = Mathf.Clamp01((flash - 0.2f) / 0.8f);
                    if (ripple > 0.01f)
                    {
                        _glow.Sprite(echo, at, baseRadius * (0.83f + 1.4f * (1f - ripple)),
                            FlockGlow.Light(FlockGlow.Whiten(ink, 0.3f), 1.2f, 0.42f * ripple * dim), SporeGlow.Echo);
                    }
                    else
                    {
                        _glow.HideSprite(echo);
                    }
                }

                // Spore dust round the cell, scaled with it. A mid hit puffs it out.
                float dust = 0.5f + 0.5f * grain;
                int first = _moteFirst[i];
                int end = _moteFirst[i + 1];
                for (int c = first; c < end; c++)
                {
                    Vector3 rate = _rate[c];
                    Vector3 phase = _phase[c];
                    var wander = new Vector3(
                        Mathf.Sin(_stir * rate.x + phase.x),
                        Mathf.Sin(_stir * rate.y + phase.y) * 0.8f,
                        Mathf.Cos(_stir * rate.z + phase.z));
                    Vector3 mote = at + wander * (_reach[c] * dust * (1f + 0.4f * flash + 0.5f * midHit));
                    float spark = _spark[c];
                    _spark[c] = spark * fade;
                    _glow.Sprite(_motes + c, mote, _size[c] * (0.7f + 0.3f * grain) * (1f + 0.45f * level + 1.4f * spark),
                        FlockGlow.Light(FlockGlow.Whiten(ink, 0.15f + 0.6f * spark), 1.35f + spark,
                            Mathf.Min(1f, (0.35f + 0.5f * level + 0.35f * flash) * dim + 0.6f * spark + 0.25f * trebleHit)),
                        SporeGlow.SoftDot);
                }
            }

            // The kick's pressure wave, as a thin ring leaving the middle of the colony.
            float front = _sim.WaveRadius;
            float wave = silent ? 0f : _sim.WaveStrength * Mathf.Clamp01((1.7f - front) / 0.5f);
            if (wave > 0.02f)
            {
                _glow.Ring(_ring, Vector3.zero, front, 0.012f + 0.014f * wave,
                    FlockGlow.Light(FlockGlow.Whiten(_ink[0], 0.35f), 1.25f, 0.6f * wave));
            }
            else
            {
                _glow.HideRing(_ring);
            }
        }

        // The warm end of the palette, as it is. Grey palettes have no warm end, so the mothers are white there.
        static Color HeroInk(Palette palette)
        {
            Color c = palette.Sample(0f);
            float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float low = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return top - low < 0.06f ? FlockGlow.Ink(new Color(0.98f, 0.98f, 0.98f)) : FlockGlow.Ink(c);
        }
    }
}
