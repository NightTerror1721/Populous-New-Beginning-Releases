using System;

namespace Populous.UI.Common
{
    /// <summary>
    /// The top and bottom rows repeated from the left corner while short of the far corner; the side columns repeated from the
    /// top corner while short of <c>bottom − side − bottom-left corner</c>, then one more side piece against the bottom-left
    /// corner (when the sides have room); the four corners. The original draws every piece whole, so the last edge tiles run
    /// under the corners and the extra side piece over the one above it: invisible when opaque, but a translucent frame (an off
    /// button, alpha 0x55) would blend those pixels twice and show bright bars. Here an earlier piece is cut where a later one
    /// starts, so each pixel is drawn once and the opaque result is the same as long as the later pieces are opaque where they
    /// cover (true for every original frame). Corners are kept whole. Pure; no allocation.
    /// </summary>
    public static class NineSlice
    {
        /// <summary>Sprites of a 9-slice.</summary>
        public const int Slots = 9;

        /// <summary>Slot of the centre.</summary>
        public const int Centre = 4;

        /// <summary>
        /// The most pieces <see cref="Layout"/> writes for a <paramref name="width"/> × <paramref name="height"/> frame whose
        /// pieces are at least <paramref name="minPiece"/> pixels on a side.
        /// </summary>
        public static int MaxPieces(int width, int height, int minPiece)
        {
            int step = Math.Max(1, minPiece);
            int across = (Math.Max(0, width) / step) + 1;
            int down = (Math.Max(0, height) / step) + 1;
            return (across * down) + (2 * across) + (2 * (down + 1)) + 4;
        }

        /// <summary>
        /// Writes the pieces of a <paramref name="width"/> × <paramref name="height"/> frame at (0, 0) into
        /// <paramref name="pieces"/> in drawing order and returns how many. <paramref name="widths"/> and
        /// <paramref name="heights"/> hold the nine sprites' sizes; a slot of size 0 is missing (a hollow centre, no edge).
        /// Nothing is written when the frame is smaller than its top-left corner.
        /// </summary>
        public static int Layout(int width, int height, ReadOnlySpan<int> widths, ReadOnlySpan<int> heights, Span<NineSlicePiece> pieces)
        {
            if (widths.Length < Slots || heights.Length < Slots)
            {
                throw new ArgumentException("A 9-slice needs nine sizes.");
            }

            int cornerW = widths[0];
            int cornerH = heights[0];
            if (cornerW <= 0 || cornerH <= 0 || cornerW > width || cornerH > height)
            {
                return 0;
            }

            int n = 0;
            int sideW = widths[3];
            int sideH = heights[3];
            int topH = heights[1];
            int bottomH = heights[7];
            int bottomLeftH = heights[6];

            // The centre, clipped to the inside.
            int cw = widths[Centre];
            int ch = heights[Centre];
            int cx0 = sideW;
            int cx1 = width - sideW;
            int cy0 = topH;
            int cy1 = height - bottomH;
            if (cw > 0 && ch > 0)
            {
                for (int y = cy0; y < cy1; y += ch)
                {
                    for (int x = cx0; x < cx1; x += cw)
                    {
                        pieces[n++] = new NineSlicePiece(Centre, x, y, Math.Min(cw, cx1 - x), Math.Min(ch, cy1 - y), 0, 0);
                    }
                }
            }

            // Top and bottom rows: from the left corner while short of the far one, cut where the far corner starts.
            int rowEnd = width - cornerW;
            n = Row(1, widths[1], topH, 0, cornerW, rowEnd, rowEnd, pieces, n);
            n = Row(7, widths[7], bottomH, height - bottomH, cornerW, rowEnd, Math.Min(rowEnd, width - widths[6]), pieces, n);

            // Side columns (both stepped by the left piece's height): repeated while short of the last side piece, cut where it
            // starts; it sits on the bottom-left corner.
            int last = height - sideH - bottomLeftH;
            bool lastFits = height - bottomLeftH - cornerH > 0;
            n = Column(3, widths[3], sideH, 0, cornerH, last, lastFits, height - bottomLeftH, pieces, n);
            n = Column(5, widths[5], sideH, width - sideW, cornerH, last, lastFits, height - bottomLeftH, pieces, n);

            // The corners (the right ones placed by the left ones' widths; whole).
            pieces[n++] = new NineSlicePiece(0, 0, 0, cornerW, cornerH, 0, 0);
            n = Whole(2, width - cornerW, 0, widths, heights, pieces, n);
            n = Whole(6, 0, height - bottomLeftH, widths, heights, pieces, n);
            n = Whole(8, width - widths[6], height - bottomLeftH, widths, heights, pieces, n);
            return n;
        }

        private static int Row(int slot, int w, int h, int y, int start, int end, int cut, Span<NineSlicePiece> pieces, int n)
        {
            if (w <= 0 || h <= 0)
            {
                return n;
            }

            for (int x = start; x < end; x += w)
            {
                int shown = Math.Min(w, cut - x);
                if (shown > 0)
                {
                    pieces[n++] = new NineSlicePiece(slot, x, y, shown, h, 0, 0);
                }
            }

            return n;
        }

        private static int Column(int slot, int w, int h, int x, int start, int last, bool lastFits, int bottom, Span<NineSlicePiece> pieces, int n)
        {
            if (w <= 0 || h <= 0)
            {
                return n;
            }

            int cut = lastFits ? last : bottom;
            for (int y = start; y < last; y += h)
            {
                int shown = Math.Min(h, cut - y);
                if (shown > 0)
                {
                    pieces[n++] = new NineSlicePiece(slot, x, y, w, shown, 0, 0);
                }
            }

            if (lastFits)
            {
                // Under the top corner when the frame is short: only the part below it shows.
                int skip = Math.Max(0, start - last);
                int shown = Math.Min(h, bottom - last) - skip;
                if (shown > 0)
                {
                    pieces[n++] = new NineSlicePiece(slot, x, last + skip, w, shown, 0, skip);
                }
            }

            return n;
        }

        private static int Whole(int slot, int x, int y, ReadOnlySpan<int> widths, ReadOnlySpan<int> heights, Span<NineSlicePiece> pieces, int n)
        {
            if (widths[slot] > 0 && heights[slot] > 0)
            {
                pieces[n++] = new NineSlicePiece(slot, x, y, widths[slot], heights[slot], 0, 0);
            }

            return n;
        }
    }
}
