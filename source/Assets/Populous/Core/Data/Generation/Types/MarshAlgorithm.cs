namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Marsh: high-frequency fBm (side/9) + low-frequency fBm give a fragmented coast; height 16-60; channels = thin
    /// Worley edges (F2 − F1 &lt; 0.05). Low land, many channels.
    /// </summary>
    public sealed class MarshAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K70 = Fx.Hundredths(70);
        private static readonly int K60 = Fx.Hundredths(60);
        private static readonly int K05 = Fx.Hundredths(5);

        private NoiseField _high;
        private NoiseField _low;
        private NoiseField _hills;
        private WorleyField _channels;

        /// <inheritdoc/>
        protected override void Build()
        {
            _high = Fbm("hi", 90, 4);
            _low = Fbm("lo", 20, 2);
            _hills = Fbm("h", 50, 3);
            _channels = Worley("w", 100);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) => Fx.Mul(_high.At(x, z), K70) + Fx.Mul(_low.At(x, z), K60);

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((16L << 16) + Fx.Mul(Ramp(coastDistance, 6), TimesA((18 << 16) + (_hills.At(x, z) * 30))));

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) => water.Each((x, z) => _channels.Edge(x, z) < K05);
    }
}
