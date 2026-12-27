using System;
using System.Collections.Generic;

namespace Populous.Formats.Models
{
    /// <summary>A point of <c>PNTS0-k</c> (6 bytes): s16 x, y (up, base at 0), z, in model units before the scale.</summary>
    public readonly struct OriginalModelPoint
    {
        public OriginalModelPoint(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public int X { get; }

        public int Y { get; }

        public int Z { get; }
    }
}
