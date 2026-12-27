using System;
using System.Collections.Generic;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Atolls: Poisson centres (min side/6.5); each atoll is a ring of radius 4.5-9 % of the side and thickness 28 % of
    /// the radius, with a noise-warped edge and cuts. Very low (20-90). Thin long islands, naval.
    /// </summary>
    public sealed class AtollsAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K28 = Fx.Hundredths(28);
        private static readonly int K45 = Fx.Hundredths(45);

        private int[] _ring;

        /// <inheritdoc/>
        protected override void Build()
        {
            StageRandom random = Context.Rng("p");
            int count = ((11 * Side * Side) + 8192) / 16384; // round(11 · (side/128)²)
            List<GenPoint> centres = Context.Noise.Poisson(random, count, (int)(((long)Side << 16) * 10 / 65));
            var items = new List<ScatterPoint>(centres.Count);
            for (int i = 0; i < centres.Count; i++)
            {
                int radius = (int)(((long)Side << 16) * ((45L << 16) + (45L * random.NextFraction())) / (1000L << 16));
                items.Add(new ScatterPoint(centres[i], radius));
            }

            List<ScatterPoint> atolls = Context.Scatter(items);
            NoiseField edge = Fbm("n", 120, 3);
            _ring = new int[Context.Cells];
            for (int z = 0; z < Side; z++)
            {
                for (int x = 0; x < Side; x++)
                {
                    int best = -Fx.One;
                    int wobble = Fx.One + Fx.Mul(K45, edge.At(x, z));
                    for (int a = 0; a < atolls.Count; a++)
                    {
                        int r = atolls[a].Radius;
                        int d = DistanceTo(x, z, atolls[a].Point.X, atolls[a].Point.Z);
                        int v = Fx.One - Fx.Div(Math.Abs(d - r), Math.Max(1, Fx.Mul(Fx.Mul(r, K28), wobble)));
                        if (v > best)
                        {
                            best = v;
                        }
                    }

                    _ring[(z * Side) + x] = best;
                }
            }
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _ring[(z * Side) + x];

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((20L << 16) + Fx.Mul(Fx.Clamp01(_ring[(z * Side) + x]), TimesA(70 << 16)));
    }
}
