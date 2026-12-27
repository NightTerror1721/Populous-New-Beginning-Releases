using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// A 3 × 5 pixel font for the digits the selection draws (group numbers and the selected count, plan F6.7), made of
    /// rectangles in a <see cref="ScreenMesh"/>: no texture or font asset, no allocation. Each digit can be drawn twice, first
    /// in a shadow colour one pixel down and right, as the original draws its group numbers (item 8).
    /// </summary>
    public static class DigitFont
    {
        /// <summary>Font pixels across a digit.</summary>
        public const int Columns = 3;

        /// <summary>Font pixels up a digit.</summary>
        public const int Rows = 5;

        // One row per entry, top row first, bit 2 = left column.
        private static readonly byte[] Glyphs =
        {
            7, 5, 5, 5, 7, // 0
            2, 6, 2, 2, 7, // 1
            7, 1, 7, 4, 7, // 2
            7, 1, 3, 1, 7, // 3
            5, 5, 7, 1, 1, // 4
            7, 4, 7, 1, 7, // 5
            7, 4, 7, 5, 7, // 6
            7, 1, 2, 2, 2, // 7
            7, 5, 7, 5, 7, // 8
            7, 5, 7, 1, 7, // 9
        };

        /// <summary>Screen width of a digit of font pixel <paramref name="pixel"/>, with the gap after it.</summary>
        public static float Advance(float pixel) => (Columns + 1) * pixel;

        /// <summary>Whether font pixel (<paramref name="column"/>, <paramref name="row"/>) of <paramref name="digit"/> is lit (row 0 at the top).</summary>
        public static bool IsLit(int digit, int column, int row) =>
            digit >= 0 && digit <= 9 && column >= 0 && column < Columns && row >= 0 && row < Rows
            && (Glyphs[(digit * Rows) + row] & (4 >> column)) != 0;

        /// <summary>Draws <paramref name="digit"/> with its bottom left at (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public static void AddDigit(ScreenMesh mesh, int digit, float x, float y, float pixel, Color32 colour)
        {
            for (int row = 0; row < Rows; row++)
            {
                float top = y + ((Rows - row) * pixel);
                for (int column = 0; column < Columns; column++)
                {
                    if (IsLit(digit, column, row))
                    {
                        float left = x + (column * pixel);
                        mesh.AddRect(left, top - pixel, left + pixel, top, colour);
                    }
                }
            }
        }

        /// <summary>Draws <paramref name="digit"/> over its shadow (the shadow first, a pixel down and right).</summary>
        public static void AddShadowedDigit(ScreenMesh mesh, int digit, float x, float y, float pixel, Color32 colour, Color32 shadow)
        {
            AddDigit(mesh, digit, x + pixel, y - pixel, pixel, shadow);
            AddDigit(mesh, digit, x, y, pixel, colour);
        }

        /// <summary>Draws the decimal digits of <paramref name="value"/> (0 or more) from (<paramref name="x"/>, <paramref name="y"/>); returns the width.</summary>
        public static float AddNumber(ScreenMesh mesh, int value, float x, float y, float pixel, Color32 colour, Color32 shadow)
        {
            if (value < 0)
            {
                value = 0;
            }

            int digits = 1;
            for (int rest = value / 10; rest > 0; rest /= 10)
            {
                digits++;
            }

            float advance = Advance(pixel);
            int divisor = 1;
            for (int i = 1; i < digits; i++)
            {
                divisor *= 10;
            }

            for (int i = 0; i < digits; i++)
            {
                AddShadowedDigit(mesh, value / divisor % 10, x + (i * advance), y, pixel, colour, shadow);
                divisor /= 10;
            }

            return (digits * advance) - pixel;
        }
    }
}
