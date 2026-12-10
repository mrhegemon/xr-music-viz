using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A tiered crystal chandelier: three lit rings on curved arms with candle flames, 36 strands of faceted
    /// drops around a large central pendant, and bead garlands slung between them. Each tier listens to its own
    /// part of the spectrum (lows in the middle, highs outside), mirrored round the ring, and its drops sink and
    /// brighten with it. A kick plucks the pendant and then the tiers one after another, so a bounce and a flash
    /// roll outward, and thickens the rings; mids send a light round the garlands; highs strike four-point
    /// glints off the facets. Three draw calls: the glass (hung and swung in its vertex shader), all the light
    /// (cords, rings, arms, garlands and halos, from one static mesh the shader lights) and the glints.
    /// </summary>
    public sealed class CrystalDropChandelierVisual : VisualBase
    {
        const int Hangers = 37;            // 8 + 12 + 16 strands, then the central pendant
        const int Pendant = 36;
        const int Slots = 40;              // CRYSTAL_SLOTS in the shaders
        const int Glints = 24;             // GLINTS in XrCrystalGlint.shader
        const int Plucks = 4;
        const int Arms = 8;
        const int CordPoints = 10;
        const int RingPoints = 49;
        const int ArmPoints = 25;
        const int SwagPoints = 9;
        const int FrameColors = 10;
        const float TierDelay = 0.08f;
        const float HubY = 0.70f;
        const float CandleHeight = 0.075f;

        // Inner, middle and outer tier.
        static readonly int[] TierCount = { 8, 12, 16 };
        static readonly float[] TierRadius = { 0.30f, 0.57f, 0.86f };
        static readonly float[] TierTop = { 0.58f, 0.43f, 0.25f };
        static readonly float[] TierCord = { 0.74f, 0.50f, 0.27f };
        static readonly float[] TierWidth = { 0.088f, 0.080f, 0.072f };
        static readonly float[] TierHeight = { 0.23f, 0.21f, 0.185f };
        static readonly float[] TierLow = { 0.04f, 0.30f, 0.62f };      // the slice of the spectrum a tier hears
        static readonly float[] TierHigh = { 0.32f, 0.62f, 1f };
        static readonly float[] TierHue = { 0.82f, 0.50f, 0.16f };

        static readonly int HangId = Shader.PropertyToID("_Hang");
        static readonly int DownId = Shader.PropertyToID("_Down");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int PluckId = Shader.PropertyToID("_Pluck");
        static readonly int SpinId = Shader.PropertyToID("_Spin");
        static readonly int RunId = Shader.PropertyToID("_Run");
        static readonly int BeatId = Shader.PropertyToID("_Beat");
        static readonly int SpaceId = Shader.PropertyToID("_Space");
        static readonly int FrameId = Shader.PropertyToID("_Frame");
        static readonly int FireAId = Shader.PropertyToID("_FireA");
        static readonly int FireBId = Shader.PropertyToID("_FireB");
        static readonly int GlintId = Shader.PropertyToID("_Glint");
        static readonly int GlintColorId = Shader.PropertyToID("_GlintColor");

        struct Hanger
        {
            public Vector3 Anchor, Out, Along;   // where it hangs, and the ring's outward and onward directions
            public float Rest, Width, Height, Mirror, Phase;
            public int Tier;                     // 0 inner, 1 middle, 2 outer, -1 the pendant
            public float Level, Flash, Stretch, StretchSpeed, Radial, RadialSpeed, Side, SideSpeed;
            public float PluckedAt, PluckStrength;
            public Vector3 Down;
            public float Length;
            public Vector4 GlintLight;           // the colour of a glint struck off this drop, as linear light
        }

        struct Glint
        {
            public int Hanger;
            public Vector3 Offset;               // out, down the drop, along
            public float Age, Life, Size;
        }

        struct Pluck
        {
            public float At, Strength;
            public int Next;                     // 0 the pendant, 1..3 the tiers, 4 done
        }

        readonly Hanger[] _hangers = new Hanger[Hangers];
        readonly Glint[] _glints = new Glint[Glints];
        readonly Pluck[] _plucks = new Pluck[Plucks];
        readonly Vector4[] _hang = new Vector4[Slots];
        readonly Vector4[] _down = new Vector4[Slots];
        readonly Vector4[] _tint = new Vector4[Slots];
        readonly Vector4[] _pluck = new Vector4[Slots];
        readonly Vector4[] _frame = new Vector4[FrameColors];
        readonly Vector4[] _glintAt = new Vector4[Glints];
        readonly Vector4[] _glintColor = new Vector4[Glints];

        Transform _crown;
        Mesh _glassMesh, _lightMesh, _glintMesh;
        Material _glass, _light, _glintMaterial;
        MobileRandom _random;
        Palette _palette;
        Vector4 _fireA, _fireB;
        float _time, _yaw, _yawSin, _yawCos, _spin, _twinkle, _runAt, _runStrength;
        int _glintNext;

        public override string Name => "Crystal Drops";

        public override VisualFraming Framing => new VisualFraming(1.0f, 0.1f, 17f);

        protected override void OnBuild()
        {
            _time = _yaw = _spin = _twinkle = 0f;
            _yawSin = 0f;
            _yawCos = 1f;
            _runAt = -10f;
            _runStrength = 0f;
            _glintNext = 0;
            _palette = null;
            _random = new MobileRandom(0x2B7E1516u);
            System.Array.Clear(_glints, 0, _glints.Length);
            System.Array.Clear(_hang, 0, Slots);
            System.Array.Clear(_down, 0, Slots);
            System.Array.Clear(_tint, 0, Slots);
            System.Array.Clear(_pluck, 0, Slots);
            System.Array.Clear(_glintAt, 0, Glints);
            System.Array.Clear(_glintColor, 0, Glints);
            for (int i = 0; i < Plucks; i++) _plucks[i] = new Pluck { Next = 4 };
            SetUpHangers();

            _crown = new GameObject("Crystal Chandelier").transform;
            _crown.SetParent(Root, false);

            _glass = MobileKit.ShaderMaterial("XrMusicViz/CrystalDrops");
            if (_glass != null)
            {
                _glassMesh = BuildGlass();
                MobileKit.AddMesh(_crown, "Crystal Glass", _glassMesh, _glass);
            }

            _light = MobileKit.ShaderMaterial("XrMusicViz/CrystalLight");
            if (_light != null)
            {
                _lightMesh = BuildLight();
                MobileKit.AddMesh(_crown, "Crystal Light", _lightMesh, _light);
            }

            _glintMaterial = MobileKit.ShaderMaterial("XrMusicViz/CrystalGlint");
            if (_glintMaterial != null)
            {
                _glintMesh = BuildGlints();
                MobileKit.AddMesh(_crown, "Crystal Glints", _glintMesh, _glintMaterial);
            }
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_crown == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _time += dt;
            bool silent = features.Silent;
            if (!ReferenceEquals(palette, _palette)) Recolour(palette);

            // The chandelier turns in the shaders, not on its transform, so its bounds stay snug.
            _yaw = Mathf.Repeat(_yaw + dt * (silent ? 2.5f : 3f + 6f * features.Energy), 360f);
            float yawRadians = _yaw * Mathf.Deg2Rad;
            _yawSin = Mathf.Sin(yawRadians);
            _yawCos = Mathf.Cos(yawRadians);

            if (features.Beat && !silent) QueuePluck(0.55f + 0.45f * features.BeatStrength);
            RunPlucks();
            if (features.MidBeat && !silent && _time - _runAt > 0.45f)
            {
                _runAt = _time;
                _runStrength = 0.65f + 0.35f * features.MidHit;
            }

            // A light that runs once round the garlands and rings on a mid hit; in silence it just drifts.
            float runAge = _time - _runAt;
            float runHead = Mathf.Repeat(runAge * 1.5f, 1f);
            float runPower = 1.4f * _runStrength * Mathf.Clamp01(1.4f - runAge * 1.6f);
            if (silent)
            {
                runHead = Mathf.Repeat(_time * 0.11f, 1f);
                runPower = 0.55f;
            }

            for (int k = 0; k < Hangers; k++) UpdateHanger(features, k, dt, silent);
            UpdateGlints(features, dt, silent);

            // The rings answer the mids, and now the kick as well: they brighten and thicken with it.
            float shine = 0.7f + 0.2f * features.Mid + 0.25f * features.MidHit + 0.3f * features.BassHit;

            if (_glass != null)
            {
                _spin += dt * (silent ? 0.3f : 0.4f + 1.3f * features.Treble);
                _glass.SetVectorArray(HangId, _hang);
                _glass.SetVectorArray(DownId, _down);
                _glass.SetVectorArray(TintId, _tint);
                _glass.SetVector(SpinId, new Vector4(_spin, _time, _yawSin, _yawCos));
                _glass.SetVector(RunId, new Vector4(runHead, runPower, 0f, 0f));
            }

            if (_light != null)
            {
                _light.SetVectorArray(HangId, _hang);
                _light.SetVectorArray(DownId, _down);
                _light.SetVectorArray(TintId, _tint);
                _light.SetVectorArray(PluckId, _pluck);
                _light.SetVector(SpinId, new Vector4(0f, _time, _yawSin, _yawCos));
                _light.SetVector(RunId, new Vector4(runHead, runPower, shine, features.BassHit));
                _light.SetVector(BeatId, new Vector4(features.Treble, features.BassHit, 0f, 0f));
            }

            if (_glintMaterial != null)
            {
                _glintMaterial.SetVectorArray(GlintId, _glintAt);
                _glintMaterial.SetVectorArray(GlintColorId, _glintColor);
            }
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_glassMesh);
            CreatureDraw.DestroyOwned(_lightMesh);
            CreatureDraw.DestroyOwned(_glintMesh);
            CreatureDraw.DestroyOwned(_glass);
            CreatureDraw.DestroyOwned(_light);
            CreatureDraw.DestroyOwned(_glintMaterial);
            _glassMesh = _lightMesh = _glintMesh = null;
            _glass = _light = _glintMaterial = null;
            _palette = null;
            _crown = null;
        }

        void SetUpHangers()
        {
            int k = 0;
            for (int tier = 0; tier < TierCount.Length; tier++)
            {
                for (int j = 0; j < TierCount[tier]; j++, k++)
                {
                    float angle = (j + 0.5f * (tier & 1)) / TierCount[tier] * MobileKit.Turn;
                    float sin = Mathf.Sin(angle);
                    float cos = Mathf.Cos(angle);
                    _hangers[k] = new Hanger
                    {
                        Anchor = new Vector3(sin * TierRadius[tier], TierTop[tier], cos * TierRadius[tier]),
                        Out = new Vector3(sin, 0f, cos),
                        Along = new Vector3(cos, 0f, -sin),
                        Rest = TierCord[tier],
                        Width = TierWidth[tier],
                        Height = TierHeight[tier],
                        Mirror = MobileKit.Mirror(angle / MobileKit.Turn + 0.5f),  // 0 in front, 1 behind
                        Phase = k * 2.39996f,
                        Tier = tier,
                        PluckedAt = -10f,
                        Down = Vector3.down,
                        Length = TierCord[tier]
                    };
                }
            }

            _hangers[Pendant] = new Hanger
            {
                Anchor = new Vector3(0f, HubY, 0f),
                Out = Vector3.back,
                Along = Vector3.right,
                Rest = 1.06f,
                Width = 0.175f,
                Height = 0.35f,
                Tier = -1,
                PluckedAt = -10f,
                Down = Vector3.down,
                Length = 1.06f
            };
        }

        // Everything that depends on the palette is worked out when the palette changes, not every frame.
        void Recolour(Palette palette)
        {
            _palette = palette;
            for (int k = 0; k < Hangers; k++)
            {
                ref Hanger h = ref _hangers[k];
                float hue = h.Tier < 0 ? 0.66f : TierHue[h.Tier] + 0.16f * (h.Mirror - 0.5f);
                Color color = MobileKit.Tone(palette, hue);
                Vector4 light = MobileKit.Linear(color, 0f);
                _tint[k].x = light.x;
                _tint[k].y = light.y;
                _tint[k].z = light.z;
                h.GlintLight = MobileKit.Linear(MobileKit.Pale(color, 0.65f), 1f);
            }

            _fireA = MobileKit.Linear(MobileKit.Tone(palette, 0.04f), 1f);
            _fireB = MobileKit.Linear(MobileKit.Tone(palette, 0.98f), 1f);
            if (_glass != null)
            {
                _glass.SetVector(FireAId, _fireA);
                _glass.SetVector(FireBId, _fireB);
            }

            if (_light == null) return;

            // The rings, arms, chain and candles are mixed in the space the palette is written in (see the shader).
            for (int tier = 0; tier < 3; tier++) _frame[tier] = Raw(MobileKit.Pale(MobileKit.Tone(palette, TierHue[tier]), 0.18f));
            _frame[3] = Raw(MobileKit.Tone(palette, 0.95f));
            _frame[4] = Raw(MobileKit.Tone(palette, TierHue[2]));
            Color gold = MobileKit.Lit(MobileKit.Tone(palette, 0.92f), 0.7f);
            _frame[5] = Raw(CreatureDraw.Hush(gold));
            _frame[6] = Raw(CreatureDraw.Hush(MobileKit.Pale(gold, 0.5f)));
            // The flames and the hub are plain light.
            _frame[7] = MobileKit.Linear(CreatureDraw.Hush(MobileKit.Pale(MobileKit.Tone(palette, 0.9f), 0.35f)), 1f);
            _frame[8] = MobileKit.Linear(CreatureDraw.Hush(MobileKit.Tone(palette, 0.9f)), 1f);
            _light.SetVectorArray(FrameId, _frame);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            _light.SetVector(SpaceId, linear ? new Vector4(1f / 2.2f, 2.2f, 0f, 0f) : new Vector4(1f, 1f, 0f, 0f));
        }

        static Vector4 Raw(Color c) => new Vector4(c.r, c.g, c.b, 1f);

        void QueuePluck(float strength)
        {
            int slot = 0;
            for (int i = 0; i < Plucks; i++)
            {
                if (_plucks[i].Next >= 4)
                {
                    slot = i;
                    break;
                }

                if (_plucks[i].At < _plucks[slot].At) slot = i;
            }

            _plucks[slot] = new Pluck { At = _time, Strength = strength, Next = 0 };
        }

        // The pendant first, then each tier 80 ms after the one inside it.
        void RunPlucks()
        {
            for (int i = 0; i < Plucks; i++)
            {
                while (_plucks[i].Next < 4 && _time >= _plucks[i].At + _plucks[i].Next * TierDelay)
                {
                    PluckTier(_plucks[i].Next - 1, _plucks[i].Strength);
                    _plucks[i].Next++;
                }
            }
        }

        void PluckTier(int tier, float strength)
        {
            for (int k = 0; k < Hangers; k++)
            {
                if (_hangers[k].Tier != tier) continue;
                ref Hanger h = ref _hangers[k];
                h.StretchSpeed += strength * (tier < 0 ? 0.7f : 0.9f);
                if (tier >= 0) h.RadialSpeed += strength * 0.55f;
                h.SideSpeed += _random.Range(-0.2f, 0.2f) * strength;
                h.Flash = Mathf.Max(h.Flash, strength);
                h.PluckedAt = _time;
                h.PluckStrength = strength;
            }
        }

        void UpdateHanger(AudioFeatures features, int k, float dt, bool silent)
        {
            ref Hanger h = ref _hangers[k];
            float from = 0f;
            float to = 0.14f;
            if (h.Tier >= 0)
            {
                float span = TierHigh[h.Tier] - TierLow[h.Tier];
                from = TierLow[h.Tier] + span * h.Mirror * 0.76f;
                to = from + span * 0.24f;
            }

            float level = silent
                ? 0.24f + 0.16f * Mathf.Sin(_time * 1.15f + h.Mirror * 3.4f + h.Tier * 1.3f)
                : MobileKit.Heard(features, from, to);
            h.Level = MobileKit.Follow(h.Level, level, dt, 0.04f, 0.16f);
            h.Flash *= Mathf.Exp(-dt / 0.2f);

            MobileKit.Spring(ref h.Stretch, ref h.StretchSpeed, 1.5f, 0.15f, dt);
            float swingHz = Mathf.Sqrt(9.81f / h.Rest) / MobileKit.Turn;
            MobileKit.Spring(ref h.Radial, ref h.RadialSpeed, swingHz, 0.1f, dt);
            MobileKit.Spring(ref h.Side, ref h.SideSpeed, swingHz * 1.04f, 0.1f, dt);
            h.Radial = Mathf.Clamp(h.Radial, -0.22f, 0.22f);
            h.Side = Mathf.Clamp(h.Side, -0.22f, 0.22f);

            float idle = 0.022f * Mathf.Sin(_time * 1.1f + h.Phase);
            h.Down = (h.Out * (h.Radial + 0.5f * idle) + h.Along * (h.Side + idle) + Vector3.down).normalized;
            h.Length = Mathf.Max(0.1f, h.Rest + 0.17f * h.Level + h.Stretch);

            float glow = 0.5f + 0.7f * h.Level + 0.5f * h.Flash;
            if (h.Tier < 0) glow += 0.25f * features.BassHit;

            _hang[k] = new Vector4(h.Anchor.x, h.Anchor.y, h.Anchor.z, h.Length);
            _down[k] = new Vector4(h.Down.x, h.Down.y, h.Down.z, glow);
            _tint[k].w = h.Flash;

            // A pluck sends a light down the cord to the drop (the shader draws it).
            float head = (_time - h.PluckedAt) / 0.18f;
            _pluck[k] = new Vector4(head, head < 1.8f ? h.PluckStrength : 0f, 0.46f + 0.32f * h.Level, h.Level);
        }

        void SpawnGlint(float size)
        {
            int k = _random.Index(Hangers);
            float width = _hangers[k].Width;
            _glints[_glintNext] = new Glint
            {
                Hanger = k,
                Offset = new Vector3(_random.Range(-0.45f, 0.45f) * width, _random.Range(0.1f, 0.85f) * _hangers[k].Height,
                    _random.Range(-0.45f, 0.45f) * width),
                Life = _random.Range(0.15f, 0.26f),
                Size = size
            };
            _glintNext = (_glintNext + 1) % Glints;
        }

        void UpdateGlints(AudioFeatures features, float dt, bool silent)
        {
            if (features.TrebleBeat && !silent)
            {
                int count = 6 + _random.Index(5);
                for (int i = 0; i < count; i++) SpawnGlint(_random.Range(0.075f, 0.11f));
            }

            _twinkle += dt * (silent ? 1.4f : 2f + 10f * features.Treble);
            while (_twinkle >= 1f)
            {
                _twinkle -= 1f;
                SpawnGlint(_random.Range(0.045f, 0.07f));
            }

            for (int i = 0; i < Glints; i++)
            {
                ref Glint g = ref _glints[i];
                if (g.Age >= g.Life)
                {
                    _glintAt[i] = Vector4.zero;
                    continue;
                }

                g.Age += dt;
                float envelope = g.Age < 0.035f ? g.Age / 0.035f : Mathf.Clamp01(1f - (g.Age - 0.035f) / (g.Life - 0.035f));
                ref Hanger h = ref _hangers[g.Hanger];
                Vector3 at = h.Anchor + h.Down * (h.Length + g.Offset.y) + h.Out * g.Offset.x + h.Along * g.Offset.z;
                _glintAt[i] = new Vector4(at.x * _yawCos + at.z * _yawSin, at.y, at.z * _yawCos - at.x * _yawSin,
                    g.Size * (0.5f + 0.5f * envelope));
                _glintColor[i] = new Vector4(h.GlintLight.x, h.GlintLight.y, h.GlintLight.z, envelope);
            }
        }

        static Vector3 CandleFoot(int arm)
        {
            float angle = (arm * 2 + 1) / (float)(Arms * 2) * MobileKit.Turn;
            return new Vector3(Mathf.Sin(angle) * TierRadius[2], TierTop[2], Mathf.Cos(angle) * TierRadius[2]);
        }

        // A point of a garland slung between two drops of a ring, hung a little proud of the ring.
        Vector3 Garland(int a, int b, float s, int tier, float sag)
        {
            Vector3 at = Vector3.Lerp(_hangers[a].Anchor, _hangers[b].Anchor, s);
            var flat = new Vector3(at.x, 0f, at.z).normalized * (TierRadius[tier] + 0.012f);
            return new Vector3(flat.x, at.y - sag * 4f * s * (1f - s), flat.z);
        }

        // All the light in one static mesh: every cord, ring, arm, garland, candle and halo. The shader hangs the
        // cords and halos from the same uniforms as the glass and lights the rest, so nothing here is rewritten.
        Mesh BuildLight()
        {
            var light = new LightWriter();
            var points = new Vector3[RingPoints];
            var turns = new float[RingPoints];

            for (int k = 0; k < Hangers; k++) light.Cord(k, CordPoints, k == Pendant ? 0.0055f : 0.0036f);

            for (int tier = 0; tier < 3; tier++)
            {
                for (int p = 0; p < RingPoints; p++)
                {
                    float t = p / (float)(RingPoints - 1);
                    float angle = t * MobileKit.Turn;
                    points[p] = new Vector3(Mathf.Sin(angle) * TierRadius[tier], TierTop[tier], Mathf.Cos(angle) * TierRadius[tier]);
                    turns[p] = t;
                }

                light.Frame(points, turns, RingPoints, tier, 0.0085f - 0.001f * tier);
            }

            System.Array.Clear(turns, 0, turns.Length);
            for (int arm = 0; arm < Arms; arm++)
            {
                Vector3 foot = CandleFoot(arm);
                var outward = new Vector3(foot.x, 0f, foot.z).normalized;
                for (int p = 0; p < ArmPoints; p++)
                {
                    // An S from the hub, dipping under the inner tiers and rising into the outer ring.
                    float t = p / (float)(ArmPoints - 1);
                    float u = 1f - t;
                    float radius = u * u * u * 0.04f + 3f * u * u * t * 0.20f + 3f * u * t * t * 0.64f + t * t * t * TierRadius[2];
                    float y = u * u * u * HubY + 3f * u * u * t * 0.14f + 3f * u * t * t * -0.04f + t * t * t * TierTop[2];
                    points[p] = outward * radius + Vector3.up * y;
                }

                light.Frame(points, turns, ArmPoints, 3, 0.0065f);
            }

            points[0] = new Vector3(0f, 1.02f, 0f);
            points[1] = new Vector3(0f, HubY, 0f);
            light.Frame(points, turns, 2, 4, 0.005f);
            for (int arm = 0; arm < Arms; arm++)
            {
                points[0] = CandleFoot(arm);
                points[1] = points[0] + Vector3.up * CandleHeight;
                light.Frame(points, turns, 2, 5, 0.007f);
            }

            // The garlands the beads are strung on.
            int first = TierCount[0];
            for (int tier = 1; tier < 3; tier++)
            {
                int count = TierCount[tier];
                float sag = tier == 2 ? 0.125f : 0.10f;
                for (int j = 0; j < count; j++)
                {
                    int a = first + j;
                    int b = first + (j + 1) % count;
                    for (int i = 0; i < SwagPoints; i++)
                    {
                        points[i] = Garland(a, b, i / (float)(SwagPoints - 1), tier, sag);
                        turns[i] = Mathf.Repeat(Mathf.Atan2(points[i].x, points[i].z) / MobileKit.Turn, 1f);
                    }

                    light.Frame(points, turns, SwagPoints, 5 + tier, 0.0028f);
                }

                first += count;
            }

            // Halos last, so they are added over the strands.
            for (int k = 0; k < Hangers; k++) light.Halo(2f, Vector3.zero, new Vector4(k, _hangers[k].Height, 0f, 0f));
            for (int arm = 0; arm < Arms; arm++)
            {
                Vector3 flame = CandleFoot(arm) + Vector3.up * (CandleHeight + 0.022f);
                light.Halo(3f, flame, new Vector4(arm, 1f, 0f, 0f));
                light.Halo(3f, flame, new Vector4(arm, 0f, 0f, 0f));
            }

            light.Halo(4f, new Vector3(0f, HubY, 0f), Vector4.zero);
            return light.ToMesh();
        }

        // Every piece of glass in one mesh: 37 faceted drops and some 250 beads, hung or draped.
        // Vertex data: tangent = (barycentric, facet tone), uv0 = (hanger, fraction down it or second hanger,
        // width, height), uv1 = (rest position of draped beads, seed), uv2 = (kind 0 drop, 1 strung bead,
        // 2 draped bead; position along its garland; turn round the ring; edge light).
        Mesh BuildGlass()
        {
            var glass = new GlassWriter();
            for (int k = 0; k < Hangers; k++)
            {
                Hanger h = _hangers[k];
                glass.Drop(new Vector4(k, 1f, h.Width, h.Height), new Vector4(0f, 0f, 0f, _random.Next()),
                    new Vector4(0f, 0f, 0f, 0.5f));
            }

            for (int k = 0; k < Pendant; k++)
            {
                int beads = _hangers[k].Tier == 2 ? 2 : 3;
                for (int b = 0; b < beads; b++)
                {
                    float fraction = beads == 2 ? 0.42f + 0.40f * b : 0.34f + 0.26f * b;
                    float radius = b == beads - 1 ? 0.024f : 0.016f;
                    glass.Bead(new Vector4(k, fraction, radius, radius * 1.15f), new Vector4(0f, 0f, 0f, _random.Next()),
                        new Vector4(1f, 0f, 0f, 0.3f));
                }
            }

            glass.Bead(new Vector4(Pendant, 0.9f, 0.048f, 0.048f), new Vector4(0f, 0f, 0f, 0.2f), new Vector4(1f, 0f, 0f, 0.45f));
            glass.Bead(new Vector4(Pendant, 0.62f, 0.024f, 0.03f), new Vector4(0f, 0f, 0f, 0.7f), new Vector4(1f, 0f, 0f, 0.3f));

            // Fewer, larger beads on a thread, so a garland reads as a string and not as confetti.
            const int Beads = 5;
            int first = TierCount[0];
            for (int tier = 1; tier < 3; tier++)
            {
                int count = TierCount[tier];
                float sag = tier == 2 ? 0.125f : 0.10f;
                float small = tier == 2 ? 0.017f : 0.016f;
                float big = tier == 2 ? 0.028f : 0.026f;
                for (int j = 0; j < count; j++)
                {
                    int a = first + j;
                    int b = first + (j + 1) % count;
                    for (int i = 1; i <= Beads; i++)
                    {
                        float s = i / (float)(Beads + 1);
                        Vector3 at = Garland(a, b, s, tier, sag);
                        bool lowest = i == (Beads + 1) / 2;
                        float radius = lowest ? big : small;
                        float turn = Mathf.Repeat(Mathf.Atan2(at.x, at.z) / MobileKit.Turn, 1f);
                        glass.Bead(new Vector4(a, b, radius, radius * (lowest ? 1.6f : 1f)),
                            new Vector4(at.x, at.y, at.z, _random.Next()), new Vector4(2f, s, turn, 0.25f));
                    }
                }

                first += count;
            }

            // The hub the arms spring from, and beads on the chain above it.
            glass.Bead(new Vector4(Pendant, Pendant, 0.058f, 0.07f), new Vector4(0f, HubY, 0f, 0.4f), new Vector4(2f, 0f, 0f, 0.5f));
            for (int i = 0; i < 6; i++)
            {
                float angle = i / 6f * MobileKit.Turn;
                glass.Bead(new Vector4(Pendant, Pendant, 0.02f, 0.028f),
                    new Vector4(Mathf.Sin(angle) * 0.08f, HubY - 0.045f, Mathf.Cos(angle) * 0.08f, _random.Next()),
                    new Vector4(2f, 0f, i / 6f, 0.35f));
            }

            for (int i = 0; i < 3; i++)
            {
                float radius = 0.016f + 0.004f * i;
                glass.Bead(new Vector4(Pendant, Pendant, radius, radius), new Vector4(0f, 0.97f - 0.08f * i, 0f, _random.Next()),
                    new Vector4(2f, 0f, 0f, 0.35f));
            }

            return glass.ToMesh();
        }

        static Mesh BuildGlints()
        {
            var vertices = new Vector3[Glints * 4];
            var index = new Vector2[Glints * 4];
            var triangles = new int[Glints * 6];
            for (int g = 0; g < Glints; g++)
            {
                for (int c = 0; c < 4; c++)
                {
                    vertices[g * 4 + c] = new Vector3((c & 1) == 0 ? -1f : 1f, c < 2 ? -1f : 1f, 0f);
                    index[g * 4 + c] = new Vector2(g, 0f);
                }

                int t = g * 6;
                int v = g * 4;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            var mesh = new Mesh { name = "Crystal Glints" };
            mesh.vertices = vertices;
            mesh.uv = index;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(2.1f, 2.4f, 2.1f));
            return mesh;
        }

        /// <summary>The static mesh of the chandelier's light. See XrCrystalLight.shader for what each vertex says.</summary>
        sealed class LightWriter
        {
            readonly List<Vector3> _positions = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<Vector4> _corner = new List<Vector4>();
            readonly List<Vector4> _a = new List<Vector4>();
            readonly List<int> _triangles = new List<int>();

            /// <summary>A cord of a drop, hung by the shader from where that drop hangs.</summary>
            public void Cord(int hanger, int points, float halfWidth)
            {
                int first = _positions.Count;
                for (int p = 0; p < points; p++)
                {
                    float s = p / (float)(points - 1);
                    Point(Vector3.zero, Vector3.zero, 0f, new Vector4(hanger, s, halfWidth, 0f));
                }

                Close(first, points);
            }

            /// <summary>A fixed strand: a ring, an arm, the chain, a candle or a garland.</summary>
            public void Frame(Vector3[] points, float[] turns, int count, int type, float halfWidth)
            {
                int first = _positions.Count;
                for (int p = 0; p < count; p++)
                {
                    Vector3 tangent = points[Mathf.Min(p + 1, count - 1)] - points[Mathf.Max(p - 1, 0)];
                    float t = p / (float)(count - 1);
                    Point(points[p], tangent, 1f, new Vector4(type, t, turns[p], halfWidth));
                }

                Close(first, count);
            }

            /// <summary>A soft halo: a camera-facing quad the shader sizes and lights.</summary>
            public void Halo(float role, Vector3 centre, Vector4 parameters)
            {
                int first = _positions.Count;
                for (int c = 0; c < 4; c++)
                {
                    _positions.Add(centre);
                    _normals.Add(Vector3.zero);
                    _corner.Add(new Vector4((c & 1) == 0 ? -1f : 1f, c < 2 ? -1f : 1f, 1f, role));
                    _a.Add(parameters);
                }

                _triangles.Add(first);
                _triangles.Add(first + 2);
                _triangles.Add(first + 1);
                _triangles.Add(first + 1);
                _triangles.Add(first + 2);
                _triangles.Add(first + 3);
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { name = "Crystal Light", indexFormat = IndexFormat.UInt16 };
                mesh.SetVertices(_positions);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _corner);
                mesh.SetUVs(1, _a);
                mesh.SetTriangles(_triangles, 0);
                mesh.bounds = new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(2.1f, 2.4f, 2.1f));
                return mesh;
            }

            // Two vertices a point, one on each side of the strand.
            void Point(Vector3 position, Vector3 tangent, float role, Vector4 parameters)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    _positions.Add(position);
                    _normals.Add(tangent);
                    _corner.Add(new Vector4(side, 0f, 0f, role));
                    _a.Add(parameters);
                }
            }

            void Close(int first, int points)
            {
                for (int p = 1; p < points; p++)
                {
                    int v = first + (p - 1) * 2;
                    _triangles.Add(v);
                    _triangles.Add(v + 1);
                    _triangles.Add(v + 2);
                    _triangles.Add(v + 2);
                    _triangles.Add(v + 1);
                    _triangles.Add(v + 3);
                }
            }
        }

        /// <summary>Flat-shaded facets with barycentric coordinates, so the shader can light their edges.</summary>
        sealed class GlassWriter
        {
            readonly List<Vector3> _positions = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<Vector4> _bary = new List<Vector4>();
            readonly List<Vector4> _a = new List<Vector4>();
            readonly List<Vector4> _b = new List<Vector4>();
            readonly List<Vector4> _c = new List<Vector4>();
            readonly List<int> _triangles = new List<int>();
            MobileRandom _random = new MobileRandom(0x9E3779B9u);

            /// <summary>A pendant drop of width and height 1 hanging down from the origin.</summary>
            public void Drop(Vector4 a, Vector4 b, Vector4 c)
            {
                const int Sides = 6;
                var top = Vector3.zero;
                var tip = new Vector3(0f, -1f, 0f);
                var middle = new Vector3(0f, -0.45f, 0f);
                for (int s = 0; s < Sides; s++)
                {
                    Vector3 s0 = Ring(s, Sides, 0.5f, -0.25f);
                    Vector3 s1 = Ring(s + 1, Sides, 0.5f, -0.25f);
                    Vector3 w0 = Ring(s, Sides, 0.42f, -0.58f);
                    Vector3 w1 = Ring(s + 1, Sides, 0.42f, -0.58f);
                    Face(top, s0, s1, -1, middle, a, b, c);
                    Face(s0, s1, w1, 1, middle, a, b, c);   // the diagonal of the side face is not an edge
                    Face(s0, w1, w0, 2, middle, a, b, c);
                    Face(w0, w1, tip, -1, middle, a, b, c);
                }
            }

            /// <summary>An octahedron of radius 1.</summary>
            public void Bead(Vector4 a, Vector4 b, Vector4 c)
            {
                for (int f = 0; f < 8; f++)
                {
                    var x = new Vector3((f & 1) == 0 ? 1f : -1f, 0f, 0f);
                    var y = new Vector3(0f, (f & 2) == 0 ? 1f : -1f, 0f);
                    var z = new Vector3(0f, 0f, (f & 4) == 0 ? 1f : -1f);
                    Face(x, y, z, -1, Vector3.zero, a, b, c);
                }
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { name = "Crystal Glass", indexFormat = IndexFormat.UInt16 };
                mesh.SetVertices(_positions);
                mesh.SetNormals(_normals);
                mesh.SetTangents(_bary);
                mesh.SetUVs(0, _a);
                mesh.SetUVs(1, _b);
                mesh.SetUVs(2, _c);
                mesh.SetTriangles(_triangles, 0);
                mesh.bounds = new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(2.1f, 2.4f, 2.1f));
                return mesh;
            }

            static Vector3 Ring(int s, int sides, float radius, float y)
            {
                float angle = s / (float)sides * MobileKit.Turn;
                return new Vector3(Mathf.Sin(angle) * radius, y, Mathf.Cos(angle) * radius);
            }

            void Face(Vector3 p0, Vector3 p1, Vector3 p2, int hidden, Vector3 inside, Vector4 a, Vector4 b, Vector4 c)
            {
                var b0 = new Vector3(1f, 0f, 0f);
                var b1 = new Vector3(0f, 1f, 0f);
                var b2 = new Vector3(0f, 0f, 1f);
                if (hidden >= 0)
                {
                    b0[hidden] += 1f;
                    b1[hidden] += 1f;
                    b2[hidden] += 1f;
                }

                Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0);
                if (Vector3.Dot(normal, (p0 + p1 + p2) / 3f - inside) < 0f)
                {
                    (p1, p2) = (p2, p1);
                    (b1, b2) = (b2, b1);
                    normal = -normal;
                }

                normal.Normalize();
                float tone = _random.Next();
                Add(p0, normal, b0, tone, a, b, c);
                Add(p1, normal, b1, tone, a, b, c);
                Add(p2, normal, b2, tone, a, b, c);
            }

            void Add(Vector3 position, Vector3 normal, Vector3 bary, float tone, Vector4 a, Vector4 b, Vector4 c)
            {
                _triangles.Add(_positions.Count);
                _positions.Add(position);
                _normals.Add(normal);
                _bary.Add(new Vector4(bary.x, bary.y, bary.z, tone));
                _a.Add(a);
                _b.Add(b);
                _c.Add(c);
            }
        }
    }
}
