using System;

namespace Populous.Data.Generation.Types
{
    /// <summary>
    /// Dune desert: sawtooth wave (long windward side, short lee side) along an integer direction (p, q) so it closes on
    /// the torus, phase warped by fBm, plus a cross wave; rock mesas in 1 of 14 Worley cells; oases = small lakes with
    /// the trees around them. Open sand, scarce wood.
    /// </summary>
    public sealed class DunesAlgorithm : MapTypeAlgorithm
    {
        private static readonly int[] DirX = { 1, 1, 2, 1, 0, 1 };
        private static readonly int[] DirZ = { 0, 1, 1, 2, 1, -1 };
        private static readonly int K50 = Fx.Hundredths(50);
        private static readonly int K60 = Fx.Hundredths(60);
        private static readonly int K70 = Fx.Hundredths(70);
        private static readonly int K72 = Fx.Hundredths(72);
        private static readonly int K28 = Fx.Hundredths(28);
        private static readonly int K07 = Fx.Hundredths(7);
        private static readonly int K25 = Fx.Hundredths(25);
        private static readonly int K20 = Fx.Hundredths(20);
        private static readonly int K14 = Fx.Hundredths(14);
        private static readonly int P13 = Fx.Hundredths(130);

        private int _dx;
        private int _dz;
        private int _waves;
        private int _crossWaves;
        private NoiseField _base;
        private NoiseField _phase;
        private NoiseField _spread;
        private WorleyField _mesas;
        private WorleyField _oases;

        /// <inheritdoc/>
        protected override void Build()
        {
            int dir = Context.Rng("dir").NextInt(DirX.Length);
            _dx = DirX[dir];
            _dz = DirZ[dir];
            _waves = Math.Max(4, (Side + 5) / 10);
            _crossWaves = ((_waves * 17) + 5) / 10;
            _base = Fbm("b", 16, 2);
            _phase = Fbm("wp", 50, 2);
            _mesas = Worley("m", 160);
            _oases = Worley("o", 220);
            _spread = Fbm("sp", 70, 3);
        }

        /// <inheritdoc/>
        public override bool HasMountains => false;

        /// <inheritdoc/>
        public override int Potential(int x, int z) => Fx.Mul(_base.At(x, z), K50) + Fx.Mul(_spread.At(x, z), K60);

        /// <inheritdoc/>
        public override int Height(int x, int z, int coastDistance, int potential)
        {
            int ramp = Ramp(coastDistance, 5);
            int phase1 = (int)(((long)_waves * ((_dx * x) + (_dz * z)) << 16) / Side) + Fx.Mul(_phase.At(x, z), K70);
            int phase2 = (int)(((long)_crossWaves * ((_dz * x) - (_dx * z)) << 16) / Side) + (_phase.At(z, x) / 2);
            int dune = Fx.Pow(Saw(phase1), P13);
            int cross = Saw(phase2);
            long v = (30L << 16) + Fx.Mul(ramp, TimesA((40 << 16) + (dune * 110) + (cross * 30)));
            if (_mesas.CellValue(x, z) < K07 && _mesas.F1(x, z) < K25)
            {
                v += Fx.Mul(TimesM(260 << 16), ramp);
            }

            return Units(v);
        }

        /// <inheritdoc/>
        public override void CarveWater(WaterCarver water) =>
            water.Each((x, z) => _oases.CellValue(x, z) < K20 && _oases.F1(x, z) < K14, true);

        private static int Saw(int t)
        {
            t = Fx.Frac(t);
            return t < K72 ? Fx.Div(t, K72) : Fx.Div(Fx.One - t, K28);
        }
    }
}
