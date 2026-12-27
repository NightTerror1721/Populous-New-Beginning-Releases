using System;
using Populous.UI.Spells;
using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// Where the shot pips of a slot go (plan F13 Q18, pure): up to 5, the original's single row (see
    /// <see cref="SpellBarLayout.PipOffsets"/>) of 4 × 6 pips at y = h / 16; 6 to 10, two rows of smaller pips (3.2 × 4.6, 5 px
    /// apart) — 5 on top, the rest below — each row centred; 0 = no pip (infinite shots: the slot shows its icon only).
    /// Rectangles in virtual pixels from the slot's top-left.
    /// </summary>
    public static class PipRowLayout
    {
        /// <summary>Most pips a slot shows.</summary>
        public const int MaxPips = 10;

        /// <summary>Pips of the first row.</summary>
        public const int RowPips = SpellBarLayout.MaxPips;

        /// <summary>Width of an original pip.</summary>
        public const float PipWidth = 4f;

        /// <summary>Height of an original pip.</summary>
        public const float PipHeight = 6f;

        /// <summary>Width of a small pip (two rows).</summary>
        public const float SmallWidth = 3.2f;

        /// <summary>Height of a small pip (two rows).</summary>
        public const float SmallHeight = 4.6f;

        /// <summary>Distance between small pips' centres, across and down.</summary>
        public const float SmallPitch = 5f;

        /// <summary>
        /// Writes the rectangles of <paramref name="count"/> pips of a slot <paramref name="width"/> × <paramref name="height"/>
        /// into <paramref name="into"/>; returns how many (0 when <paramref name="count"/> is 0 or above <see cref="MaxPips"/>).
        /// </summary>
        public static int Layout(int count, int width, int height, Span<Rect> into)
        {
            if (count <= 0 || count > MaxPips || into.Length < count)
            {
                return 0;
            }

            float top = height / 16;
            if (count <= RowPips)
            {
                Span<int> xs = stackalloc int[RowPips];
                SpellBarLayout.PipOffsets(count, width, (int)PipWidth, xs);
                for (int k = 0; k < count; k++)
                {
                    into[k] = new Rect(xs[k], top, PipWidth, PipHeight);
                }

                return count;
            }

            int second = count - RowPips;
            for (int k = 0; k < count; k++)
            {
                int row = k < RowPips ? 0 : 1;
                int inRow = row == 0 ? RowPips : second;
                int q = row == 0 ? k : k - RowPips;
                float centre = (width / 2f) + ((q - ((inRow - 1) / 2f)) * SmallPitch);
                into[k] = new Rect(centre - (SmallWidth / 2f), top - 1f + (row * SmallPitch), SmallWidth, SmallHeight);
            }

            return count;
        }
    }
}
