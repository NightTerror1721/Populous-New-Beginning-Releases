using System;
using System.Collections.Generic;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Volcanic archipelago: Poisson centres (min side/9), radius 3.5-8.5 % of the side; potential = max of cones with
    /// noise-warped edges; height = cone^1.6, crater sunk in the top 12 %. Naval, high islands.
    /// </summary>
    public sealed class VolcanicAlgorithm : MapTypeAlgorithm
    {
        private static readonly int P16 = Fx.Hundredths(160);
        private static readonly int K30 = Fx.Hundredths(30);
        private static readonly int K12 = Fx.Hundredths(12);
        private static readonly int K88 = Fx.Hundredths(88);

        private int[] _cone;
        private NoiseField _fine;

        /// <inheritdoc/>
        protected override void Build()
        {
            StageRandom random = Context.Rng("p");
            int count = ((16 * Side * Side) + 8192) / 16384; // round(16 · (side/128)²)
            List<GenPoint> centres = Context.Noise.Poisson(random, count, (Side << 16) / 9);
            var items = new List<ScatterPoint>(centres.Count);
            for (int i = 0; i < centres.Count; i++)
            {
                int radius = (int)(((long)Side << 16) * ((35L << 16) + (50L * random.NextFraction())) / (1000L << 16));
                items.Add(new ScatterPoint(centres[i], radius));
            }

            List<ScatterPoint> cones = Context.Scatter(items);
            NoiseField edge = Fbm("n", 100, 3);
            _fine = Fbm("f", 160, 3);
            _cone = new int[Context.Cells];
            for (int z = 0; z < Side; z++)
            {
                for (int x = 0; x < Side; x++)
                {
                    int best = -Fx.One;
                    int wobble = Fx.One + Fx.Mul(K30, edge.At(x, z));
                    for (int c = 0; c < cones.Count; c++)
                    {
                        int d = DistanceTo(x, z, cones[c].Point.X, cones[c].Point.Z);
                        int v = Fx.One - Fx.Div(d, Fx.Mul(cones[c].Radius, wobble));
                        if (v > best)
                        {
                            best = v;
                        }
                    }

                    _cone[(z * Side) + x] = best;
                }
            }
        }

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _cone[(z * Side) + x] + Fx.Mul(_fine.At(x, z), K12);

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int c = Fx.Clamp01(_cone[(z * Side) + x]);
            long v = (40L << 16) + Fx.Mul(Fx.Pow(c, P16), TimesA(650 << 16) + TimesM(300 << 16));
            if (c > K88)
            {
                v -= Fx.Mul(c - K88, TimesM(2600 << 16));
            }

            return Math.Max(30, Units(v));
        }
    }
}
