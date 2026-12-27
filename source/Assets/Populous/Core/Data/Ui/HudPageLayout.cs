using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// One page of the side panel (plan F13.3): which slot source fills it and its grid. <see cref="Columns"/> 0 = as many as
    /// fit the panel width, <see cref="ColumnsPerType"/> = one per person type plus one (the followers page).
    /// </summary>
    public sealed class HudPageLayout
    {
        /// <summary>The <see cref="Columns"/> value meaning "person types + 1".</summary>
        public const int ColumnsPerType = -1;

        /// <summary>Creates a page.</summary>
        public HudPageLayout(string id, string source, int cellWidth, int cellHeight, int gapX, int gapY, int columns, int rows,
            IReadOnlyList<string> rowNames, HudFill fill, HudRowAlign rowAlign,
            IReadOnlyList<IReadOnlyList<string>> slots = null)
        {
            Id = id;
            Source = source;
            CellWidth = cellWidth;
            CellHeight = cellHeight;
            GapX = gapX;
            GapY = gapY;
            Columns = columns;
            Rows = rows;
            RowNames = rowNames ?? System.Array.Empty<string>();
            Fill = fill;
            RowAlign = rowAlign;
            Slots = slots ?? System.Array.Empty<IReadOnlyList<string>>();
        }

        /// <summary>The page id (tab).</summary>
        public string Id { get; }

        /// <summary>The slot source kind.</summary>
        public string Source { get; }

        /// <summary>Cell width.</summary>
        public int CellWidth { get; }

        /// <summary>Cell height.</summary>
        public int CellHeight { get; }

        /// <summary>Horizontal gap.</summary>
        public int GapX { get; }

        /// <summary>Vertical gap.</summary>
        public int GapY { get; }

        /// <summary>Columns, 0 = fit, <see cref="ColumnsPerType"/> = types + 1.</summary>
        public int Columns { get; }

        /// <summary>Rows per page.</summary>
        public int Rows { get; }

        /// <summary>Named rows (the followers page's buckets), else empty.</summary>
        public IReadOnlyList<string> RowNames { get; }

        /// <summary>Where row 0 sits.</summary>
        public HudFill Fill { get; }

        /// <summary>Where the incomplete row sits.</summary>
        public HudRowAlign RowAlign { get; }

        /// <summary>
        /// The default place of each item: entry i = slot i in fill order across pages (page = i / per page), listing the item
        /// ids sharing it (more than one = a shared slot, rotated in game); an empty entry keeps a gap. Ids the content lacks
        /// are skipped; items with no entry take the first free slot in the source's own order, then new slots. For a table
        /// page (followers) the entries order the type columns.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<string>> Slots { get; }
    }
}
