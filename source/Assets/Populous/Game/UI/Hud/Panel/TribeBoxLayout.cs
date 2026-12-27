using UnityEngine;

namespace Populous.UI.Hud.Panel
{
    /// <summary>
    /// Where the side panel shows the other tribes' colour boxes: inside the original's column
    /// (<see cref="SidePanelLayout.TribeIcon"/>, 3 boxes of 20 × 11 every 12 px), a grid chosen by how many other tribes the
    /// level starts with: up to 3 → 3 rows × 1 column (the original's); 4 → 4 × 1 (lower boxes); 5–6 → 3 × 2; 7 → 4 × 2. Boxes
    /// go row by row (left, then right) in tribe id order; the grid never changes during the level, so a fallen tribe leaves a
    /// gap.
    /// </summary>
    public static class TribeBoxLayout
    {
        /// <summary>Most other tribes shown (8 tribes, one of them the local).</summary>
        public const int MaxBoxes = 7;

        /// <summary>The column's height: the original's 3 boxes and their 2 gaps.</summary>
        public const int AreaHeight = (3 * 11) + 2;

        /// <summary>Pixels between two rows.</summary>
        public const int RowGap = 1;

        /// <summary>Pixels between the two columns.</summary>
        public const int ColumnGap = 1;

        /// <summary>The grid for <paramref name="boxes"/> other tribes.</summary>
        public static void Grid(int boxes, out int rows, out int columns)
        {
            rows = boxes == 4 || boxes >= 7 ? 4 : 3;
            columns = boxes >= 5 ? 2 : 1;
        }

        /// <summary>True when the boxes are smaller than the original's (drawn with half-thick frames).</summary>
        public static bool Compact(int boxes)
        {
            Grid(boxes, out int rows, out int columns);
            return rows > 3 || columns > 1;
        }

        /// <summary>Box <paramref name="slot"/> (0 = first other tribe by id) of a grid for <paramref name="boxes"/> tribes.</summary>
        public static RectInt Slot(int boxes, int slot)
        {
            Grid(boxes, out int rows, out int columns);
            RectInt area = SidePanelLayout.TribeIcon;
            int height = (AreaHeight - ((rows - 1) * RowGap)) / rows;
            int width = (area.width - ((columns - 1) * ColumnGap)) / columns;
            int row = slot / columns, column = slot % columns;
            return new RectInt(area.x + (column * (width + ColumnGap)), area.y + (row * (height + RowGap)), width, height);
        }
    }
}
