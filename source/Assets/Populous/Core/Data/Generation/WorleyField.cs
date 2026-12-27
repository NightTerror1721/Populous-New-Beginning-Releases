using System;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Cellular (Worley) noise sampled per cell: one random point per lattice cell, tiling with the map. For every map
    /// cell it keeps F1 and F2 (distances to the nearest and second-nearest points, in lattice-cell units, Q16), the id
    /// of the nearest lattice cell and its random value (Q16, 0 … 1).
    /// </summary>
    public sealed class WorleyField
    {
        private readonly int[] _f1;
        private readonly int[] _f2;
        private readonly int[] _id;
        private readonly int[] _value;
        private readonly int _side;

        internal WorleyField(int side, int[] f1, int[] f2, int[] id, int[] value)
        {
            _side = side;
            _f1 = f1 ?? throw new ArgumentNullException(nameof(f1));
            _f2 = f2 ?? throw new ArgumentNullException(nameof(f2));
            _id = id ?? throw new ArgumentNullException(nameof(id));
            _value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>F1 at cell (x, z), lattice units Q16.</summary>
        public int F1(int x, int z) => _f1[Index(x, z)];

        /// <summary>F2 at cell (x, z), lattice units Q16.</summary>
        public int F2(int x, int z) => _f2[Index(x, z)];

        /// <summary>F2 − F1 at cell (x, z): small along the borders between lattice cells.</summary>
        public int Edge(int x, int z) => _f2[Index(x, z)] - _f1[Index(x, z)];

        /// <summary>The lattice cell nearest to cell (x, z).</summary>
        public int CellId(int x, int z) => _id[Index(x, z)];

        /// <summary>The random value (Q16, 0 … 1) of the lattice cell nearest to cell (x, z).</summary>
        public int CellValue(int x, int z) => _value[Index(x, z)];

        private int Index(int x, int z) => (TorusMath.Wrap(z, _side) * _side) + TorusMath.Wrap(x, _side);
    }
}
