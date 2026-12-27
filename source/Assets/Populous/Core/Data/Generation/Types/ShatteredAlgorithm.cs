namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Shattered land: each Worley cell (side/9) is a flat plate with its own height 100-480; cracks (F2 − F1 &lt; 0.11)
    /// are sea except where bridge noise &gt; 0.35. Plateaus joined by bridges.
    /// </summary>
    public sealed class ShatteredAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K11 = Fx.Hundredths(11);
        private static readonly int K35 = Fx.Hundredths(35);
        private static readonly int K30 = Fx.Hundredths(30);
        private static readonly int K10 = Fx.Hundredths(10);

        private WorleyField _plates;
        private NoiseField _bridges;
        private NoiseField _hills;

        /// <inheritdoc/>
        protected override void Build()
        {
            _plates = Worley("w", 90);
            _bridges = Fbm("br", 120, 2);
            _hills = Fbm("h", 80, 2);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z)
        {
            if (_plates.Edge(x, z) < K11 && _bridges.At(x, z) < K35)
            {
                return -Fx.One;
            }

            return Fx.Half + Fx.Mul(_plates.CellValue(x, z), K30) + Fx.Mul(_hills.At(x, z), K10);
        }

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((60L << 16) + Fx.Mul(Ramp(coastDistance, 2),
                (40 << 16) + TimesA(_plates.CellValue(x, z) * 380) + (_hills.At(x, z) * 20)));
    }
}
