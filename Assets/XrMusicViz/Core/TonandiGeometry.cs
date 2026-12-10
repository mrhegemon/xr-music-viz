using System;
using static XrMusicViz.Core.TonandiMath;

namespace XrMusicViz.Core
{
    /// <summary>
    /// Builds the meshes the Tónandi shaders pose. Engine-free; the visuals upload them. The channel
    /// layout of each part is repeated at the top of the shader that reads it. Uv0.w names the part.
    /// </summary>
    public static class TonandiGeometry
    {
        public const int MeadowPollen = 320;
        public const int CoralPlankton = 150;
        public const int QuartetBubbles = 140;
        public const int WireGlints = 180;

        static int[] BackToFront(int count, Func<int, float> depth)
        {
            var order = new int[count];
            var keys = new float[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
                keys[i] = -depth(i);
            }

            Array.Sort(keys, order);
            return order;
        }

        // Parts: 0 blade, 1 tip bud, 2 pod lattice, 3 pod glow, 4 pod stalk, 5 pollen, 6 kick ring, 7 hand glow.
        public static TonandiMesh Meadow(FilamentMeadowSim sim)
        {
            var mesh = new TonandiMesh();
            for (int w = 0; w < FilamentMeadowSim.Waves; w++)
            {
                int wave = w;
                mesh.Strand(65, (i, t) => new TonandiVertex
                {
                    Position = new Float4(Cos(t * Tau), 0f, Sin(t * Tau)),
                    Uv0 = new Float4(0f, 0f, wave, 6f)
                });
            }

            foreach (int i in BackToFront(FilamentMeadowSim.Filaments, n => sim.RootZ[n]))
            {
                var blade = new TonandiVertex
                {
                    Position = new Float4(sim.RootX[i], 0f, sim.RootZ[i]),
                    Uv0 = new Float4(0f, 0f, sim.Seed[i], 0f),
                    Uv1 = new Float4(sim.Zone[i], sim.Tall[i], sim.LeanX[i], sim.LeanZ[i])
                };
                mesh.Strand(FilamentMeadowSim.Segments, (k, t) => blade);
                blade.Uv0.W = 1f;
                mesh.Dot(blade);
            }

            for (int s = 0; s < FilamentMeadowSim.Stalks; s++)
            {
                int pod = s;
                float a = sim.PodAngle[s];
                var stalk = new TonandiVertex
                {
                    Position = new Float4(Cos(a) * sim.PodRing[s], 0f, Sin(a) * sim.PodRing[s]),
                    Uv0 = new Float4(0f, 0f, s, 4f)
                };
                mesh.Strand(12, (k, t) => stalk);

                float size = sim.PodSize[s];
                for (int m = 0; m < 6; m++)
                {
                    float lon = m / 6f * Tau + 0.3f;
                    mesh.Strand(9, (k, t) => Lattice(pod, size, t * 3.14159f, lon, 0.7f, 0f));
                }

                for (int r = 1; r <= 2; r++)
                {
                    float lat = r * 3.14159f / 3f;
                    mesh.Strand(13, (k, t) => Lattice(pod, size, lat, t * Tau, 0f, 1f));
                }

                mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, s, 3f), Uv1 = new Float4(size) });
            }

            for (int m = 0; m < MeadowPollen; m++)
            {
                float r = sim.Radius * Sqrt(Math.Max(0f, (m + 0.5f) / MeadowPollen));
                r = Math.Max(r, sim.Clearing);
                float a = m * Golden + 1.1f;
                mesh.Dot(new TonandiVertex
                {
                    Position = new Float4(Cos(a) * r, 0f, Sin(a) * r),
                    Uv0 = new Float4(0f, 0f, Hash(2000 + m), 5f),
                    Uv1 = new Float4(Hash(2600 + m), Hash(3200 + m), sim.HeightScale)
                });
            }

            for (int h = 0; h < 2; h++) mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, h, 7f) });
            return mesh;
        }

        /// <summary>One strand of a pod's cage: a meridian (lat runs) or a ring (lon runs).</summary>
        static TonandiVertex Lattice(int pod, float size, float lat, float lon, float twist, float ring)
        {
            Float4 p = Surface(size, lat, lon + Sin(lat) * twist);
            Float4 q = ring > 0.5f
                ? Surface(size, lat, lon + 0.05f)
                : Surface(size, lat + 0.05f, lon + Sin(lat + 0.05f) * twist);
            return new TonandiVertex
            {
                Position = p,
                Normal = new Float4(q.X - p.X, q.Y - p.Y, q.Z - p.Z),
                Uv0 = new Float4(0f, 0f, pod, 2f)
            };
        }

        static Float4 Surface(float size, float lat, float lon)
        {
            float s = Sin(lat);
            return new Float4(Cos(lon) * s * size, Cos(lat) * 1.3f * size, Sin(lon) * s * size);
        }

        // Parts: 0 wood, 1 polyp, 2 floor glow, 3 spore, 4 plankton, 5 canopy glow.
        public static TonandiMesh Coral(CrimsonBranchSim sim)
        {
            var mesh = new TonandiMesh();
            // The pool reaches as far as the limbs do.
            mesh.Dot(new TonandiVertex
            {
                Position = new Float4(0f, CrimsonBranchSim.Floor + 0.004f, 0f),
                Uv0 = new Float4(0f, 0f, 0.88f, 2f)
            });
            // The faint glow the fan throws round its canopy; drawn first, so the wood stands in front of it.
            mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, 0.85f, 5f) });

            foreach (int bone in BackToFront(CrimsonBranchSim.Bones, n => sim.A[n * 3 + 2] + sim.C[n * 3 + 2]))
            {
                mesh.Strand(sim.Level[bone] <= 2 ? 8 : 6, (k, t) =>
                {
                    Bezier(sim.A, sim.B, sim.C, bone, t, out float x, out float y, out float z,
                        out float tx, out float ty, out float tz);
                    return new TonandiVertex
                    {
                        Position = new Float4(x, y, z),
                        Normal = new Float4(tx, ty, tz),
                        Uv0 = new Float4(0f, 0f, CoreMath.Lerp(sim.Radius0[bone], sim.Radius1[bone], t), 0f),
                        Uv1 = new Float4(sim.Limb[bone], CoreMath.Lerp(sim.Path0[bone], sim.Path1[bone], t), sim.Level[bone], Hash(bone * 3 + 1))
                    };
                });

                if (sim.Level[bone] < 3) continue;
                int polyps = sim.Level[bone] == 4 ? 3 : 1;
                for (int n = 0; n < polyps; n++)
                {
                    int seed = bone * 17 + n * 5;
                    float spread = n == 0 ? 0f : 0.026f;
                    mesh.Dot(new TonandiVertex
                    {
                        Position = new Float4(
                            sim.C[bone * 3] + (Hash(seed + 1) - 0.5f) * 2f * spread,
                            sim.C[bone * 3 + 1] + (Hash(seed + 2) - 0.3f) * spread,
                            sim.C[bone * 3 + 2] + (Hash(seed + 3) - 0.5f) * 2f * spread),
                        Uv0 = new Float4(0f, 0f, n == 0 ? (sim.Level[bone] == 4 ? 0.021f : 0.016f) : 0.012f, 1f),
                        Uv1 = new Float4(sim.Limb[bone], sim.Path1[bone], sim.Level[bone], Hash(seed + 4))
                    });
                }
            }

            for (int i = 0; i < CrimsonBranchSim.Seeds; i++)
            {
                mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, i, 3f) });
            }

            for (int m = 0; m < CoralPlankton; m++)
            {
                float a = m * Golden;
                float r = 1.05f * Sqrt((m + 0.5f) / CoralPlankton);
                mesh.Dot(new TonandiVertex
                {
                    Position = new Float4(Cos(a) * r, Hash(4000 + m) * 1.5f, Sin(a) * r * 0.55f),
                    Uv0 = new Float4(0f, 0f, Hash(4500 + m), 4f)
                });
            }

            return mesh;
        }

        // Parts: 0 marginal tendril, 1 oral arm, 2 bell, 3 core glow, 4 bubble.
        public static TonandiMesh Quartet(TendrilQuartetSim sim)
        {
            var mesh = new TonandiMesh();
            foreach (int c in BackToFront(TendrilQuartetSim.Creatures, n => TendrilQuartetSim.CenterZ[n]))
            {
                mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, c, 3f) });
                for (int t = 0; t < TendrilQuartetSim.Tendrils; t++)
                {
                    int i = c * TendrilQuartetSim.Tendrils + t;
                    var tendril = new TonandiVertex
                    {
                        Uv0 = new Float4(0f, 0f, c, t < TendrilQuartetSim.Marginal ? 0f : 1f),
                        Uv1 = new Float4(sim.Angle[i], sim.Seed[i], sim.Reach[i])
                    };
                    mesh.Strand(TendrilQuartetSim.Segments, (k, s) => tendril);
                }

                int creature = c;
                mesh.Grid(48, 14, (u, v) => new TonandiVertex { Uv0 = new Float4(v, u, creature, 2f) });
            }

            for (int m = 0; m < QuartetBubbles; m++)
            {
                mesh.Dot(new TonandiVertex
                {
                    Position = new Float4((Hash(5000 + m) - 0.5f) * 2.6f, Hash(5400 + m) * 1.9f, (Hash(5800 + m) - 0.5f) * 0.8f),
                    Uv0 = new Float4(0f, 0f, Hash(6200 + m), 4f)
                });
            }

            return mesh;
        }

        // Parts: 0 ridge, 1 skirt under a ridge, 2 line running away, 3 treble glint.
        public static TonandiMesh Wire()
        {
            var mesh = new TonandiMesh();
            const int across = WireTerrainSim.Width;
            const int back = WireTerrainSim.Height;
            for (int k = 0; k < 8; k++)
            {
                int column = k * 9;
                mesh.Strand(back, (row, t) => new TonandiVertex
                {
                    Uv0 = new Float4(0f, 0f, row, 2f),
                    Uv1 = new Float4(column, column / (float)(across - 1))
                });
            }

            // Farthest first, so a nearer ridge's skirt hides what runs behind it.
            for (int r = back - 1; r >= 0; r--)
            {
                int row = r;
                for (int part = 1; part >= 0; part--)
                {
                    int kind = part;
                    mesh.Strand(across, (column, t) => new TonandiVertex
                    {
                        Uv0 = new Float4(0f, 0f, row, kind),
                        Uv1 = new Float4(column, t)
                    });
                }
            }

            for (int g = 0; g < WireGlints; g++)
            {
                int column = (int)(Hash(7000 + g) * 20f);
                if (g % 2 == 1) column = across - 1 - column;
                int row = (int)(Hash(7400 + g) * (back - 1));
                mesh.Dot(new TonandiVertex
                {
                    Uv0 = new Float4(0f, 0f, row, 3f),
                    Uv1 = new Float4(column, column / (float)(across - 1), Hash(7800 + g))
                });
            }

            return mesh;
        }

        // Parts: 0 link or dendrite, 1 axon, 2 cell body, 3 synapse spark, 4 axon tip, 5 bloom behind a hub, 6 membrane.
        public static TonandiMesh Veil(NeuralVeilSim sim)
        {
            var mesh = new TonandiMesh();
            float far = 0.1f;
            for (int i = 0; i < sim.NodeCount; i++) far = Math.Max(far, sim.Distance[i * NeuralVeilSim.Sources]);

            // Drawn first, so the lace sits in front of them: the sheet the net is draped on, then a bloom behind each hub.
            Membrane(mesh, sim, far);
            for (int h = 0; h < NeuralVeilSim.Blobs; h++)
            {
                int n = sim.Hub[h];
                Along(sim, n, n, 0f, 0f, out Float4 haloReach);
                mesh.Dot(new TonandiVertex
                {
                    Position = new Float4(sim.Node[n * 3], sim.Node[n * 3 + 1], sim.Node[n * 3 + 2] + 0.03f),
                    Uv0 = new Float4(0f, 0f, h == 0 ? 0.30f : 0.15f, 5f),
                    Uv1 = haloReach,
                    Uv2 = new Float4(CoreMath.Clamp01(sim.Distance[n * NeuralVeilSim.Sources] / far), Hash(n * 31 + 10), h == 0 ? 1f : 0.55f)
                });
            }

            // The deeper layer of lace goes in before the front one, so the front is drawn over it.
            BackLace(mesh, sim, far);

            foreach (int e in BackToFront(sim.EdgeCount, n => sim.Node[sim.EdgeA[n] * 3 + 2] + sim.Node[sim.EdgeB[n] * 3 + 2]))
            {
                int a = sim.EdgeA[e];
                int b = sim.EdgeB[e];
                float length = sim.Gap(a, b);
                float ax = sim.Node[a * 3], ay = sim.Node[a * 3 + 1], az = sim.Node[a * 3 + 2];
                float bx = sim.Node[b * 3], by = sim.Node[b * 3 + 1], bz = sim.Node[b * 3 + 2];
                float bow = (Hash(e * 5 + 1) - 0.5f) * 0.55f;
                float mx = (ax + bx) * 0.5f - (by - ay) * bow;
                float my = (ay + by) * 0.5f + (bx - ax) * bow;
                float mz = (az + bz) * 0.5f + (Hash(e * 5 + 2) - 0.5f) * 0.05f;
                mesh.Strand(7, (k, t) =>
                {
                    float u = 1f - t;
                    var v = new TonandiVertex
                    {
                        Position = new Float4(u * u * ax + 2f * u * t * mx + t * t * bx, u * u * ay + 2f * u * t * my + t * t * by,
                            u * u * az + 2f * u * t * mz + t * t * bz),
                        Normal = new Float4(u * (mx - ax) + t * (bx - mx), u * (my - ay) + t * (by - my), u * (mz - az) + t * (bz - mz)),
                        // Links are thinner in the middle, like drawn-out fibres.
                        Uv0 = new Float4(0f, 0f, 0.0062f - 0.0062f * 1.7f * t * u, 0f)
                    };
                    Along(sim, a, b, t, length, out v.Uv1);
                    float from = Math.Min(sim.Distance[a * NeuralVeilSim.Sources] + t * length, sim.Distance[b * NeuralVeilSim.Sources] + u * length);
                    v.Uv2 = new Float4(CoreMath.Clamp01(from / far), Hash(e * 5 + 3), 1f);
                    return v;
                });

                if (e % 2 != 0) continue;
                var spark = new TonandiVertex
                {
                    Position = new Float4((ax + 2f * mx + bx) * 0.25f, (ay + 2f * my + by) * 0.25f, (az + 2f * mz + bz) * 0.25f),
                    Uv0 = new Float4(0f, 0f, 0.022f, 3f),
                    Uv2 = new Float4(0.5f, Hash(e * 5 + 4))
                };
                Along(sim, a, b, 0.5f, length, out spark.Uv1);
                mesh.Dot(spark);
            }

            foreach (int i in BackToFront(sim.NodeCount, n => sim.Node[n * 3 + 2]))
            {
                float x = sim.Node[i * 3], y = sim.Node[i * 3 + 1], z = sim.Node[i * 3 + 2];
                float tint = CoreMath.Clamp01(sim.Distance[i * NeuralVeilSim.Sources] / far);
                Along(sim, i, i, 0f, 0f, out Float4 reach);
                int hub = Array.IndexOf(sim.Hub, i);
                // Cells toward the rim keep short, gently curled whiskers (one at most at the very edge), so the outline
                // of the net stays clean instead of sprouting hooks.
                float edgeness = CoreMath.Clamp01((x * x / (NeuralVeilSim.HalfWidth * NeuralVeilSim.HalfWidth)
                    + y * y / (NeuralVeilSim.HalfHeight * NeuralVeilSim.HalfHeight) - 0.45f) / 0.45f);
                int dendrites = hub >= 0 ? 7 : edgeness > 0.6f ? 1 : 2;
                for (int d = 0; d < dendrites; d++)
                {
                    int seed = i * 31 + d * 7;
                    float angle = Hash(seed + 1) * Tau;
                    float length = (hub >= 0 ? 0.11f : 0.04f * (1f - 0.45f * edgeness)) * (0.65f + 0.7f * Hash(seed + 2));
                    float curl = (Hash(seed + 3) - 0.5f) * (hub >= 0 ? 3.4f : 2f);
                    float lift = (Hash(seed + 4) - 0.5f) * 0.6f;
                    mesh.Strand(5, (k, t) =>
                    {
                        float turn = angle + curl * t;
                        return new TonandiVertex
                        {
                            Position = new Float4(x + Cos(turn) * length * t, y + Sin(turn) * length * t, z + lift * length * t),
                            Normal = new Float4(Cos(turn + curl * t), Sin(turn + curl * t), lift),
                            Uv0 = new Float4(0f, 0f, 0.0055f * (1f - 0.7f * t), 0f),
                            Uv1 = reach,
                            Uv2 = new Float4(tint, Hash(seed + 5), 1.25f * (1f - 0.45f * t))
                        };
                    });
                }

                mesh.Dot(new TonandiVertex
                {
                    Position = new Float4(x, y, z),
                    Uv0 = new Float4(0f, 0f, hub == 0 ? 0.062f : hub > 0 ? 0.044f : 0.017f + 0.009f * Hash(i * 31 + 9), 2f),
                    Uv1 = reach,
                    Uv2 = new Float4(tint, Hash(i * 31 + 10), hub >= 0 ? 1f : 0f)
                });
            }

            for (int i = 0; i < NeuralVeilSim.Filaments; i++)
            {
                int axon = i;
                // A tract carries the signal on from the cell it starts at.
                Along(sim, sim.AxonNode[i], sim.AxonNode[i], 0f, 0f, out Float4 root);
                var tip = new Float4(sim.AxonC[i * 3], sim.AxonC[i * 3 + 1], sim.AxonC[i * 3 + 2]);
                mesh.Strand(26, (k, t) =>
                {
                    Bezier(sim.AxonA, sim.AxonB, sim.AxonC, axon, t, out float x, out float y, out float z,
                        out float tx, out float ty, out float tz);
                    float s = t * sim.AxonLength[axon];
                    return new TonandiVertex
                    {
                        Position = new Float4(x, y, z),
                        Normal = new Float4(tx, ty, tz),
                        Uv0 = new Float4(0f, 0f, 0.0075f * (1f - 0.62f * t), 1f),
                        Uv1 = new Float4(root.X + s, root.Y + s, root.Z + s, root.W + s),
                        Uv2 = new Float4(CoreMath.Clamp01((root.X + s) / far), Hash(950 + axon), axon, t)
                    };
                });
                mesh.Dot(new TonandiVertex
                {
                    Position = new Float4(sim.AxonA[i * 3], sim.AxonA[i * 3 + 1], sim.AxonA[i * 3 + 2]),
                    Uv1 = new Float4(sim.AxonB[i * 3], sim.AxonB[i * 3 + 1], sim.AxonB[i * 3 + 2]),
                    Uv0 = new Float4(0f, 0f, 0.03f, 4f),
                    Uv2 = new Float4(CoreMath.Clamp01((root.X + sim.AxonLength[i]) / far), Hash(950 + i), i),
                    Uv3 = tip
                });
            }

            return mesh;
        }

        /// <summary>
        /// The deeper layer of the veil: a mirrored, slightly larger copy of every other link and a small bead at the end
        /// of each, hung behind the net. Uv3.x = 1 marks it; the shader dims it, leans its colour toward the rim and drifts
        /// it against the front layer, so the two part as the net moves. Its path lengths are the front's with the left and
        /// right sources swapped, so a pulse runs through both layers together.
        /// </summary>
        static void BackLace(TonandiMesh mesh, NeuralVeilSim sim, float far)
        {
            const float spread = 1.06f;
            const float behind = 0.3f;
            var beaded = new bool[sim.NodeCount];
            for (int e = 1; e < sim.EdgeCount; e += 2)
            {
                int a = sim.EdgeA[e];
                int b = sim.EdgeB[e];
                int edge = e;
                float length = sim.Gap(a, b);
                float ax = -sim.Node[a * 3] * spread, ay = sim.Node[a * 3 + 1] * spread, az = sim.Node[a * 3 + 2] + behind;
                float bx = -sim.Node[b * 3] * spread, by = sim.Node[b * 3 + 1] * spread, bz = sim.Node[b * 3 + 2] + behind;
                float bow = (Hash(e * 5 + 701) - 0.5f) * 0.55f;
                float mx = (ax + bx) * 0.5f - (by - ay) * bow;
                float my = (ay + by) * 0.5f + (bx - ax) * bow;
                float mz = (az + bz) * 0.5f + (Hash(e * 5 + 702) - 0.5f) * 0.05f;
                mesh.Strand(6, (k, t) =>
                {
                    float u = 1f - t;
                    Along(sim, a, b, t, length, out Float4 along);
                    float from = Math.Min(sim.Distance[a * NeuralVeilSim.Sources] + t * length, sim.Distance[b * NeuralVeilSim.Sources] + u * length);
                    return new TonandiVertex
                    {
                        Position = new Float4(u * u * ax + 2f * u * t * mx + t * t * bx, u * u * ay + 2f * u * t * my + t * t * by,
                            u * u * az + 2f * u * t * mz + t * t * bz),
                        Normal = new Float4(u * (mx - ax) + t * (bx - mx), u * (my - ay) + t * (by - my), u * (mz - az) + t * (bz - mz)),
                        Uv0 = new Float4(0f, 0f, 0.0048f - 0.0048f * 1.7f * t * u, 0f),
                        Uv1 = new Float4(along.X, along.Z, along.Y, along.W),
                        Uv2 = new Float4(CoreMath.Clamp01(from / far), Hash(edge * 5 + 703), 1f),
                        Uv3 = new Float4(1f)
                    };
                });

                for (int end = 0; end < 2; end++)
                {
                    int n = end == 0 ? a : b;
                    if (beaded[n]) continue;
                    beaded[n] = true;
                    Along(sim, n, n, 0f, 0f, out Float4 reachN);
                    mesh.Dot(new TonandiVertex
                    {
                        Position = new Float4(-sim.Node[n * 3] * spread, sim.Node[n * 3 + 1] * spread, sim.Node[n * 3 + 2] + behind),
                        Uv0 = new Float4(0f, 0f, 0.012f, 2f),
                        Uv1 = new Float4(reachN.X, reachN.Z, reachN.Y, reachN.W),
                        Uv2 = new Float4(CoreMath.Clamp01(sim.Distance[n * NeuralVeilSim.Sources] / far), Hash(n * 31 + 711), 0f),
                        Uv3 = new Float4(1f)
                    });
                }
            }
        }

        /// <summary>Path length from each source to a point <paramref name="t"/> along the link a-b.</summary>
        static void Along(NeuralVeilSim sim, int a, int b, float t, float length, out Float4 reach)
        {
            const int n = NeuralVeilSim.Sources;
            reach = new Float4(
                Math.Min(sim.Distance[a * n] + t * length, sim.Distance[b * n] + (1f - t) * length),
                Math.Min(sim.Distance[a * n + 1] + t * length, sim.Distance[b * n + 1] + (1f - t) * length),
                Math.Min(sim.Distance[a * n + 2] + t * length, sim.Distance[b * n + 2] + (1f - t) * length),
                Math.Min(sim.Distance[a * n + 3] + t * length, sim.Distance[b * n + 3] + (1f - t) * length));
        }

        const int MembraneColumns = 40;
        const int MembraneRows = 28;

        /// <summary>
        /// Part 6 of the veil: the sheet the net is draped on. A grid over the dish, cut to its elliptical outline, that
        /// the shader lights softly (brighter toward the rim, shaded by its slope) and runs the kick rings across.
        /// Uv0.xy is where it is on the ellipse (-1..1), Normal the slope of the dish, Uv1 the path length from each
        /// source (through the nearest cell, then straight), Uv2.x the colour position.
        /// </summary>
        static void Membrane(TonandiMesh mesh, NeuralVeilSim sim, float far)
        {
            const float hw = NeuralVeilSim.HalfWidth;
            const float hh = NeuralVeilSim.HalfHeight;
            const int sources = NeuralVeilSim.Sources;
            int first = mesh.Vertices.Count;
            for (int r = 0; r <= MembraneRows; r++)
            {
                for (int c = 0; c <= MembraneColumns; c++)
                {
                    float x = (c / (float)MembraneColumns * 2f - 1f) * hw;
                    float y = (r / (float)MembraneRows * 2f - 1f) * hh;
                    float z = NeuralVeilSim.Dish(x, y);
                    float wave = Cos(x * 6.2f + y * 1.6f);
                    float slopeX = 0.68f * x / (hw * hw) + 0.055f * 6.2f * wave;
                    float slopeY = 0.32f * y / (hh * hh) + 0.055f * 1.6f * wave;
                    float r0 = 100f, r1 = 100f, r2 = 100f, r3 = 100f;
                    for (int n = 0; n < sim.NodeCount; n++)
                    {
                        float dx = sim.Node[n * 3] - x, dy = sim.Node[n * 3 + 1] - y, dz = sim.Node[n * 3 + 2] - z;
                        float gap = Sqrt(dx * dx + dy * dy + dz * dz);
                        r0 = Math.Min(r0, sim.Distance[n * sources] + gap);
                        r1 = Math.Min(r1, sim.Distance[n * sources + 1] + gap);
                        r2 = Math.Min(r2, sim.Distance[n * sources + 2] + gap);
                        r3 = Math.Min(r3, sim.Distance[n * sources + 3] + gap);
                    }

                    mesh.Vertices.Add(new TonandiVertex
                    {
                        Position = new Float4(x, y, z),
                        Normal = new Float4(slopeX, slopeY, -1f),
                        Uv0 = new Float4(x / hw, y / hh, 0f, 6f),
                        Uv1 = new Float4(r0, r1, r2, r3),
                        Uv2 = new Float4(CoreMath.Clamp01(r0 / far), Hash(r * 53 + c * 7 + 11))
                    });
                }
            }

            int stride = MembraneColumns + 1;
            for (int r = 0; r < MembraneRows; r++)
            {
                for (int c = 0; c < MembraneColumns; c++)
                {
                    int a = first + r * stride + c;
                    float inside = 9f;
                    for (int k = 0; k < 4; k++)
                    {
                        Float4 p = mesh.Vertices[a + (k >> 1) * stride + (k & 1)].Uv0;
                        inside = Math.Min(inside, p.X * p.X + p.Y * p.Y);
                    }

                    if (inside >= 1f) continue; // wholly outside the outline
                    mesh.Indices.Add(a);
                    mesh.Indices.Add(a + stride);
                    mesh.Indices.Add(a + 1);
                    mesh.Indices.Add(a + 1);
                    mesh.Indices.Add(a + stride);
                    mesh.Indices.Add(a + stride + 1);
                }
            }
        }

        /// <summary>Topology of Lumen Trail's drawing; the sim writes its points every tick.</summary>
        public static TonandiMesh Trail()
        {
            var mesh = new TonandiMesh();
            var blank = new TonandiVertex();
            // A cross-section is three vertices, edge, middle and edge: with only the two edges the middle of the glow
            // would zigzag along the diagonals of the quads wherever the strip turns.
            for (int i = 0; i < LumenTrailSim.Lumens; i++)
            {
                mesh.Grid(2, LumenTrailSim.TrailPoints, (u, v) => new TonandiVertex { Uv0 = new Float4(v, 2f * u - 1f) });
            }

            for (int p = 0; p < LumenTrailSim.Capacity; p++) mesh.Strand(2, (k, t) => blank);
            for (int h = 0; h < LumenTrailSim.Lumens * 2; h++) mesh.Dot(blank);
            for (int s = 0; s < LumenTrailSim.Sparks; s++) mesh.Dot(blank);
            return mesh;
        }

        /// <summary>The grove's conductor: a unit circle the shader widens into a ring running over the floor.</summary>
        public static TonandiMesh GroveRing()
        {
            var mesh = new TonandiMesh();
            for (int r = 0; r < 4; r++)
            {
                int ring = r;
                mesh.Strand(97, (i, t) => new TonandiVertex
                {
                    Position = new Float4(Cos(t * Tau), 0f, Sin(t * Tau)),
                    Uv0 = new Float4(0f, 0f, ring, 0f)
                });
            }

            return mesh;
        }

        /// <summary>One quad of light; part 1 of the grove shader.</summary>
        public static TonandiMesh Lantern()
        {
            var mesh = new TonandiMesh();
            mesh.Dot(new TonandiVertex { Uv0 = new Float4(0f, 0f, 0f, 1f) });
            return mesh;
        }
    }
}
