using UnityEngine;
using UnityEngine.Rendering;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Shared raymarch host for the 3D fractal scenes. One sphere, one material, audio uniforms
    /// updated every frame. Formula numbers match XrFractalWorld.shader.
    /// </summary>
    public abstract class FractalWorldVisual : VisualBase
    {
        const float Radius = 0.72f;

        static readonly int Ramp0Id = Shader.PropertyToID("_Ramp0");
        static readonly int Ramp1Id = Shader.PropertyToID("_Ramp1");
        static readonly int Ramp2Id = Shader.PropertyToID("_Ramp2");
        static readonly int Ramp3Id = Shader.PropertyToID("_Ramp3");
        static readonly int FormulaId = Shader.PropertyToID("_Formula");
        static readonly int PowerId = Shader.PropertyToID("_Power");
        static readonly int FoldId = Shader.PropertyToID("_Fold");
        static readonly int ScaleId = Shader.PropertyToID("_Scale");
        static readonly int BassId = Shader.PropertyToID("_Bass");
        static readonly int MidId = Shader.PropertyToID("_Mid");
        static readonly int TrebleId = Shader.PropertyToID("_Treble");
        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int FlyId = Shader.PropertyToID("_Fly");
        static readonly int SpinId = Shader.PropertyToID("_Spin");
        static readonly int JuliaId = Shader.PropertyToID("_Julia");

        readonly int _formula;
        readonly float _fly;
        Material _material;
        GameObject _shell;
        float _clock;
        float _spin;
        float _bass, _mid, _treble, _pulse;

        protected FractalWorldVisual(int formula, float fly)
        {
            _formula = formula;
            _fly = fly;
        }

        public override VisualFraming Framing => new VisualFraming(1.35f, 0f, 14f, StagePlacement.Floating);

        protected override void OnBuild()
        {
            _material = BarsKit.Owned("XrMusicViz/FractalWorld", Context.BarMaterial);
            _material.SetFloat(FormulaId, _formula);
            _shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _shell.name = Name;
            VisualUtil.StripCollider(_shell);
            _shell.transform.SetParent(Root, false);
            _shell.transform.localScale = Vector3.one * (Radius * 2f);
            Renderer renderer = VisualUtil.PrepRenderer(_shell, _material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        protected override void OnTeardown()
        {
            if (_material != null) CreatureDraw.DestroyOwned(_material);
            _material = null;
            _shell = null;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _clock += dt;
            _bass = Mathf.Lerp(_bass, features.Bass, 1f - Mathf.Exp(-dt * 8f));
            _mid = Mathf.Lerp(_mid, features.Mid, 1f - Mathf.Exp(-dt * 8f));
            _treble = Mathf.Lerp(_treble, features.Treble, 1f - Mathf.Exp(-dt * 10f));
            _pulse = Mathf.Max(features.Pulse, _pulse * Mathf.Exp(-dt * 4f));
            _spin += dt * (0.18f + _mid * 0.35f + features.Centroid * 0.12f);

            Color a = palette.Sample(0f);
            Color b = palette.Sample(0.33f);
            Color c = palette.Sample(0.66f);
            Color d = palette.Sample(1f);
            _material.SetColor(Ramp0Id, a);
            _material.SetColor(Ramp1Id, b);
            _material.SetColor(Ramp2Id, c);
            _material.SetColor(Ramp3Id, d);
            _material.SetFloat(BassId, _bass);
            _material.SetFloat(MidId, _mid);
            _material.SetFloat(TrebleId, _treble);
            _material.SetFloat(PulseId, _pulse);
            _material.SetFloat(ClockId, _clock);
            _material.SetFloat(FlyId, _fly * (0.35f + _bass * 0.4f));
            _material.SetFloat(SpinId, _spin);
            DriveShape(features);
        }

        protected abstract void DriveShape(AudioFeatures features);

        protected void SetPower(float power) => _material.SetFloat(PowerId, power);
        protected void SetFold(float fold) => _material.SetFloat(FoldId, fold);
        protected void SetScale(float scale) => _material.SetFloat(ScaleId, scale);
        protected void SetJulia(Vector4 julia) => _material.SetVector(JuliaId, julia);
    }

    /// <summary>
    /// Kaleidoscopic fold world inspired by fly-through fractal explorers. Bass opens the scale,
    /// mids twist the fold, and the camera path drifts through the caverns.
    /// </summary>
    public sealed class AestrethraVisual : FractalWorldVisual
    {
        public AestrethraVisual() : base(0, 0.22f) { }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.Aestrethra);

        protected override void DriveShape(AudioFeatures features)
        {
            SetFold(0.85f + features.Mid * 0.7f + features.Centroid * 0.25f);
            SetScale(1.85f + features.Bass * 0.55f + features.Pulse * 0.12f);
        }
    }

    /// <summary>Power-n Mandelbulb. The power rises with the mids so the lobes split on brighter tone.</summary>
    public sealed class MandelbulbVisual : FractalWorldVisual
    {
        public MandelbulbVisual() : base(1, 0.04f) { }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.Mandelbulb);

        protected override void DriveShape(AudioFeatures features)
        {
            SetPower(6.2f + features.Mid * 3.4f + features.Treble * 1.1f);
        }
    }

    /// <summary>Mandelbox with a music-driven scale. Bass folds the rooms tighter; beats punch the glow.</summary>
    public sealed class MandelboxVisual : FractalWorldVisual
    {
        public MandelboxVisual() : base(2, 0.06f) { }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.Mandelbox);

        protected override void DriveShape(AudioFeatures features)
        {
            SetScale(2.05f + features.Bass * 0.7f - features.Treble * 0.15f);
        }
    }

    /// <summary>Quaternion Julia orb. The constant wanders with centroid and mid energy.</summary>
    public sealed class JuliaOrbVisual : FractalWorldVisual
    {
        public JuliaOrbVisual() : base(3, 0.03f) { }

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.JuliaOrb);

        protected override void DriveShape(AudioFeatures features)
        {
            float t = features.Time * 0.15f + features.Centroid;
            SetJulia(new Vector4(
                -0.22f + features.Mid * 0.18f,
                0.52f + Mathf.Sin(t) * 0.16f,
                0.12f + features.Treble * 0.2f,
                0.08f + features.Bass * 0.1f));
        }
    }
}
