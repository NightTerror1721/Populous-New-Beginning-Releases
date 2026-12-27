using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// River basin: inland plateau (long coast ramp); 3-6 sources on high land; rivers by coast-distance descent
    /// (plan F19.6 §3.6). Crossings at fords.
    /// </summary>
    public sealed class RiversAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K55 = Fx.Hundredths(55);
        private static readonly int K45 = Fx.Hundredths(45);
        private static readonly int K60 = Fx.Hundredths(60);

        private NoiseField _base;
        private NoiseField _hills;
        private NoiseField _ridges;

        /// <inheritdoc/>
        protected override void Build()
        {
            _base = Fbm("b", 18, 3);
            _hills = Fbm("h", 30, Context.Octaves);
            _ridges = Ridged("r", 40, 3);
        }

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _base.At(x, z);

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int ramp = Ramp(coastDistance, 14);
            int plateau = Fx.Mul(TimesA(230 << 16), K55 + Fx.Mul(K45, _hills.At(x, z)));
            long h = (30L << 16) + Fx.Mul(ramp, plateau) + Fx.Mul(ramp, TimesM(Math.Max(0, _ridges.At(x, z) - K60) * 500));
            return Units(h);
        }

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) =>
            water.Rivers(3 + (((3 * Side) + 64) / 128), Context.Rng("rv"));
    }
}
