using System;

namespace Populous.Formats.Models
{
    /// <summary>
    /// One record of <c>objects/shapes.dat</c>: a building footprint at one heading. Sizes in cells; the anchor in half cells
    /// from the grid's first cell; spawn and entrance points in 1/8 cell (signed) and smoke points in 1/16 cell, both measured
    /// so that world = position − anchor × 256 + point × unit. Mask bits: 0x01 body, 0x02 flatten point, 0x04 margin, 0x08
    /// coast, 0x10 centre, 0x20 entrance, 0x80 sea-level point.
    /// </summary>
    public sealed class OriginalShape
    {
        private readonly byte[] _mask;
        private readonly int[] _smoke;
        private readonly int[] _attach;

        internal OriginalShape(int width, int depth, int anchorX, int anchorZ, int spawnX, int spawnZ, int entranceX, int entranceZ,
            int[] smoke, byte[] mask, int[] attach = null)
        {
            Width = width;
            Depth = depth;
            AnchorX = anchorX;
            AnchorZ = anchorZ;
            SpawnX = spawnX;
            SpawnZ = spawnZ;
            EntranceX = entranceX;
            EntranceZ = entranceZ;
            _smoke = smoke ?? Array.Empty<int>();
            _attach = attach ?? Array.Empty<int>();
            _mask = mask ?? throw new ArgumentNullException(nameof(mask));
        }

        /// <summary>Cells along x (record +0).</summary>
        public int Width { get; }

        /// <summary>Cells along z (record +1).</summary>
        public int Depth { get; }

        /// <summary>Anchor x in half cells (record +2).</summary>
        public int AnchorX { get; }

        /// <summary>Anchor z in half cells (record +3).</summary>
        public int AnchorZ { get; }

        /// <summary>Spawn point x in 1/8 cell (record +4, signed).</summary>
        public int SpawnX { get; }

        /// <summary>Spawn point z in 1/8 cell (record +5, signed).</summary>
        public int SpawnZ { get; }

        /// <summary>Entrance point x in 1/8 cell (record +6, signed).</summary>
        public int EntranceX { get; }

        /// <summary>Entrance point z in 1/8 cell (record +7, signed).</summary>
        public int EntranceZ { get; }

        /// <summary>
        /// Smoke (and fire) points (fire size − 1, z; an all-zero triple is skipped).
        /// </summary>
        public int SmokeCount => _smoke.Length / 3;

        /// <summary>Smoke point <paramref name="index"/> x in 1/16 cell.</summary>
        public int SmokeX(int index) => _smoke[index * 3];

        /// <summary>Smoke point <paramref name="index"/>'s middle byte: the fire size there − 1 (in 1/16 of the fire object).</summary>
        public int SmokeSize(int index) => _smoke[(index * 3) + 1];

        /// <summary>Smoke point <paramref name="index"/> z in 1/16 cell.</summary>
        public int SmokeZ(int index) => _smoke[(index * 3) + 2];

        /// <summary>Attach points (shape +8: where effects, smoke and a tower's guard go).</summary>
        public int AttachCount => _attach.Length / 3;

        /// <summary>Attach point <paramref name="index"/> x in 1/16 cell.</summary>
        public int AttachX(int index) => _attach[index * 3];

        /// <summary>Attach point <paramref name="index"/> height in steps of 16 world units.</summary>
        public int AttachHeight(int index) => _attach[(index * 3) + 1];

        /// <summary>Attach point <paramref name="index"/> z in 1/16 cell.</summary>
        public int AttachZ(int index) => _attach[(index * 3) + 2];

        /// <summary>The mask byte of cell (<paramref name="x"/>, <paramref name="z"/>), z-major.</summary>
        public byte MaskAt(int x, int z) => _mask[x + (z * Width)];
    }
}
