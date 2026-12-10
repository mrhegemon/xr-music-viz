using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// Five lumens, one per register from bass to treble, flying and writing the music into six-second ribbons of
    /// light: a hit in a lumen's range makes it dart, swell, burst into sparks and sets its path swaying, every kick
    /// runs a glint down all the trails, a build opens the figure up and the whole drawing breathes with the
    /// loudness. The light they throw is a soft glow along each trail. A pinch (hand, controller or mouse button)
    /// takes the nearest lumen as a pen; the strokes stay and fade over ten seconds. <see cref="LumenTrailSim"/>
    /// writes the drawing into one small dynamic mesh.
    /// </summary>
    public sealed class LumenTrailVisual : VisualBase
    {
        // A ribbon's quad reaches 4.4 half widths past the path but never more than 0.05 m past its core (0.08 m
        // for the broadest). A lumen's halo is a soft dot of up to 0.3 m and a bead of up to 0.2 m: both too faint
        // past a third of that to be worth holding the box open for (a renderer is culled whole, so the soft edge of a
        // glow past the box still draws while any of the box is in view).
        const float Pad = 0.11f;

        LumenTrailSim _sim;
        TonandiDraw _draw;
        LineRenderer _stroke;
        Bounds _bounds;

        public override string Name => VisualCatalogContract.DisplayName(VisualCatalogContract.LumenTrail);
        // The drawing is a wide, shallow tangle (a metre either side, half a metre up and down), so a landscape
        // screen is fitted to that box rather than to a sphere round it. The box holds the figure a little wider
        // open than it rests, so a build does not run it off the screen.
        public override VisualFraming Framing => new VisualFraming(1.1f, 0f, 6f, StagePlacement.Floating, 0.92f, 0.58f, 0.46f);
        public float SpectrumResponse => _sim?.SpectrumResponse ?? 0f;
        public float HandResponse => _sim?.HandResponse ?? 0f;
        public int StrokeCount => _sim?.Count ?? 0;
        public Vector3 HeadLocal => _sim != null ? new Vector3(_sim.HeadX, _sim.HeadY, _sim.HeadZ) : Vector3.zero;

        protected override void OnBuild()
        {
            _sim = new LumenTrailSim();
            // Until the first tick says where everything is: the paths with the room they need.
            _bounds = new Bounds(Vector3.zero,
                new Vector3(2f * (LumenTrailSim.ReachX + Pad), 2f * (LumenTrailSim.ReachY + Pad), 2f * (LumenTrailSim.ReachZ + Pad)));
            TonandiMesh topology = LumenTrailMesh.Build();
            _draw = new TonandiDraw(Root, "Trails", "XrMusicViz/LumenTrail", topology, _sim.Uniforms, _bounds, Context.BarMaterial);
            LumenTrailMesh.Restream(_draw.Mesh, topology);
            // Nothing is in the buffer until something is written to it: the whole drawing goes up once, blank.
            LumenTrailMesh.Upload(_draw.Mesh, _sim.VertexBuffer, 0, LumenTrailSim.Vertices);
            // A crisp core laid over the stroke while it is being drawn.
            _stroke = VisualUtil.MakeLine(Root, "Stroke", Context.BarMaterial, 0.006f, 0);
            _stroke.enabled = false;
        }

        public override void Tick(AudioFeatures features, Palette palette, float dt)
        {
            _sim.Tick(features, PrimaryCreature, SecondaryCreature, dt);
            Upload();
            _draw.Apply(palette);

            int first = _sim.NewestStart;
            int count = _sim.Count - first;
            if (!_sim.Drawing || count < 2)
            {
                _stroke.enabled = false;
                return;
            }

            _stroke.positionCount = count;
            for (int i = 0; i < count; i++) _stroke.SetPosition(i, CreatureDraw.Point(_sim.Stroke, first + i));
            _stroke.enabled = true;
            Color ink = Color.Lerp(palette.Sample(_sim.ColorT), Color.white, 0.65f);
            ink.a = 0.75f;
            CreatureDraw.Paint(_stroke, ink, 0.004f + 0.05f * _sim.Width);
        }

        void Upload()
        {
            // The trail strips, then the stroke block (left alone while there is no drawing to show), then the heads,
            // sparks and beads: each run is one copy of what the sim wrote, already laid out the way the mesh streams it.
            const int strokeStart = LumenTrailSim.TrailVertices;
            const int strokeEnd = strokeStart + LumenTrailSim.StrokeVertices;
            Mesh mesh = _draw.Mesh;
            float[] buffer = _sim.VertexBuffer;
            LumenTrailMesh.Upload(mesh, buffer, 0, _sim.StrokeChanged ? strokeEnd : strokeStart);
            LumenTrailMesh.Upload(mesh, buffer, strokeEnd, LumenTrailSim.Vertices);

            // Culling goes by the box round what is really drawn, so a pen carried far from the paths is still seen
            // and an idle drawing is not held to a box that would fit it anywhere.
            float[] e = _sim.Extent;
            _bounds.SetMinMax(new Vector3(e[0] - Pad, e[1] - Pad, e[2] - Pad), new Vector3(e[3] + Pad, e[4] + Pad, e[5] + Pad));
            mesh.bounds = _bounds;
        }

        protected override void OnTeardown()
        {
            _draw?.Release();
            _draw = null;
            _sim = null;
        }
    }
}
