using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A round landscape of light. A spire of light stands in the middle and climbs with the bass; each kick lifts
    /// the whole surface, flares a needle of light over the spire and sends a glowing ring over the terrain, and
    /// mid hits send narrower, faster ones; the bass of the last second rolls out underneath as swell; the
    /// spectrum raises a ring of mountains at the rim (bass at the far side, mirrored round to the highs in
    /// front) and treble sparks the rim and the motes above. One static mesh shaped by XrMusicViz/RippleTerrain:
    /// one draw call.
    /// </summary>
    public sealed class RippleTerrainVisual : VisualBase
    {
        const float Radius = 1.2f;
        const float MountainHeight = 0.44f;
        const int Rings = 22;
        const int Segments = 144;      // the shader steps 1/144 of a turn to find a ring's direction
        const int Spokes = 24;
        const int SpokePoints = 36;
        const int SkinRows = 40;
        const int Motes = 160;
        const int Ripples = 12;
        const int WaveSegments = 96;   // the shader steps 1/96 of a turn along a wave ring
        const int BeamPoints = 5;
        const int MountainStops = 24;
        const int SwellBins = 32;
        const int SwellSamples = 84;   // 1.4 s at 60 a second, more than the swell needs to reach the rim
        const float SwellRate = 60f;
        const float SwellSpeed = 0.95f;
        const int Stops = 8;

        static readonly int RippleId = Shader.PropertyToID("_RtRipple");
        static readonly int MountainId = Shader.PropertyToID("_RtMountain");
        static readonly int SwellId = Shader.PropertyToID("_RtSwell");
        static readonly int RampId = Shader.PropertyToID("_RtRamp");
        static readonly int WaveId = Shader.PropertyToID("_RtWave");
        static readonly int ToneId = Shader.PropertyToID("_RtTone");
        static readonly int SizeId = Shader.PropertyToID("_RtSize");
        static readonly int MoodId = Shader.PropertyToID("_RtMood");

        readonly Vector4[] _ripple = new Vector4[Ripples];
        readonly Vector4[] _mountain = new Vector4[MountainStops];
        readonly Vector4[] _swell = new Vector4[SwellBins];
        readonly Vector4[] _ramp = new Vector4[Stops];
        readonly float[] _rippleRadius = new float[Ripples];
        readonly float[] _rippleHeight = new float[Ripples];
        readonly float[] _rippleWidth = new float[Ripples];
        readonly float[] _rippleSpeed = new float[Ripples];
        readonly float[] _rippleKind = new float[Ripples];
        readonly bool[] _rippleLive = new bool[Ripples];
        readonly float[] _level = new float[MountainStops];
        readonly float[] _past = new float[SwellSamples];

        Mesh _mesh;
        Material _material;
        int _head;
        float _time, _clock, _bass, _treble, _energy, _swellNow, _idleWait, _midWait, _idlePhase, _moteClock;

        public override string Name => "Ripple Terrain";

        public override VisualFraming Framing => new VisualFraming(1.16f, 0.12f, -30f, StagePlacement.Ground);

        protected override void OnBuild()
        {
            _head = 0;
            _time = _clock = _bass = _treble = _energy = _swellNow = _midWait = _idlePhase = _moteClock = 0f;
            _idleWait = 0.4f;
            System.Array.Clear(_rippleLive, 0, Ripples);
            System.Array.Clear(_rippleRadius, 0, Ripples);
            System.Array.Clear(_rippleKind, 0, Ripples);
            System.Array.Clear(_level, 0, MountainStops);
            System.Array.Clear(_past, 0, SwellSamples);

            Shader shader = Shader.Find("XrMusicViz/RippleTerrain");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/RippleTerrain is missing.");
                return;
            }

            _material = new Material(shader) { name = "Ripple Terrain" };
            _mesh = BuildMesh();
            var go = new GameObject("Ripple Terrain");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _time += dt;
            bool silent = features.Silent;
            float bassHit = silent ? 0f : features.BassHit;
            float midHit = silent ? 0f : features.MidHit;
            float trebleHit = silent ? 0f : features.TrebleHit;
            _bass = WaveNeonTint.Follow(_bass, silent ? 0f : features.Bass, dt, 0.04f, 0.22f);
            _treble = WaveNeonTint.Follow(_treble, silent ? 0f : features.Treble, dt, 0.04f, 0.2f);
            _energy = WaveNeonTint.Follow(_energy, silent ? 0f : features.Energy, dt, 0.6f, 1.2f);
            _idlePhase = Mathf.Repeat(_idlePhase + dt * 1.6f, Mathf.PI * 2f);
            _moteClock += dt * (0.12f + 0.45f * _treble);

            Spawn(features, silent, dt);
            MoveRipples(dt);
            RaiseMountains(features, silent, dt);
            RollSwell(bassHit, dt);
            for (int i = 0; i < Stops; i++)
            {
                _ramp[i] = CreatureDraw.ToVertex(WaveNeonTint.Lift(palette.Sample(i / (float)(Stops - 1))));
            }

            _material.SetVectorArray(RippleId, _ripple);
            _material.SetVectorArray(MountainId, _mountain);
            _material.SetVectorArray(SwellId, _swell);
            _material.SetVectorArray(RampId, _ramp);

            // The spire climbs with the bass and snaps up on each kick; the whole surface lifts with it and a
            // needle of light shoots up from its tip. In silence both only breathe.
            float spire = silent ? 0.075f + 0.02f * Mathf.Sin(_time * 1.2f) : 0.09f + 0.2f * _bass + 0.26f * bassHit;
            float lift = silent ? 0f : 0.07f * bassHit + 0.025f * _bass;
            float beam = silent ? 0.09f : 0.14f + 0.12f * _bass + 0.5f * bassHit;
            _material.SetVector(WaveId, new Vector4(_idlePhase, spire, silent ? 0.016f : 0.006f, _moteClock));
            _material.SetVector(ToneId, new Vector4(bassHit, midHit, trebleHit, _treble));
            _material.SetVector(SizeId, new Vector4(Radius, MountainHeight, 0.95f + 0.2f * Mathf.Clamp01(_energy), 0f));
            _material.SetVector(MoodId, new Vector4(lift, beam, 0f, 0f));
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        void Spawn(AudioFeatures features, bool silent, float dt)
        {
            _midWait -= dt;
            if (!silent)
            {
                _idleWait = 1.2f;
                if (features.Beat) Launch(0.17f * (0.65f + 0.35f * Mathf.Clamp01(features.BeatStrength)), 0.075f, 1.3f, 0f);
                if (features.MidBeat && _midWait <= 0f)
                {
                    Launch(0.06f, 0.045f, 1.9f, 1f);
                    _midWait = 0.22f;
                }

                return;
            }

            // In silence a slow, low ripple leaves the middle now and then.
            _idleWait -= dt;
            if (_idleWait > 0f) return;
            Launch(0.06f, 0.11f, 0.7f, 0f);
            _idleWait = 2.8f;
        }

        void Launch(float height, float width, float speed, float kind)
        {
            int slot = 0;
            for (int n = 0; n < Ripples; n++)
            {
                if (!_rippleLive[n])
                {
                    slot = n;
                    break;
                }

                if (_rippleRadius[n] > _rippleRadius[slot]) slot = n;
            }

            _rippleLive[slot] = true;
            _rippleRadius[slot] = 0.05f;
            _rippleHeight[slot] = height;
            _rippleWidth[slot] = width;
            _rippleSpeed[slot] = speed;
            _rippleKind[slot] = kind;
        }

        void MoveRipples(float dt)
        {
            for (int n = 0; n < Ripples; n++)
            {
                float height = 0f;
                float width = 0.05f;
                if (_rippleLive[n])
                {
                    _rippleRadius[n] += _rippleSpeed[n] * dt;
                    float r = _rippleRadius[n];
                    if (r > Radius * 1.12f) _rippleLive[n] = false;
                    else
                    {
                        // It grows as it leaves the spire (so it never stacks into a drum), widens as it goes and
                        // dies at the rim.
                        height = _rippleHeight[n] * WaveNeonTint.Ease(0.05f, 0.4f, r) *
                                 (1f - WaveNeonTint.Ease(Radius * 0.82f, Radius * 1.1f, r));
                        width = _rippleWidth[n] * (1f + 0.45f * r / Radius);
                    }
                }

                _ripple[n] = new Vector4(_rippleRadius[n], height, width, _rippleKind[n]);
            }
        }

        void RaiseMountains(AudioFeatures features, bool silent, float dt)
        {
            for (int k = 0; k < MountainStops; k++)
            {
                float u = k / (float)(MountainStops - 1);
                float target;
                if (silent)
                {
                    target = 0.22f + 0.16f * Mathf.Sin(k * 0.55f - _time * 0.6f);
                }
                else
                {
                    // Music is quieter at the top, so the near side is lifted to keep it alive.
                    float level = VisualUtil.BandRange(features, u * 0.92f, u * 0.92f + 0.08f);
                    target = Mathf.Clamp01(level * (1f + 2.2f * u * u));
                }

                _level[k] = WaveNeonTint.Follow(_level[k], target, dt, 0.04f, 0.3f);
                _mountain[k] = new Vector4(_level[k], 0f, 0f, 0f);
            }
        }

        // The bass level over the last second, laid out from the middle (now) to the rim.
        void RollSwell(float bassHit, float dt)
        {
            _swellNow = WaveNeonTint.Follow(_swellNow, 0.07f * _bass + 0.1f * bassHit, dt, 0.02f, 0.1f);
            _clock += dt;
            while (_clock >= 1f / SwellRate)
            {
                _clock -= 1f / SwellRate;
                _head = (_head + 1) % SwellSamples;
                _past[_head] = _swellNow;
            }

            for (int b = 0; b < SwellBins; b++)
            {
                float delay = b / (float)(SwellBins - 1) * Radius / SwellSpeed;
                float back = (delay - _clock) * SwellRate;
                float value = _swellNow;
                if (back > 0f)
                {
                    int whole = Mathf.Min((int)back, SwellSamples - 2);
                    float newer = _past[(_head - whole + SwellSamples) % SwellSamples];
                    float older = _past[(_head - whole - 1 + SwellSamples) % SwellSamples];
                    value = newer + (older - newer) * Mathf.Clamp01(back - whole);
                }

                _swell[b] = new Vector4(value, 0f, 0f, 0f);
            }
        }

        // Every fifth ring is a glowing major (the one on the crest of the mountains included); the outer edge is in between.
        static float RingWeight(int ring) => ring == Rings - 1 ? 0.5f : (ring == 4 || ring == 9 || ring == 14 || ring == 19) ? 1f : 0f;

        static Mesh BuildMesh()
        {
            int count = SkinRows * (Segments + 1) + Rings * (Segments + 1) * 2 + Spokes * SpokePoints * 2 + (Motes + 1) * 4 +
                        Ripples * (WaveSegments + 1) * 2 + BeamPoints * 2;
            int quads = (SkinRows - 1) * Segments + Rings * Segments + Spokes * (SpokePoints - 1) + Motes + 1 +
                        Ripples * WaveSegments + (BeamPoints - 1);
            var positions = new Vector3[count];
            var data = new Vector4[count];
            var triangles = new int[quads * 6];
            int v = 0;
            int t = 0;

            // The skin: a polar grid, finer near the middle where the spire is.
            for (int row = 0; row < SkinRows; row++)
            {
                float q = Mathf.Pow(row / (float)(SkinRows - 1), 1.5f);
                for (int s = 0; s <= Segments; s++, v++)
                {
                    positions[v] = new Vector3(q, s / (float)Segments, 2f);
                    if (row == 0 || s == 0) continue;
                    int below = v - (Segments + 1);
                    Quad(triangles, ref t, below - 1, below, v - 1, v);
                }
            }

            // Contour rings, a little closer together near the middle.
            for (int ring = 0; ring < Rings; ring++)
            {
                float q = 0.025f + 0.975f * Mathf.Pow(ring / (float)(Rings - 1), 1.2f);
                float weight = RingWeight(ring);
                for (int s = 0; s <= Segments; s++, v += 2)
                {
                    for (int e = 0; e < 2; e++)
                    {
                        positions[v + e] = new Vector3(q, s / (float)Segments, 0f);
                        data[v + e] = new Vector4(e * 2 - 1, 0f, weight, 0f);
                    }

                    if (s > 0) Quad(triangles, ref t, v - 2, v - 1, v, v + 1);
                }
            }

            // Spokes; every other one starts further out so the middle stays clear.
            for (int spoke = 0; spoke < Spokes; spoke++)
            {
                float start = spoke % 2 == 0 ? 0.18f : 0.44f;
                for (int p = 0; p < SpokePoints; p++, v += 2)
                {
                    float q = Mathf.Lerp(start, 1f, p / (float)(SpokePoints - 1));
                    for (int e = 0; e < 2; e++)
                    {
                        positions[v + e] = new Vector3(q, spoke / (float)Spokes, 1f);
                        data[v + e] = new Vector4(e * 2 - 1, start, 0f, 0f);
                    }

                    if (p > 0) Quad(triangles, ref t, v - 2, v - 1, v, v + 1);
                }
            }

            // Motes, spread evenly over the disc, and the glow on the tip of the spire.
            var random = new System.Random(5);
            for (int m = 0; m <= Motes; m++, v += 4)
            {
                bool core = m == Motes;
                float q = core ? 0f : 0.06f + 0.9f * Mathf.Sqrt((float)random.NextDouble());
                float turn = core ? 0.5f : (float)random.NextDouble();
                float seed = (float)random.NextDouble();
                float phase = (float)random.NextDouble();
                for (int c = 0; c < 4; c++)
                {
                    positions[v + c] = new Vector3(q, turn, core ? 4f : 3f);
                    data[v + c] = new Vector4((c & 1) * 2 - 1, (c >> 1) * 2 - 1, seed, phase);
                }

                Quad(triangles, ref t, v, v + 1, v + 2, v + 3);
            }

            // One ring of light per ripple slot; the shader puts it on the crest and hides it when the slot is dead.
            for (int n = 0; n < Ripples; n++)
            {
                for (int s = 0; s <= WaveSegments; s++, v += 2)
                {
                    for (int e = 0; e < 2; e++)
                    {
                        positions[v + e] = new Vector3(n, s / (float)WaveSegments, 5f);
                        data[v + e] = new Vector4(e * 2 - 1, 0f, 0f, 0f);
                    }

                    if (s > 0) Quad(triangles, ref t, v - 2, v - 1, v, v + 1);
                }
            }

            // The needle of light over the spire.
            for (int p = 0; p < BeamPoints; p++, v += 2)
            {
                for (int e = 0; e < 2; e++)
                {
                    positions[v + e] = new Vector3(p / (float)(BeamPoints - 1), 0f, 6f);
                    data[v + e] = new Vector4(e * 2 - 1, 0f, 0f, 0f);
                }

                if (p > 0) Quad(triangles, ref t, v - 2, v - 1, v, v + 1);
            }

            var mesh = new Mesh { name = "Ripple Terrain" };
            mesh.vertices = positions;
            mesh.SetUVs(0, data);
            mesh.triangles = triangles;
            // The shader moves everything, so the mesh's own bounds mean nothing; this box holds all it can
            // reach: the peaks (0.45 m, 0.65 m on a kick), the swell and a crest riding on them (0.3 m), and the
            // motes that lift off them (0.3 m more), with the rim 1.2 m out. The needle over the spire may
            // poke out of the top for a moment.
            mesh.bounds = new Bounds(new Vector3(0f, 0.4f, 0f), new Vector3(2.5f, 1.3f, 2.5f));
            return mesh;
        }

        static void Quad(int[] triangles, ref int t, int a, int b, int c, int d)
        {
            triangles[t++] = a;
            triangles[t++] = c;
            triangles[t++] = b;
            triangles[t++] = b;
            triangles[t++] = c;
            triangles[t++] = d;
        }
    }
}
