using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A true oscilloscope, seen through the glass of its tube. The live waveform is a glowing trace across a curved,
    /// ruled glass, locked to the stretch of the waveform that lines up with the last frame so that a steady tone
    /// stands still, and the beam is brightest where it moves slowly (on the peaks and the flats), as on a real tube.
    /// The last 19 frames of the trace linger behind it as phosphor ghosts that cool down the palette as they fade, and
    /// they drift back in depth through a tube of dark glass, so the persistence has a body and parallax in a headset.
    /// Below the trace the three ranges of the music each have their own place: the kick sends a ring of light out
    /// across the glass and lights the graticule and the bars of the low bands on the left; the mids open the petals of
    /// a rose in the round graticule at the middle (a kick closes them for a moment, a brighter sound gives more
    /// petals, and its size never moves); the highs are the fine bars on the right, the ripple that crawls round the
    /// rose and the dust that the trace throws off. A long, loud passage lengthens the persistence. In silence the
    /// trace is a flat line that breathes, the rose is a small slow star and the bars sink to a low swell.
    /// The lines are one mesh and one draw call (only the newest copy of each ring buffer, the bars and the dust are
    /// rewritten each frame, and the shader ages the older ones from the head slot); the dark tube is a second, static
    /// mesh and a second draw call with a faint tint, a haze of phosphor, the kick rings and a sheen that slides with the
    /// viewer.
    /// </summary>
    public sealed class PhosphorScopeVisual : VisualBase
    {
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        static readonly int RingId = Shader.PropertyToID("_Ring");
        static readonly int RingLoopId = Shader.PropertyToID("_RingL");
        static readonly int BeamId = Shader.PropertyToID("_Beam");
        static readonly int GainId = Shader.PropertyToID("_Gain");
        static readonly int LookId = Shader.PropertyToID("_Look");
        static readonly int RoseId = Shader.PropertyToID("_Rose");
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int WaveId = Shader.PropertyToID("_Wave");
        static readonly int WaveCentreId = Shader.PropertyToID("_WaveC");
        static readonly int BarsId = Shader.PropertyToID("_Bars");
        static readonly int ScreenId = Shader.PropertyToID("_Screen");
        static readonly int GridId = Shader.PropertyToID("_Grid");
        static readonly int RampId = Shader.PropertyToID("_Ramp");
        static readonly int HazeId = Shader.PropertyToID("_Haze");
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int HazeColourId = Shader.PropertyToID("_HazeCol");
        static readonly int RimColourId = Shader.PropertyToID("_RimCol");
        static readonly int WaveColourId = Shader.PropertyToID("_WaveCol");
        static readonly int SheenId = Shader.PropertyToID("_Sheen");

        readonly Vector4[] _ramp = new Vector4[8];
        readonly Vector4[] _wave = new Vector4[PhosphorScopeEngine.Waves];

        PhosphorScopeEngine _engine;
        Mesh _mesh;
        Mesh _glassMesh;
        Material _material;
        Material _glassMaterial;

        public override string Name => "Phosphor Scope";

        // A flat instrument: it is turned to face the viewer, also when hung overhead. 3.3 m wide and 2.05 m high.
        public override VisualFraming Framing => new VisualFraming(2.0f, 0f, 3f, StagePlacement.Panel, 1.70f, 1.06f, 0.06f);

        protected override void OnBuild()
        {
            Shader shader = Shader.Find("XrMusicViz/PhosphorScope");
            if (shader == null)
            {
                Debug.LogError("XrMusicViz: shader XrMusicViz/PhosphorScope is missing.");
                return;
            }

            _material = new Material(shader) { name = "Phosphor Scope" };
            _engine = new PhosphorScopeEngine();

            int count = _engine.Vertices.Length;
            _mesh = new Mesh { name = "Phosphor Scope" };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2));
            _mesh.SetVertexBufferData(_engine.Vertices, 0, 0, count, 0, Quiet);
            _mesh.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.SetTriangles(_engine.Triangles, 0, false);
            // Fixed, and measured on the vertices: the rim and its ribbon (1.73 m by 1.09 m), the oldest ghosts' depth behind
            // the glass and the barrel of the glass (z from 0.02 to 0.55).
            _mesh.bounds = new Bounds(new Vector3(0f, 0f, 0.285f), new Vector3(3.46f, 2.18f, 0.53f));

            var holder = new GameObject("Phosphor Scope");
            holder.transform.SetParent(Root, false);
            holder.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            Quieten(renderer);

            // Half width and half height of the graticule, the barrel of the glass and how far its edges fall away.
            var screen = new Vector4(PhosphorScopeEngine.GridHalfWidth, PhosphorScopeEngine.GridHalfHeight, 0.04f, 0.10f);
            _material.SetVector(ScreenId, screen);
            for (int i = 0; i < _ramp.Length; i++) _ramp[i] = Vector4.one;
            _material.SetVectorArray(RampId, _ramp);
            _material.SetVector(GridId, new Vector4(0.5f, 0.5f, 0.5f, 0.4f));
            for (int i = 0; i < _wave.Length; i++) _wave[i] = Vector4.zero;
            _material.SetVectorArray(WaveId, _wave);

            // The dark tube behind it. Without its shader the scope still works, only flatter.
            Shader glassShader = Shader.Find("XrMusicViz/PhosphorGlass");
            if (glassShader == null)
            {
                Debug.LogWarning("XrMusicViz: shader XrMusicViz/PhosphorGlass is missing; the scope is drawn without its glass.");
                return;
            }

            _glassMaterial = new Material(glassShader) { name = "Phosphor Glass" };
            int glassCount = _engine.GlassVertices.Length;
            _glassMesh = new Mesh { name = "Phosphor Glass" };
            _glassMesh.SetVertexBufferParams(glassCount,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4));
            _glassMesh.SetVertexBufferData(_engine.GlassVertices, 0, 0, glassCount, 0, Quiet);
            _glassMesh.indexFormat = glassCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _glassMesh.SetTriangles(_engine.GlassTriangles, 0, false);
            // The rim, its aura (1.77 m by 1.13 m at the outer edge) and the depth of the tube (z from 0.11 to 0.65).
            _glassMesh.bounds = new Bounds(new Vector3(0f, 0f, 0.36f), new Vector3(3.56f, 2.28f, 0.60f));

            var glass = new GameObject("Phosphor Glass");
            glass.transform.SetParent(Root, false);
            glass.AddComponent<MeshFilter>().sharedMesh = _glassMesh;
            var glassRenderer = glass.AddComponent<MeshRenderer>();
            glassRenderer.sharedMaterial = _glassMaterial;
            Quieten(glassRenderer);
            _glassMaterial.SetVector(ScreenId, screen);
            _glassMaterial.SetVector(SheenId, new Vector4(0.055f, 0.45f, 0f, 0f));
            _glassMaterial.SetVectorArray(WaveId, _wave);
            _glassMaterial.SetVector(HazeColourId, Vector4.one);
            _glassMaterial.SetVector(RimColourId, Vector4.one);
            _glassMaterial.SetVector(WaveColourId, Vector4.one);
        }

        static void Quieten(MeshRenderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            if (_engine == null || _mesh == null || _material == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _engine.Step(features, dt);

            // Only the newest copy of each ring buffer, the bars and the dust changed.
            _mesh.SetVertexBufferData(_engine.Vertices, _engine.TraceDirtyStart, _engine.TraceDirtyStart, _engine.TraceDirtyCount, 0, Quiet);
            _mesh.SetVertexBufferData(_engine.Vertices, _engine.LoopDirtyStart, _engine.LoopDirtyStart, _engine.LoopDirtyCount, 0, Quiet);
            _mesh.SetVertexBufferData(_engine.Vertices, _engine.BarDirtyStart, _engine.BarDirtyStart, _engine.BarDirtyCount, 0, Quiet);
            _mesh.SetVertexBufferData(_engine.Vertices, _engine.DustDirtyStart, _engine.DustDirtyStart, _engine.DustDirtyCount, 0, Quiet);

            float[] u = _engine.U;
            _material.SetVector(RingId, Pack(u, PhosphorScopeEngine.UTrace));
            _material.SetVector(RingLoopId, Pack(u, PhosphorScopeEngine.ULoop));
            _material.SetVector(BeamId, Pack(u, PhosphorScopeEngine.UBeam));
            _material.SetVector(GainId, Pack(u, PhosphorScopeEngine.UGain));
            _material.SetVector(LookId, Pack(u, PhosphorScopeEngine.ULook));
            _material.SetVector(RoseId, Pack(u, PhosphorScopeEngine.URose));
            _material.SetVector(ClockId, Pack(u, PhosphorScopeEngine.UClock));
            _material.SetVector(WaveCentreId, Pack(u, PhosphorScopeEngine.UWaveC));
            _material.SetVector(BarsId, Pack(u, PhosphorScopeEngine.UBars));
            for (int w = 0; w < _wave.Length; w++) _wave[w] = Pack(u, PhosphorScopeEngine.UWave + 4 * w);
            _material.SetVectorArray(WaveId, _wave);
            Tint(palette);

            if (_glassMaterial != null)
            {
                _glassMaterial.SetVector(WaveCentreId, Pack(u, PhosphorScopeEngine.UWaveC));
                _glassMaterial.SetVector(HazeId, Pack(u, PhosphorScopeEngine.UHaze));
                _glassMaterial.SetVector(TintId, Pack(u, PhosphorScopeEngine.UTint));
                _glassMaterial.SetVectorArray(WaveId, _wave);
                _glassMaterial.SetVector(HazeColourId, Glow(palette, 0.72f));
                _glassMaterial.SetVector(RimColourId, Glow(palette, 0.55f));
                _glassMaterial.SetVector(WaveColourId, Glow(palette, 0.16f));
            }
        }

        protected override void OnTeardown()
        {
            CreatureDraw.DestroyOwned(_mesh);
            CreatureDraw.DestroyOwned(_glassMesh);
            CreatureDraw.DestroyOwned(_material);
            CreatureDraw.DestroyOwned(_glassMaterial);
            _mesh = null;
            _glassMesh = null;
            _material = null;
            _glassMaterial = null;
            _engine = null;
        }

        static Vector4 Pack(float[] u, int at) => new Vector4(u[at], u[at + 1], u[at + 2], u[at + 3]);

        // The palette as linear light for the shader, and a muted tone of it for the graticule.
        void Tint(Palette palette)
        {
            for (int i = 0; i < _ramp.Length; i++)
            {
                Color c = CreatureDraw.ToVertex(Lift(palette.Sample(i / (float)(_ramp.Length - 1))));
                _ramp[i] = new Vector4(c.r, c.g, c.b, 1f);
            }

            _material.SetVectorArray(RampId, _ramp);

            Color grid = palette.Sample(0.42f);
            float grey = 0.3f * grid.r + 0.59f * grid.g + 0.11f * grid.b;
            grid = Color.Lerp(grid, new Color(grey, grey, grey, 1f), 0.45f);
            float top = Mathf.Max(grid.r, Mathf.Max(grid.g, Mathf.Max(grid.b, 0.05f)));
            grid *= 0.85f / top;
            grid = CreatureDraw.ToVertex(grid);
            _material.SetVector(GridId, new Vector4(grid.r, grid.g, grid.b, 0.42f));
        }

        // A stop of the palette at full strength, as linear light: the hue the haze, the aura and the rings take.
        static Vector4 Glow(Palette palette, float t)
        {
            Color c = palette.Sample(t);
            float top = Mathf.Max(c.r, Mathf.Max(c.g, Mathf.Max(c.b, 0.05f)));
            c = CreatureDraw.ToVertex(new Color(c.r / top, c.g / top, c.b / top, 1f));
            return new Vector4(c.r, c.g, c.b, 1f);
        }

        // Keeps the hue of a palette stop and lifts the dark ones, so every element reads as light.
        static Color Lift(Color c)
        {
            float value = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float gain = (0.55f + 0.45f * value) / Mathf.Max(value, 0.05f);
            return new Color(c.r * gain, c.g * gain, c.b * gain, 1f);
        }
    }
}
