namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Canals: almost all land, crossed by 1-2 cell canals on the torus lines (1, 0) and (0, 1) half-way between each
    /// pair of starts; a ford noise cuts them every ~10 cells (more often above 4 tribes).
    /// </summary>
    public sealed class CanalsAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K40 = Fx.Hundredths(40);
        private static readonly int K30 = Fx.Hundredths(30);
        private static readonly int K12 = Fx.Hundredths(120);

        private NoiseField _base;
        private NoiseField _hills;
        private NoiseField _fords;
        private GenPoint[] _mids;
        private int _fordAbove;

        /// <inheritdoc/>
        protected override void Build()
        {
            _base = Fbm("b", 18, 2);
            _hills = Fbm("h", 50, 3);
            _fords = Fbm("f", 120, 2);
            int k = System.Math.Max(1, Context.Tribes);
            // More tribes, more canal lines and smaller blocks: more fords keep every start reachable on foot.
            _fordAbove = K30 - (System.Math.Max(0, k - 4) * Fx.Hundredths(5));
            long n = (long)Side << 16;
            int vx = (int)(n / k);
            int vz = (int)((n * Context.LatticeB / k) % n);
            _mids = new GenPoint[Context.Starts.Count];
            for (int i = 0; i < _mids.Length; i++)
            {
                GenPoint s = Context.Starts[i];
                _mids[i] = new GenPoint(TorusMath.WrapQ(s.X + (vx / 2), Side), TorusMath.WrapQ(s.Z + (vz / 2), Side));
            }
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _base.At(x, z) + K40;

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential) =>
            Units((30L << 16) + Fx.Mul(Ramp(coastDistance, 8), TimesA((40 << 16) + (_hills.At(x, z) * 90))));

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) => water.Each(IsCanal);

        private bool IsCanal(int x, int z)
        {
            if (_fords.At(x, z) > _fordAbove)
            {
                return false;
            }

            for (int i = 0; i < _mids.Length; i++)
            {
                GenPoint m = _mids[i];
                if (TorusMath.GeodesicDistance(x << 16, z << 16, m.X, m.Z, 1, 0, Side) < K12
                    || TorusMath.GeodesicDistance(x << 16, z << 16, m.X, m.Z, 0, 1, Side) < K12)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
