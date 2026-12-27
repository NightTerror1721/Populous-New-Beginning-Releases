namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Plains and hills: 3-octave billow noise (|noise|: rounded hills), low amplitude; ponds in 1 of 7 Worley cells near
    /// the cell centre, warped edge. Open, fast, wood-rich economy.
    /// </summary>
    public sealed class PlainsAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K14 = Fx.Hundredths(14);
        private static readonly int K24 = Fx.Hundredths(24);
        private static readonly int K60 = Fx.Hundredths(60);

        private NoiseField _base0;
        private NoiseField _base1;
        private NoiseField _billow;
        private WorleyField _ponds;
        private NoiseField _pondEdge;

        /// <inheritdoc/>
        protected override void Build()
        {
            _base0 = Fbm("b", 18, 3);
            _base1 = Fbm("b1", 50, 3);
            _billow = Billow("h", 60, 3);
            _ponds = Worley("w", 120);
            _pondEdge = Fbm("wn", 140, 2);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _base0.At(x, z) + (_base1.At(x, z) / 2);

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((30L << 16) + Fx.Mul(Ramp(coastDistance, 10), TimesA((30 << 16) + (_billow.At(x, z) * 120))));

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) =>
            water.Each((x, z) => _ponds.CellValue(x, z) < K14
                && _ponds.F1(x, z) < Fx.Mul(K24, Fx.One + Fx.Mul(K60, _pondEdge.At(x, z))));
    }
}
