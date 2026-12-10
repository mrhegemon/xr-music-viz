using System;
using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A kaleidoscope facing the viewer. Panes of coloured glass in a single thirty degree wedge are mirrored
    /// into twelve: a fan of long blades that follows the spectrum, three star rings for bass, mids and highs,
    /// and loose shards that tumble in and out of the mirrors. A kick opens the figure and throws a star of
    /// light from the middle that lights the glass it crosses; highs set shards sparkling.
    /// </summary>
    public sealed class KaleidoscopeFanVisual : VisualBase
    {
        const int Copies = 12;
        const float Wedge = 30f * Mathf.Deg2Rad;
        const int Rings = 3;
        const int CoreRing = Rings;
        const int RingVerts = 9;
        const int Blades = 4;
        const int BladeVerts = 6;
        const int Kites = 2;
        const int KiteVerts = 5;
        const int Shards = 18;
        const float BladeRoot = 0.19f;
        const float ShardInner = 0.18f;
        const float ShardSpan = 0.92f;
        const float Dish = 0.12f;
        const float FrameRadius = 1.2f;
        const int Shocks = 3;
        const float ShockSeconds = 0.6f;
        const int StarPoints = 25;
        const int FrameLine = Shocks;
        const int Sparkles = 4;
        const int TipDots = 36;
        const int SparkleGlow = TipDots;
        const int CoreGlow = SparkleGlow + Sparkles * Copies;
        const int GlowSlots = CoreGlow + 1;

        static readonly float[] RingRadius = { 0.31f, 0.6f, 0.88f };
        // Blades stand at 0, 10, 20 and 30 degrees; around the whole circle that reads bass, high-mid, treble,
        // low-mid and back, so the two quiet and the two loud ranges never bunch together.
        static readonly float[] BladeFrom = { 0f, 0.45f, 0.7f, 0.2f };
        static readonly float[] BladeTo = { 0.2f, 0.7f, 1f, 0.45f };

        readonly BarsWaves _shocks = new BarsWaves(Shocks);
        readonly int[] _ringFirst = new int[Rings + 1];
        readonly int[] _bladeFirst = new int[Blades];
        readonly int[] _kiteFirst = new int[Kites];
        readonly int[] _shardFirst = new int[Shards];
        readonly float[] _shardHome = new float[Shards];
        readonly float[] _shardAngle = new float[Shards];
        readonly float[] _shardSize = new float[Shards];
        readonly float[] _shardPhase = new float[Shards];
        readonly float[] _shardRate = new float[Shards];
        readonly float[] _shardSpin = new float[Shards];
        readonly Vector2[] _shardNow = new Vector2[Shards];
        readonly Color[] _ringTint = new Color[Rings + 1];
        readonly Color[] _bladeTint = new Color[Blades];
        readonly Color[] _shardTint = new Color[Shards];
        readonly Color[] _bladeLamp = new Color[Blades];
        readonly float[] _path = new float[StarPoints * 3];
        readonly int[] _sparkleShard = new int[Sparkles];
        readonly float[] _sparkleLife = new float[Sparkles];

        // One wedge's worth of glass, rebuilt every frame and then copied into the twelve.
        Vector3[] _pane;
        Color[] _paneColor;
        Vector2[] _paneLead;
        Vector3[] _vertices;
        Color[] _colors;
        Vector2[] _lead;

        Transform _figure;
        Mesh _glass;
        Bounds _glassBounds;
        BarsGlow _glow;
        RibbonMesh _lines;
        Material _glassMaterial;
        Material _glowMaterial;
        Material _lineMaterial;
        Palette _painted;
        BarsSpring _bump;
        Color _kiteTint;
        Color _coreLamp;
        Color _sparkLamp;
        Color _shockColor;
        Color _frameColor;
        int _nextSparkle;
        int _sparkleRound;
        float _time;
        float _drift;
        float _turn;
        float _idle;
        // Pale palettes (Mono, the top of Ember) stack to white, so their glass is made thinner.
        float _body = 1f;

        public override string Name => "Kaleidoscope Fan";

        public override VisualFraming Framing => new VisualFraming(1.28f, 0f, 0f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = 0f;
            _drift = 0f;
            _turn = 0f;
            _idle = 0f;
            _bump = default;
            _painted = null;
            _nextSparkle = 0;
            _shocks.Clear();
            for (int s = 0; s < Sparkles; s++) _sparkleLife[s] = 0f;

            for (int i = 0; i < Shards; i++)
            {
                _shardHome[i] = ShardInner + (i + 0.5f) / Shards * ShardSpan + (BarsKit.Hash(i, 1) - 0.5f) * 0.05f;
                _shardAngle[i] = Mathf.Repeat(i * 0.618034f + 0.13f, 1f) * Wedge;
                _shardSize[i] = 0.032f + 0.026f * BarsKit.Hash(i, 2);
                _shardPhase[i] = BarsKit.Hash(i, 3) * Mathf.PI * 2f;
                _shardRate[i] = 0.22f + 0.3f * BarsKit.Hash(i, 4);
                _shardSpin[i] = ((i & 1) == 0 ? 1f : -1f) * (0.35f + 0.8f * BarsKit.Hash(i, 5));
            }

            _figure = new GameObject("Kaleidoscope").transform;
            _figure.SetParent(Root, false);
            var bounds = new Bounds(new Vector3(0f, 0f, -0.08f), new Vector3(2.6f, 2.6f, 0.4f));

            _glassMaterial = BarsKit.Owned("XrMusicViz/KaleidoFan", Context.BarMaterial);
            _glowMaterial = BarsKit.Owned("XrMusicViz/BarsGlow", Context.BarMaterial);
            _lineMaterial = CreatureDraw.RibbonMaterial(Context.BarMaterial);

            BuildGlass(bounds);
            _glow = new BarsGlow("Kaleidoscope Lights", GlowSlots, _figure, _glowMaterial, bounds);
            _lines = new RibbonMesh("Kaleidoscope Stars", Shocks + 1, StarPoints, _lineMaterial, _figure);
        }

        // Lays out the panes of one wedge, then repeats their triangles for the twelve copies.
        void BuildGlass(Bounds bounds)
        {
            int count = 0;
            int corners = 0;
            for (int r = 0; r <= Rings; r++, count += RingVerts) _ringFirst[r] = count;
            for (int b = 0; b < Blades; b++, count += BladeVerts) _bladeFirst[b] = count;
            for (int i = 0; i < Shards; i++)
            {
                _shardFirst[i] = count;
                count += Sides(i) + 1;
                corners += Sides(i);
            }

            for (int k = 0; k < Kites; k++, count += KiteVerts) _kiteFirst[k] = count;

            _pane = new Vector3[count];
            _paneColor = new Color[count];
            _paneLead = new Vector2[count];
            _vertices = new Vector3[count * Copies];
            _colors = new Color[count * Copies];
            _lead = new Vector2[count * Copies];

            // 0 on a pane's outline, 1 inside it.
            var edge = new float[count];
            var wedge = new int[((Rings + 1) * 8 + Blades * 5 + Kites * 4 + corners) * 3];
            int t = 0;
            for (int r = 0; r <= Rings; r++)
            {
                int first = _ringFirst[r];
                for (int col = 0; col < 3; col++) edge[first + col * 3 + 1] = 1f;
                for (int col = 0; col < 2; col++)
                {
                    for (int row = 0; row < 2; row++)
                    {
                        int a = first + col * 3 + row;
                        int b = a + 3;
                        wedge[t++] = a;
                        wedge[t++] = b;
                        wedge[t++] = b + 1;
                        wedge[t++] = a;
                        wedge[t++] = b + 1;
                        wedge[t++] = a + 1;
                    }
                }
            }

            for (int b = 0; b < Blades; b++) t = Fan(wedge, t, edge, _bladeFirst[b], BladeVerts - 1);
            for (int i = 0; i < Shards; i++) t = Fan(wedge, t, edge, _shardFirst[i], Sides(i));
            for (int k = 0; k < Kites; k++) t = Fan(wedge, t, edge, _kiteFirst[k], KiteVerts - 1);

            var pane = new Vector2[count * Copies];
            var index = new int[wedge.Length * Copies];
            for (int c = 0; c < Copies; c++)
            {
                for (int v = 0; v < count; v++) pane[c * count + v] = new Vector2(edge[v], c);
                for (int i = 0; i < wedge.Length; i++) index[c * wedge.Length + i] = c * count + wedge[i];
            }

            _glassBounds = bounds;
            _glass = new Mesh { name = "Kaleidoscope Glass" };
            _glass.MarkDynamic();
            _glass.vertices = _vertices;
            _glass.SetUVs(0, pane);
            _glass.triangles = index;
            _glass.bounds = bounds;

            var go = new GameObject("Kaleidoscope Glass");
            go.transform.SetParent(_figure, false);
            go.AddComponent<MeshFilter>().sharedMesh = _glass;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _glassMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Triangles from a pane's middle vertex (listed first) to each side of its outline.
        static int Fan(int[] index, int t, float[] edge, int first, int sides)
        {
            edge[first] = 1f;
            for (int k = 0; k < sides; k++)
            {
                index[t++] = first;
                index[t++] = first + 1 + k;
                index[t++] = first + 1 + (k + 1) % sides;
            }

            return t;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (!ReferenceEquals(palette, _painted)) Paint(palette);

            _time += dt;
            _idle = BarsKit.Idle(_idle, features.Silent, dt);
            float energy = features.Silent ? 0f : Mathf.Clamp01(features.Energy);
            if (features.Beat)
            {
                float hit = 0.6f + 0.4f * features.BeatStrength;
                _shocks.Start(hit);
                _bump.V += 1.35f * hit;
            }

            _shocks.Step(dt, ShockSeconds);
            _bump.Step(230f, 19f, dt);
            _drift += dt * (0.55f + 1.1f * energy);
            _turn = Mathf.Repeat(_turn + dt * (2.5f + 8f * energy), 360f);

            TickRings(features);
            TickBlades(features);
            TickShards(features);
            TickKites(features);
            TickStars(features);
            TickSparkles(features, dt);

            _figure.localRotation = Quaternion.Euler(4f * Mathf.Sin(_time * 0.17f), 9f * Mathf.Sin(_time * 0.23f), _turn);
            _figure.localScale = Vector3.one * (1f + 1.3f * _bump.X);

            int count = _pane.Length;
            for (int c = 0; c < Copies; c++)
            {
                Array.Copy(_pane, 0, _vertices, c * count, count);
                Array.Copy(_paneColor, 0, _colors, c * count, count);
                Array.Copy(_paneLead, 0, _lead, c * count, count);
            }

            _glass.vertices = _vertices;
            _glass.colors = _colors;
            _glass.SetUVs(1, _lead);
            // The mesh only holds the first wedge's coordinates; the shader spreads it over the whole disc.
            _glass.bounds = _glassBounds;
            _glow.Upload();
            _lines.Upload();
        }

        // Star rings: bass, mids and highs each push out the points and thickness of their own.
        void TickRings(AudioFeatures features)
        {
            for (int r = 0; r <= Rings; r++)
            {
                bool core = r == CoreRing;
                float from = r == 1 ? 0.25f : r == 2 ? 0.65f : 0f;
                float to = r == 1 ? 0.65f : r == 2 ? 1f : 0.25f;
                float level = Shape(BarsKit.Slice(features.Bands, from, to) * (r == 2 ? 1.15f : 1f));
                float rest = 0.3f + 0.22f * Mathf.Sin(_time * 1.1f - r * 1.9f);
                level = Mathf.Lerp(level, rest, _idle);
                float hit = r == 1 ? features.MidHit : r == 2 ? features.TrebleHit : features.BassHit;

                float radius = core ? 0.165f : RingRadius[r];
                float point = core ? 0.012f + 0.02f * level : (r == 2 ? 0.045f : 0.02f) + 0.1f * level;
                float thick = core ? 0.006f + 0.009f * level : 0.011f + 0.022f * level;
                float light = 0.65f + 0.6f * level + 0.5f * hit + 0.75f * WaveAt(radius);
                Color tint = _ringTint[r] * light;
                tint.a = (0.24f + 0.26f * level) * _body;

                int v = _ringFirst[r];
                for (int col = 0; col < 3; col++)
                {
                    // Points on the mirrors, a notch halfway between, so the reflections close into a star.
                    float at = radius + point * (col == 0 ? 1f : col == 1 ? -0.6f : 0.35f);
                    float angle = col * Wedge * 0.5f;
                    for (int row = 0; row < 3; row++, v++)
                        Put(v, at + (1 - row) * thick, angle, 0.05f, tint, 0.8f);
                }
            }
        }

        // The fan: four blades to a wedge, as long as their range is loud, with a light on each tip.
        void TickBlades(AudioFeatures features)
        {
            float fold = 2.2f * Mathf.Deg2Rad * Mathf.Sin(_drift * 0.55f);
            int dot = 0;
            for (int b = 0; b < Blades; b++)
            {
                float level = Shape(BarsKit.Slice(features.Bands, BladeFrom[b], BladeTo[b]) * (b == 2 ? 1.18f : 1f));
                float rest = 0.34f + 0.24f * Mathf.Sin(_time * 0.9f + b * 1.7f);
                level = Mathf.Lerp(level, rest, _idle);

                float angle = b * Wedge / 3f + (b == 1 ? fold : b == 2 ? -fold : 0f);
                float length = 0.24f + 0.7f * level;
                float shoulder = length * 0.7f;
                float wide = 0.066f * (BladeRoot + shoulder);
                float wave = WaveAt(BladeRoot + shoulder);

                Color tint = _bladeTint[b] * (0.55f + 0.7f * level + 0.7f * wave);
                tint.a = (0.13f + 0.22f * level) * _body;
                float lead = 0.45f + 0.45f * level;

                var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var across = new Vector2(-along.y, along.x);
                int v = _bladeFirst[b];
                Put(v, along * (BladeRoot + shoulder * 0.8f), 0f, tint, lead);
                Put(v + 1, along * BladeRoot - across * 0.012f, 0f, tint, lead);
                Put(v + 2, along * (BladeRoot + shoulder) - across * wide, 0f, tint, lead);
                Put(v + 3, along * (BladeRoot + length), 0f, tint, lead);
                Put(v + 4, along * (BladeRoot + shoulder) + across * wide, 0f, tint, lead);
                Put(v + 5, along * BladeRoot + across * 0.012f, 0f, tint, lead);

                // The blades on the mirrors are their own reflection, so they get six lights, not twelve.
                bool onMirror = b == 0 || b == 3;
                Vector2 tip = along * (BladeRoot + length + 0.028f);
                float glow = 0.14f + 0.5f * level + 0.7f * wave;
                for (int c = 0; c < Copies; c += onMirror ? 2 : 1)
                    _glow.Dot(dot++, Reflect(tip, c, -0.01f), 0.03f + 0.022f * level, _bladeLamp[b], glow);
            }
        }

        // Loose shards drift across the mirrors and turn as they go; inner ones follow the bass, outer the highs.
        void TickShards(AudioFeatures features)
        {
            float push = Mathf.Max(0f, _bump.X) * 1.1f;
            for (int i = 0; i < Shards; i++)
            {
                float position = Mathf.Clamp01((_shardHome[i] - ShardInner) / ShardSpan);
                float level = Shape(BarsKit.At(features.Bands, position) * (1f + 0.15f * position));
                float rest = 0.3f + 0.2f * Mathf.Sin(_time * 1.3f + _shardPhase[i]);
                level = Mathf.Lerp(level, rest, _idle);

                float wander = _drift * _shardRate[i] + _shardPhase[i];
                float radius = _shardHome[i] + 0.05f * Mathf.Sin(wander * 1.7f) + push;
                float angle = _shardAngle[i] + 0.25f * Mathf.Sin(wander);
                var centre = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                _shardNow[i] = centre;

                int sides = Sides(i);
                // Outer glass is cut larger, so the rim holds its own against the busy middle.
                float size = _shardSize[i] * (0.85f + 0.85f * level) * (0.85f + 0.7f * position);
                float spin = _shardPhase[i] + _drift * _shardSpin[i];
                float cos = Mathf.Cos(spin);
                float sin = Mathf.Sin(spin);
                // Four-sided ones are long gems, the others regular.
                float stretch = sides == 4 ? 1.6f : 1f;
                float squash = sides == 4 ? 0.6f : 1f;

                float flash = (i % 3 == _sparkleRound % 3 ? 1.1f : 0.3f) * features.TrebleHit;
                Color tint = _shardTint[i] * (0.7f + 0.6f * level + flash + 0.6f * WaveAt(radius));
                tint.a = (0.26f + 0.3f * level) * _body;

                int v = _shardFirst[i];
                Put(v, centre, -0.07f, tint, 0.85f);
                for (int k = 0; k < sides; k++)
                {
                    float turn = k * Mathf.PI * 2f / sides;
                    float x = Mathf.Cos(turn) * size * stretch;
                    float y = Mathf.Sin(turn) * size * squash;
                    Put(v + 1 + k, centre + new Vector2(x * cos - y * sin, x * sin + y * cos), -0.07f, tint, 0.85f);
                }
            }
        }

        // The jewel at the middle: two small kites whose reflections make a twelve point star.
        void TickKites(AudioFeatures features)
        {
            float bass = Mathf.Lerp(features.Bass, 0.3f + 0.2f * Mathf.Sin(_time * 1.1f), _idle);
            float mid = Mathf.Lerp(features.Mid, 0.3f + 0.2f * Mathf.Sin(_time * 0.8f), _idle);
            float kick = features.BassHit;
            for (int k = 0; k < Kites; k++)
            {
                float length = k == 0 ? 0.11f + 0.05f * bass + 0.045f * kick : 0.07f + 0.05f * mid;
                float wide = k == 0 ? 0.03f : 0.021f;
                float angle = k * Wedge;
                var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var across = new Vector2(-along.y, along.x);
                Color tint = _kiteTint * (0.75f + 0.45f * bass + 0.7f * kick);
                tint.a = 0.42f * _body;

                int v = _kiteFirst[k];
                Put(v, along * (length * 0.45f), -0.11f, tint, 0.9f);
                Put(v + 1, along * 0.004f, -0.11f, tint, 0.9f);
                Put(v + 2, along * (length * 0.5f) - across * wide, -0.11f, tint, 0.9f);
                Put(v + 3, along * length, -0.11f, tint, 0.9f);
                Put(v + 4, along * (length * 0.5f) + across * wide, -0.11f, tint, 0.9f);
            }

            _glow.Dot(CoreGlow, new Vector3(0f, 0f, -0.1f), 0.13f + 0.05f * bass + 0.09f * kick, _coreLamp,
                0.18f + 0.22f * bass + 0.4f * kick);
        }

        // The twelve point stars: a still one framing the figure, and one thrown out by each kick.
        void TickStars(AudioFeatures features)
        {
            for (int n = 0; n < Shocks; n++)
            {
                float strength = _shocks.Strength(n);
                float t = Mathf.Clamp01(_shocks.Age(n) / ShockSeconds);
                float fade = strength > 0f ? strength * (1f - t) * (1f - t) : 0f;
                float radius = ShockRadius(t);
                Star(radius, radius * 0.84f);
                Color c = _shockColor;
                c.a = Mathf.Clamp01(fade * 1.5f);
                float width = strength > 0f ? 0.01f + 0.04f * fade : 0f;
                _lines.WriteGradient(n, _path, 0, c, c, width, width);
            }

            // Cos(15 degrees) puts the in-between points on the sides of a true twelve-sided figure.
            Star(FrameRadius, FrameRadius * 0.9659f);
            Color frame = _frameColor * (0.35f + 0.3f * Mathf.Clamp01(features.Energy) + 0.45f * features.MidHit);
            frame.a = 1f;
            _lines.WriteGradient(FrameLine, _path, 0, frame, frame, 0.011f, 0.011f);
        }

        void Star(float tips, float notches)
        {
            for (int p = 0; p < StarPoints; p++)
            {
                float angle = p * Wedge * 0.5f;
                float radius = (p & 1) == 0 ? tips : notches;
                _path[p * 3] = Mathf.Cos(angle) * radius;
                _path[p * 3 + 1] = Mathf.Sin(angle) * radius;
                _path[p * 3 + 2] = -Dish * radius * radius;
            }
        }

        // Highs pick a shard and light it in all twelve places at once.
        void TickSparkles(AudioFeatures features, float dt)
        {
            if (features.TrebleBeat)
            {
                _sparkleRound++;
                _sparkleShard[_nextSparkle] = Mathf.Min(Shards - 1, (int)(BarsKit.Hash(_sparkleRound, 7) * Shards));
                _sparkleLife[_nextSparkle] = 0.45f;
                _nextSparkle = (_nextSparkle + 1) % Sparkles;
            }

            for (int s = 0; s < Sparkles; s++)
            {
                int slot = SparkleGlow + s * Copies;
                if (_sparkleLife[s] <= 0f)
                {
                    for (int c = 0; c < Copies; c++) _glow.Hide(slot + c);
                    continue;
                }

                _sparkleLife[s] -= dt;
                float life = Mathf.Clamp01(_sparkleLife[s] / 0.45f);
                Vector2 at = _shardNow[_sparkleShard[s]];
                // Fold a shard that has wandered past a mirror back into the wedge.
                float radius = at.magnitude;
                float angle = Mathf.Atan2(at.y, at.x);
                if (angle < 0f) angle = -angle;
                if (angle > Wedge) angle = Wedge * 2f - angle;
                var folded = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                for (int c = 0; c < Copies; c++)
                    _glow.Dot(slot + c, Reflect(folded, c, -0.09f), 0.018f + 0.04f * life, _sparkLamp, life);
            }
        }

        /// <summary>The travelling kick star as the glass feels it at this radius.</summary>
        float WaveAt(float radius)
        {
            float sum = 0f;
            for (int n = 0; n < Shocks; n++)
            {
                float strength = _shocks.Strength(n);
                if (strength <= 0f) continue;
                float t = Mathf.Clamp01(_shocks.Age(n) / ShockSeconds);
                float d = (radius - ShockRadius(t)) / 0.1f;
                sum += strength * (1f - t) * Mathf.Exp(-d * d);
            }

            return Mathf.Min(1.2f, sum);
        }

        static float ShockRadius(float t) => Mathf.Lerp(0.14f, 1.24f, 1f - (1f - t) * (1f - t));

        void Put(int v, float radius, float angle, float layer, Color tint, float lead)
        {
            Put(v, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, layer, tint, lead);
        }

        void Put(int v, Vector2 at, float layer, Color tint, float lead)
        {
            _pane[v] = new Vector3(at.x, at.y, layer - Dish * at.sqrMagnitude);
            _paneColor[v] = tint;
            _paneLead[v] = new Vector2(lead, 0f);
        }

        /// <summary>Where a point of the first wedge lands in copy <paramref name="c"/>; matches the shader.</summary>
        static Vector3 Reflect(Vector2 at, int c, float layer)
        {
            float turn = (c / 2) * Wedge * 2f;
            float x = at.x;
            float y = (c & 1) == 0 ? at.y : -at.y;
            float cos = Mathf.Cos(turn);
            float sin = Mathf.Sin(turn);
            return new Vector3(x * cos - y * sin, x * sin + y * cos, layer - Dish * at.sqrMagnitude);
        }

        void Paint(Palette palette)
        {
            _painted = palette;
            // A grey palette has only brightness to tell panes apart, so its dark stops stay darker.
            Color middle = palette.Sample(0.5f);
            bool grey = Mathf.Max(middle.r, Mathf.Max(middle.g, middle.b)) - Mathf.Min(middle.r, Mathf.Min(middle.g, middle.b)) < 0.05f;
            float floor = grey ? 0.42f : 0.86f;
            for (int r = 0; r <= Rings; r++)
            {
                float t = r == CoreRing ? 0.3f : 0.12f + 0.38f * r;
                _ringTint[r] = CreatureDraw.ToVertex(BarsKit.Lit(palette, t, floor));
            }

            for (int b = 0; b < Blades; b++)
            {
                Color c = BarsKit.Lit(palette, (BladeFrom[b] + BladeTo[b]) * 0.5f, floor);
                _bladeTint[b] = CreatureDraw.ToVertex(c);
                _bladeLamp[b] = BarsKit.Pale(c, 0.35f);
            }

            for (int i = 0; i < Shards; i++)
            {
                // Mostly the colour of its distance from the middle, with every third one a step further round.
                float t = (_shardHome[i] - ShardInner) / ShardSpan;
                if (i % 3 == 1) t = Mathf.Repeat(t + 0.35f, 1f);
                _shardTint[i] = CreatureDraw.ToVertex(BarsKit.Lit(palette, Mathf.Clamp01(t), floor));
            }

            float light = 0f;
            for (int i = 0; i < Shards; i++) light += 0.3f * _shardTint[i].r + 0.55f * _shardTint[i].g + 0.15f * _shardTint[i].b;
            _body = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((light / Shards - 0.3f) / 0.5f));

            Color heart = BarsKit.Pale(BarsKit.Lit(palette, 0.05f), 0.4f);
            _kiteTint = CreatureDraw.ToVertex(heart);
            _coreLamp = heart;
            _sparkLamp = BarsKit.Pale(BarsKit.Lit(palette, 0.9f), 0.55f);
            _shockColor = BarsKit.Pale(BarsKit.Lit(palette, 0.3f), 0.45f);
            _frameColor = BarsKit.Lit(palette, 0.65f);
        }

        protected override void OnTeardown()
        {
            _glow?.Release();
            CreatureDraw.DestroyOwned(_glass);
            if (_lines != null) CreatureDraw.DestroyOwned(_lines.Mesh);
            CreatureDraw.DestroyOwned(_glassMaterial);
            CreatureDraw.DestroyOwned(_glowMaterial);
            CreatureDraw.DestroyOwned(_lineMaterial);
            _glass = null;
            _glow = null;
            _lines = null;
            _figure = null;
        }

        static int Sides(int shard) => shard % 3 == 0 ? 3 : shard % 3 == 1 ? 4 : 6;

        static float Shape(float level) => Mathf.Pow(Mathf.Clamp01(level), 1.35f);
    }
}
