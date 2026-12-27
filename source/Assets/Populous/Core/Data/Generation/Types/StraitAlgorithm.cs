using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Strait: on a torus two water bands are needed to split the land in two. Bands of direction (1, 0) at a quarter
    /// and three quarters of the side from the first start; centre shifted by fBm (meanders), width down to 1-2 cells
    /// where another noise is low (passes). Teams in rows.
    /// </summary>
    public sealed class StraitAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K25 = Fx.Hundredths(25);
        private static readonly int K50 = Fx.Hundredths(50);
        private static readonly int K120 = Fx.Hundredths(120);
        private static readonly int K30 = Fx.Hundredths(30);

        private NoiseField _meander;
        private NoiseField _width;
        private NoiseField _hills;
        private NoiseField _lumps;
        private int _band1;
        private int _band2;

        /// <inheritdoc/>
        protected override void Build()
        {
            _meander = Fbm("m", 40, 3);
            _width = Fbm("w", 60, 2);
            _hills = Fbm("h", 50, Context.Octaves);
            _lumps = Fbm("l", 30, 2);
            int z0 = Context.Starts.Count > 0 ? Context.Starts[0].Z : 0;
            int n = Side << 16;
            _band1 = TorusMath.WrapQ((long)z0 + (n / 4), Side);
            _band2 = TorusMath.WrapQ((long)z0 + (3L * n / 4), Side);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z)
        {
            int zz = TorusMath.WrapQ((z << 16) + (long)Fx.Mul(_meander.At(x, z), SideFraction(70)), Side);
            int d = Math.Min(TorusMath.WrapDeltaQ(zz, _band1, Side), TorusMath.WrapDeltaQ(zz, _band2, Side));
            int wn = _width.At(x, z);
            int w = wn < -K25 ? SideFraction(12) : Fx.Mul(SideFraction(50), Fx.One + Fx.Mul(K50, wn));
            return Math.Min(K120, Fx.Div(d, Math.Max(1, w)) - Fx.One) + Fx.Mul(_lumps.At(x, z), K30);
        }

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((30L << 16) + Fx.Mul(Ramp(coastDistance, 6), TimesA((80 << 16) + (_hills.At(x, z) * 160))));
    }
}
