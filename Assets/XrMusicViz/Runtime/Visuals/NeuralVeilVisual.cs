using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// A curved veil of neurons hung on a faint, softly lit membrane. Every kick swells the whole net a few percent
    /// and fires a signal from the central cell that travels the links cell by cell, mids start signals at the rim,
    /// treble sparks single synapses and draws the long axons out, and bass swells the hub cells. Cells nearer the
    /// viewer are brighter and a little larger, so the dish has depth, a second, dimmer layer of lace hangs behind
    /// the net and drifts against it, and Energy keeps the whole net lively. The kick's burst keeps a hot core and
    /// the colour of its cells instead of clipping to white. A hand draws the veil toward it and a pinch rings it
    /// where it was touched.
    /// <see cref="NeuralVeilSim"/> grows the net; XrNeuralVeil runs the signals along its path lengths.
    /// </summary>
    public sealed class NeuralVeilVisual : VisualBase
    {
        NeuralVeilSim _sim;
        TonandiDraw _draw;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.NeuralVeil);
        // The net is 2.1 x 1.56 m with a little give for the kick swell and the bob; the box lets a flat screen
        // fit that instead of the sphere around it, so the net fills the frame.
        public override VisualFraming Framing =>
            new VisualFraming(1.05f, NeuralVeilSim.RestY, 8f, StagePlacement.Panel, 1.12f, 0.86f, 0.25f);
        public float SpectrumResponse => _sim?.SpectrumResponse ?? 0f;
        public float HandResponse => _sim?.HandResponse ?? 0f;

        public Vector3 CenterLocal => _sim != null
            ? new Vector3(_sim.CenterX, _sim.CenterY, _sim.CenterZ)
            : new Vector3(0f, NeuralVeilSim.RestY, 0f);

        /// <summary>How far the first axon reaches from the centre.</summary>
        public float FilamentSpan()
        {
            if (_sim == null) return 0f;
            return Vector3.Distance(CreatureDraw.Point(_sim.FilamentLines, 0), CreatureDraw.Point(_sim.FilamentLines, 1));
        }

        protected override void OnBuild()
        {
            _sim = new NeuralVeilSim();
            // Covers the net and the deeper layer of lace hung behind it, their swell and ripple, with a little give
            // for the pull toward a hand. The gallery frames a visual on these bounds, so they are kept close.
            var bounds = new Bounds(new Vector3(0f, 0f, 0.1f), new Vector3(2.25f, 1.75f, 0.9f));
            _draw = new TonandiDraw(Root, "Veil", "XrMusicViz/NeuralVeil", TonandiGeometry.Veil(_sim),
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
