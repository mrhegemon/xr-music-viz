using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A crimson sea fan growing from a pool of light, and lit from inside: every limb is a tube with a hot middle
    /// and a halo that spills onto the twigs beside it. Mids open its five limbs, each limb listening to its own
    /// slice of the spectrum, and a drop throws the whole fan wide; bass sways and thickens the wood; every kick
    /// sends a packet of light up the branches that flashes the polyps as it arrives, swells the pool and pulses
    /// the ground ring; treble flickers single polyps and speeds the orbiting spores. The fan leans toward a hand.
    /// <see cref="CrimsonBranchSim"/> grows it once; XrCrimsonBranch poses and lights it.
    /// </summary>
    public sealed class CrimsonBranchVisual : VisualBase
    {
        // A ring this thin would be less than a pixel wide from the distance a still is framed at.
        const float RingWidth = 0.011f;

        readonly Vector3[] _ringScratch = new Vector3[CrimsonBranchSim.RingPoints];
        CrimsonBranchSim _sim;
        TonandiDraw _draw;
        LineRenderer _ring;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.CrimsonBranch);
        // The fan is wider and taller than it was when loud (up to 1.15 m a side), so the view is a little higher.
        public override VisualFraming Framing => new VisualFraming(1.0f, -0.36f, -9f, StagePlacement.Ground);
        public float SpectrumResponse => _sim?.SpectrumResponse ?? 0f;
        public float HandResponse => _sim?.HandResponse ?? 0f;
        public float RingRadius => _sim?.RingRadius ?? 0f;
        public Vector3 Joint(int i) => _sim != null ? CreatureDraw.Point(_sim.JointsPos, i) : Vector3.zero;

        protected override void OnBuild()
        {
            _sim = new CrimsonBranchSim { FillPoints = false };
            // The fan (1.1 m a side loud), the pool and the plankton it drifts through; the shader poses it all after
            // culling has looked, so these have to hold the loudest pose.
            var bounds = new Bounds(new Vector3(0f, -0.38f, 0f), new Vector3(2.2f, 1.8f, 1.8f));
            _draw = new TonandiDraw(Root, "Coral", "XrMusicViz/CrimsonBranch", TonandiGeometry.Coral(_sim),
                _sim.Uniforms, bounds, Context.BarMaterial);
            _draw.UseCoral();
            _ring = VisualUtil.MakeLine(Root, "Ground Ring", Context.BarMaterial, RingWidth, CrimsonBranchSim.RingPoints);
            _ring.loop = true;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            _draw.Apply(palette);
            CreatureDraw.Polyline(_ring, _sim.Ring, 0, CrimsonBranchSim.RingPoints, _ringScratch);
            Color ring = Color.Lerp(new Color(1f, 0.18f, 0.24f), palette.Sample(0.2f), 0.2f);
            ring.a = 0.45f + 0.4f * features.Pulse;
            CreatureDraw.Paint(_ring, ring, RingWidth + 0.012f * features.Pulse);
        }

        protected override void OnTeardown()
        {
            _draw?.Release();
            _draw = null;
            _sim = null;
        }
    }
}
