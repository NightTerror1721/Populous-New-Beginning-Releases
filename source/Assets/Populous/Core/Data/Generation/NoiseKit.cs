using System;
using System.Collections.Generic;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The generator's noise toolbox (plan F19.6 §3.3 stage 2). Everything tiles with period = side, so the map has no
    /// seam on the torus. Value-noise fields (fBm, ridged, billow) are built through the map's <see cref="SymmetryFrame"/>:
    /// averaged over the k copies of each cell (×min(2.2, √k) to keep the amplitude), so every player gets the same
    /// terrain. Frequencies are lattice cells per side in tenths (16 = 1.6 cells, as "period = side/1.6").
    /// </summary>
    public sealed class NoiseKit
    {
        private readonly int _side;
        private readonly SymmetryFrame _symmetry;

        /// <summary>A kit for a map of <paramref name="side"/> cells repeating as <paramref name="symmetry"/>.</summary>
        public NoiseKit(int side, SymmetryFrame symmetry)
        {
            _side = side;
            _symmetry = symmetry ?? throw new ArgumentNullException(nameof(symmetry));
        }

        /// <summary>Fractal sum of <paramref name="octaves"/> value noises (persistence ½), −1 … 1.</summary>
        public NoiseField Fbm(StageRandom random, int frequencyTenths, int octaves) =>
            Build(Layers(random, frequencyTenths, octaves), NoiseKind.Fbm);

        /// <summary>Ridged multifractal (chained crests), 0 … 1.</summary>
        public NoiseField Ridged(StageRandom random, int frequencyTenths, int octaves) =>
            Build(Layers(random, frequencyTenths, octaves), NoiseKind.Ridged);

        /// <summary>Billow noise (|noise|: rounded hills), 0 … 1.</summary>
        public NoiseField Billow(StageRandom random, int frequencyTenths, int octaves) =>
            Build(Layers(random, frequencyTenths, octaves), NoiseKind.Billow);

        /// <summary>Cellular noise with round(<paramref name="frequencyTenths"/>/10) lattice cells per side (not symmetric).</summary>
        public WorleyField Worley(StageRandom random, int frequencyTenths)
        {
            int g = Math.Max(2, (frequencyTenths + 5) / 10);
            var px = new int[g * g];
            var pz = new int[g * g];
            var value = new int[g * g];
            for (int i = 0; i < g * g; i++)
            {
                px[i] = random.NextFraction();
                pz[i] = random.NextFraction();
                value[i] = random.NextFraction();
            }

            int cells = _side * _side;
            var f1 = new int[cells];
            var f2 = new int[cells];
            var ids = new int[cells];
            var values = new int[cells];
            for (int z = 0; z < _side; z++)
            {
                for (int x = 0; x < _side; x++)
                {
                    int gx = x * g / _side;
                    int gz = z * g / _side;
                    long best = long.MaxValue;
                    long second = long.MaxValue;
                    int id = 0;
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int cx = gx + dx;
                            int cz = gz + dz;
                            int j = (TorusMath.Wrap(cz, g) * g) + TorusMath.Wrap(cx, g);

                            // Point position in lattice units Q16 (unwrapped, beside this cell), and this cell's.
                            long qx = ((long)cx << 16) + px[j] - (((long)x << 16) * g / _side);
                            long qz = ((long)cz << 16) + pz[j] - (((long)z << 16) * g / _side);
                            long d2 = (qx * qx) + (qz * qz);
                            if (d2 < best)
                            {
                                second = best;
                                best = d2;
                                id = j;
                            }
                            else if (d2 < second)
                            {
                                second = d2;
                            }
                        }
                    }

                    int i = (z * _side) + x;
                    f1[i] = (int)IntMath.Sqrt((ulong)best);
                    f2[i] = (int)IntMath.Sqrt((ulong)second);
                    ids[i] = id;
                    values[i] = value[id];
                }
            }

            return new WorleyField(_side, f1, f2, ids, values);
        }

        /// <summary>
        /// Up to <paramref name="count"/> points at least <paramref name="minDistance"/> (Q16 cells) apart, by dart
        /// throwing (60 tries per point).
        /// </summary>
        public List<GenPoint> Poisson(StageRandom random, int count, int minDistance)
        {
            var points = new List<GenPoint>(count);
            for (int t = 0; t < count * 60 && points.Count < count; t++)
            {
                var p = new GenPoint(random.NextCoordinate(_side), random.NextCoordinate(_side));
                bool ok = true;
                for (int i = 0; i < points.Count && ok; i++)
                {
                    ok = TorusMath.Distance(points[i], p, _side) >= minDistance;
                }

                if (ok)
                {
                    points.Add(p);
                }
            }

            return points;
        }

        private enum NoiseKind
        {
            Fbm,
            Ridged,
            Billow,
        }

        private ValueLattice[] Layers(StageRandom random, int frequencyTenths, int octaves)
        {
            var layers = new ValueLattice[octaves];
            for (int o = 0; o < octaves; o++)
            {
                int g = Math.Max(2, ((frequencyTenths << o) + 5) / 10);
                layers[o] = new ValueLattice(random, g, _side);
            }

            return layers;
        }

        private NoiseField Build(ValueLattice[] layers, NoiseKind kind)
        {
            int copies = _symmetry.Copies;
            int gain = Fx.SymmetryGain(copies);
            var values = new int[_side * _side];
            for (int z = 0; z < _side; z++)
            {
                for (int x = 0; x < _side; x++)
                {
                    long sum = 0;
                    for (int c = 0; c < copies; c++)
                    {
                        GenPoint p = _symmetry.Copy(x << 16, z << 16, c);
                        sum += Raw(layers, kind, p.X, p.Z);
                    }

                    int v = (int)(sum / copies);
                    values[(z * _side) + x] = copies > 1 ? Fx.Mul(v, gain) : v;
                }
            }

            return new NoiseField(_side, values);
        }

        // One octave stack at a Q16 position. Weights 1, ½, ¼ … normalised by their sum.
        private static int Raw(ValueLattice[] layers, NoiseKind kind, int x, int z)
        {
            long sum = 0;
            long total = 0;
            int amplitude = Fx.One;
            int weight = Fx.One;
            for (int o = 0; o < layers.Length; o++)
            {
                int n = layers[o].Sample(x, z);
                int v;
                switch (kind)
                {
                    case NoiseKind.Ridged:
                        v = Fx.One - (n < 0 ? -n : n);
                        v = Fx.Mul(v, v);
                        v = Fx.Mul(v, weight);
                        weight = Fx.Clamp01(v * 2);
                        break;
                    case NoiseKind.Billow:
                        v = n < 0 ? -n : n;
                        break;
                    default:
                        v = n;
                        break;
                }

                sum += (long)v * amplitude;
                total += amplitude;
                amplitude >>= 1;
            }

            return (int)(sum / total);
        }

        // A g×g lattice of random values in −1 … 1 with smooth (cubic) interpolation; period = side.
        private sealed class ValueLattice
        {
            private readonly int[] _values;
            private readonly int _g;
            private readonly int _side;

            public ValueLattice(StageRandom random, int g, int side)
            {
                _g = g;
                _side = side;
                _values = new int[g * g];
                for (int i = 0; i < _values.Length; i++)
                {
                    _values[i] = random.NextSigned();
                }
            }

            public int Sample(int x, int z)
            {
                long gx = (long)TorusMath.WrapQ(x, _side) * _g / _side;
                long gz = (long)TorusMath.WrapQ(z, _side) * _g / _side;
                int x0 = (int)(gx >> 16);
                int z0 = (int)(gz >> 16);
                int fx = Fx.Smooth((int)(gx & 0xFFFF));
                int fz = Fx.Smooth((int)(gz & 0xFFFF));
                int x1 = x0 + 1 == _g ? 0 : x0 + 1;
                int z1 = z0 + 1 == _g ? 0 : z0 + 1;
                int a = _values[(z0 * _g) + x0];
                int b = _values[(z0 * _g) + x1];
                int c = _values[(z1 * _g) + x0];
                int d = _values[(z1 * _g) + x1];
                return a + Fx.Mul(b - a, fx) + Fx.Mul(c - a, fz) + Fx.Mul(Fx.Mul(a - b - c + d, fx), fz);
            }
        }
    }
}
