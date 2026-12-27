using System;

namespace Populous.Data.Generation
{
    /// <summary>
    /// A noise sampled once per cell over the whole map (Q16 values), read back at any Q16 position with bilinear
    /// interpolation that wraps at the edges. Built by <see cref="NoiseKit"/>, already symmetric when the map is.
    /// </summary>
    public sealed class NoiseField
    {
        private readonly int[] _values;
        private readonly int _side;

        internal NoiseField(int side, int[] values)
        {
            _side = side;
            _values = values ?? throw new ArgumentNullException(nameof(values));
        }

        /// <summary>The value at cell (<paramref name="x"/>, <paramref name="z"/>), wrapped.</summary>
        public int At(int x, int z) =>
            _values[(TorusMath.Wrap(z, _side) * _side) + TorusMath.Wrap(x, _side)];

        /// <summary>The bilinear value at the Q16 position (<paramref name="x"/>, <paramref name="z"/>), wrapped.</summary>
        public int Sample(int x, int z)
        {
            x = TorusMath.WrapQ(x, _side);
            z = TorusMath.WrapQ(z, _side);
            int x0 = x >> 16;
            int z0 = z >> 16;
            int fx = x & 0xFFFF;
            int fz = z & 0xFFFF;
            int x1 = x0 + 1 == _side ? 0 : x0 + 1;
            int z1 = z0 + 1 == _side ? 0 : z0 + 1;
            int a = _values[(z0 * _side) + x0];
            int b = _values[(z0 * _side) + x1];
            int c = _values[(z1 * _side) + x0];
            int d = _values[(z1 * _side) + x1];
            int top = a + Fx.Mul(b - a, fx);
            int bottom = c + Fx.Mul(d - c, fx);
            return top + Fx.Mul(bottom - top, fz);
        }
    }
}
