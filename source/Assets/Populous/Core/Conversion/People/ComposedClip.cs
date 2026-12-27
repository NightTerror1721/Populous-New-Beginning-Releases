using System.Collections.Generic;
using Populous.Formats.Animations;
using Populous.Formats.Graphics;

namespace Populous.Conversion.People
{
    /// <summary>
    /// The sheets of one clip (plan F19.4.3): one for every tribe (key 0) or one per shaman design (keys 1-8), same cell for
    /// all, palette indices top-down, each with its shade mask (<see cref="TribeShadeMask"/> bytes, same layout).
    /// </summary>
    public sealed class ComposedClip
    {
        public ComposedClip(PeopleClipSource source, int framesPerDirection, int cellWidth, int cellHeight, int pivotX, int pivotY)
        {
            Source = source;
            FramesPerDirection = framesPerDirection;
            CellWidth = cellWidth;
            CellHeight = cellHeight;
            PivotX = pivotX;
            PivotY = pivotY;
        }

        public PeopleClipSource Source { get; }

        public int FramesPerDirection { get; }

        public int CellWidth { get; }

        public int CellHeight { get; }

        public int PivotX { get; }

        public int PivotY { get; }

        /// <summary>Sheet width: frames × cell width.</summary>
        public int SheetWidth => FramesPerDirection * CellWidth;

        /// <summary>Sheet height: 8 directions × cell height.</summary>
        public int SheetHeight => OriginalAnimationTables.Directions * CellHeight;

        /// <summary>Variant (0 = the one sheet, 1-8 = shaman design) → indexed sheet, rows from the top.</summary>
        public SortedDictionary<int, byte[]> Sheets { get; } = new SortedDictionary<int, byte[]>();

        /// <summary>Variant → shade mask of its sheet (only for tribe-coloured clips).</summary>
        public SortedDictionary<int, byte[]> Masks { get; } = new SortedDictionary<int, byte[]>();

        /// <summary>Mask texels that mark a tribe shade, all variants.</summary>
        public int MaskedPixels { get; set; }

        /// <summary>True when no frame drew a pixel.</summary>
        public bool IsEmpty { get; set; }

        /// <summary>Drawn pixels with a palette index below 128 that is not a shadow.</summary>
        public int LowIndexPixels { get; set; }

        /// <summary>Directions whose loop is shorter than <see cref="FramesPerDirection"/> (they repeat).</summary>
        public int ShortDirections { get; set; }
    }
}
