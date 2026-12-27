using System;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// A piecewise-linear integer curve (design part ResponseCurve): points with ascending x; below the first x the first
    /// y, above the last x the last y, linear between (rounded toward zero). Linear, step, smoothstep and inverse curves are all
    /// a few points of it.
    /// </summary>
    public sealed class ResponseCurve
    {
        private readonly int[] _x;
        private readonly int[] _y;

        /// <summary>A curve over (x, y) pairs: <c>x0, y0, x1, y1, …</c>, x ascending.</summary>
        public ResponseCurve(params int[] pairs)
        {
            if (pairs == null || pairs.Length < 2 || (pairs.Length & 1) != 0)
            {
                throw new ArgumentException("the curve needs (x, y) pairs", nameof(pairs));
            }

            _x = new int[pairs.Length / 2];
            _y = new int[_x.Length];
            for (int i = 0; i < _x.Length; i++)
            {
                _x[i] = pairs[i * 2];
                _y[i] = pairs[(i * 2) + 1];
                if (i > 0 && _x[i] <= _x[i - 1])
                {
                    throw new ArgumentException("x must ascend", nameof(pairs));
                }
            }
        }

        /// <summary>The value at <paramref name="x"/>.</summary>
        public int Evaluate(int x)
        {
            if (x <= _x[0])
            {
                return _y[0];
            }

            int last = _x.Length - 1;
            if (x >= _x[last])
            {
                return _y[last];
            }

            int i = 1;
            while (_x[i] < x)
            {
                i++;
            }

            long span = _x[i] - _x[i - 1];
            return _y[i - 1] + (int)((long)(_y[i] - _y[i - 1]) * (x - _x[i - 1]) / span);
        }
    }
}
