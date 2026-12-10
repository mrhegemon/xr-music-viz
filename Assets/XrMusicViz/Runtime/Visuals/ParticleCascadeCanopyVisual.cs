using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A willow of light: thirty-two jets arch out of one nozzle and pour down into a bell-shaped canopy, each as high,
    /// wide and bright as its slice of the spectrum (mirrored, so the lowest notes sit at the front of the ring at yaw 0;
    /// the ring turns slowly after that). Every drop cools along the app palette as it falls, from white-hot at the
    /// nozzle to the cool end of the ramp at the hem, and carries a soft halo that grows in along its arc, so the
    /// whole willow glows and not just its crown. Every drop falls on its own once launched and lives until it has
    /// gone out through the canopy's soft lower edge, so the light really lands. The kick, the mids and the highs each
    /// surge their own part of the willow: a jet launched while its band's onset envelope is high throws higher and
    /// wider, thicker and whiter, and that packet of light runs down the whole arc; a collar of light slides down the
    /// bell with it. Snares twist the jets and treble hangs mist about them. A soft pool of light lies where they land. Two draw calls.
    /// </summary>
    public sealed class ParticleCascadeCanopyVisual : VisualBase
    {
        const int Jets = 32;
        const int Groups = Jets / 2;
        const int Collars = 4;

        const float NozzleY = 0.16f;
        const float Rim = 0.15f;
        const float Gravity = 1.55f;     // the plume, the mist and the glints
        const float PourGravity = 1.9f;  // the pour
        const float Drag = 0.35f;

        // Heights (in the visual's space) where a pour drop has faded out. Each drop picks its own, so the lower
        // edge of the canopy is soft and ragged instead of a line.
        const float HemHigh = -0.60f;
        const float HemLow = -0.84f;
        const float HemSoft = 0.44f;      // metres above its hem over which a drop fades out
        const float RiseSeconds = 0.10f;  // a new drop takes this long to reach full brightness
        const float KickGap = 0.34f;      // at most 2.9 kicks a second, under the three-flashes limit
        const float CollarLife = 1.6f;    // seconds a collar of light takes to slide down the bell

        readonly float[] _band = new float[48];
        readonly float[] _level = new float[Groups];
        readonly float[] _hit = new float[Groups];
        readonly float[] _rampFrom = new float[Groups];
        readonly float[] _rampTo = new float[Groups];
        readonly Color[] _baseInk = new Color[Groups];
        readonly float[] _owed = new float[Jets];
        readonly float[] _collarAge = new float[Collars];
        readonly float[] _collarPower = new float[Collars];
        readonly Vector4[] _ramp = new Vector4[OrbitalRamp.Size];

        CanopyDrops _drops;
        FlockGlow _glow;
        int _nozzle, _bases, _collars, _pool;
        System.Random _random;
        float _clock;
        float _yaw;
        float _swirl, _swirlVelocity;
        float _swirlSign;
        float _plumeOwed;
        float _mistOwed;
        float _sinceBurst;
        float _meanLevel;
        int _nextCollar;

        public override string Name => "Particle Cascade Canopy";

        // The bell is about 2.1 m across and 1.7 m tall (the pour fades out 0.85 m under the nozzle and a kicked jet
        // climbs 0.8 m over it); the sphere holds it, and the centre sits the mass a little above the middle of the screen.
        public override VisualFraming Framing => new VisualFraming(1.16f, 0.14f, 8f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _random = new System.Random(2718);
            _clock = 0f;
            _yaw = 0f;
            _swirl = _swirlVelocity = 0f;
            _swirlSign = 1f;
            _plumeOwed = 0f;
            _mistOwed = 0f;
            _sinceBurst = 1f;
            _meanLevel = 0f;
            _nextCollar = 0;
            for (int i = 0; i < Jets; i++) _owed[i] = Next();
            System.Array.Clear(_level, 0, _level.Length);
            System.Array.Clear(_hit, 0, _hit.Length);
            for (int c = 0; c < Collars; c++) _collarAge[c] = CollarLife;
            for (int g = 0; g < Groups; g++)
            {
                // Every jet starts warm and ends cool; the higher its slice of the spectrum, the further along the ramp.
                float u = g / (float)(Groups - 1);
                _rampFrom[g] = 0.02f + 0.16f * u;
                _rampTo[g] = 0.80f + 0.20f * u;
            }

            // The envelope of every drop: out to 1.1 m, from 0.9 m under the nozzle to 0.9 m over it.
            var bounds = new Bounds(new Vector3(0f, -0.02f, 0f), new Vector3(2.3f, 1.8f, 2.3f));
            _drops = new CanopyDrops("Cascade Drops", 5120, Root, Context.BarMaterial, bounds, RiseSeconds, HemSoft,
                0.40f, 4f, 0.62f, 1.18f);

            _glow = new FlockGlow();
            _nozzle = _glow.Sprites(3);
            _bases = _glow.Sprites(Jets);
            _collars = _glow.Quads(Collars);
        _pool = _glow.Quads(1);
            _glow.Create("Cascade Glow", Root, Context.BarMaterial, bounds);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _clock += dt;
            _yaw = Mathf.Repeat(_yaw + dt * (3f + 6f * features.Energy), 360f);

            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;

            OrbitalRamp.FillBands(_band, features.Bands);
            OrbitalRamp.Fill(_ramp, palette);
            _drops.SetRamp(_ramp);

            float sum = 0f;
            for (int g = 0; g < Groups; g++)
            {
                float a = _band[g * 3];
                float b = _band[g * 3 + 1];
                float c = _band[g * 3 + 2];
                float level = 0.5f * Mathf.Max(a, Mathf.Max(b, c)) + (a + b + c) / 6f;
                // Silence is a slow swell travelling round the ring, never a frozen one.
                if (silent) level = 0.1f + 0.07f * Mathf.Sin(_clock * 0.9f + g * 0.45f);
                // Quick to rise, slower to settle, so a jet's arc is not torn by every flicker.
                _level[g] = Mathf.Lerp(_level[g], level, 1f - Mathf.Exp(-dt * (level > _level[g] ? 30f : 9f)));
                sum += _level[g];

                // Each part of the spectrum surges with its own onsets: the kick lifts the whole willow and most of all
                // the low jets, the mids lift the middle jets, the highs lift the high ones.
                float u = g / (float)(Groups - 1);
                float low = Mathf.Clamp01(1f - u * 2.2f);
                float mid = Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 3.2f);
                float high = Mathf.Clamp01((u - 0.4f) * 2.2f);
                _hit[g] = Mathf.Min(1.2f, bassHit * (0.55f + 0.45f * low) + 0.55f * midHit * mid + 0.55f * trebleHit * high);
                _baseInk[g] = FlockGlow.Ink(palette, 0.02f + 0.16f * u);
            }

            _meanLevel = sum / Groups;

            if (features.MidBeat)
            {
                _swirlSign = -_swirlSign;
                _swirlVelocity += _swirlSign * 22f;
            }

            OrbitalRamp.Spring(ref _swirl, ref _swirlVelocity, 7f, 0.5f, dt);

            Pour(dt);
            Plume(features, bassHit, dt);
            Mist(features, dt);
            _sinceBurst += dt;
            if (features.Beat && _sinceBurst >= KickGap)
            {
                _sinceBurst = 0f;
                Burst(0.6f + 0.4f * features.BeatStrength);
            }

            if (features.TrebleBeat) Sparkle(46);

            _drops.Flush(_clock);
            Glows(features, palette, bassHit, dt);
        }

        protected override void OnTeardown()
        {
            _drops?.Destroy();
            _drops = null;
            _glow?.Destroy();
            _glow = null;
        }

        static int Group(int jet) => jet < Groups ? jet : Jets - 1 - jet;

        /// <summary>
        /// The outward direction of a jet. At yaw 0 group 0 (the bass) faces the viewer, who stands on -z; the ring
        /// turns 3 to 9 degrees a second, so after a while it is somewhere else.
        /// </summary>
        Vector3 Outward(int jet)
        {
            float angle = (jet + 0.5f) / Jets * Mathf.PI * 2f - Mathf.PI * 0.5f + _yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }

        /// <summary>Seconds a drop thrown up at <paramref name="up"/> metres a second needs to fall to <paramref name="hem"/>.</summary>
        static float LifeTo(float up, float hem)
        {
            float depth = NozzleY - hem;
            // Drag is left out of the sum, so the drop lives a little longer than it needs: it has faded out by then.
            return (up + Mathf.Sqrt(up * up + 2f * PourGravity * depth)) / PourGravity * 1.12f + 0.05f;
        }

        void Pour(float dt)
        {
            for (int jet = 0; jet < Jets; jet++)
            {
                int g = Group(jet);
                float hit = _hit[g];
                float level = Mathf.Min(1f, _level[g] + 0.35f * hit);
                // Two to five streak lengths between one drop and the next (more while its band is hit), so every jet
                // draws an unbroken arc: the halos fill what is left between.
                float tail = 0.14f + 0.06f * level;
                float rate = (2.4f + 2.4f * level) / tail * (1f + 0.8f * hit);
                _owed[jet] += dt * rate;
                if (_owed[jet] < 1f) continue;

                Vector3 outward = Outward(jet);
                var side = new Vector3(-outward.z, 0f, outward.x);
                while (_owed[jet] >= 1f)
                {
                    _owed[jet] -= 1f;
                    // Little scatter between the drops of one jet: it is one stroke, not a spray. A drop launched while
                    // the jet is hit goes higher, wider, thicker and whiter, and keeps that all the way down the arc.
                    float up = (0.5f + level * Mathf.Sqrt(Mathf.Sqrt(level)) + 0.22f * hit) * (0.98f + 0.04f * Next());
                    float reach = (0.44f + 0.30f * level + 0.10f * hit) * (0.97f + 0.06f * Next());
                    Vector3 velocity = outward * reach + Vector3.up * up + side * (_swirl * 0.34f + 0.09f * (Next() - 0.5f));
                    float hem = Mathf.Lerp(HemHigh, HemLow, Next());
                    _drops.Spawn(outward * Rim + Vector3.up * NozzleY, velocity, _rampFrom[g], _rampTo[g], 0.22f + 0.5f * hit,
                        0.5f + 0.3f * level + 0.2f * hit, 1f, 0.0066f + 0.0042f * level + 0.0036f * hit, tail,
                        _clock - Next() * dt, LifeTo(up, hem), Drag, PourGravity, hem);
                }
            }
        }

        /// <summary>The column through the middle, driven by the bass: a bushy fountain head, not a needle.</summary>
        void Plume(AudioFeatures features, float bassHit, float dt)
        {
            _plumeOwed += dt * (features.Silent ? 8f : 16f + 80f * features.Bass + 60f * bassHit);
            int count = (int)_plumeOwed;
            _plumeOwed -= count;
            for (int i = 0; i < count; i++)
            {
                var velocity = new Vector3((Next() - 0.5f) * 0.3f, (0.5f + 0.8f * features.Bass) * (0.85f + 0.3f * Next()),
                    (Next() - 0.5f) * 0.3f);
                _drops.Spawn(new Vector3(0f, NozzleY, 0f), velocity, 0f, 0.3f, 0.6f, 0.85f, 0.8f, 0.0068f, 0.09f,
                    _clock - Next() * dt, 1.2f, Drag, Gravity);
            }
        }

        /// <summary>Fine droplets hanging about the crown, thicker with treble.</summary>
        void Mist(AudioFeatures features, float dt)
        {
            if (features.Silent) return;
            _mistOwed += dt * (6f + 190f * features.Treble);
            int count = (int)_mistOwed;
            _mistOwed -= count;
            if (count > 0) Sparkle(count);
        }

        void Sparkle(int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = Next() * Mathf.PI * 2f;
                float radius = 0.2f + 0.8f * Mathf.Sqrt(Next());
                // Under the bell the drops trace its shape.
                float height = NozzleY + 0.45f - 0.75f * radius * radius + (Next() - 0.5f) * 0.3f;
                var origin = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
                // Short falling dashes (1.5 to 3 cm), not dots, cool and pale.
                _drops.Spawn(origin, new Vector3(0f, -0.15f - 0.15f * Next(), 0f), 0.8f + 0.2f * Next(), 1f, 0.5f, 0.8f, 0.45f,
                    0.0062f, 0.09f, _clock, 0.35f + 0.45f * Next(), 0.8f, 0.2f);
            }
        }

        /// <summary>
        /// A kick surges the plume (the pour itself surges through the band onset envelopes, see Pour) and sends a
        /// collar of light down the bell.
        /// </summary>
        void Burst(float strength)
        {
            for (int i = 0; i < 28; i++)
            {
                var velocity = new Vector3((Next() - 0.5f) * 0.3f, (1.05f + 0.55f * Next()) * strength, (Next() - 0.5f) * 0.3f);
                _drops.Spawn(new Vector3(0f, NozzleY, 0f), velocity, 0f, 0.35f, 0.7f, 1f, 0.9f, 0.0085f, 0.1f, _clock, 1.5f,
                    Drag, Gravity);
            }

            _collarAge[_nextCollar] = 0f;
            _collarPower[_nextCollar] = strength;
            _nextCollar = (_nextCollar + 1) % Collars;
        }

        void Glows(AudioFeatures features, Palette palette, float bassHit, float dt)
        {
            var nozzle = new Vector3(0f, NozzleY, 0f);
            Color warm = FlockGlow.Ink(palette, 0.1f);
            Color aura = FlockGlow.Ink(palette, 0.32f);
            _glow.Sprite(_nozzle, nozzle, 0.34f + 0.08f * features.Loudness + 0.12f * bassHit,
                FlockGlow.Light(aura, 1f, 0.11f + 0.12f * features.Bass + 0.16f * bassHit), FlockGlow.SoftDot);
            _glow.Sprite(_nozzle + 1, nozzle, 0.085f + 0.025f * features.Loudness + 0.07f * bassHit,
                FlockGlow.Light(FlockGlow.Whiten(warm, 0.45f), 1.2f, 0.75f), FlockGlow.SoftDot);
            _glow.Sprite(_nozzle + 2, nozzle, 0.14f + 0.07f * bassHit,
                FlockGlow.Light(FlockGlow.Whiten(warm, 0.8f), 1.4f, 0.6f), FlockGlow.Star);

            for (int jet = 0; jet < Jets; jet++)
            {
                int g = Group(jet);
                Color color = FlockGlow.Whiten(_baseInk[g], 0.3f);
                _glow.Sprite(_bases + jet, Outward(jet) * Rim + Vector3.up * NozzleY, 0.032f + 0.03f * _level[g] + 0.015f * _hit[g],
                    FlockGlow.Light(color, 1.15f, 0.5f + 0.4f * _level[g]), FlockGlow.SoftDot);
            }

            // Where the drops land: a soft pool of cool light just under the hem, stronger with the music.
            Color poolInk = FlockGlow.Ink(palette, 0.92f);
            float poolStrength = 0.07f + 0.16f * _meanLevel + 0.14f * bassHit;
            _glow.Floor(_pool, new Vector3(0f, HemLow - 0.02f, 0f), 0.95f + 0.12f * _meanLevel,
                FlockGlow.Light(poolInk, 1f, poolStrength), FlockGlow.FlatPool);

            // A collar of light runs up the crown and down the bell on every kick, along the path a drop launched
            // by that kick takes (the same drag and gravity as the shader's), and fades as it goes.
            for (int k = 0; k < Collars; k++)
            {
                if (_collarAge[k] >= CollarLife)
                {
                    _glow.Floor(_collars + k, Vector3.zero, 0f, default, FlockGlow.FlatRing);
                    continue;
                }

                _collarAge[k] += dt;
                float age = _collarAge[k];
                float tau = Mathf.Clamp01(age / CollarLife);
                float up = 0.85f + 0.75f * _meanLevel;
                float reach = 0.56f + 0.30f * _meanLevel;
                float s = (1f - Mathf.Exp(-Drag * age)) / Drag;
                float radius = Rim + reach * s;
                float y = NozzleY + up * s - PourGravity * (age - s) / Drag;
                float strength = _collarPower[k] * 0.5f * Mathf.Clamp01(age / 0.06f) * Mathf.Pow(1f - tau, 1.5f);
                Color color = FlockGlow.Light(FlockGlow.Ink(palette, 0.06f + 0.5f * tau), 1.1f, strength);
                _glow.Floor(_collars + k, new Vector3(0f, y, 0f), radius / 0.8f + 0.03f, color, FlockGlow.FlatRing);
            }

            _glow.Upload();
        }

        float Next() => (float)_random.NextDouble();
    }
}
