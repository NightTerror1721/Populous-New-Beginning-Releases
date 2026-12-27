using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// Where the spectator's event feed draws (plan F19.7 P8), in virtual pixels from its top-left (y down): up to
    /// <see cref="Rows"/> lines in a column at the top right of the screen under the tribe strip, newest first, each a tooltip
    /// frame with the tribe's colour box and the text.
    /// </summary>
    public static class SpectatorFeedLayout
    {
        /// <summary>Lines shown at most.</summary>
        public const int Rows = 6;

        /// <summary>A line's width.</summary>
        public const int Width = 196;

        /// <summary>A line's height.</summary>
        public const int RowHeight = 17;

        /// <summary>Pixels between two lines.</summary>
        public const int Gap = 2;

        /// <summary>Pixels from the screen's top edge (under the tribe strip).</summary>
        public const int Top = 48;

        /// <summary>Pixels from the screen's right edge.</summary>
        public const int Right = 6;

        /// <summary>A line stays this long (real ms) after it came.</summary>
        public const int ShowMs = 14000;

        /// <summary>The column's size for <paramref name="rows"/> lines.</summary>
        public static Vector2Int Size(int rows) =>
            rows <= 0 ? Vector2Int.zero : new Vector2Int(Width, (rows * RowHeight) + ((rows - 1) * Gap));

        /// <summary>Line <paramref name="row"/>'s rect.</summary>
        public static RectInt Row(int row) => new RectInt(0, row * (RowHeight + Gap), Width, RowHeight);

        /// <summary>The tribe's colour box in line <paramref name="row"/>.</summary>
        public static RectInt Box(int row)
        {
            RectInt r = Row(row);
            return new RectInt(r.x + 4, r.y + 3, SpectatorBarLayout.BoxWidth, SpectatorBarLayout.BoxHeight);
        }

        /// <summary>The text of line <paramref name="row"/>.</summary>
        public static RectInt Text(int row)
        {
            RectInt r = Row(row);
            return new RectInt(r.x + 28, r.y + 3, r.width - 32, r.height - 4);
        }

        /// <summary>The line under <paramref name="point"/> of <paramref name="rows"/>, or -1.</summary>
        public static int HitTest(Vector2Int point, int rows)
        {
            for (int i = 0; i < rows; i++)
            {
                if (Row(i).Contains(point))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The column's left edge (virtual px) in a screen <paramref name="screen"/> wide.</summary>
        public static int Left(float screen) => Mathf.FloorToInt(screen) - Width - Right;
    }
}
