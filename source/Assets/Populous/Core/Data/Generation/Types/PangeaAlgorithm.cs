using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Pangea: continental noise (2 octaves, period side/1.6) + 5-octave fBm detail, both domain-warped. Height = coast
    /// ramp + fBm hills + ridged crests above 0.55. Irregular continents, bays, capes, loose islands.
    /// </summary>
    public sealed class PangeaAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K110 = Fx.Hundredths(110);
        private static readonly int K60 = Fx.Hundredths(60);
        private static readonly int K55 = Fx.Hundredths(55);

        private NoiseField _continent;
        private NoiseField _detail;
        private NoiseField _warpX;
        private NoiseField _warpZ;
        private NoiseField _hills;
        private NoiseField _ridges;
        private int _warp;

        /// <inheritdoc/>
        protected override void Build()
        {
            _continent = Fbm("c", 16, 2);
            _detail = Fbm("d", 50, 5);
            _warpX = Fbm("wa", 40, 3);
            _warpZ = Fbm("wb", 40, 3);
            _warp = (int)((long)Context.Spec.CoastIrregularity * Side * Fx.One * 12 / 10000); // coast% · side · 0.12
            _hills = Fbm("h", 50, Context.Octaves);
            _ridges = Ridged("r", 40, 4);
        }

        /// <inheritdoc/>
        public override bool ShapesCoast => true;

        /// <inheritdoc/>
        public override int Potential(int x, int z)
        {
            int wx = (x << 16) + Fx.Mul(_warpX.At(x, z), _warp);
            int wz = (z << 16) + Fx.Mul(_warpZ.At(x, z), _warp);
            return Fx.Mul(_continent.Sample(wx, wz), K110) + Fx.Mul(_detail.Sample(wx, wz), K60);
        }

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int ramp = Ramp(coastDistance, 7);
            long h = (30L << 16)
                + Fx.Mul(ramp, TimesA((140 << 16) + (_hills.At(x, z) * 170)))
                + Fx.Mul(ramp, TimesM(Math.Max(0, _ridges.At(x, z) - K55) * 900));
            return Units(h);
        }
    }
}
