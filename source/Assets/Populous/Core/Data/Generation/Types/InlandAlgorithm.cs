using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Inland sea: potential = distance to the edge of a ring (radii 17 % and 47 % of the side, warped) round the
    /// centre; Worley islets in the central sea; fBm hills. Outside, the torus corners' ocean joins neighbours too.
    /// </summary>
    public sealed class InlandAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K30 = Fx.Hundredths(30);
        private static readonly int K15 = Fx.Hundredths(15);
        private static readonly int K40 = Fx.Hundredths(40);

        private NoiseField _edge;
        private NoiseField _hills;
        private WorleyField _islets;

        /// <inheritdoc/>
        protected override void Build()
        {
            _edge = Fbm("n", 70, 3);
            _hills = Fbm("h", 50, Context.Octaves);
            _islets = Worley("w", 140);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z)
        {
            int ns = _edge.At(x, z);
            int d = DistanceTo(x, z, Context.Centre, Context.Centre);
            int r1 = Fx.Mul(SideFraction(170), Fx.One + Fx.Mul(K30, ns));
            int r2 = Fx.Mul(SideFraction(470), Fx.One + Fx.Mul(K15, _edge.At(z, x)));
            int v = Fx.Div(Math.Min(d - r1, r2 - d), SideFraction(80)) + Fx.Mul(ns, K40);
            if (d < r1 && _islets.CellValue(x, z) < K30 && _islets.F1(x, z) < K30)
            {
                v = Fx.Half;
            }

            return v;
        }

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((30L << 16) + Fx.Mul(Ramp(coastDistance, 6), TimesA((80 << 16) + (_hills.At(x, z) * 170))));
    }
}
