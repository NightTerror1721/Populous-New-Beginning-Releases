using System;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// Where a building's model stands relative to the centre of its anchor cell, per heading quarter, in world units (512 a
    /// cell): the original moves the model off the anchor cell by its shape and bounding box.
    /// </summary>
    public sealed class ModelPlacement
    {
        private readonly int[] _offsets;

        /// <summary>Offsets x0, z0, x1, z1, x2, z2, x3, z3 (world units, quarter 0 … 3).</summary>
        /// <exception cref="ArgumentException">Not eight values.</exception>
        public ModelPlacement(int[] offsets)
        {
            if (offsets == null || offsets.Length != 8)
            {
                throw new ArgumentException("a model placement has eight values (x, z for each heading quarter)");
            }

            _offsets = (int[])offsets.Clone();
        }

        /// <summary>Offset x of heading quarter <paramref name="quarter"/>, world units.</summary>
        public int X(int quarter) => _offsets[2 * (quarter & 3)];

        /// <summary>Offset z of heading quarter <paramref name="quarter"/>, world units.</summary>
        public int Z(int quarter) => _offsets[(2 * (quarter & 3)) + 1];
    }
}
