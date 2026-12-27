using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// Where the spectator's tribe strip draws its parts (extended by plan F19.7 P7), in virtual pixels from the strip's
    /// top-left (y down): one cell per tribe of the level in a row on a panel block. A cell is a small frame with the tribe's
    /// colour box (<see cref="Populous.UI.Theme.HudPieces.TribeBox"/>, the side panel's 20 × 11) and name on the first row,
    /// charged-spell pips at its right; braves, soldiers and the shaman on the second; the mana bar at the bottom.
    /// </summary>
    public static class SpectatorBarLayout
    {
        /// <summary>Most cells (8 tribes).</summary>
        public const int MaxButtons = Populous.Core.Identity.TribeId.MaxTribes;

        /// <summary>A cell's width.</summary>
        public const int ButtonWidth = 72;

        /// <summary>A cell's height.</summary>
        public const int ButtonHeight = 32;

        /// <summary>Pixels between two cells.</summary>
        public const int Gap = 2;

        /// <summary>The block's border around the row.</summary>
        public const int Padding = 4;

        /// <summary>The colour box's width (the side panel's).</summary>
        public const int BoxWidth = 20;

        /// <summary>The colour box's height.</summary>
        public const int BoxHeight = 11;

        /// <summary>Pixels from the screen's top edge.</summary>
        public const int Top = 4;

        /// <summary>Charged-spell pips drawn at most (the tooltip gives the number).</summary>
        public const int MaxPips = 5;

        /// <summary>The strip's size for <paramref name="buttons"/> cells (zero for none).</summary>
        public static Vector2Int Size(int buttons)
        {
            if (buttons <= 0)
            {
                return Vector2Int.zero;
            }

            return new Vector2Int((Padding * 2) + (buttons * ButtonWidth) + ((buttons - 1) * Gap), (Padding * 2) + ButtonHeight);
        }

        /// <summary>Cell <paramref name="index"/>'s rect.</summary>
        public static RectInt Button(int index) =>
            new RectInt(Padding + (index * (ButtonWidth + Gap)), Padding, ButtonWidth, ButtonHeight);

        /// <summary>The colour box of cell <paramref name="index"/> (top left).</summary>
        public static RectInt Box(int index)
        {
            RectInt b = Button(index);
            return new RectInt(b.x + 3, b.y + 3, BoxWidth, BoxHeight);
        }

        /// <summary>The name's rect of cell <paramref name="index"/>.</summary>
        public static RectInt Name(int index)
        {
            RectInt b = Button(index);
            return new RectInt(b.x + 26, b.y + 2, 21, 11);
        }

        /// <summary>Pip <paramref name="pip"/> (0 first) of cell <paramref name="index"/>, right of the name.</summary>
        public static RectInt Pip(int index, int pip)
        {
            RectInt b = Button(index);
            return new RectInt(b.xMax - 4 - ((MaxPips - pip) * 4), b.y + 4, 3, 6);
        }

        /// <summary>The icon of the second row's part <paramref name="part"/> (0 braves, 1 soldiers, 2 the shaman).</summary>
        public static RectInt Icon(int index, int part)
        {
            RectInt b = Button(index);
            return new RectInt(b.x + 3 + (part * 23), b.y + 15, 6, 11);
        }

        /// <summary>The number beside <see cref="Icon"/>.</summary>
        public static RectInt Count(int index, int part)
        {
            RectInt icon = Icon(index, part);
            return new RectInt(icon.xMax + 1, icon.y + 1, 15, 10);
        }

        /// <summary>The mana bar's well (the bar fills it from the left).</summary>
        public static RectInt Mana(int index)
        {
            RectInt b = Button(index);
            return new RectInt(b.x + 3, b.yMax - 5, b.width - 6, 2);
        }

        /// <summary>The cell under <paramref name="point"/> of a strip of <paramref name="buttons"/>, or -1.</summary>
        public static int HitTest(Vector2Int point, int buttons)
        {
            for (int i = 0; i < buttons; i++)
            {
                if (Button(i).Contains(point))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// The strip's left edge (virtual px) centred over the 3D view: right of the panel (<paramref name="panel"/>) in a screen
        /// <paramref name="screen"/> wide, never under the panel.
        /// </summary>
        public static int Left(float screen, float panel, int width) =>
            Mathf.Max(Mathf.CeilToInt(panel), Mathf.FloorToInt(panel + ((screen - panel - width) / 2f)));
    }
}
