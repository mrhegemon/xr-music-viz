using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Room-scale hanging meadow. Blades are one ribbon mesh so Quest 3, a modern iPhone,
    /// and XREAL Aura can draw hundreds of strands without a draw call each.
    /// Bass sways, mids flutter, a nearby hand parts the grass. Taller stalks carry seed heads.
    /// </summary>
    public sealed class FilamentMeadowVisual : VisualBase
    {
        readonly FilamentMeadowSim _sim = new FilamentMeadowSim();
        readonly MurmurationSim _flock = new MurmurationSim();
        ParticleSystem _murmuration;
        ParticleSystem.Particle[] _flockParticles;
        Mesh _podMesh;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        RibbonMesh _blades;
        RibbonMesh _stalks;
        Transform[] _heads;
        Renderer[] _headRenderers;
        ParticleSystem _motes;
        Material _ribbonMat;
        Material _particleMat;
        Material _moteMat;
        GlowHalos _halos;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.FilamentMeadow);
        public float SpectrumResponse => _sim.SpectrumResponse;
        public float HandResponse => _sim.HandResponse;
        public int RibbonVertices => _blades != null ? _blades.Vertices.Length : 0;

        public Vector3 BladeTip(int index)
        {
            int point = index * FilamentMeadowSim.Segments + FilamentMeadowSim.Segments - 1;
            return CreatureDraw.Point(_sim.Points, point);
        }

        protected override void OnBuild()
        {
            _ribbonMat = CreatureDraw.RibbonMaterial(Context.BarMaterial);
            _particleMat = GlowHalos.SoftMaterial(Context.BarMaterial);
            _blades = new RibbonMesh("Blades", FilamentMeadowSim.Filaments, FilamentMeadowSim.Segments, _ribbonMat, Root);
            _stalks = new RibbonMesh("Stalks", FilamentMeadowSim.Stalks, FilamentMeadowSim.Segments, _ribbonMat, Root);

            _heads = new Transform[FilamentMeadowSim.Stalks];
            _headRenderers = new Renderer[FilamentMeadowSim.Stalks];
            for (int i = 0; i < _heads.Length; i++)
            {
                // Open lattice pod, not a solid ball: light reads through it like the Tónandi seed heads.
                _podMesh ??= LatticePod.Build(7, 9, 0.07f);
                var head = new GameObject($"Seed {i}");
                head.transform.SetParent(Root, false);
                head.AddComponent<MeshFilter>().sharedMesh = _podMesh;
                var mr = head.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _ribbonMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _heads[i] = head.transform;
                _headRenderers[i] = mr;
            }

            _motes = VisualUtil.MakeRichParticles(Root, "Meadow Motes", _particleMat, XrDeviceBudget.MeadowParticles, trails: true, lifetime: 1.6f);
            var shape = _motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(XrDeviceBudget.MeadowExtentX, 0.8f, XrDeviceBudget.MeadowExtentZ);
            _motes.transform.localPosition = new Vector3(0f, -0.8f, 0f);

            _halos = new GlowHalos(Root, "Meadow Glow", Context.BarMaterial, FilamentMeadowSim.Filaments / 3 + FilamentMeadowSim.Stalks);
            _moteMat = GlowHalos.SoftMaterial(Context.BarMaterial);
            _murmuration = VisualUtil.MakeGlowParticles(Root, "Murmuration", _moteMat, MurmurationSim.Count);
            var em = _murmuration.emission;
            em.enabled = false;
            var col = _murmuration.colorOverLifetime;
            col.enabled = false;
            var mrend = _murmuration.GetComponent<ParticleSystemRenderer>();
            mrend.renderMode = ParticleSystemRenderMode.Stretch;
            mrend.velocityScale = 0.04f;
            mrend.lengthScale = 1.6f;
            _flockParticles = new ParticleSystem.Particle[MurmurationSim.Count];
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            for (int i = 0; i < FilamentMeadowSim.Filaments; i++)
            {
                float level = _sim.Levels[i];
                Color tip = VisualUtil.Emissive(palette, 0.6f + 0.35f * level, 0.55f + level, 2.1f);
                Color root = VisualUtil.Emissive(palette, 0.15f, 0.12f, 0.6f);
                root.a = 0.18f;
                _blades.WriteGradient(i, _sim.Points, i * FilamentMeadowSim.Segments, root, tip, 0.002f, 0.006f + 0.008f * level);
            }

            _blades.Upload();
            _halos.Begin();
            for (int i = 0; i < FilamentMeadowSim.Filaments; i += 3)
            {
                float level = _sim.Levels[i];
                if (level < 0.2f) continue;
                Color glow = VisualUtil.Emissive(palette, 0.6f + 0.35f * level, 0.55f + level, 1f);
                glow.a = 0.12f + 0.35f * level;
                _halos.Add(Root.TransformPoint(BladeTip(i)), 0.05f + 0.09f * level, glow);
            }

            for (int i = 0; i < FilamentMeadowSim.Stalks; i++)
            {
                Color stalk = VisualUtil.Emissive(palette, 0.7f, 0.5f + features.Mid, 1.7f);
                Color stem = stalk * 0.45f;
                stem.a = 0.5f;
                _stalks.WriteGradient(i, _sim.StalkPoints, i * FilamentMeadowSim.Segments, stem, stalk, 0.03f, 0.012f + 0.01f * features.Mid);
                int tip = i * FilamentMeadowSim.Segments + FilamentMeadowSim.Segments - 1;
                CreatureDraw.Place(_heads[i], _sim.StalkPoints, tip);
                _heads[i].localScale = Vector3.one * (1f + 1.1f * features.Mid + (features.Beat ? 0.4f : 0f));
                _heads[i].localRotation = Quaternion.Euler(0f, Time.time * (20f + 40f * features.Mid) + i * 31f, 12f * Mathf.Sin(Time.time + i));
                VisualUtil.SetColor(_headRenderers[i], _block, stalk);
                Color podGlow = stalk;
                podGlow.a = 0.35f + 0.4f * features.Mid + (features.Beat ? 0.2f : 0f);
                _halos.Add(_heads[i].position, 0.22f * _heads[i].localScale.x, podGlow);
            }

            _stalks.Upload();
            _halos.End();
            CreatureDraw.SetRate(_motes, _sim.MoteRate);
            TickMurmuration(features, palette, dt);
            var main = _motes.main;
            main.startColor = VisualUtil.Emissive(palette, 0.8f, 0.55f + features.Treble, 2f);
        }

        void TickMurmuration(AudioFeatures features, Palette palette, float dt)
        {
            _flock.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            float[] p = _flock.Pos, v = _flock.Vel;
            for (int i = 0; i < MurmurationSim.Count; i++)
            {
                int o = i * 3;
                float shade = (i * 0.6180339f) % 1f;
                Color c = VisualUtil.Emissive(palette, 0.55f + 0.4f * shade, 0.45f + 0.5f * features.Treble, 1.8f);
                c.a = 0.55f + 0.45f * shade;
                _flockParticles[i].position = new Vector3(p[o], p[o + 1], p[o + 2]);
                _flockParticles[i].velocity = new Vector3(v[o], v[o + 1], v[o + 2]);
                _flockParticles[i].startSize = 0.02f + 0.016f * shade; // soft dot: wider quad, same visual core
                _flockParticles[i].startColor = c;
                _flockParticles[i].remainingLifetime = 10f;
                _flockParticles[i].startLifetime = 10f;
            }

            _murmuration.SetParticles(_flockParticles, MurmurationSim.Count);
            if (!_murmuration.isPlaying) _murmuration.Play();
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_podMesh);
            _podMesh = null;
            CreatureDraw.DestroyOwned(_ribbonMat);
            GlowHalos.Release(_particleMat);
            GlowHalos.Release(_moteMat);
            _halos?.Teardown();
            _halos = null;
            _moteMat = null;
            CreatureDraw.DestroyOwned(_blades != null ? _blades.Mesh : null);
            CreatureDraw.DestroyOwned(_stalks != null ? _stalks.Mesh : null);
            _ribbonMat = null;
            _particleMat = null;
        }
    }

    /// <summary>Wire seed pod: latitude and longitude bands as thin quads lying on a slightly elongated sphere.</summary>
    public static class LatticePod
    {
        public static Mesh Build(int rings, int meridians, float radius)
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var cols = new System.Collections.Generic.List<Color>();
            var tris = new System.Collections.Generic.List<int>();
            const int steps = 18;
            float w = radius * 0.06f;
            for (int r = 1; r < rings; r++)
            {
                float lat = Mathf.PI * r / rings;
                Band(verts, cols, tris, steps, w, t => Surface(lat, t * Mathf.PI * 2f, radius), true);
            }

            for (int m = 0; m < meridians; m++)
            {
                float lon = Mathf.PI * 2f * m / meridians + 0.2f;
                Band(verts, cols, tris, steps, w, t => Surface(t * Mathf.PI, lon + Mathf.Sin(t * Mathf.PI) * 0.5f, radius), false);
            }

            var mesh = new Mesh { name = "Lattice Pod" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3 Surface(float lat, float lon, float radius)
        {
            float y = Mathf.Cos(lat) * 1.25f; // pods hang slightly long
            float s = Mathf.Sin(lat);
            return new Vector3(Mathf.Cos(lon) * s, y, Mathf.Sin(lon) * s) * radius;
        }

        static void Band(System.Collections.Generic.List<Vector3> verts, System.Collections.Generic.List<Color> cols,
            System.Collections.Generic.List<int> tris, int steps, float width, System.Func<float, Vector3> at, bool closed)
        {
            int start = verts.Count;
            int n = closed ? steps + 1 : steps + 1;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)steps;
                Vector3 p = at(t);
                Vector3 tangent = (at(Mathf.Min(1f, t + 0.01f)) - at(Mathf.Max(0f, t - 0.01f))).normalized;
                Vector3 side = Vector3.Cross(tangent, p.sqrMagnitude > 1e-8f ? p.normalized : Vector3.up).normalized * width;
                verts.Add(p + side);
                verts.Add(p - side);
                // Brighter toward the pod's lower lip, like light pooling in the cage.
                float glow = 0.55f + 0.45f * Mathf.Clamp01(-p.y / 0.08f);
                cols.Add(new Color(glow, glow, glow, 1f));
                cols.Add(new Color(glow, glow, glow, 1f));
            }

            for (int i = 0; i < n - 1; i++)
            {
                int a = start + i * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                tris.Add(a + 2); tris.Add(a + 1); tris.Add(a + 3);
            }
        }
    }
}
