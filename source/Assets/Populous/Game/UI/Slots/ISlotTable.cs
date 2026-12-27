using System.Collections.Generic;

namespace Populous.UI.Slots
{
    /// <summary>
    /// A source whose page is a table (the followers page, <c>"columns": "types+1"</c>): column 0 holds the row headers, the
    /// other columns one item column each (paged five at a time); item <c>row × Columns + column</c>.
    /// </summary>
    public interface ISlotTable
    {
        /// <summary>Takes the page's row names (<c>hud.json</c> <c>rows</c>); called when the layout is bound.</summary>
        void BindRows(IReadOnlyList<string> rows);

        /// <summary>Rows.</summary>
        int RowCount { get; }

        /// <summary>Item columns (follower types).</summary>
        int ColumnCount(Hud.HudContext context);

        /// <summary>Atlas name of row <paramref name="row"/>'s header icon, or null (its lit look: the name + <c>-lit</c>).</summary>
        string RowIcon(int row);

        /// <summary>The tooltip of row <paramref name="row"/>'s header cell (default: none).</summary>
        Text.TextKey RowTooltip(int row);

        /// <summary>Whether row <paramref name="row"/> shows now (a vehicle row only while its vehicle is available).</summary>
        bool RowShown(Hud.HudContext context, int row);

        /// <summary>Whether row <paramref name="row"/> is a vehicle row (placed below the follower rows, after a gap).</summary>
        bool IsVehicleRow(int row);
    }
}
