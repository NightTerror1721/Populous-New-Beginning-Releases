using System;

namespace Populous.UI.Spells
{
    /// <summary>
    /// The geometry of the spell panel in the original's panel pixels (640 × 480 coordinates): three columns of 31 × 43 buttons
    /// at x 2 / 34 / 66 (pitch 32), rows 44 apart, button 0 (the cheapest) at the bottom left, rows filled left to right and
    /// upward; a partial top row is centred. Inside a button: the charge pips at the top, the charge bar near the bottom and
    /// the icon centred between them. Pure arithmetic, no engine types.
    /// </summary>
    public static class SpellBarLayout
    {
        /// <summary>Columns of buttons.</summary>
        public const int Columns = 3;

        /// <summary>Button width.</summary>
        public const int CellWidth = 31;

        /// <summary>Button height.</summary>
        public const int CellHeight = 43;

        /// <summary>From one column to the next.</summary>
        public const int ColumnPitch = 32;

        /// <summary>From one row to the next.</summary>
        public const int RowPitch = 44;

        /// <summary>Left edge of the first column.</summary>
        public const int Left = 2;

        /// <summary>Top edge of the top row.</summary>
        public const int Top = 8;

        /// <summary>Most pips a button lays out (the table holds rows for 1 … 5).</summary>
        public const int MaxPips = 5;

        /// <summary>Widest gap between two pips.</summary>
        public const int MaxPipGap = 6;

        /// <summary>The panel's width (the third column's right edge plus the left margin).</summary>
        public const int Width = Left + ((Columns - 1) * ColumnPitch) + CellWidth + Left;

        /// <summary>Rows for <paramref name="buttons"/> buttons.</summary>
        public static int Rows(int buttons) => buttons <= 0 ? 0 : (buttons + Columns - 1) / Columns;

        /// <summary>The panel's height for <paramref name="buttons"/> buttons.</summary>
        public static int Height(int buttons) => buttons <= 0 ? 0 : Top + ((Rows(buttons) - 1) * RowPitch) + CellHeight + Left;

        /// <summary>The top-left of button <paramref name="index"/> of <paramref name="buttons"/>, panel pixels (y down).</summary>
        public static void Cell(int index, int buttons, out int x, out int y)
        {
            int rows = Rows(buttons);
            int row = index / Columns; // from the bottom
            int column = index % Columns;
            int inRow = Math.Min(Columns, buttons - (row * Columns));
            x = Left + (column * ColumnPitch) + ((Columns - inRow) * ColumnPitch / 2);
            y = Top + ((rows - 1 - row) * RowPitch);
        }

        /// <summary>The button under panel pixel (<paramref name="x"/>, <paramref name="y"/>), or −1.</summary>
        public static int HitTest(int x, int y, int buttons)
        {
            for (int i = 0; i < buttons; i++)
            {
                Cell(i, buttons, out int cx, out int cy);
                if (x >= cx && x < cx + CellWidth && y >= cy && y < cy + CellHeight)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The pips' top inside a button: h / 16.</summary>
        public static int PipTop(int height = CellHeight) => height / 16;

        /// <summary>
        /// The left edges of <paramref name="count"/> pips of <paramref name="pipWidth"/> inside a button of
        /// <paramref name="width"/>: over the width less 2, the pips are spread by a gap of 1, or wider (up to 6) while they
        /// fit in three quarters of the width, and centred; the five-pip row is moved one pixel right. A 31-wide button with
        /// 4-wide pips: 1 → 12; 2 → 7, 17; 3 → 7, 12, 17; 4 → 5, 10, 15, 20; 5 → 3, 8, 13, 18, 23. Returns how many were
        /// written (0 past <see cref="MaxPips"/>).
        /// </summary>
        public static int PipOffsets(int count, int width, int pipWidth, Span<int> into)
        {
            if (count <= 0 || count > MaxPips || into.Length < count)
            {
                return 0;
            }

            int inner = width - 2;
            int gap = 1;
            int row = 0;
            for (int n = 1; n <= count; n++)
            {
                int gaps = n - 1;
                int span = (gap * gaps) + (n * pipWidth);
                while (span > inner && span > pipWidth)
                {
                    span -= gaps;
                    gap--;
                }

                int spare = inner - ((inner * 2) >> 2) - span;
                row = gaps < 1 || spare <= gap * gaps ? gap : spare / gaps;
                row = Math.Min(row, MaxPipGap);
                if (n == count)
                {
                    int start = (inner - (n * pipWidth) - (row * gaps)) / 2;
                    int full = n == MaxPips ? 1 : 0; // a local: ?: after a computed operand miscompiles under IL2CPP
                    for (int k = 0; k < n; k++)
                    {
                        into[k] = start + (k * (pipWidth + row)) + full;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// The charge bar's box inside a button, the original's rect with exclusive ends: x0 = w/16 + 1, x1 = w − (w/16 + 1) −
        /// 1, y1 = h − (h/16 + 1) − 1, y0 = y1 − clamp(h/8, 4, 8). 31 × 43: (2, 34)–(28, 39), 26 × 5.
        /// </summary>
        public static void BarBox(out int x0, out int y0, out int x1, out int y1, int width = CellWidth, int height = CellHeight)
        {
            int side = (width / 16) + 1;
            x0 = side;
            x1 = width - side - 1;
            y1 = height - ((height / 16) + 1) - 1;
            y0 = y1 - Math.Max(4, Math.Min(8, height / 8));
        }

        /// <summary>
        /// The charge bar's fill inside a button: from (x0 + 1, y0 + 1), <see cref="BarWidth"/> wide at most, y1 − y0 − 2 rows
        /// (31 × 43: x 3, y 35, 24 × 3). Each bar is [left, left + width).
        /// </summary>
        public static void BarFill(out int left, out int top, out int rows, int width = CellWidth, int height = CellHeight)
        {
            BarBox(out int x0, out int y0, out _, out int y1, width, height);
            left = x0 + 1;
            top = y0 + 1;
            rows = y1 - y0 - 2;
        }

        /// <summary>Pixels of the charge bar's fill (W): x1 − x0 − 2 of the box (24 for a 31-wide button).</summary>
        public static int BarWidth(int width = CellWidth)
        {
            BarBox(out int x0, out _, out int x1, out _, width);
            return x1 - x0 - 2;
        }

        /// <summary>The top-left of an icon of <paramref name="iconWidth"/> × <paramref name="iconHeight"/>: centred across, and between the pips' bottom and the bar's top.</summary>
        public static void Icon(int iconWidth, int iconHeight, int pipHeight, out int x, out int y, int width = CellWidth, int height = CellHeight)
        {
            BarBox(out _, out int barTop, out _, out _, width, height);
            x = (width / 2) - (iconWidth / 2);
            y = ((pipHeight + PipTop(height) + barTop) / 2) - (iconHeight / 2);
        }
    }
}
