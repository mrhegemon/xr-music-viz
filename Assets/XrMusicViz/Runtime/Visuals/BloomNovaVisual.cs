using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A star in the middle of a solar flare. A white-hot photosphere (granulated, darker toward the limb, with a
    /// glowing chromosphere) sits inside a corona whose rays follow the spectrum (bass at the bottom, treble at the
    /// top, mirrored), ringed by prominence arches that rise with their bands: tall nested arcades for the bass, quick
    /// loops for the mids, fine ones for the treble, and a few loops that lie across the disc. Every kick fires a
    /// flare off the limb: a white flash, a big arcade that climbs and fades, a saturated shock ring that sweeps
    /// outwards and a plume of embers, and the star swells and flares white-hot. Everything is drawn in the plane
    /// facing the viewer but at different depths (haze behind, loops in front, flares nearest), so a head that moves
    /// sees the layers slide against one another. One draw call: the mesh never changes and the shader flies
    /// everything.
    /// </summary>
    public sealed class BloomNovaVisual : VisualBase
    {
        const int Arcs = 13;               // prominences standing on the limb
        const int FaceLoops = 3;           // and loops that lie across the disc
        const int ArcStrands = 3;          // nested strands in each
        const int FlareStrands = 4;        // nested strands in a flare's arcade
        const int ArcPoints = 24;
        const int Slots = 4;               // flares alive at once
        const int Plume = 56;              // embers thrown along a flare's axis
        const int Spray = 24;              // and thrown all round
        const int Flecks = 96;             // the solar wind
        const int Sparkles = 96;
        const int CoronaSegments = 240;
        const int CrescentSegments = 64;

        // The stage centre is about 2 m from a headset wearer's eyes. Everything except the sparkles is drawn in a plane
        // facing the viewer, but the planes stand at different distances (up to 0.6 m behind the star or 0.4 m in front
        // of it) with the same size on screen, and nothing reaches further than about 1.05 m from the centre, which is
        // what the mesh bounds cover.
        const float CoreRadius = 0.44f;
        const float FlareLife = 1.5f;
        const float KickGap = 0.34f;       // never more than three flares a second, whatever started them

        static readonly int SpinId = Shader.PropertyToID("_Spin");
        static readonly int BandId = Shader.PropertyToID("_Band");
        static readonly int CoreId = Shader.PropertyToID("_Core");
        static readonly int DriveId = Shader.PropertyToID("_Drive");
        static readonly int HitsId = Shader.PropertyToID("_Hits");
        static readonly int SwirlId = Shader.PropertyToID("_Swirl");
        static readonly int WavesId = Shader.PropertyToID("_Waves");
        static readonly int RampId = Shader.PropertyToID("_Ramp");

        readonly float[] _band = new float[48];
        readonly Vector4[] _ramp = new Vector4[OrbitalRamp.Size];
        readonly Vector4[] _waves = new Vector4[Slots];
        readonly float[] _flareAge = new float[Slots];
        readonly float[] _flareStrength = new float[Slots];
        readonly float[] _flareAngle = new float[Slots];
        readonly float[] _flareHue = new float[Slots];

        Mesh _mesh;
        Material _material;
        System.Random _random;
        float _clock;
        float _yaw;
        float _flow;
        float _boil;
        float _hue;
        float _spring, _springVelocity;
        float _flareColor;
        float _nextAngle;
        float _lastKick;
        float _lastFlare;
        float _idleWait;
        int _nextSlot;
        int _trebleCount;

        public override string Name => "Bloom Nova";

        // The star with its glow and arches fills about 40% of the height of a screen; the strongest flare (about
        // 1.05 m from the centre) runs out to the top and bottom edges.
        public override VisualFraming Framing => new VisualFraming(0.9f, 0f, 10f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _random = new System.Random(1572);
            _clock = 0f;
            _yaw = 0f;
            _flow = 0f;
            _boil = 0f;
            _hue = 0.3f;
            _spring = _springVelocity = 0f;
            _flareColor = 0f;
            _nextAngle = 4.2f;
            _lastKick = -10f;
            _lastFlare = -10f;
            _idleWait = 1.6f;
            _nextSlot = 0;
            _trebleCount = 0;
            for (int i = 0; i < Slots; i++)
            {
                _flareAge[i] = FlareLife;
                _flareStrength[i] = 0f;
                _flareAngle[i] = 0f;
                _flareHue[i] = 0f;
                _waves[i] = new Vector4(FlareLife, 0f, 0f, 0f);
            }

            BuildMesh();
            _material = OrbitalRamp.Create("XrMusicViz/BloomNova", Context.BarMaterial);
            OrbitalRamp.Renderer("Star", Root, _mesh, _material);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            _clock += dt;
            _yaw = Mathf.Repeat(_yaw + dt * (4f + 9f * features.Energy), 360f);
            _flow = Mathf.Repeat(_flow + dt * (0.22f + 0.8f * features.Mid + 0.5f * features.MidHit), 100f);
            // The surface boils faster when the mids are busy and when the sound is changing quickly.
            _boil += dt * (0.5f + 1.1f * features.Mid + 0.8f * features.MidHit + 0.8f * features.Flux);
            float brightness = features.Silent ? 0.3f : Mathf.Clamp01((features.Centroid - 0.08f) * 2.2f);
            _hue = Mathf.Lerp(_hue, brightness, 1f - Mathf.Exp(-dt * 1.2f));

            OrbitalRamp.FillBands(_band, features.Bands);
            // Dark stops are lifted further than the other particle scenes do: a star is the brightest thing in the sky.
            for (int i = 0; i < _ramp.Length; i++) _ramp[i] = OrbitalRamp.Linear(OrbitalRamp.Sample(palette, i / (float)(_ramp.Length - 1), 0.8f));

            // A kick fires a full flare. With no kick for a while the mids fire a small one, and a quiet star (silence,
            // a breakdown, music the beat detector cannot follow) still lets off a soft one now and then.
            float sinceFlare = _clock - _lastFlare;
            if (features.Beat && sinceFlare >= KickGap) Erupt(0.6f + 0.4f * features.BeatStrength, true, false);
            else if (features.MidBeat && !features.Silent && _clock - _lastKick >= 0.7f && sinceFlare >= 0.6f) Erupt(0.42f, false, false);
            else if (sinceFlare > _idleWait) Erupt(features.Silent ? 0.36f : 0.45f, false, features.Silent);
            if (features.TrebleBeat) _trebleCount = (_trebleCount + 1) % 1024;
            OrbitalRamp.Spring(ref _spring, ref _springVelocity, 13f, 0.8f, dt);

            for (int i = 0; i < Slots; i++)
            {
                _flareAge[i] = Mathf.Min(FlareLife, _flareAge[i] + dt);
                bool alive = _flareAge[i] < FlareLife;
                // The shader flies the whole flare from its age; a spent one is switched off with a strength of zero.
                _waves[i] = new Vector4(_flareAge[i], alive ? _flareStrength[i] : 0f, _flareAngle[i], _flareHue[i]);
            }

            // The star is larger and hotter in a build than in a breakdown, and thumps on every kick.
            float core = CoreRadius * (0.93f + 0.1f * features.Energy + 0.04f * features.Loudness) * (1f + 0.13f * _spring);
            Quaternion spin = Quaternion.Euler(-18f, 0f, -12f) * Quaternion.AngleAxis(_yaw, Vector3.up);

            _material.SetMatrix(SpinId, Matrix4x4.Rotate(spin));
            _material.SetFloatArray(BandId, _band);
            _material.SetVector(CoreId, new Vector4(core, _hue, _clock, _flow));
            _material.SetVector(DriveId, new Vector4(features.Loudness, features.Energy, features.Bass, features.Treble));
            _material.SetVector(HitsId, new Vector4(features.BassHit, features.MidHit, features.TrebleHit, _trebleCount));
            _material.SetVector(SwirlId, new Vector4(_boil, features.Mid, _spring, features.Flux));
            _material.SetVectorArray(WavesId, _waves);
            _material.SetVectorArray(RampId, _ramp);
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_material);
            _mesh = null;
            _material = null;
        }

        /// <summary>A flare off the limb: the shader draws its flash, arcade, shock ring and embers from the age.</summary>
        void Erupt(float strength, bool kick, bool silent)
        {
            _lastFlare = _clock;
            if (kick) _lastKick = _clock;
            _idleWait = silent ? 4f + 2f * Next() : 2.4f + 1.4f * Next();
            // Every flare takes the next colour round the whole palette, so the rings are not all one family.
            _flareColor = Mathf.Repeat(_flareColor + 0.31f, 1f);
            // The golden angle, shaken a little, so no two flares in a row stand side by side.
            _nextAngle = Mathf.Repeat(_nextAngle + 2.4f + (Next() - 0.5f) * 0.9f, Mathf.PI * 2f);
            int k = _nextSlot;
            _nextSlot = (_nextSlot + 1) % Slots;
            _flareAge[k] = 0f;
            _flareStrength[k] = strength;
            _flareAngle[k] = _nextAngle;
            _flareHue[k] = _flareColor;
            _springVelocity += (kick ? 34f : 12f) * strength;
        }

        float Next() => (float)_random.NextDouble();

        void BuildMesh()
        {
            const int CoronaVertices = (CoronaSegments + 1) * 3;
            const int CrescentVertices = (CrescentSegments + 1) * 3;
            const int Embers = Plume + Spray;
            int vertexCount = 4 + CoronaVertices + 2 * 4 +
                              ((Arcs + FaceLoops) * ArcStrands + Slots * FlareStrands) * ArcPoints * 2 +
                              Sparkles * 4 + Slots * CrescentVertices + Slots * 4 + Slots * Embers * 4 + Flecks * 4;
            int indexCount = 6 + CoronaSegments * 12 + 2 * 6 +
                             ((Arcs + FaceLoops) * ArcStrands + Slots * FlareStrands) * (ArcPoints - 1) * 6 +
                             Sparkles * 6 + Slots * CrescentSegments * 12 + Slots * 6 + Slots * Embers * 6 + Flecks * 6;
            var positions = new Vector3[vertexCount];
            var a = new Vector4[vertexCount];
            var b = new Vector4[vertexCount];
            var c = new Vector4[vertexCount];
            var triangles = new int[indexCount];
            int v = 0;
            int t = 0;

            // Photosphere: one quad facing the viewer; the shader draws the ball on it.
            for (int k = 0; k < 4; k++) a[v + k] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, 0f, 0f);
            t = Quad(triangles, t, v, v + 1, v + 2, v + 3);
            v += 4;

            // Corona: three rings; each direction follows a band, mirrored left and right with bass at the bottom.
            for (int s = 0; s <= CoronaSegments; s++)
            {
                float angle = s / (float)CoronaSegments * Mathf.PI * 2f;
                var around = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float fromBottom = Mathf.Acos(Mathf.Clamp(-around.y, -1f, 1f)) / Mathf.PI;
                for (int ring = 0; ring < 3; ring++)
                {
                    int at = v + s * 3 + ring;
                    positions[at] = new Vector3(around.x, around.y, ring);
                    a[at] = new Vector4(angle, 0f, 1f, fromBottom);
                }

                if (s == CoronaSegments) continue;
                int here = v + s * 3;
                t = Quad(triangles, t, here, here + 1, here + 3, here + 4);
                t = Quad(triangles, t, here + 1, here + 2, here + 4, here + 5);
            }

            v += CoronaVertices;

            // Soft blooms: a warm glow close round the star and a faint wash in the corona's colour.
            float[] bloomSize = { 0.95f, 1.15f };
            for (int g = 0; g < 2; g++)
            {
                for (int k = 0; k < 4; k++)
                {
                    a[v + k] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, 2f, g);
                    b[v + k] = new Vector4(bloomSize[g], 0f, 0f, 0f);
                }

                t = Quad(triangles, t, v, v + 1, v + 2, v + 3);
                v += 4;
            }

            // Prominences. Each stands on the limb at its own angle (golden-angle steps) and follows a band; the bands
            // are dealt out by the golden ratio, whatever the angle, so a loud kick raises tall arches all round the
            // star rather than a crown along the bottom. Three strands nest inside one another, the outer one tallest,
            // like an arcade of loops. The last few lie across the disc instead: feet inside the limb, seen from above.
            for (int arc = 0; arc < Arcs + FaceLoops; arc++)
            {
                bool face = arc >= Arcs;
                float phi = Mathf.Repeat(0.35f + arc * 2.3999632f, Mathf.PI * 2f);
                float band = Mathf.Repeat(0.07f + arc * 0.618034f, 1f);
                int tier = Mathf.Min(2, (int)(band * 3f));
                float span = (tier == 0 ? 0.3f : tier == 1 ? 0.23f : 0.16f) * (0.7f + 0.7f * OrbitalRamp.Hash(arc, 33));
                float halfWidth = (tier == 0 ? 0.016f : tier == 1 ? 0.0125f : 0.0095f) * 1.45f;
                // Prominences lean; no two stand square on the limb.
                float lean = (OrbitalRamp.Hash(arc, 36) - 0.5f) * 0.7f;
                float reach = 0.65f + 0.7f * OrbitalRamp.Hash(arc, 37);
                // Where the feet stand, in star radii: on the limb, or well inside it for a loop across the disc.
                float rim = face ? 0.5f + 0.2f * OrbitalRamp.Hash(arc, 38) : 0.985f;
                if (face)
                {
                    span = 0.5f + 0.4f * OrbitalRamp.Hash(arc, 39);
                    halfWidth = 0.0125f;
                }
                for (int strand = 0; strand < ArcStrands; strand++)
                {
                    float seed = Mathf.Repeat(OrbitalRamp.Hash(arc, 31) + 0.31f * strand, 1f);
                    for (int p = 0; p < ArcPoints; p++)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            int at = v + p * 2 + side;
                            positions[at] = new Vector3(tier, halfWidth, band);
                            a[at] = new Vector4(p / (float)(ArcPoints - 1), side == 0 ? -1f : 1f, 3f, -1f);
                            b[at] = new Vector4(phi, span, seed, strand);
                            c[at] = new Vector4(lean, reach, face ? 1f : 0f, rim);
                        }

                        if (p < ArcPoints - 1) t = Quad(triangles, t, v + p * 2, v + p * 2 + 1, v + p * 2 + 2, v + p * 2 + 3);
                    }

                    v += ArcPoints * 2;
                }
            }

            // A flare's arcade: four strands, switched on and raised by the flare's age.
            for (int slot = 0; slot < Slots; slot++)
            {
                for (int strand = 0; strand < FlareStrands; strand++)
                {
                    float seed = OrbitalRamp.Hash(slot * FlareStrands + strand, 35);
                    for (int p = 0; p < ArcPoints; p++)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            int at = v + p * 2 + side;
                            positions[at] = new Vector3(0f, 0.02f, 0.5f);
                            a[at] = new Vector4(p / (float)(ArcPoints - 1), side == 0 ? -1f : 1f, 3f, slot);
                            b[at] = new Vector4(0f, 0.17f, seed, strand);
                            c[at] = new Vector4(0f, 1f, 0f, 0.985f);
                        }

                        if (p < ArcPoints - 1) t = Quad(triangles, t, v + p * 2, v + p * 2 + 1, v + p * 2 + 2, v + p * 2 + 3);
                    }

                    v += ArcPoints * 2;
                }
            }

            // Sparkles: treble glitter between the corona and the embers.
            for (int i = 0; i < Sparkles; i++)
            {
                Vector3 direction = OrbitalRamp.Fibonacci(i, Sparkles);
                direction = Quaternion.Euler(OrbitalRamp.Hash(i, 41) * 14f - 7f, OrbitalRamp.Hash(i, 42) * 360f,
                    OrbitalRamp.Hash(i, 43) * 14f - 7f) * direction;
                float spread = OrbitalRamp.Hash(i, 44);
                float radius = 1.35f + 0.85f * spread;   // in star radii
                float size = 0.036f * (0.7f + 0.8f * OrbitalRamp.Hash(i, 45));
                float seed = OrbitalRamp.Hash(i, 46);
                for (int k = 0; k < 4; k++)
                {
                    positions[v + k] = direction;
                    a[v + k] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, 5f, 0f);
                    b[v + k] = new Vector4(radius, 0f, size, seed);
                    c[v + k] = new Vector4(0.2f + 0.75f * spread, 0f, 0f, 0f);
                }

                t = Quad(triangles, t, v, v + 1, v + 2, v + 3);
                v += 4;
            }

            // Shock fronts: one crescent per flare slot, a ring the shader sweeps outwards and fades to one side.
            for (int slot = 0; slot < Slots; slot++)
            {
                for (int s = 0; s <= CrescentSegments; s++)
                {
                    float angle = s / (float)CrescentSegments * Mathf.PI * 2f;
                    for (int ring = 0; ring < 3; ring++)
                    {
                        int at = v + s * 3 + ring;
                        a[at] = new Vector4(angle, ring - 1f, 6f, slot);
                    }

                    if (s == CrescentSegments) continue;
                    int here = v + s * 3;
                    t = Quad(triangles, t, here, here + 1, here + 3, here + 4);
                    t = Quad(triangles, t, here + 1, here + 2, here + 4, here + 5);
                }

                v += CrescentVertices;
            }

            // The white flash at the foot of each flare.
            for (int slot = 0; slot < Slots; slot++)
            {
                for (int k = 0; k < 4; k++) a[v + k] = new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? -1f : 1f, 7f, slot);
                t = Quad(triangles, t, v, v + 1, v + 2, v + 3);
                v += 4;
            }

            // Embers: streaks of light with seeds for their direction, speed and life. A plume along each flare's
            // axis (thickest in the middle) and a thin spray all round.
            for (int slot = 0; slot < Slots; slot++)
            {
                for (int e = 0; e < Embers; e++)
                {
                    bool spray = e >= Plume;
                    int n = spray ? e - Plume : e;
                    int count = spray ? Spray : Plume;
                    int salt = slot * Embers + e;
                    float along = (n + OrbitalRamp.Hash(salt, 51)) / count;
                    for (int k = 0; k < 4; k++)
                    {
                        a[v + k] = new Vector4(k < 2 ? 0f : 1f, (k & 1) == 0 ? -1f : 1f, 8f, slot);
                        b[v + k] = new Vector4(along, OrbitalRamp.Hash(salt, 52), OrbitalRamp.Hash(salt, 53), spray ? 1f : 0f);
                    }

                    t = Quad(triangles, t, v, v + 1, v + 2, v + 3);
                    v += 4;
                }
            }

            // The solar wind: flecks that leave the limb all the time, more of them when the music is loud.
            for (int i = 0; i < Flecks; i++)
            {
                float sa = OrbitalRamp.Hash(i, 61);
                float sb = OrbitalRamp.Hash(i, 62);
                float sc = (i + OrbitalRamp.Hash(i, 63)) / Flecks;
                for (int k = 0; k < 4; k++)
                {
                    a[v + k] = new Vector4(k < 2 ? 0f : 1f, (k & 1) == 0 ? -1f : 1f, 9f, 0f);
                    b[v + k] = new Vector4(sa, sb, sc, 0f);
                }

                t = Quad(triangles, t, v, v + 1, v + 2, v + 3);
                v += 4;
            }

            _mesh = new Mesh { name = "Nova Star" };
            _mesh.vertices = positions;
            _mesh.SetUVs(0, a);
            _mesh.SetUVs(1, b);
            _mesh.SetUVs(2, c);
            _mesh.triangles = triangles;
            // The strongest flare reaches about 1.05 m from the centre in the plane facing the viewer (the depth layers
            // move along the line of sight but land at the same place on screen), so the bounds hold a sphere of that
            // radius: a kick is never culled at the edge of a view.
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.15f);
        }

        // Two triangles over a quad given as two pairs: (p0, p1) and (p2, p3).
        static int Quad(int[] triangles, int t, int p0, int p1, int p2, int p3)
        {
            triangles[t] = p0;
            triangles[t + 1] = p2;
            triangles[t + 2] = p1;
            triangles[t + 3] = p1;
            triangles[t + 4] = p2;
            triangles[t + 5] = p3;
            return t + 6;
        }
    }
}
