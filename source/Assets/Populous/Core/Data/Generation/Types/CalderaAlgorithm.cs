namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Caldera: land = a big warped disc; height = ramp + a Gaussian ring (radius 20 % of the side) for the crater rim,
    /// lowered at the passes. Inside (r &lt; 12 %) water, except an islet (r &lt; 3 %) with the stone heads.
    /// </summary>
    public sealed class CalderaAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K35 = Fx.Hundredths(35);
        private static readonly int K30 = Fx.Hundredths(30);
        private static readonly int K15 = Fx.Hundredths(15);
        private static readonly int K45 = Fx.Hundredths(45);
        private static readonly int K85 = Fx.Hundredths(85);
        private static readonly int K20 = Fx.Hundredths(20);

        private NoiseField _edge;
        private NoiseField _hills;
        private NoiseField _passes;

        /// <inheritdoc/>
        protected override void Build()
        {
            _edge = Fbm("n", 60, 3);
            _hills = Fbm("h", 50, Context.Octaves);
            _passes = Fbm("p", 90, 2);
        }

        /// <inheritdoc/>
        public override bool UsesLandPercent => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) =>
            Fx.One - Fx.Div(CentreDistance(x, z), SideFraction(500)) + Fx.Mul(_edge.At(x, z), K35) + K30;

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int d = CentreDistance(x, z);
            int t = Fx.Div(d - SideFraction(200), SideFraction(50));
            int rim = Fx.Mul(Fx.Gauss(t), Fx.One - Fx.Mul(K85, Fx.SmoothStep(K15, K45, _passes.At(x, z))));
            long h = (40L << 16)
                + Fx.Mul(Ramp(coastDistance, 6), TimesA((70 << 16) + (_hills.At(x, z) * 90)))
                + Fx.Mul(rim, (250 << 16) + TimesM(550 << 16));
            return Units(h);
        }

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) => water.Each(IsLake);

        private bool IsLake(int x, int z)
        {
            int d = CentreDistance(x, z);
            return d < Fx.Mul(SideFraction(120), Fx.One + Fx.Mul(K20, _edge.At(x, z))) && d > SideFraction(30);
        }

        private int CentreDistance(int x, int z) => DistanceTo(x, z, Context.Centre, Context.Centre);
    }
}
