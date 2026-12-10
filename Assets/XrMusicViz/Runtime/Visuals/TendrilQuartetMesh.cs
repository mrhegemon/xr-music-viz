using System;
using XrMusicViz.Core;
using static XrMusicViz.Core.TonandiMath;

namespace XrMusicViz.Visuals
{
    /// <summary>
    /// The geometry XrTendrilQuartet poses: for each jellyfish a halo, a plume of light, its tendrils and oral arms,
    /// the bell and an inner glow, drawn in that order; and the motes of marine snow and the soft bokeh discs
    /// between them. Everything is sorted far to near so one transparent mesh composes correctly. Uv0.w names the
    /// part (the list is repeated at the top of the shader).
    /// </summary>
    static class TendrilQuartetMesh
    {
        public const int Specks = 150;
        public const int Bokeh = 16;
        const int PlumePoints = 14;

        // Parts: 0 marginal tendril, 1 oral arm, 2 bell, 3 inner glow, 4 speck of snow, 5 halo, 6 plume, 7 bokeh.
        public static TonandiMesh Build(TendrilQuartetSim sim)
        {
            var mesh = new TonandiMesh();
            int creatures = TendrilQuartetSim.Creatures;
            int items = creatures + Specks + Bokeh;
            var order = new int[items];
            var key = new float[items];
            for (int i = 0; i < items; i++)
            {
                order[i] = i;
                key[i] = i < creatures ? -TendrilQuartetSim.CenterZ[i] : -Z(i - creatures);
            }

            // Smaller keys first: the farthest (largest z, the viewer looks along +z) is drawn first.
            Array.Sort(key, order);
            for (int n = 0; n < items; n++)
            {
                int item = order[n];
                if (item < creatures) Jellyfish(mesh, sim, item);
                else Mote(mesh, item - creatures);
            }

            return mesh;
        }

        static float Z(int mote) => (Hash(5800 + mote) - 0.5f) * 1.6f;

        static void Jellyfish(TonandiMesh mesh, TendrilQuartetSim sim, int c)
        {
            mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, c, 5f) });
            mesh.Strand(PlumePoints, (k, s) => new TonandiVertex { Uv0 = new Float4(0f, 0f, c, 6f) });

            for (int t = 0; t < TendrilQuartetSim.Tendrils; t++)
            {
                int i = c * TendrilQuartetSim.Tendrils + t;
                var tendril = new TonandiVertex
                {
                    Uv0 = new Float4(0f, 0f, c, t < TendrilQuartetSim.Marginal ? 0f : 1f),
                    Uv1 = new Float4(sim.Angle[i], sim.Seed[i], sim.Reach[i], sim.Pull[i]),
                    Uv2 = new Float4(sim.Curl[i], 0f, 0f, 0f)
                };
                mesh.Strand(TendrilQuartetSim.Segments, (k, s) => tendril);
            }

            mesh.Grid(48, 14, (u, v) => new TonandiVertex { Uv0 = new Float4(v, u, c, 2f) });
            mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, c, 3f) });
        }

        // The motes drift upward in the shader (the vertex y is where in the loop one starts). The first Specks of
        // them are fine snow; the last few are big, faint discs that sit out of focus.
        static void Mote(TonandiMesh mesh, int m)
        {
            bool bokeh = m >= Specks;
            float spread = bokeh ? 1.35f : 1.5f;
            mesh.Dot(new TonandiVertex
            {
                Position = new Float4((Hash(5000 + m) - 0.5f) * 2f * spread, Hash(5400 + m) * 2.2f, Z(m)),
                Uv0 = new Float4(0f, 0f, Hash(6200 + m), bokeh ? 7f : 4f)
            });
        }
    }
}
