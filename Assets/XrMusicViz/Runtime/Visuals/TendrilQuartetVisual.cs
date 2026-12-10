using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Four jellyfish swimming as a pod at different depths, one per quarter of the spectrum, biggest for the bass.
    /// Each keeps its own beat: a hit in its range snaps the bell shut, kicks the animal upward and sends the jolt
    /// and a ripple of light down its tendrils; how loud its quarter is sets how long the tendrils trail. The
    /// nearest one reaches for a hand. <see cref="TendrilQuartetSim"/> holds the state; XrTendrilQuartet draws
    /// them, with the light they throw on the water around them, in one call.
    /// </summary>
    public sealed class TendrilQuartetVisual : VisualBase
    {
        TendrilQuartetSim _sim;
        TonandiDraw _draw;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.TendrilQuartet);

        // The sphere holds the pod and the glow around it; the box is what a landscape screen really fits: the
        // pod is about 2.1 m across and 1.8 m tall from the pink bell's top to the longest feeder, and 1.5 m deep.
        public override VisualFraming Framing => new VisualFraming(1.3f, -0.15f, 6f, StagePlacement.Floating, 1.15f, 0.85f, 0.5f);
        public float SpectrumResponse => _sim?.SpectrumResponse ?? 0f;
        public float HandResponse => _sim?.HandResponse ?? 0f;

        public Vector3 TendrilTip(int creature, int tendril)
        {
            if (_sim == null) return Vector3.zero;
            _sim.TendrilPoint(creature, tendril, 1f, out float x, out float y, out float z);
            return new Vector3(x, y, z);
        }

        protected override void OnBuild()
        {
            _sim = new TendrilQuartetSim { FillPoints = false };
            // The shader moves the vertices after culling has looked, so the bounds are what the four animals fill:
            // the bells and the tendrils that hang below them (the longest tips and the haze round the bells reach a
            // little past it, and are faint). The stills frame on them.
            var bounds = new Bounds(new Vector3(0f, -0.03f, -0.02f), new Vector3(2.3f, 1.6f, 1.2f));
            _draw = new TonandiDraw(Root, "Quartet", "XrMusicViz/TendrilQuartet", TendrilQuartetMesh.Build(_sim),
                _sim.Uniforms, bounds, Context.BarMaterial);
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            _draw.Apply(palette);
        }

        protected override void OnTeardown()
        {
            _draw?.Release();
            _draw = null;
            _sim = null;
        }
    }
}
