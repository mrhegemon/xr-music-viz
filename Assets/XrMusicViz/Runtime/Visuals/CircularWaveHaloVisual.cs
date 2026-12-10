using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A circular oscilloscope standing in front of the viewer. The live ring is the waveform, mirrored left and
    /// right so it closes without a seam. Every few frames it leaves a copy that swells outward and sinks back, so
    /// the sound ripples away from the centre, and a kick travels out as one heavy ring that lights the dotted
    /// bezel when it arrives. Ninety-six spectrum ticks (bass at the foot, treble at the crown) point in at a
    /// pulsing heart with treble motes. Colour follows how bright the music sounds. One mesh, one draw call.
    /// </summary>
    public sealed class CircularWaveHaloVisual : VisualBase
    {
        const int Half = 96;                    // wave samples from the crown to the foot
        const int RingPoints = Half * 2 + 1;
        const int Echoes = 8;
        const float EchoLife = 0.75f;
        const float EchoEvery = 0.115f;
        const float EchoReach = 0.5f;           // metres a copy travels outward
        const float KickReach = 0.64f;          // the heavy ring of a kick goes further, out to the bezel
        const float EchoDepth = 0.34f;          // and back
        const float BaseRadius = 0.45f;
        const int Ticks = 96;
        const int Motes = 30;
        const int Bezel = 72;
        const float BezelRadius = 1.02f;
        const int HeartPoints = 49;
        const float Turn = Mathf.PI * 2f;

        readonly float[] _raw = new float[Half + 1];
        readonly float[] _smooth = new float[Half + 1];
        readonly float[] _held = new float[Half + 1];   // eased in time, before it is levelled
        readonly float[] _wave = new float[Half + 1];
        readonly float[] _radius = new float[RingPoints];
        readonly float[] _sin = new float[RingPoints];
        readonly float[] _cos = new float[RingPoints];
        readonly Vector3[] _path = new Vector3[RingPoints];

        readonly float[] _echoRadius = new float[Echoes * RingPoints];
        readonly float[] _echoAge = new float[Echoes];
        readonly float[] _echoStrength = new float[Echoes];
        readonly float[] _echoHue = new float[Echoes];
        readonly bool[] _echoKick = new bool[Echoes];
        readonly bool[] _echoArrived = new bool[Echoes];

        readonly int[] _echo = new int[Echoes];
        readonly int[] _tick = new int[Ticks];
        readonly int[] _peak = new int[Ticks];
        readonly int[] _mote = new int[Motes];
        readonly int[] _bezel = new int[Bezel];

        RingLightMesh _light;
        Material _material;
        int _ring;
        int _companion;
        int _heart;
        int _heartGlow;
        int _heartStar;

        float _time;
        float _quiet;
        float _loud;
        float _treble;
        float _hue;
        float _swell;
        float _wavePeak;
        float _echoWait;
        float _orbit;
        float _bezelFlash;
        float _bezelHue;
        int _echoNext;

        public override string Name => "Circular Wave Halo";

        public override VisualFraming Framing => new VisualFraming(1.15f, 0f, 0f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _time = _quiet = _loud = _treble = _swell = _wavePeak = _orbit = _bezelFlash = _echoWait = 0f;
            _hue = _bezelHue = 0.4f;
            _echoNext = 0;
            System.Array.Clear(_wave, 0, _wave.Length);
            System.Array.Clear(_held, 0, _held.Length);
            for (int i = 0; i < Echoes; i++)
            {
                _echoAge[i] = EchoLife;
                _echoKick[i] = false;
                _echoArrived[i] = true;
            }
            for (int i = 0; i < RingPoints; i++)
            {
                // Clockwise from the crown.
                float angle = i / (float)(RingPoints - 1) * Turn;
                _sin[i] = Mathf.Sin(angle);
                _cos[i] = Mathf.Cos(angle);
            }

            _material = RingLightMesh.CreateMaterial(Context.BarMaterial, 10f, 0.34f);
            _light = new RingLightMesh();
            for (int i = 0; i < Echoes; i++) _echo[i] = _light.AddStrand(RingPoints);
            _companion = _light.AddStrand(RingPoints);
            _ring = _light.AddStrand(RingPoints);
            for (int i = 0; i < Ticks; i++) _tick[i] = _light.AddStrand(2);
            for (int i = 0; i < Ticks; i++) _peak[i] = _light.AddSpot();
            _heartGlow = _light.AddSpot();
            _heart = _light.AddStrand(HeartPoints);
            _heartStar = _light.AddSpot(true);
            for (int i = 0; i < Motes; i++) _mote[i] = _light.AddSpot(i % 4 == 0);
            for (int i = 0; i < Bezel; i++) _bezel[i] = _light.AddSpot();
            _light.Create(Root, "Wave Halo", _material, new Vector3(2.7f, 2.7f, 1f));
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_light == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;

            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _quiet = RingLightMesh.Follow(_quiet, silent ? 1f : 0f, dt, 0.7f, 0.15f);
            _loud = RingLightMesh.Follow(_loud, silent ? 0f : features.Loudness, dt, 0.05f, 0.3f);
            _treble = RingLightMesh.Follow(_treble, silent ? 0f : features.Treble, dt, 0.04f, 0.25f);
            _swell = RingLightMesh.Follow(_swell, bassHit, dt, 0.025f, 0.16f);
            float tone = silent ? 0.35f + 0.25f * Mathf.Sin(_time * 0.21f) : Mathf.Clamp01((features.Centroid - 0.3f) * 1.9f);
            _hue = RingLightMesh.Follow(_hue, tone, dt, 0.35f, 0.35f);
            _orbit = Mathf.Repeat(_orbit + dt * (0.35f + 1.2f * _treble), Turn);

            float scale = 1f + 0.2f * _swell + 0.015f * Mathf.Sin(_time * 1.3f) * _quiet;
            ShapeWave(features, dt);
            ShapeRing(features, scale);
            Echo(features, silent, dt);

            DrawLive(palette, bassHit, midHit);
            DrawEchoes(palette);
            DrawTicks(features, palette, scale);
            DrawHeart(palette, bassHit, trebleHit);
            DrawBezel(palette, dt);
            _light.Upload();

            // A slow sway, a few degrees, so the depth of the echoes can be seen.
            _light.Pose(Quaternion.Euler(4f * Mathf.Sin(_time * 0.23f), 8f * Mathf.Sin(_time * 0.17f), 0f));
        }

        protected override void OnTeardown()
        {
            _light?.Release();
            CreatureDraw.DestroyOwned(_material);
            _light = null;
            _material = null;
        }

        // Half a ring of waveform: smoothed along its length, levelled, and eased in time.
        void ShapeWave(AudioFeatures features, float dt)
        {
            float[] samples = features.Waveform;
            int last = samples.Length - 1;
            for (int h = 0; h <= Half; h++)
            {
                float x = h / (float)Half * last;
                int i = Mathf.Min((int)x, last);
                _raw[h] = Mathf.Lerp(samples[i], samples[Mathf.Min(i + 1, last)], x - i);
            }

            Smooth(_raw, _smooth);
            Smooth(_smooth, _raw);
            Smooth(_raw, _smooth);
            // A new window of sound arrives every frame and little of it carries over: following it closely makes the
            // ring boil, so it is eased over about a seventh of a second.
            float ease = 1f - Mathf.Exp(-dt * 7f);
            float peak = 0f;
            for (int h = 0; h <= Half; h++)
            {
                _held[h] += (_smooth[h] - _held[h]) * ease;
                peak = Mathf.Max(peak, Mathf.Abs(_held[h]));
            }

            // The level follows the peak quickly upward and slowly back down, so the ring never jumps in size.
            _wavePeak = RingLightMesh.Follow(_wavePeak, peak, dt, 0.12f, 2.4f);
            float gain = 1f / Mathf.Max(_wavePeak, 0.14f);
            for (int h = 0; h <= Half; h++) _wave[h] = Mathf.Clamp(_held[h] * gain, -1.3f, 1.3f);
        }

        static void Smooth(float[] from, float[] to)
        {
            for (int h = 0; h <= Half; h++)
            {
                float before = from[h > 0 ? h - 1 : 0];
                float after = from[h < Half ? h + 1 : Half];
                to[h] = 0.25f * before + 0.5f * from[h] + 0.25f * after;
            }
        }

        void ShapeRing(AudioFeatures features, float scale)
        {
            float amplitude = 0.045f + 0.11f * _loud;
            for (int i = 0; i < RingPoints; i++)
            {
                int h = i <= Half ? i : RingPoints - 1 - i;
                float s = h / (float)Half;              // 0 at the crown, 1 at the foot
                float music = amplitude * _wave[h] + 0.05f * RingLightMesh.BandAt(features, (1f - s) * RingLightMesh.UsefulSpectrum);
                float angle = i / (float)(RingPoints - 1) * Turn;
                float calm = 0.024f * Mathf.Sin(6f * angle + _time * 0.9f) + 0.018f * Mathf.Sin(3f * angle - _time * 0.6f);
                _radius[i] = BaseRadius * scale + Mathf.Lerp(music, calm, _quiet);
            }
        }

        // Takes a copy of the live ring now and then, and at once on a kick.
        void Echo(AudioFeatures features, bool silent, float dt)
        {
            for (int e = 0; e < Echoes; e++)
            {
                if (_echoAge[e] < EchoLife) _echoAge[e] += dt;
            }

            _echoWait -= dt;
            bool kick = features.Beat && !silent;
            if (!kick && _echoWait > 0f) return;

            _echoWait = silent ? 0.5f : EchoEvery;
            int slot = _echoNext;
            // A kick's ring is the story of the next moment: do not overwrite it while it still travels.
            for (int tries = 0; tries < Echoes && _echoKick[slot] && _echoAge[slot] < EchoLife * 0.9f; tries++)
            {
                slot = (slot + 1) % Echoes;
            }

            _echoNext = (slot + 1) % Echoes;
            System.Array.Copy(_radius, 0, _echoRadius, slot * RingPoints, RingPoints);
            _echoAge[slot] = 0f;
            _echoKick[slot] = kick;
            _echoArrived[slot] = false;
            _echoHue[slot] = _hue;
            _echoStrength[slot] = kick ? 0.85f + 0.5f * features.BeatStrength : silent ? 0.25f : 0.24f + 0.34f * _loud;
        }

        void DrawLive(Palette palette, float bassHit, float midHit)
        {
            Color main = RingLightMesh.Tint(palette, _hue, 0.45f);
            Color other = RingLightMesh.Tint(palette, Mathf.PingPong(_hue + 0.36f, 1f), 0.45f);
            for (int i = 0; i < RingPoints; i++) _path[i] = new Vector3(_sin[i] * _radius[i], _cos[i] * _radius[i], 0f);
            main.a = 0.95f + 0.4f * bassHit;
            float width = 0.024f + 0.014f * bassHit;
            for (int i = 0; i < RingPoints; i++)
            {
                _light.Strand(_ring, i, _path[i], RingLightMesh.Along(_path, 0, i, RingPoints, true), main, width);
            }

            // A finer companion that moves against the first and sits a little behind it.
            float centre = BaseRadius * (1f + 0.2f * _swell) - 0.028f;
            for (int i = 0; i < RingPoints; i++)
            {
                float r = centre - (_radius[i] - BaseRadius * (1f + 0.2f * _swell)) * 0.55f;
                _path[i] = new Vector3(_sin[i] * r, _cos[i] * r, 0.035f);
            }

            other.a = 0.5f + 0.2f * _loud + 0.45f * midHit;
            float fine = 0.01f + 0.007f * midHit;
            for (int i = 0; i < RingPoints; i++)
            {
                _light.Strand(_companion, i, _path[i], RingLightMesh.Along(_path, 0, i, RingPoints, true), other, fine);
            }
        }

        void DrawEchoes(Palette palette)
        {
            for (int e = 0; e < Echoes; e++)
            {
                float k = Mathf.Clamp01(_echoAge[e] / EchoLife);
                bool kick = _echoKick[e];
                float travel = (kick ? KickReach : EchoReach) * k * (2f - k);
                float fade = kick ? 1f - k * k : (1f - k) * (1f - k);
                float strength = k < 1f ? _echoStrength[e] * fade * Mathf.Clamp01(k * 9f) : 0f;
                float width = (kick ? 0.034f : 0.013f) * (1f - 0.35f * k);
                // Copies drift along the palette as they age, so the history reads as bands of colour.
                Color color = RingLightMesh.Tint(palette, Mathf.PingPong(_echoHue[e] + 0.42f * k, 1f), 0.45f);
                if (kick) color = Color.LerpUnclamped(color, Color.white, 0.18f);
                color.a = strength;
                if (strength <= 0f) width = 0f;

                int first = e * RingPoints;
                float depth = EchoDepth * k;
                for (int i = 0; i < RingPoints; i++)
                {
                    float r = _echoRadius[first + i] + travel;
                    _path[i] = new Vector3(_sin[i] * r, _cos[i] * r, depth);
                }

                for (int i = 0; i < RingPoints; i++)
                {
                    _light.Strand(_echo[e], i, _path[i], RingLightMesh.Along(_path, 0, i, RingPoints, true), color, width);
                }

                if (kick && !_echoArrived[e] && k > 0.74f && k < 1f)
                {
                    _echoArrived[e] = true;
                    _bezelFlash = Mathf.Max(_bezelFlash, Mathf.Min(1f, _echoStrength[e]));
                    _bezelHue = _echoHue[e];
                }
            }
        }

        // Forty-eight bands, mirrored, pointing inward, with a bead that holds each peak.
        void DrawTicks(AudioFeatures features, Palette palette, float scale)
        {
            float inner = (BaseRadius - 0.085f) * scale;
            for (int i = 0; i < Ticks; i++)
            {
                float turn = (i + 0.5f) / Ticks;
                float s = turn < 0.5f ? turn * 2f : 2f - turn * 2f;
                // The lowest two or three bands are nearly always quiet and would cut a notch at the foot.
                float at = Mathf.Lerp(0.06f, RingLightMesh.UsefulSpectrum, 1f - s);
                int band = Mathf.Clamp((int)(at * features.BandCount), 0, features.BandCount - 1);
                float calm = 0.13f + 0.1f * Mathf.Sin(s * 9f - _time * 1.4f);
                float tilt = 1f + 0.5f * (1f - s);      // the quiet top end gets a lift
                float level = Mathf.Lerp(Mathf.Clamp01(features.Bands[band] * tilt), calm, _quiet);
                float peak = Mathf.Lerp(Mathf.Clamp01(features.Peaks[band] * tilt), calm, _quiet);

                float angle = turn * Turn;
                var out2 = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                Vector3 from = out2 * inner;
                Vector3 to = out2 * (inner - 0.014f - 0.19f * level);
                Color color = RingLightMesh.Tint(palette, 1f - s);
                _light.Strand(_tick[i], 0, from, -out2, RingLightMesh.Fade(color, 0.32f + 0.4f * level), 0.0075f);
                _light.Strand(_tick[i], 1, to, -out2, RingLightMesh.Fade(color, 0.55f + 0.55f * level), 0.0075f);

                Vector3 bead = out2 * (inner - 0.03f - 0.19f * peak);
                _light.Spot(_peak[i], bead, RingLightMesh.Fade(Color.LerpUnclamped(color, Color.white, 0.3f), 0.32f + 0.4f * peak), 0.0085f);
            }
        }

        void DrawHeart(Palette palette, float bassHit, float trebleHit)
        {
            Color warm = RingLightMesh.Tint(palette, _hue, 0.45f);
            float radius = 0.045f + 0.045f * _swell + 0.006f * Mathf.Sin(_time * 1.7f) * _quiet;
            _light.Spot(_heartGlow, new Vector3(0f, 0f, 0.04f), RingLightMesh.Fade(warm, 0.2f + 0.45f * bassHit), 0.17f + 0.13f * _swell);
            for (int i = 0; i < HeartPoints; i++)
            {
                float angle = i / (float)(HeartPoints - 1) * Turn;
                _path[i] = new Vector3(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius, 0f);
            }

            Color ring = RingLightMesh.Fade(Color.LerpUnclamped(warm, Color.white, 0.2f), 0.7f + 0.4f * bassHit);
            for (int i = 0; i < HeartPoints; i++)
            {
                _light.Strand(_heart, i, _path[i], RingLightMesh.Along(_path, 0, i, HeartPoints, true), ring, 0.01f);
            }

            _light.Spot(_heartStar, Vector3.zero, RingLightMesh.Fade(Color.white, 0.35f + 0.5f * bassHit), 0.035f + 0.04f * _swell);

            Color spark = Color.LerpUnclamped(RingLightMesh.Tint(palette, 1f), Color.white, 0.25f);
            for (int i = 0; i < Motes; i++)
            {
                float seed = i * 0.618034f % 1f;
                float lane = 0.09f + 0.11f * (i * 0.754877f % 1f);
                float angle = seed * Turn + _orbit * (i % 2 == 0 ? 1f : -0.7f);
                float wink = 0.5f + 0.5f * Mathf.Sin(_time * (3f + 3f * seed) + i);
                wink *= wink;
                wink *= wink;
                float highs = Mathf.Min(1.2f, _treble + trebleHit);
                float lit = 0.3f + wink * (0.35f + highs);
                var at = new Vector3(Mathf.Sin(angle) * lane, Mathf.Cos(angle) * lane, 0.03f * Mathf.Sin(angle * 2f + i));
                _light.Spot(_mote[i], at, RingLightMesh.Fade(spark, lit), 0.011f + 0.016f * wink * highs);
            }
        }

        void DrawBezel(Palette palette, float dt)
        {
            _bezelFlash *= Mathf.Exp(-dt / 0.28f);
            Color idle = RingLightMesh.Tint(palette, _hue);
            Color hit = RingLightMesh.Tint(palette, _bezelHue);
            Color color = Color.LerpUnclamped(idle, hit, Mathf.Clamp01(_bezelFlash * 2f));
            for (int i = 0; i < Bezel; i++)
            {
                float angle = i / (float)Bezel * Turn;
                bool major = i % 6 == 0;
                float r = BezelRadius + 0.025f * _bezelFlash;
                var at = new Vector3(Mathf.Sin(angle) * r, Mathf.Cos(angle) * r, EchoDepth * 0.7f);
                // A slow glint walks round the bezel so the frame is alive even between kicks.
                float walk = Mathf.Max(0f, Mathf.Cos(angle - _time * 0.5f));
                walk *= walk;
                walk *= walk;
                walk *= walk;
                float lit = (major ? 0.45f : 0.28f) + 0.2f * walk + 0.75f * _bezelFlash;
                _light.Spot(_bezel[i], at, RingLightMesh.Fade(color, lit), (major ? 0.017f : 0.011f) + 0.012f * _bezelFlash);
            }
        }
    }
}
