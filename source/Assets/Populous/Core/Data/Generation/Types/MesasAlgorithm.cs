using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Mesas and canyons: height terraced in steps of 130 (near-vertical walls); canyons = Worley edges (F2 − F1 &lt; 0.22)
    /// cut down to 50; water in the canyon core (&lt; 0.035). High ground, canyon routes.
    /// </summary>
    public sealed class MesasAlgorithm : MapTypeAlgorithm
    {
        private static readonly int K20 = Fx.Hundredths(20);
        private static readonly int K15 = Fx.Hundredths(15);
        private static readonly int K40 = Fx.Hundredths(40);
        private static readonly int K22 = Fx.Hundredths(22);
        private static readonly int K07 = Fx.Hundredths(7);
        private static readonly int K035 = Fx.Thousandths(35);

        private NoiseField _base;
        private NoiseField _hills;
        private WorleyField _canyons;
        private NoiseField _canyonEdge;

        /// <inheritdoc/>
        protected override void Build()
        {
            _base = Fbm("b", 18, 3);
            _hills = Fbm("h", 40, 3);
            _canyons = Worley("w", 160);
            _canyonEdge = Fbm("wn", 100, 2);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) => _base.At(x, z) + K20;

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int raw = (280 << 16) + Fx.Mul(_hills.At(x, z), TimesA(300 << 16));
            const int Step = 130 << 16;
            int steps = raw >= 0 ? raw / Step : ((raw + 1) / Step) - 1;
            int terraced = (steps * Step) + Fx.Mul(raw - (steps * Step), K15);
            int v = terraced + Fx.Mul((50 << 16) - terraced, Fx.SmoothStep(K22, K07, Edge(x, z)));
            return Units((30L << 16) + Fx.Mul(Ramp(coastDistance, 3), v - (30 << 16)));
        }

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) => water.Each((x, z) => Edge(x, z) < K035);

        private int Edge(int x, int z) => Fx.Mul(_canyons.Edge(x, z), Fx.One + Fx.Mul(K40, _canyonEdge.At(x, z)));
    }
}
