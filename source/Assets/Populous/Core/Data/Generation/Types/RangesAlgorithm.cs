using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Mountain ranges: 5-octave ridged multifractal R; ((R − 0.3)/0.7)^1.5 gives chained high ranges and wide valleys;
    /// low-frequency pass noise cuts the ranges to 0; valleys are soft fBm. Chokepoints and passes.
    /// </summary>
    public sealed class RangesAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K30 = Fx.Hundredths(30);
        private static readonly int K70 = Fx.Hundredths(70);
        private static readonly int K20 = Fx.Hundredths(20);
        private static readonly int K50 = Fx.Hundredths(50);
        private static readonly int P15 = Fx.Hundredths(150);

        private NoiseField _base;
        private NoiseField _ridges;
        private NoiseField _passes;
        private NoiseField _valleys;

        /// <inheritdoc/>
        protected override void Build()
        {
            _base = Fbm("b", 22, 3);
            _ridges = Ridged("r", 30, 5);
            _passes = Fbm("p", 60, 2);
            _valleys = Fbm("v", 60, Context.Octaves);
        }

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _base.At(x, z);

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int ramp = Ramp(coastDistance, 6);
            int crest = Fx.Pow(Fx.Div(Math.Max(0, _ridges.At(x, z) - K30), K70), P15);
            int open = Fx.One - Fx.SmoothStep(K20, K50, _passes.At(x, z));
            long h = (40L << 16)
                + Fx.Mul(ramp, TimesA((50 << 16) + (_valleys.At(x, z) * 50)))
                + Fx.Mul(Fx.Mul(ramp, crest), Fx.Mul(TimesM(1100 << 16), open));
            return Units(h);
        }
    }
}
