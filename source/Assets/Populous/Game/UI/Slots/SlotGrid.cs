using System;
using Populous.Data.Ui;

namespace Populous.UI.Slots
{
    /// <summary>
    /// Where the slots of a page go (plan F13.3, pure): columns × rows per page, pages when the items do not fit (Q5: the pager
    /// strip appears only then), row 0 at the top or bottom (<see cref="HudFill"/>) and the last, incomplete row placed by
    /// <see cref="HudRowAlign"/>. Positions are virtual pixels from the page's top-left, the grid centred in the panel width.
    /// The followers page (<see cref="HudPageLayout.ColumnsPerType"/>) pages by person types, five per page, one column each
    /// plus the totals column.
    /// </summary>
    public readonly struct SlotGrid
    {
        /// <summary>Person types per followers page.</summary>
        public const int TypesPerPage = 5;

        private readonly HudFill _fill;
        private readonly HudRowAlign _align;
        private readonly int _cellWidth;
        private readonly int _cellHeight;
        private readonly int _gapX;
        private readonly int _gapY;
        private readonly int _left;

        /// <summary>The grid of <paramref name="page"/> for <paramref name="count"/> items in a panel <paramref name="panelWidth"/> wide.</summary>
        public SlotGrid(HudPageLayout page, int count, int panelWidth)
        {
            if (page == null)
            {
                throw new ArgumentNullException(nameof(page));
            }

            _fill = page.Fill;
            _align = page.RowAlign;
            _cellWidth = page.CellWidth;
            _cellHeight = page.CellHeight;
            _gapX = page.GapX;
            _gapY = page.GapY;
            Count = Math.Max(0, count);
            Rows = Math.Max(1, page.Rows);
            if (page.Columns == HudPageLayout.ColumnsPerType)
            {
                PerPage = TypesPerPage;
                Columns = Math.Min(Math.Max(1, Count), TypesPerPage) + 1;
            }
            else
            {
                Columns = page.Columns > 0 ? page.Columns : Math.Max(1, (panelWidth + _gapX) / Math.Max(1, _cellWidth + _gapX));
                PerPage = Columns * Rows;
            }

            Pages = Math.Max(1, (Count + PerPage - 1) / PerPage);
            int width = (Columns * _cellWidth) + ((Columns - 1) * _gapX);
            _left = Math.Max(0, (panelWidth - width) / 2);
        }

        /// <summary>Items.</summary>
        public int Count { get; }

        /// <summary>Columns.</summary>
        public int Columns { get; }

        /// <summary>Rows.</summary>
        public int Rows { get; }

        /// <summary>Items per page.</summary>
        public int PerPage { get; }

        /// <summary>Pages (at least 1).</summary>
        public int Pages { get; }

        /// <summary>Whether the page needs the pager strip (Q5).</summary>
        public bool NeedsPager => Pages > 1;

        /// <summary>Items on page <paramref name="page"/>.</summary>
        public int OnPage(int page) => page < 0 || page >= Pages ? 0 : Math.Min(PerPage, Count - (page * PerPage));

        /// <summary>The first item of page <paramref name="page"/>.</summary>
        public int FirstOf(int page) => Math.Max(0, Math.Min(page, Pages - 1)) * PerPage;

        /// <summary>
        /// The top-left of the <paramref name="slot"/>-th item of page <paramref name="page"/> (0-based within the page); false when
        /// the page has no such item. Not for the followers table (its cells are type × bucket: <see cref="Cell"/>).
        /// </summary>
        public bool Place(int page, int slot, out int x, out int y)
        {
            int onPage = OnPage(page);
            x = y = 0;
            if ((uint)slot >= (uint)onPage)
            {
                return false;
            }

            int row = slot / Columns;
            int column = slot % Columns;
            int lastRow = (onPage - 1) / Columns;
            int inRow = row < lastRow ? Columns : onPage - (lastRow * Columns);
            int free = (Columns - inRow) * (_cellWidth + _gapX);
            int shift = _align == HudRowAlign.Left ? 0 : _align == HudRowAlign.Right ? free : free / 2;
            Cell(column, row, out x, out y);
            x += shift;
            return true;
        }

        /// <summary>The top-left of grid cell (<paramref name="column"/>, <paramref name="row"/>).</summary>
        public void Cell(int column, int row, out int x, out int y)
        {
            x = _left + (column * (_cellWidth + _gapX));
            int r = _fill == HudFill.BottomUp ? Rows - 1 - row : row;
            y = r * (_cellHeight + _gapY);
        }
    }
}
