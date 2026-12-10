using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A gate of concentric rings receding into the dark, facing the viewer, lit from within. The front rings
    /// are the bass and the innermost the treble: each one thickens, brightens and crystallises from a circle
    /// into a star polygon with its own band. The three groups of six turn as stacks, each ring a fixed twist
    /// from the last, so the gate reads as a spiral and never tangles; every kick snaps the bass hexagons
    /// crisp, steps the stack round and sends a wave of light inward that blooms in the heart of the portal.
    /// A faint wash of colour fills the tunnel behind the rings. Nothing travels toward the viewer.
    /// One mesh, one draw call: the shader shapes it from a few numbers per ring.
    /// </summary>
    public sealed class PortalRingsVisual : VisualBase
    {
        const int RingCount = 18; // XrPortalRings.shader declares the same
        const int Segments = 144; // a multiple of 12, 18 and 24, so every polygon corner lands on a vertex
        const int MoteCount = 180;
        const int WaveSlots = 6;
        const int Groups = 3;
        const int RingsPerGroup = 6;
        const float FrontRadius = 1.4f;
        const float BackRadius = 0.26f;
        const float Depth = 1.4f;
        const float BodyScale = 0.82f; // the gate is built at this size, so its front ring stays inside a 90 degree view
        const float WaveRingsPerSecond = 36f;
        const float WaveMinInterval = 0.34f; // never more than three waves a second
        const float RatchetStep = 2.5f * Mathf.Deg2Rad; // how far a kick turns the bass stack
        const float Tau = Mathf.PI * 2f;

        // Each group of six rings turns as one: the same speed, a fixed twist from ring to ring. Neighbouring
        // groups turn opposite ways, so only one pair of rings ever crosses.
        static readonly float[] GroupRate = { 3.2f, -3.8f, 4.4f };       // degrees per second
        static readonly float[] GroupEnergy = { 2.5f, -4.5f, 5.5f };     // more with the loudness trend
        static readonly float[] Twist = { 8f, 5.5f, 3.4f };             // degrees from one ring to the next

        static readonly int RingShapeId = Shader.PropertyToID("_RingShape");
        static readonly int RingFormId = Shader.PropertyToID("_RingForm");
        static readonly int RingGlowId = Shader.PropertyToID("_RingGlow");
        static readonly int RingTintId = Shader.PropertyToID("_RingTint");
        static readonly int HeartId = Shader.PropertyToID("_Heart");
        static readonly int HeartTintId = Shader.PropertyToID("_HeartTint");
        static readonly int WashId = Shader.PropertyToID("_Wash");
        static readonly int WashAId = Shader.PropertyToID("_WashA");
        static readonly int WashBId = Shader.PropertyToID("_WashB");
        static readonly int MoteId = Shader.PropertyToID("_Mote");
        static readonly int MoteTintAId = Shader.PropertyToID("_MoteTintA");
        static readonly int MoteTintBId = Shader.PropertyToID("_MoteTintB");
        static readonly int ClockId = Shader.PropertyToID("_Clock");

        readonly Vector4[] _shape = new Vector4[RingCount];
        readonly Vector4[] _form = new Vector4[RingCount];
        readonly Vector4[] _glow = new Vector4[RingCount];
        readonly Vector4[] _tint = new Vector4[RingCount];
        readonly float[] _level = new float[RingCount];
        readonly float[] _floor = new float[RingCount];
        readonly float[] _ceiling = new float[RingCount];
        readonly float[] _crystal = new float[RingCount];
        readonly float[] _groupAngle = new float[Groups];
        readonly float[] _waveStart = new float[WaveSlots];
        readonly float[] _waveStrength = new float[WaveSlots];

        GameObject _body;
        Mesh _mesh;
        Material _material;
        float _clock;
        float _idle;
        float _lastWave;
        float _orbit;
        float _rayAngle;
        float _flarePick;
        float _ratchet;
        float _ratchetGoal;
        int _waveNext;

        public override string Name => "Portal Rings";

        // The gate is a flat picture facing the viewer; the flat camera backs off far enough that the front
        // hexagon, which sits nearest the camera, keeps some headroom even at the peak of a kick.
        public override VisualFraming Framing => new VisualFraming(1.6f, 0.05f, 0f, StagePlacement.Panel);

        protected override void OnBuild()
        {
            _clock = 0f;
            _idle = 0f;
            _lastWave = -10f;
            _orbit = 0f;
            _rayAngle = 0f;
            _flarePick = 0f;
            _ratchet = 0f;
            _ratchetGoal = 0f;
            _waveNext = 0;
            for (int w = 0; w < WaveSlots; w++)
            {
                _waveStart[w] = -100f;
                _waveStrength[w] = 0f;
            }

            for (int g = 0; g < Groups; g++) _groupAngle[g] = g * 0.35f;
            for (int i = 0; i < RingCount; i++)
            {
                _level[i] = 0f;
                _floor[i] = 0f;
                _ceiling[i] = 0f;
                _crystal[i] = 0f;
            }

            Shader shader = Shader.Find("XrMusicViz/PortalRings");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/PortalRings is missing.");
                return;
            }

            _material = new Material(shader) { name = "Portal Rings" };
            _mesh = BuildMesh();
            _body = new GameObject("Portal Rings");
            _body.transform.SetParent(Root, false);
            _body.transform.localScale = Vector3.one * BodyScale;
            _body.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _body.AddComponent<MeshRenderer>();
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
            _clock += dt;
            _idle += ((features.Silent ? 1f : 0f) - _idle) * CoreMath.SmoothingFactor(dt, 0.8f);

            if (features.Beat && _clock - _lastWave >= WaveMinInterval)
            {
                _lastWave = _clock;
                _waveStart[_waveNext] = _clock;
                _waveStrength[_waveNext] = 0.65f + 0.35f * Mathf.Clamp01(features.BeatStrength);
                _waveNext = (_waveNext + 1) % WaveSlots;
                _ratchetGoal += RatchetStep;
            }

            // Each treble onset picks a different handful of motes to flare.
            if (features.TrebleBeat) _flarePick = Mathf.Repeat(_flarePick + 0.618f, 1f);

            for (int g = 0; g < Groups; g++)
            {
                float degrees = GroupRate[g] + GroupEnergy[g] * features.Energy;
                _groupAngle[g] = Mathf.Repeat(_groupAngle[g] + degrees * Mathf.Deg2Rad * dt, Tau);
            }

            // Eased over a fifth of a second: the front stack never turns faster than about 20 degrees a second.
            _ratchet += (_ratchetGoal - _ratchet) * CoreMath.SmoothingFactor(dt, 0.22f);
            if (_ratchet > Tau)
            {
                _ratchet -= Tau;
                _ratchetGoal -= Tau;
            }

            for (int i = 0; i < RingCount; i++) UpdateRing(i, features, palette, dt);
            _material.SetVectorArray(RingShapeId, _shape);
            _material.SetVectorArray(RingFormId, _form);
            _material.SetVectorArray(RingGlowId, _glow);
            _material.SetVectorArray(RingTintId, _tint);
            UpdateHeartAndWash(features, palette, dt);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_body);
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _body = null;
            _mesh = null;
            _material = null;
        }

        void UpdateRing(int i, AudioFeatures features, Palette palette, float dt)
        {
            float t = i / (float)(RingCount - 1);
            int range = i / RingsPerGroup; // six rings each of bass, mids and highs
            int inGroup = i - range * RingsPerGroup;
            float hit = range == 0 ? features.BassHit : range == 1 ? features.MidHit : features.TrebleHit;
            float kick = range == 0 ? features.BassHit : 0f;

            _level[i] = Follow(_level[i], RingBand(features, i), dt, 0.02f, 0.18f);
            // Mostly where the band sits within its own recent range, partly how loud it is. Level alone
            // would pin every ring open in a dense mix and leave the top rings dead in a soft one.
            _floor[i] = Mathf.Min(_level[i], _floor[i] + 0.1f * dt);
            _ceiling[i] = Mathf.Max(_level[i], _ceiling[i] - 0.1f * dt);
            float own = Mathf.Clamp01((_level[i] - _floor[i]) / Mathf.Max(0.22f, _ceiling[i] - _floor[i]));
            float drive = Mathf.SmoothStep(0f, 1f, 0.65f * own + 0.4f * Mathf.Clamp01((_level[i] - 0.15f) / 0.8f));
            // Every kick snaps the whole bass stack into crisp hexagons, whatever the band levels are doing.
            if (range == 0) drive = Mathf.Max(drive, 0.95f * features.BassHit);
            // Slow to let go, so a busy band cannot make its ring flicker. The bass lets go sooner, or the
            // big hexagons would never relax between one kick and the next.
            _crystal[i] = Follow(_crystal[i], drive, dt, 0.035f, range == 0 ? 0.32f : 0.45f);

            // In silence a slow swell of light keeps drifting inward.
            float breathe = 0.5f + 0.5f * Mathf.Sin(_clock * 1.25f - i * 0.45f);
            float light = Mathf.Max(_crystal[i], _idle * (0.2f + 0.38f * breathe));
            float punch = hit * (0.3f + 0.7f * _crystal[i]);
            float wave = WaveAt(i, 0.9f, 4.5f) * (1f - 0.18f * t);

            // A soft hexagon (or nonagon) even at rest, so the idea always reads; a kick makes it crisp.
            float morph = Mathf.Clamp01(_crystal[i] * 1.3f - 0.32f + 0.22f * punch + 0.35f * wave);
            float restMorph = range == 0 ? 0.5f : range == 1 ? 0.38f : 0.3f;
            morph = Mathf.Max(morph, restMorph * (0.82f + 0.18f * breathe));
            morph = Mathf.Max(morph, _idle * 0.4f * breathe);

            float notch = range == 0 ? 0.012f : range == 1 ? 0.04f : 0.07f;
            float depth = notch * (Mathf.Clamp01((_crystal[i] - 0.45f) * 1.9f) + 0.6f * punch);
            depth *= 0.85f + 0.15f * Mathf.Sin(_clock * (4f + 5f * t) + i * 1.7f); // the ripple quivers

            // Each group turns as one stack: a fixed twist from ring to ring, so nothing ever crosses itself.
            float angle = _groupAngle[range] + inGroup * Twist[range] * Mathf.Deg2Rad + (range == 0 ? _ratchet : 0f);
            float spin = Mathf.Repeat(angle, Tau);

            float rest = RadiusAt(t);
            float radius = rest * (1f + 0.035f * wave + 0.025f * kick);
            float coreHalf = (0.03f + 0.03f * light + 0.012f * wave + 0.014f * kick + 0.006f * (range == 2 ? hit : 0f))
                * (0.5f + 0.5f * rest / FrontRadius);
            coreHalf = Mathf.Min(coreHalf, 0.075f * radius); // much wider and the small stars fold over at their corners
            // The glow around the bright line: a strip several times as wide, widest on the big front rings.
            float reach = range == 0 ? 2.7f : range == 1 ? 2.2f : 1.8f;
            reach = Mathf.Min(reach, 0.14f * radius / coreHalf);

            _shape[i] = new Vector4(radius, Depth * (t - 0.5f), coreHalf, spin);
            _form[i] = new Vector4(range == 0 ? 6f : range == 1 ? 9f : 12f, morph, depth, Mathf.Max(1f, reach));
            // The kick's light is the wave alone, but for the front rings' own snap. Brightening the rings
            // behind them with BassHit as well would flash them twice per kick: at the hit, and again as the
            // wave reaches them.
            float baseGlow = 0.3f + 0.16f * features.Energy;
            _glow[i] = new Vector4(
                baseGlow + 0.62f * light + (range == 0 ? 0f : 0.26f * punch) + 0.8f * wave,
                0.05f + 0.13f * light + 0.2f * wave,
                0f,
                Mathf.Clamp01(0.1f * light + 0.3f * wave));
            Color tint = CreatureDraw.ToVertex(Color.Lerp(Lift(palette.Sample(t)), Color.white, 0.1f * wave));
            // Alpha is not a colour here: it is how hard the hi-hats make this ring's star points glint.
            tint.a = range == 2 ? features.TrebleHit : 0f;
            _tint[i] = tint;
        }

        void UpdateHeartAndWash(AudioFeatures features, Palette palette, float dt)
        {
            // The wave ends here: the heart blooms as the light arrives, and a little at the kick itself.
            float arrival = WaveAt(RingCount + 0.8f, 0.1f, 9f);
            float surge = Mathf.Max(arrival, 0.55f * features.BassHit);
            float breathe = 0.5f + 0.5f * Mathf.Sin(_clock * 1.25f - RingCount * 0.45f);
            _rayAngle = Mathf.Repeat(_rayAngle + 0.14f * dt, Tau);
            float size = 0.74f + 0.08f * features.Energy + 0.22f * surge;
            float brightness = 0.55f + 0.35f * features.Energy + 0.75f * surge + 0.3f * _idle * breathe;
            float rays = 0.16f + 0.55f * features.TrebleHit + 0.3f * arrival;
            _material.SetVector(HeartId, new Vector4(size, brightness, rays, _rayAngle));
            Color heart = Color.Lerp(Lift(palette.Sample(1f)), Color.white, 0.2f + 0.4f * surge);
            _material.SetVector(HeartTintId, CreatureDraw.ToVertex(heart));

            // The wash lights the tunnel's walls: the heart's colour in the middle, the front rings' at the rim.
            float wash = 0.032f + 0.04f * features.Energy + 0.05f * surge + 0.03f * _idle * breathe;
            _material.SetVector(WashId, new Vector4(1.6f, wash, 0f, 0f));
            _material.SetVector(WashAId, CreatureDraw.ToVertex(Lift(palette.Sample(0.78f))));
            _material.SetVector(WashBId, CreatureDraw.ToVertex(Lift(palette.Sample(0.25f))));

            _orbit += (0.035f + 0.07f * features.Mid + 0.04f * features.Energy) * dt;
            float shimmer = 0.34f + 0.7f * features.Treble + 0.15f * _idle;
            _material.SetVector(MoteId, new Vector4(_orbit, shimmer, features.TrebleHit, _flarePick));
            _material.SetVector(MoteTintAId, CreatureDraw.ToVertex(Lift(palette.Sample(0.55f))));
            _material.SetVector(MoteTintBId, CreatureDraw.ToVertex(Color.Lerp(Lift(palette.Sample(0.9f)), Color.white, 0.4f)));
            _material.SetFloat(ClockId, _clock);
        }

        /// <summary>
        /// Light of the strongest wave at a position counted in rings from the front: it arrives quickly and
        /// leaves a short afterglow behind it.
        /// </summary>
        float WaveAt(float ring, float front, float tail)
        {
            float best = 0f;
            for (int w = 0; w < WaveSlots; w++)
            {
                float age = _clock - _waveStart[w];
                if (age > 2f) continue;
                float ahead = ring - (age * WaveRingsPerSecond - 0.8f);
                float light = ahead >= 0f ? Mathf.Exp(-ahead * ahead * front) : Mathf.Exp(ahead / tail);
                light *= _waveStrength[w];
                if (light > best) best = light;
            }

            return best;
        }

        // Ring 0 takes the lowest bands, the last ring the highest.
        static float RingBand(AudioFeatures features, int ring)
        {
            int count = features.BandCount;
            int first = ring * count / RingCount;
            int end = Mathf.Max(first + 1, (ring + 1) * count / RingCount);
            float sum = 0f;
            float max = 0f;
            for (int b = first; b < end && b < count; b++)
            {
                float v = features.Bands[b];
                sum += v;
                if (v > max) max = v;
            }

            return Mathf.Clamp01(0.5f * sum / (end - first) + 0.5f * max);
        }

        static float Follow(float current, float target, float dt, float attack, float release)
        {
            return current + (target - current) * CoreMath.SmoothingFactor(dt, target > current ? attack : release);
        }

        // t runs from 0 at the front ring to 1 at the back.
        static float RadiusAt(float t) => Mathf.Lerp(FrontRadius, BackRadius, Mathf.Pow(t, 0.85f));

        // Keeps the hue but raises dim stops (Mono's grey, Ember's red) so every ring reads as light.
        static Color Lift(Color c)
        {
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak < 0.001f) return Color.gray;
            float gain = Mathf.Lerp(peak, 1f, 0.65f) / peak;
            return new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
        }

        static float Hash(int index, int salt)
        {
            float x = Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.547f;
            return x - Mathf.Floor(x);
        }

        // See the layout notes at the top of XrPortalRings.shader.
        static Mesh BuildMesh()
        {
            const int quads = MoteCount + 2; // the motes, then the heart, then the wash
            var vertices = new Vector3[RingCount * (Segments + 1) * 2 + quads * 4];
            var uv = new Vector2[vertices.Length];
            var data = new Vector4[vertices.Length];
            var triangles = new int[(RingCount * Segments + quads) * 6];
            int v = 0;
            int w = 0;

            for (int ring = 0; ring < RingCount; ring++)
            {
                for (int s = 0; s <= Segments; s++)
                {
                    float angle = s / (float)Segments * Tau;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        vertices[v] = new Vector3(angle, 0f, 0f);
                        uv[v] = new Vector2(side, 0f);
                        data[v] = new Vector4(0f, ring, 0f, 0f);
                        v++;
                    }

                    if (s == Segments) continue;
                    int a = v - 2;
                    triangles[w++] = a;
                    triangles[w++] = a + 1;
                    triangles[w++] = a + 2;
                    triangles[w++] = a + 2;
                    triangles[w++] = a + 1;
                    triangles[w++] = a + 3;
                }
            }

            for (int q = 0; q < quads; q++)
            {
                Vector3 anchor;
                Vector4 kind;
                if (q < MoteCount)
                {
                    float t = (q + Hash(q, 1)) / MoteCount;
                    float radius = RadiusAt(t) * Mathf.Lerp(0.45f, 1.08f, Hash(q, 2));
                    // The bright middle is about a seventh of this; much smaller and it is under a pixel on a phone.
                    float size = 0.022f + 0.034f * Hash(q, 3) * Hash(q, 3);
                    anchor = new Vector3(radius, Hash(q, 4) * Tau, Depth * (t - 0.5f) + 0.045f);
                    kind = new Vector4(1f, Hash(q, 5), size, 0f);
                }
                else if (q == MoteCount)
                {
                    anchor = new Vector3(0f, 0f, Depth * 0.5f + 0.07f);
                    kind = new Vector4(2f, 0f, 0f, 0f);
                }
                else
                {
                    anchor = new Vector3(0f, 0f, Depth * 0.5f + 0.14f);
                    kind = new Vector4(3f, 0f, 0f, 0f);
                }

                int first = v;
                for (int c = 0; c < 4; c++)
                {
                    vertices[v] = anchor;
                    uv[v] = new Vector2(c == 1 || c == 2 ? 1f : -1f, c >= 2 ? 1f : -1f);
                    data[v] = kind;
                    v++;
                }

                triangles[w++] = first;
                triangles[w++] = first + 1;
                triangles[w++] = first + 2;
                triangles[w++] = first;
                triangles[w++] = first + 2;
                triangles[w++] = first + 3;
            }

            var mesh = new Mesh { name = "Portal Rings" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.SetUVs(1, data);
            mesh.triangles = triangles;
            // The shader places every vertex, so the bounds have to be given by hand. They also frame the stills.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(3.0f, 3.0f, Depth + 0.2f));
            return mesh;
        }
    }
}
