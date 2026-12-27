namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Fjords: fBm continent minus channels where |fBm(side/7)| &lt; 0.09 (potential −1.6): thin branching inlets; a short
    /// 3-cell ramp up to high ridged mountains. Steep coasts, naval.
    /// </summary>
    public sealed class FjordsAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K09 = Fx.Hundredths(9);
        private static readonly int K160 = Fx.Hundredths(160);

        private NoiseField _base;
        private NoiseField _channels;
        private NoiseField _warp;
        private NoiseField _ridges;
        private NoiseField _hills;
        private int _warpSize;

        /// <inheritdoc/>
        protected override void Build()
        {
            _base = Fbm("b", 22, 4);
            _channels = Fbm("c", 70, 3);
            _warp = Fbm("wa", 50, 2);
            _ridges = Ridged("r", 40, 4);
            _hills = Fbm("h", 60, 3);
            _warpSize = SideFraction(60);
        }

        /// <inheritdoc/>
        public override bool UsesLandPercent => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z)
        {
            int c = _channels.Sample((x << 16) + Fx.Mul(_warp.At(x, z), _warpSize), (z << 16) + Fx.Mul(_warp.At(z, x), _warpSize));
            if (c < 0)
            {
                c = -c;
            }

            return _base.At(x, z) - Fx.Mul(Fx.SmoothStep(K09, 0, c), K160);
        }

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int ramp = Ramp(coastDistance, 3);
            long h = (40L << 16) + Fx.Mul(ramp, TimesA((220 << 16) + (_hills.At(x, z) * 120)))
                + Fx.Mul(ramp, TimesM(_ridges.At(x, z) * 650));
            return Units(h);
        }
    }
}
