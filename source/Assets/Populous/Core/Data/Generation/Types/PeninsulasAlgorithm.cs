namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Peninsulas: a central disc, an arm towards every start and a wider tip; domain warping makes the shores
    /// irregular. One peninsula per tribe split by gulfs: the centre is the key.
    /// </summary>
    public sealed class PeninsulasAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K140 = Fx.Hundredths(140);
        private static readonly int K07 = Fx.Hundredths(7);

        private NoiseField _warpA;
        private NoiseField _warpB;
        private NoiseField _edge;
        private NoiseField _hills;
        private int _warp;
        private int _core;
        private int _arm;
        private int _tip;

        /// <inheritdoc/>
        protected override void Build()
        {
            _warpA = Fbm("wa", 50, 3);
            _warpB = Fbm("wb", 50, 3);
            _edge = Fbm("n", 80, 3);
            _hills = Fbm("h", 50, Context.Octaves);
            _warp = SideFraction(35);
            _core = SideFraction(130);
            _arm = SideFraction(55);
            _tip = SideFraction(110);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z)
        {
            int wx = TorusMath.WrapQ((x << 16) + (long)Fx.Mul(_warpA.At(x, z), _warp), Side);
            int wz = TorusMath.WrapQ((z << 16) + (long)Fx.Mul(_warpB.At(x, z), _warp), Side);
            int c = Context.Centre;
            int v = ShapePrimitives.Disc(wx, wz, c, c, _core, K140, Side);
            for (int i = 0; i < Context.Starts.Count; i++)
            {
                GenPoint s = Context.Starts[i];
                v += ShapePrimitives.Arm(wx, wz, c, c, s.X, s.Z, _arm, K140, Side);
                v += ShapePrimitives.Disc(wx, wz, s.X, s.Z, _tip, Fx.One, Side);
            }

            return v + Fx.Mul(_edge.At(x, z), K07);
        }

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((30L << 16) + Fx.Mul(Ramp(coastDistance, 5), TimesA((80 << 16) + (_hills.At(x, z) * 170))));
    }
}
