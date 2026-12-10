using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A bridge of live waveform between two glowing portals. The strands are the real waveform, mirrored about
    /// mid-span and pinned to the hubs: a wide bass strand (low-passed), the voice (the waveform with its grain
    /// blurred off, so it reads as a few broad swells; while the window is a comb of fast teeth it is swapped for
    /// the window's loudness shaping a slow wave), and two fine treble threads (what the low-pass took out). A
    /// mirrored spectrum hangs under the deck with the bass at the towers and the whole range, treble included,
    /// moving. Each portal is a lit disc inside a turning spectrum ring. Each bass hit (at most 2.9 a second)
    /// swells both portals and fires a packet of light from each end; the two meet in the middle and burst in a
    /// flash and a ring. One draw call.
    /// </summary>
    public sealed class DualHubWaveBridgeVisual : VisualBase
    {
        const float Size = 1.2f;            // drawn this much larger than the numbers below say
        const float HalfSpan = 0.95f;
        const float DeckY = -0.37f;
        const float PacketSeconds = 0.34f;
        const float BurstSeconds = 0.55f;
        const float MinLaunchGap = 0.34f;   // packets, bursts and portal swells: at most 2.9 a second
        const float WaveSpan = 0.6f;       // the share of the waveform window one half of the bridge shows
        const int VoiceBlur = 5;            // binomial passes over the voice (about 1.2 samples of blur)
        const int BusyBlur = 4;             // passes over the running peak that stands in for a busy window
        const int BusyReach = 6;            // samples either side the running peak looks at
        const int BusyFrom = 11;            // direction changes in the shown window before it counts as busy ...
        const int BusyRange = 9;            // ... and this many more before it is smoothed for good
        const float SpectrumTop = 0.72f;    // the cables stop short of the top of the range, where music is empty
        const float HangerReach = 0.44f;    // the longest cable
        const float HubYaw = 34f * Mathf.Deg2Rad; // the portals turn this far toward the viewer
        const int WaveSamples = 128;
        const int StrandPoints = 129;
        const int DeckPoints = 33;
        const int RingPoints = 73;
        const int RingsPerHub = 4;
        const int Hangers = 48;
        const int Packets = 4;
        const int Bursts = 3;
        const int Sparks = 96;
        const int StreakPoints = 9;

        const int Voice = 0;
        const int Low = 1;
        const int ThreadFront = 2;
        const int ThreadBack = 3;
        const int Deck = 4;
        const int FirstRing = 5;
        const int FirstBurst = FirstRing + RingsPerHub * 2;
        const int FirstStreak = FirstBurst + Bursts;
        const int FirstHanger = FirstStreak + Bursts;
        const int Strands = FirstHanger + Hangers;

        const int HubGlow = 0;
        const int HubCore = HubGlow + 2;
        const int PacketGlow = HubCore + 2;
        const int BurstGlow = PacketGlow + Packets * 2;
        const int BurstCore = BurstGlow + Bursts;
        const int HangerTip = BurstCore + Bursts;
        const int HangerCap = HangerTip + Hangers;
        const int FirstSpark = HangerCap + Hangers;
        const int Sprites = FirstSpark + Sparks;

        readonly float[] _wave = new float[WaveSamples];
        readonly float[] _voice = new float[WaveSamples];
        readonly float[] _calm = new float[WaveSamples];
        readonly float[] _scratch = new float[WaveSamples];
        readonly float[] _ring = new float[RingPoints];
        readonly float[] _ringLag = new float[RingPoints];
        readonly float[] _low = new float[WaveSamples];
        readonly float[] _high = new float[WaveSamples];
        readonly float[] _window = new float[StrandPoints];
        readonly Color[] _ramp = new Color[WaveNeonTint.Stops];
        readonly float[] _packetAge = new float[Packets];
        readonly float[] _packetPower = new float[Packets];
        readonly float[] _packetAt = new float[Packets]; // mirrored position: 1 at the hubs, 0 at mid-span
        readonly float[] _burstAge = new float[Bursts];
        readonly float[] _burstPower = new float[Bursts];
        readonly Vector3[] _sparkAt = new Vector3[Sparks];
        readonly Vector3[] _sparkMove = new Vector3[Sparks];
        readonly float[] _sparkAge = new float[Sparks];
        readonly float[] _sparkLife = new float[Sparks];
        readonly float[] _sparkTone = new float[Sparks];

        WaveNeonMesh _mesh;
        Material _material;
        System.Random _random;
        int _nextSpark;
        float _time, _bass, _mid, _treble, _loud, _spin, _peak, _highPeak, _voiceGain, _idleWait, _energy;
        float _sinceLaunch, _hubHit, _busy;

        public override string Name => "Dual-Hub Wave Bridge";

        // A flat composition: it is turned to face the viewer, also when hung overhead. The flat-screen camera fits the
        // box that really holds the bridge (measured over four tracks, in the authored metres: rims 1.27 out, cables
        // 0.86 down, a kicked portal 0.45 up, the yawed rims 0.37 toward the viewer). The sphere also sets the phone-AR
        // distance and caps the flat camera, so it is kept just above what the box needs on a tall phone (1.68 m).
        public override VisualFraming Framing =>
            new VisualFraming(1.44f * Size, -0.2f * Size, 7f, StagePlacement.Panel, 1.34f * Size, 0.68f * Size, 0.4f * Size);

        protected override void OnBuild()
        {
            _time = _bass = _mid = _treble = _loud = _spin = _energy = 0f;
            _peak = 0.3f;
            _highPeak = 0.1f;
            _voiceGain = 1f;
            _idleWait = 1f;
            _sinceLaunch = 1f;
            _hubHit = _busy = 0f;
            _nextSpark = 0;
            _random = new System.Random(11);
            System.Array.Clear(_wave, 0, _wave.Length);
            System.Array.Clear(_voice, 0, _voice.Length);
            System.Array.Clear(_ringLag, 0, RingPoints);
            System.Array.Clear(_packetPower, 0, Packets);
            System.Array.Clear(_burstPower, 0, Bursts);
            System.Array.Clear(_sparkLife, 0, Sparks);
            for (int i = 0; i < StrandPoints; i++)
            {
                float u = i / (float)(StrandPoints - 1);
                _window[i] = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.7f);
            }

            _material = WaveNeonMesh.CreateMaterial(1f, 0.5f, 0.36f);
            if (_material == null) return;
            var strands = new int[Strands];
            strands[Voice] = strands[Low] = strands[ThreadFront] = strands[ThreadBack] = StrandPoints;
            strands[Deck] = DeckPoints;
            for (int i = FirstRing; i < FirstStreak; i++) strands[i] = RingPoints;
            for (int i = FirstStreak; i < FirstHanger; i++) strands[i] = StreakPoints;
            for (int i = FirstHanger; i < Strands; i++) strands[i] = 2;
            // The measured reach plus the strand widths: 1.34 out, 0.88 down, 0.47 up, 0.4 toward and away.
            var bounds = new Bounds(new Vector3(0f, -0.2f, 0f) * Size, new Vector3(2.68f, 1.38f, 0.8f) * Size);
            // One filled body per portal: a disc of light inside the turning dashes.
            _mesh = new WaveNeonMesh("Wave Bridge", Root, _material, bounds, strands, new[] { RingPoints, RingPoints }, Sprites);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_mesh == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;
            bool silent = features.Silent;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _bass = WaveNeonTint.Follow(_bass, silent ? 0f : features.Bass, dt, 0.04f, 0.2f);
            _mid = WaveNeonTint.Follow(_mid, silent ? 0f : features.Mid, dt, 0.06f, 0.25f);
            _treble = WaveNeonTint.Follow(_treble, silent ? 0f : features.Treble, dt, 0.04f, 0.2f);
            _loud = WaveNeonTint.Follow(_loud, silent ? 0f : features.Loudness, dt, 0.05f, 0.3f);
            // Builds and breakdowns: a slow trend (never faster than about a second), so it cannot flicker.
            _energy = WaveNeonTint.Follow(_energy, silent ? 0f : features.Energy, dt, 0.8f, 1.2f);
            // The six dashes of a hub ring advance spin / 6 radians a second: about 10 to 13 degrees a second at
            // typical mids and 24 at the very loudest. The wrap is where both uses of the angle repeat.
            _spin = Mathf.Repeat(_spin + dt * (0.35f + 1.4f * _mid + 0.8f * midHit), Mathf.PI * 4f);
            WaveNeonTint.Fill(palette, _ramp);

            UpdateWave(features, silent, dt);
            UpdatePackets(features, silent, dt);
            // The portals and the bass strand answer the rate-limited kick, not the raw onset envelope.
            float bassHit = _hubHit;
            DrawStrands(bassHit, trebleHit);
            DrawHangers(features, silent, trebleHit);
            DrawHubs(features, silent, bassHit, midHit, trebleHit, dt);
            DrawPackets();
            DrawBursts(dt);
            UpdateSparks(features, silent, dt);
            _mesh.Upload();
        }

        protected override void OnTeardown()
        {
            _mesh?.Release();
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        // The triggered waveform, eased between frames, split into its slow and fast parts. The voice is the wave
        // with its grain blurred off: the raw trace reverses direction every few pixels, which reads as noise.
        void UpdateWave(AudioFeatures features, bool silent, float dt)
        {
            float[] source = features.Waveform;
            float ease = 1f - Mathf.Exp(-dt * 22f);
            for (int i = 0; i < WaveSamples; i++)
            {
                float target = silent
                    ? 0.3f * Mathf.Sin(i * 0.1f - _time * 1.8f)
                    : source[i * source.Length / WaveSamples];
                _wave[i] += (target - _wave[i]) * ease;
            }

            Smooth(_wave, _scratch, 6);
            Smooth(_scratch, _low, 6);
            System.Array.Copy(_wave, _voice, WaveSamples);
            for (int pass = 0; pass < VoiceBlur; pass++) Blur(_voice);
            // The bridge draws the first WaveSpan of the window (and looks a little past it for depth).
            int shown = Mathf.CeilToInt((WaveSpan + 0.1f) * (WaveSamples - 1)) + 1;
            // Hats or a bright lead make the window a comb of fast teeth that reads as noise, not as a wave. The
            // busier it is, the more of a calm stand-in replaces it: the window's loudness (its running peak, which
            // still follows the music) shaping a slow travelling wave. The fine detail stays in the cyan threads.
            float busy = Mathf.Clamp01((Turns(_voice, shown) - BusyFrom) / (float)BusyRange);
            _busy += (busy - _busy) * (1f - Mathf.Exp(-dt * 5f));
            if (_busy > 0.005f)
            {
                for (int i = 0; i < WaveSamples; i++)
                {
                    float loud = 0f;
                    int to = Mathf.Min(WaveSamples - 1, i + BusyReach);
                    for (int j = Mathf.Max(0, i - BusyReach); j <= to; j++) loud = Mathf.Max(loud, Mathf.Abs(_voice[j]));
                    _calm[i] = loud;
                }

                for (int pass = 0; pass < BusyBlur; pass++) Blur(_calm);
                for (int i = 0; i < WaveSamples; i++)
                {
                    float stand = _calm[i] * 0.85f * Mathf.Sin(i * 0.115f - _time * 2.4f);
                    _voice[i] += (stand - _voice[i]) * _busy;
                }
            }

            // The gain follows what the bridge draws.
            float peak = 0f;
            float highPeak = 0f;
            for (int i = 0; i < WaveSamples; i++)
            {
                _high[i] = _wave[i] - _low[i];
                if (i <= shown) peak = Mathf.Max(peak, Mathf.Abs(_voice[i]));
                highPeak = Mathf.Max(highPeak, Mathf.Abs(_high[i]));
            }

            // A smoothed window is quieter than the comb it replaces, so the gain is let back up quickly then.
            _peak = Mathf.Max(peak, _peak - dt * (0.3f + 2.2f * _busy));
            _highPeak = Mathf.Max(highPeak, _highPeak - dt * 0.12f);
            _voiceGain = 1f / Mathf.Max(_peak, silent ? 0.75f : 0.12f);
        }

        void UpdatePackets(AudioFeatures features, bool silent, float dt)
        {
            _sinceLaunch += dt;
            _hubHit *= Mathf.Exp(-dt / 0.18f);
            if (!silent)
            {
                _idleWait = 1f;
                // The bass detector may fire every 0.32 s; packets, bursts and portal swells are held to 0.34 s,
                // so none of them can flash more than three times a second.
                if (features.Beat && _sinceLaunch >= MinLaunchGap)
                {
                    float strength = Mathf.Clamp01(features.BeatStrength);
                    Launch(0.6f + 0.4f * strength);
                    _hubHit = Mathf.Max(_hubHit, 0.55f + 0.45f * strength);
                }
            }
            else
            {
                _idleWait -= dt;
                if (_idleWait <= 0f)
                {
                    Launch(0.35f);
                    _hubHit = Mathf.Max(_hubHit, 0.3f);
                    _idleWait = 3.4f;
                }
            }

            for (int n = 0; n < Packets; n++)
            {
                if (_packetPower[n] <= 0f) continue;
                _packetAge[n] += dt;
                float k = _packetAge[n] / PacketSeconds;
                if (k >= 1f)
                {
                    Collide(_packetPower[n]);
                    _packetPower[n] = 0f;
                    continue;
                }

                _packetAt[n] = 1f - Mathf.Pow(k, 1.25f);
            }
        }

        void Launch(float power)
        {
            int slot = 0;
            for (int n = 0; n < Packets; n++)
            {
                if (_packetPower[n] <= 0f)
                {
                    slot = n;
                    break;
                }

                if (_packetAge[n] > _packetAge[slot]) slot = n;
            }

            _packetPower[slot] = power;
            _packetAge[slot] = 0f;
            _packetAt[slot] = 1f;
            _sinceLaunch = 0f;
        }

        // The two halves of a packet meet: a ring opens at mid-span and throws sparks.
        void Collide(float power)
        {
            int slot = 0;
            for (int n = 0; n < Bursts; n++)
            {
                if (_burstPower[n] <= 0f)
                {
                    slot = n;
                    break;
                }

                if (_burstAge[n] > _burstAge[slot]) slot = n;
            }

            _burstPower[slot] = power;
            _burstAge[slot] = 0f;
            int count = Mathf.RoundToInt(10f + 14f * power);
            for (int i = 0; i < count; i++)
            {
                float angle = Range(0f, Mathf.PI * 2f);
                var move = new Vector3(Range(-0.45f, 0.45f), Mathf.Sin(angle), Mathf.Cos(angle) * 0.6f) * Range(0.5f, 1.3f);
                Spark(Vector3.zero, move, Range(0.35f, 0.7f), Range(0.3f, 0.75f));
            }
        }

        void DrawStrands(float bassHit, float trebleHit)
        {
            float lift = Mathf.Clamp01((_energy - 0.25f) / 0.6f);   // 0 in a breakdown, 1 in a drop
            float amplitude = (0.2f + 0.08f * _loud) * (0.9f + 0.2f * lift);
            float highGain = 1f / Mathf.Max(_highPeak, 0.035f);
            float threadDepth = 0.025f + 0.06f * _treble + 0.045f * trebleHit;
            for (int i = 0; i < StrandPoints; i++)
            {
                float u = i / (float)(StrandPoints - 1);
                float x = (u * 2f - 1f) * HalfSpan;
                float m = Mathf.Abs(u * 2f - 1f);
                float window = _window[i];
                float boost = Boost(m);
                float along = Along(m);

                var voice = new Vector3(x,
                    Sample(_voice, along * WaveSpan) * _voiceGain * amplitude * window,
                    Sample(_voice, along * WaveSpan + 0.08f) * _voiceGain * 0.09f * window);
                Point(Voice, i, voice,
                    WaveNeonTint.Light(_ramp, Mathf.Lerp(0.62f, 0.3f, m), 0.95f + 0.45f * _loud + 1.4f * boost, 0.95f),
                    0.017f * (1f + 0.3f * _loud + 1.3f * boost));

                var low = new Vector3(x, Sample(_low, along * WaveSpan) * _voiceGain * (0.2f + 0.15f * _bass) * window, 0.06f * window);
                Point(Low, i, low,
                    WaveNeonTint.Light(_ramp, 0.06f, 0.4f + 0.5f * _bass + 0.45f * bassHit + boost, 0.6f),
                    0.048f * (1f + 0.35f * bassHit + 0.8f * boost) * (0.35f + 0.65f * window));

                float sway = (0.085f + 0.025f * Mathf.Sin(u * 7f + _time * 0.7f)) * window;
                Color thread = WaveNeonTint.Light(_ramp, 0.94f, 0.55f + 0.7f * _treble + 0.8f * trebleHit + boost, 0.9f);
                float front = Sample(_high, along) * highGain * threadDepth * window;
                float back = Sample(_high, 1f - along) * highGain * threadDepth * window;
                Point(ThreadFront, i, new Vector3(x, front + 0.07f * window, -sway), thread, 0.0055f);
                Point(ThreadBack, i, new Vector3(x, back - 0.07f * window, sway), thread, 0.0055f);
            }

            for (int i = 0; i < DeckPoints; i++)
            {
                float u = i / (float)(DeckPoints - 1);
                Point(Deck, i, new Vector3((u * 2f - 1f) * HalfSpan, DeckY, 0f),
                    WaveNeonTint.Light(_ramp, 0.4f, 0.3f + 0.2f * _loud + Boost(Mathf.Abs(u * 2f - 1f)), 0.8f), 0.0045f);
            }
        }

        // The spectrum as hangers under the deck, bass at both towers.
        void DrawHangers(AudioFeatures features, bool silent, float trebleHit)
        {
            int bands = features.BandCount;
            for (int h = 0; h < Hangers; h++)
            {
                float u = (h + 0.5f) / Hangers;
                float x = (u * 2f - 1f) * HalfSpan * 0.96f;
                float m = Mathf.Abs(u * 2f - 1f);
                float tone = 1f - m;
                float level, peak;
                if (silent)
                {
                    level = 0.14f + 0.1f * Mathf.Sin(m * 9f - _time * 1.5f);
                    peak = level;
                }
                else
                {
                    // Tower to mid-span runs from the lowest band to SpectrumTop, where the music still has energy.
                    float from = tone * SpectrumTop;
                    level = Tilted(VisualUtil.BandRange(features, from, from + 0.06f), tone);
                    peak = Tilted(features.Peaks[Mathf.Clamp(Mathf.RoundToInt((from + 0.03f) * (bands - 1)), 0, bands - 1)], tone);
                    // What lives above the cables' range (hats, air) lifts the middle ones on each treble hit.
                    level = Mathf.Max(level, 0.5f * trebleHit * tone * tone);
                    peak = Mathf.Max(peak, level);
                }

                float length = 0.018f + HangerReach * Mathf.Pow(level, 1.35f);
                float boost = Boost(m);
                float hue = 0.05f + 0.9f * tone;
                Color tip = WaveNeonTint.Light(_ramp, hue, 0.55f + level + 1.2f * boost, 0.95f);
                var top = new Vector3(x, DeckY, 0f);
                var end = new Vector3(x, DeckY - length, 0f);
                Point(FirstHanger + h, 0, top, WaveNeonTint.Light(_ramp, hue, 0.25f + 0.3f * level + boost, 0.8f), 0.0075f);
                Point(FirstHanger + h, 1, end, tip, 0.0075f * (1f + boost));
                Sprite(HangerTip + h, end, 0.017f + 0.016f * level + 0.012f * boost, tip);
                float cap = DeckY - 0.045f - HangerReach * Mathf.Pow(Mathf.Max(peak, level), 1.35f);
                Sprite(HangerCap + h, new Vector3(x, cap, 0f), 0.01f, WaveNeonTint.Light(_ramp, hue, 0.9f, 0.65f));
            }
        }

        // Two portals: a body of light, iris (bass), turning dashes (mids), a spectrum ring and a ticked rim.
        void DrawHubs(AudioFeatures features, bool silent, float bassHit, float midHit, float trebleHit, float dt)
        {
            float iris = 0.062f * (1f + 0.3f * _bass) * (1f + 0.8f * bassHit);
            float dashRadius = 0.15f * (1f + 0.35f * bassHit);
            float rimRadius = 0.34f * (1f + 0.3f * bassHit);
            float bodyRadius = 0.2f * (1f + 0.3f * bassHit);
            Color irisColor = WaveNeonTint.Light(_ramp, 0.1f, 1.2f + 0.8f * bassHit, 1f);
            Color bodyCentre = WaveNeonTint.Light(_ramp, 0.06f, 1f + 0.3f * bassHit, 1f);
            Color bodyEdge = WaveNeonTint.Light(_ramp, 0.3f, 0.7f + 0.4f * bassHit, 1f);

            // The spectrum around the ring, bass at the foot and treble at the crown. Both portals show the same
            // one, blurred so that single bands do not make it ragged.
            for (int k = 0; k < RingPoints; k++)
            {
                float phi = k / (float)(RingPoints - 1) * Mathf.PI * 2f;
                float tone = RingTone(phi);
                _ring[k] = silent
                    ? 0.2f + 0.12f * Mathf.Sin(phi * 5f + _time * 1.2f)
                    : Tilted(VisualUtil.BandRange(features, tone * SpectrumTop, tone * SpectrumTop + 0.1f), tone);
            }

            BlurClosed(_ring);
            BlurClosed(_ring);
            // The right portal trails the left a little, so the two are not stamped copies of each other.
            float follow = 1f - Mathf.Exp(-dt * 9f);
            for (int k = 0; k < RingPoints; k++) _ringLag[k] += (_ring[k] - _ringLag[k]) * follow;

            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1f : 1f;
                var hub = new Vector3(s * HalfSpan, 0f, 0f);
                // The ring plane faces along the bridge, turned toward the viewer.
                var across = new Vector3(-Mathf.Sin(HubYaw), 0f, s * Mathf.Cos(HubYaw));
                int first = FirstRing + side * RingsPerHub;
                for (int k = 0; k < RingPoints; k++)
                {
                    float phi = k / (float)(RingPoints - 1) * Mathf.PI * 2f;
                    Vector3 spoke = Vector3.up * Mathf.Cos(phi) + across * Mathf.Sin(phi);
                    // The body is a disc that glows from the middle and fades out toward its edge (the band's bright
                    // hem is the middle point, its transparent side the edge).
                    Rung(side, k, hub + spoke * bodyRadius, hub, bodyEdge, bodyCentre);
                    Point(first, k, hub + new Vector3(-s * 0.035f, 0f, 0f) + spoke * iris, irisColor, 0.012f);

                    float dash = Mathf.Clamp01(0.5f + 1.7f * Mathf.Sin(phi * 6f + _spin));
                    Point(first + 1, k, hub + spoke * dashRadius,
                        WaveNeonTint.Light(_ramp, 0.5f, (0.25f + 0.75f * dash) * (0.8f + 0.6f * _mid + 1.1f * midHit), 0.95f),
                        0.0045f + 0.0045f * dash);

                    float tone = RingTone(phi);
                    float level = side == 0 ? _ring[k] : _ringLag[k];
                    float spectrum = 0.215f * (1f + 0.28f * bassHit) + 0.075f * level;
                    Point(first + 2, k, hub + new Vector3(s * 0.035f, 0f, 0f) + spoke * spectrum,
                        WaveNeonTint.Light(_ramp, 0.05f + 0.9f * tone, 0.6f + 0.9f * level + 0.9f * trebleHit * tone, 0.95f), 0.0065f);

                    float tick = Mathf.Clamp01(0.5f + 2f * Mathf.Sin(phi * 18f - _spin * 0.5f));
                    Point(first + 3, k, hub + new Vector3(s * 0.08f, 0f, 0f) + spoke * rimRadius,
                        WaveNeonTint.Light(_ramp, 0.75f, 0.2f + 0.45f * tick, 0.85f), 0.004f);
                }

                Sprite(HubGlow + side, hub, 0.2f * (1f + 0.6f * bassHit),
                    WaveNeonTint.Light(_ramp, 0.2f, 0.5f + 0.4f * bassHit, 0.55f));
                Sprite(HubCore + side, hub, 0.055f * (1f + 0.6f * bassHit), WaveNeonTint.Light(_ramp, 0.08f, 1.8f, 1f));
            }
        }

        // 1 at the crown of a ring (phi 0), 0 at its foot.
        static float RingTone(float phi)
        {
            float fromTop = phi <= Mathf.PI ? phi : Mathf.PI * 2f - phi;
            return Mathf.Clamp01(1f - fromTop / Mathf.PI);
        }

        // The heads of the travelling packets, riding the voice strand.
        void DrawPackets()
        {
            float lift = Mathf.Clamp01((_energy - 0.25f) / 0.6f);
            float amplitude = (0.2f + 0.08f * _loud) * (0.9f + 0.2f * lift);
            for (int n = 0; n < Packets; n++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int sprite = PacketGlow + n * 2 + side;
                    if (_packetPower[n] <= 0f)
                    {
                        _mesh.HideSprite(sprite);
                        continue;
                    }

                    float m = _packetAt[n];
                    float window = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(m * Mathf.PI * 0.5f)), 0.7f);
                    float along = Along(m) * WaveSpan;
                    // The same point of the voice strand that DrawStrands places at this distance from mid-span.
                    float y = Sample(_voice, along) * _voiceGain * amplitude * window;
                    float z = Sample(_voice, along + 0.08f) * _voiceGain * 0.09f * window;
                    float x = (side == 0 ? -m : m) * HalfSpan;
                    Sprite(sprite, new Vector3(x, y, z), 0.13f * (0.6f + 0.4f * _packetPower[n]),
                        WaveNeonTint.Light(_ramp, 0.35f, 1.8f, _packetPower[n]));
                }
            }
        }

        void DrawBursts(float dt)
        {
            for (int n = 0; n < Bursts; n++)
            {
                if (_burstPower[n] > 0f)
                {
                    _burstAge[n] += dt;
                    if (_burstAge[n] >= BurstSeconds) _burstPower[n] = 0f;
                }

                if (_burstPower[n] <= 0f)
                {
                    _mesh.HideStrand(FirstBurst + n);
                    _mesh.HideStrand(FirstStreak + n);
                    _mesh.HideSprite(BurstGlow + n);
                    _mesh.HideSprite(BurstCore + n);
                    continue;
                }

                float k = _burstAge[n] / BurstSeconds;
                float life = 1f - k;
                float power = _burstPower[n];
                float radius = 0.045f + 0.42f * (1f - Mathf.Exp(-_burstAge[n] * 7f));
                float fade = power * life * life;            // the ring
                float flash = power * life * life * life;    // the flash and the streak go out faster
                // The same hot pink as the packets that made it.
                Color ring = WaveNeonTint.Light(_ramp, 0.36f, 1.3f, fade);
                for (int j = 0; j < RingPoints; j++)
                {
                    float phi = j / (float)(RingPoints - 1) * Mathf.PI * 2f;
                    float c = Mathf.Cos(phi) * radius;
                    Point(FirstBurst + n, j, new Vector3(c * 0.8f, Mathf.Sin(phi) * radius, c * 0.4f), ring, 0.007f + 0.017f * life);
                }

                // A flash where the two halves meet, and a streak of light along the bridge.
                Sprite(BurstGlow + n, Vector3.zero, 0.14f + 0.2f * life, WaveNeonTint.Light(_ramp, 0.3f, 2f, flash * 0.9f));
                Sprite(BurstCore + n, Vector3.zero, 0.05f + 0.06f * life, WaveNeonTint.Light(_ramp, 0.12f, 2.2f, flash));
                float reach = 0.18f + 0.5f * (1f - Mathf.Exp(-_burstAge[n] * 9f));
                for (int j = 0; j < StreakPoints; j++)
                {
                    float v = j / (float)(StreakPoints - 1) * 2f - 1f;
                    float window = 1f - v * v;
                    Point(FirstStreak + n, j, new Vector3(v * reach, 0f, 0f), WaveNeonTint.Light(_ramp, 0.3f, 1.8f, flash * window),
                        0.004f + 0.01f * life * window);
                }
            }
        }

        void UpdateSparks(AudioFeatures features, bool silent, float dt)
        {
            if (!silent && features.TrebleBeat)
            {
                // Treble glints lift off the fine threads.
                for (int i = 0; i < 9; i++)
                {
                    float x = Range(-0.9f, 0.9f) * HalfSpan;
                    var at = new Vector3(x, Range(-0.1f, 0.1f), Range(-0.1f, 0.1f));
                    Spark(at, new Vector3(0f, Range(-0.25f, 0.35f), Range(-0.08f, 0.08f)), Range(0.3f, 0.6f), Range(0.8f, 1f));
                }
            }

            float drag = Mathf.Exp(-dt * 3f);
            for (int i = 0; i < Sparks; i++)
            {
                float left = 0f;
                if (_sparkLife[i] > 0f)
                {
                    _sparkAge[i] += dt;
                    left = 1f - _sparkAge[i] / _sparkLife[i];
                }

                if (left <= 0f)
                {
                    _sparkLife[i] = 0f;
                    _mesh.HideSprite(FirstSpark + i);
                    continue;
                }

                _sparkAt[i] += _sparkMove[i] * dt;
                _sparkMove[i] *= drag;
                Sprite(FirstSpark + i, _sparkAt[i], 0.016f + 0.018f * left, WaveNeonTint.Light(_ramp, _sparkTone[i], 1.7f, left));
            }
        }

        void Spark(Vector3 at, Vector3 move, float life, float tone)
        {
            int i = _nextSpark;
            _nextSpark = (_nextSpark + 1) % Sparks;
            _sparkAt[i] = at;
            _sparkMove[i] = move;
            _sparkAge[i] = 0f;
            _sparkLife[i] = life;
            _sparkTone[i] = tone;
        }

        // Light carried by the packets at mirrored position m.
        float Boost(float m)
        {
            float sum = 0f;
            for (int n = 0; n < Packets; n++)
            {
                if (_packetPower[n] <= 0f) continue;
                float d = (m - _packetAt[n]) / 0.11f;
                if (d * d < 6f) sum += _packetPower[n] * Mathf.Exp(-d * d);
            }

            return sum;
        }

        float Range(float min, float max) => min + (max - min) * (float)_random.NextDouble();

        // Everything is authored at one metre scale and drawn Size times larger, so the bridge fills more of a
        // headset wearer's view without a single number below changing.
        void Point(int strand, int i, Vector3 position, Color color, float halfWidth) =>
            _mesh.Point(strand, i, position * Size, color, halfWidth * Size);

        void Sprite(int index, Vector3 centre, float radius, Color color) =>
            _mesh.Sprite(index, centre * Size, radius * Size, color);

        void Rung(int band, int i, Vector3 inner, Vector3 outer, Color innerColor, Color outerColor) =>
            _mesh.Rung(band, i, inner * Size, outer * Size, innerColor, outerColor);

        // Music is quieter at the top: lift it there (gently, the cables no longer reach the empty top octaves).
        static float Tilted(float level, float tone) => Mathf.Clamp01(level * (1f + 0.6f * tone * tone));

        static float Sample(float[] values, float t)
        {
            float f = Mathf.Clamp01(t) * (values.Length - 1);
            int i = (int)f;
            if (i >= values.Length - 1) return values[values.Length - 1];
            return values[i] + (values[i + 1] - values[i]) * (f - i);
        }

        // Where on the waveform (0..1) a point at distance m (0 at mid-span, 1 at a hub) reads it. The two halves
        // mirror each other, so the plain distance would fold the strand into a sharp crease at mid-span; this
        // rounds the fold off over the middle few centimetres and still runs from 0 to 1.
        static float Along(float m)
        {
            const float Soft = 0.06f;
            return (Mathf.Sqrt(m * m + Soft * Soft) - Soft) / (Mathf.Sqrt(1f + Soft * Soft) - Soft);
        }

        // One binomial blur pass (1 2 1) in place, the ends held.
        static void Blur(float[] values)
        {
            int last = values.Length - 1;
            float before = values[0];
            for (int i = 0; i <= last; i++)
            {
                float here = values[i];
                values[i] = 0.25f * before + 0.5f * here + 0.25f * values[i < last ? i + 1 : last];
                before = here;
            }
        }

        // How many times the first count samples change direction by more than a sixteenth of their range.
        static int Turns(float[] values, int count)
        {
            float low = values[0];
            float high = values[0];
            for (int i = 1; i < count; i++)
            {
                low = Mathf.Min(low, values[i]);
                high = Mathf.Max(high, values[i]);
            }

            float step = (high - low) * 0.0625f;
            int turns = 0;
            int direction = 0;
            float extreme = values[0];
            for (int i = 1; i < count; i++)
            {
                float v = values[i];
                if (direction >= 0 && v < extreme - step)
                {
                    if (direction > 0) turns++;
                    direction = -1;
                    extreme = v;
                }
                else if (direction <= 0 && v > extreme + step)
                {
                    if (direction < 0) turns++;
                    direction = 1;
                    extreme = v;
                }
                else if (direction >= 0) extreme = Mathf.Max(extreme, v);
                else extreme = Mathf.Min(extreme, v);
            }

            return turns;
        }

        // One (1 2 1) pass around a closed ring whose last point repeats the first.
        static void BlurClosed(float[] values)
        {
            int n = values.Length - 1;
            float first = values[0];
            float before = values[n - 1];
            for (int i = 0; i < n; i++)
            {
                float here = values[i];
                float after = i < n - 1 ? values[i + 1] : first;
                values[i] = 0.25f * before + 0.5f * here + 0.25f * after;
                before = here;
            }

            values[n] = values[0];
        }

        static void Smooth(float[] from, float[] to, int radius)
        {
            for (int i = 0; i < from.Length; i++)
            {
                float sum = 0f;
                for (int d = -radius; d <= radius; d++) sum += Extended(from, i + d);
                to[i] = sum / (2 * radius + 1);
            }
        }

        // Past either end the line carries on with the slope it had there, so a steady wave does not leave a
        // false fast residue at the ends (clamping would, and it would also set the gain of the fine threads).
        static float Extended(float[] values, int j)
        {
            int last = values.Length - 1;
            if (j < 0) return 2f * values[0] - values[Mathf.Min(-j, last)];
            if (j > last) return 2f * values[last] - values[Mathf.Max(2 * last - j, 0)];
            return values[j];
        }
    }
}
