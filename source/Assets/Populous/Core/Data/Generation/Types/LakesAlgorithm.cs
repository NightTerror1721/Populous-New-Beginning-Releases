namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Lake land: Worley cells of side/13; half become lakes where F1 &lt; 0.32 (warped edge); moraines = 4-octave fBm.
    /// Detours, narrow passes.
    /// </summary>
    public sealed class LakesAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K50 = Fx.Hundredths(50);
        private static readonly int K32 = Fx.Hundredths(32);

        private NoiseField _base;
        private NoiseField _hills;
        private WorleyField _lakes;
        private NoiseField _lakeEdge;

        /// <inheritdoc/>
        protected override void Build()
        {
            _base = Fbm("b", 18, 3);
            _hills = Fbm("h", 60, 4);
            _lakes = Worley("w", 130);
            _lakeEdge = Fbm("wn", 120, 3);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _base.At(x, z);

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((40L << 16) + Fx.Mul(Ramp(coastDistance, 6), TimesA((60 << 16) + (_hills.At(x, z) * 150))));

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) =>
            water.Each((x, z) => _lakes.CellValue(x, z) < K50
                && _lakes.F1(x, z) < Fx.Mul(K32, Fx.One + (_lakeEdge.At(x, z) / 2)));
    }
}
