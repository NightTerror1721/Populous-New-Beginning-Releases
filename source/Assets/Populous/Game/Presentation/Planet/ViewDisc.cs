using System;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// The disc drawn around the focus. The original builds it from grid <b>points</b>, the vertices its renderer projects: for
    /// each row <c>dz</c> = −(r − 1) … r − 1 the points <c>−w … w</c> with <c>w = ⌊√(r² − dz²)⌋</c> (only the centre point when
    /// w is below 3); then the row <c>dz = −r</c> copies the span of <c>dz = −(r − 1)</c>. A cell is drawn when its four
    /// corners are in the disc, so the outline has no lone cells (the middle row of points is one point wider than its
    /// neighbours, but no cell can use that extra point). The default radius 25 is the original's 50 "view cells" across. The
    /// terrain shader applies the same rule per pixel.
    /// </summary>
    public readonly struct ViewDisc
    {
        /// <summary>The original's radius in the normal view.</summary>
        public const int OriginalRadius = 25;

        /// <summary>Half-widths below this keep only the centre point of the row (the original's rounding of the tips).</summary>
        public const int MinimumHalfWidth = 3;

        /// <summary>A disc of <paramref name="radiusCells"/> cells.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A radius below 1.</exception>
        public ViewDisc(int radiusCells)
        {
            if (radiusCells < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(radiusCells), radiusCells, "the view radius is at least one cell");
            }

            RadiusCells = radiusCells;
        }

        /// <summary>The original's disc.</summary>
        public static ViewDisc Original => new ViewDisc(OriginalRadius);

        /// <summary>Radius in cells.</summary>
        public int RadiusCells { get; }

        /// <summary>True when the cell at (<paramref name="dx"/>, <paramref name="dz"/>) from the focus cell is drawn: its four corners are in the disc.</summary>
        public bool Contains(int dx, int dz) =>
            ContainsPoint(dx, dz) && ContainsPoint(dx + 1, dz) && ContainsPoint(dx, dz + 1) && ContainsPoint(dx + 1, dz + 1);

        /// <summary>True when the grid point at (<paramref name="dx"/>, <paramref name="dz"/>) from the focus point is in the disc.</summary>
        public bool ContainsPoint(int dx, int dz)
        {
            int r = RadiusCells;
            if (dz < -r || dz >= r)
            {
                return false;
            }

            int row = dz == -r ? 1 - r : dz;
            int halfWidth = HalfWidth((r * r) - (row * row));
            return dx >= -halfWidth && dx <= halfWidth;
        }

        // ⌊√room⌋, or 0 when that is below the minimum.
        private static int HalfWidth(int room)
        {
            int w = (int)Math.Sqrt(room);
            while (w * w > room)
            {
                w--;
            }

            while ((w + 1) * (w + 1) <= room)
            {
                w++;
            }

            return w < MinimumHalfWidth ? 0 : w;
        }
    }
}
