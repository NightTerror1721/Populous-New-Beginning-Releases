using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Belt: a band round the closed torus line of direction (1, b) through the starts, 11 % of the side wide
    /// (noise-warped); a ridged crest along its middle with passes. One neighbour on each side.
    /// </summary>
    public sealed class BeltAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K11 = Fx.Thousandths(110);
        private static readonly int K035 = Fx.Thousandths(35);
        private static readonly int K40 = Fx.Hundredths(40);
        private static readonly int K20 = Fx.Hundredths(20);
        private static readonly int K10 = Fx.Hundredths(10);

        private NoiseField _edge;
        private NoiseField _hills;
        private NoiseField _passes;
        private int[] _line;

        /// <inheritdoc/>
        protected override void Build()
        {
            _edge = Fbm("n", 80, 3);
            _hills = Fbm("h", 50, Context.Octaves);
            _passes = Fbm("p", 80, 2);
            GenPoint s0 = Context.Starts.Count > 0 ? Context.Starts[0] : new GenPoint(Context.Centre, Context.Centre);
            _line = new int[Context.Cells];
            for (int z = 0; z < Side; z++)
            {
                for (int x = 0; x < Side; x++)
                {
                    _line[(z * Side) + x] = TorusMath.GeodesicDistance(x << 16, z << 16, s0.X, s0.Z, 1, Context.LatticeB, Side);
                }
            }
        }

        /// <inheritdoc/>
        public override int Potential(int x, int z)
        {
            int width = Fx.Mul(SideFraction(110), Fx.One + Fx.Mul(K40, _edge.At(x, z)));
            return Fx.One - Fx.Div(_line[(z * Side) + x], Math.Max(1, width)) + Fx.Mul(_hills.At(x, z), K20);
        }

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int ramp = Ramp(coastDistance, 6);
            int crest = Math.Max(0, Fx.One - Fx.Div(_line[(z * Side) + x], SideFraction(35)));
            int open = Fx.One - Fx.SmoothStep(K10, K40, _passes.At(x, z));
            long h = (40L << 16)
                + Fx.Mul(ramp, TimesA((90 << 16) + (_hills.At(x, z) * 120)))
                + Fx.Mul(Fx.Mul(ramp, crest), Fx.Mul(TimesM(600 << 16), open));
            return Units(h);
        }
    }
}
