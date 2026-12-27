namespace Populous.UI.Common
{
    /// <summary>
    /// One piece of a tiled 9-slice (<see cref="NineSlice"/>): sprite <see cref="Slot"/> (0 top-left … 8 bottom-right, row by
    /// row) drawn at <see cref="X"/>, <see cref="Y"/> (pixels, y down) showing the sprite's sub-rectangle of
    /// <see cref="Width"/> × <see cref="Height"/> from (<see cref="SourceX"/>, <see cref="SourceY"/>) (y down).
    /// </summary>
    public readonly struct NineSlicePiece
    {
        /// <summary>Creates a piece.</summary>
        public NineSlicePiece(int slot, int x, int y, int width, int height, int sourceX, int sourceY)
        {
            Slot = slot;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            SourceX = sourceX;
            SourceY = sourceY;
        }

        /// <summary>The sprite: 0 top-left, 1 top, 2 top-right, 3 left, 4 centre, 5 right, 6 bottom-left, 7 bottom, 8 bottom-right.</summary>
        public int Slot { get; }

        /// <summary>Left on the target.</summary>
        public int X { get; }

        /// <summary>Top on the target (y down).</summary>
        public int Y { get; }

        /// <summary>Pixels across.</summary>
        public int Width { get; }

        /// <summary>Pixels down.</summary>
        public int Height { get; }

        /// <summary>Left of the shown part in the sprite.</summary>
        public int SourceX { get; }

        /// <summary>Top of the shown part in the sprite (y down).</summary>
        public int SourceY { get; }
    }
}
