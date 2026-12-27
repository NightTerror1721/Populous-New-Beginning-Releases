using System;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>
    /// A signed distance field of a 1-bit mask for TMP SDF fonts (plan F13.2, D18): each output byte is
    /// <c>0.5 + d / (2 · spread)</c> clamped to 0 … 1, with <c>d</c> the distance in pixels from the pixel's centre to the
    /// mask's edge (positive inside), searched within <c>spread</c>. The output has <c>spread</c> pixels of margin on every
    /// side, rows top-down. Exact: the squared distances are whole numbers. Pure.
    /// </summary>
    public static class SignedDistanceField
    {
        /// <summary>The field of <paramref name="mask"/> (<paramref name="width"/> × <paramref name="height"/>, rows top-down) with <paramref name="spread"/> margin.</summary>
        public static byte[] Generate(bool[] mask, int width, int height, int spread)
        {
            int ow = width + (2 * spread);
            int oh = height + (2 * spread);
            var inside = new bool[ow * oh];
            for (int y = 0; y < height; y++)
            {
                Array.Copy(mask, y * width, inside, ((y + spread) * ow) + spread, width);
            }

            // Two passes: the nearest pixel of each state up or down every column, then the best of the columns in reach.
            int[] toInk = ColumnDistances(inside, ow, oh, spread, true);
            int[] toClear = ColumnDistances(inside, ow, oh, spread, false);
            var field = new byte[ow * oh];
            for (int y = 0; y < oh; y++)
            {
                for (int x = 0; x < ow; x++)
                {
                    int o = (y * ow) + x;
                    int[] toOther = inside[o] ? toClear : toInk;
                    int best = int.MaxValue;
                    int last = Math.Min(spread, ow - 1 - x); // no ink beyond the field, and ink is spread pixels away from its borders
                    for (int dx = Math.Max(-spread, -x); dx <= last; dx++)
                    {
                        int dy = toOther[o + dx];
                        if (dy <= spread)
                        {
                            best = Math.Min(best, (dx * dx) + (dy * dy));
                        }
                    }

                    // The edge lies half a pixel before the nearest pixel of the other state.
                    float distance = best == int.MaxValue ? spread : Math.Min(spread, (float)Math.Sqrt(best) - 0.5f);
                    float value = 0.5f + ((inside[o] ? distance : -distance) / (2f * spread));
                    field[o] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round((double)(float)(value * 255f))));
                }
            }

            return field;
        }

        // Rows from each pixel to the nearest one of its column whose state is wanted, spread + 1 when none is in reach.
        private static int[] ColumnDistances(bool[] inside, int width, int height, int spread, bool wanted)
        {
            var distances = new int[inside.Length];
            for (int x = 0; x < width; x++)
            {
                int far = spread + 1;
                int d = far;
                for (int y = 0; y < height; y++)
                {
                    int o = (y * width) + x;
                    d = inside[o] == wanted ? 0 : Math.Min(far, d + 1);
                    distances[o] = d;
                }

                d = far;
                for (int y = height - 1; y >= 0; y--)
                {
                    int o = (y * width) + x;
                    d = inside[o] == wanted ? 0 : Math.Min(far, d + 1);
                    distances[o] = Math.Min(distances[o], d);
                }
            }

            return distances;
        }

        /// <summary>Scale2x (EPX) of a mask: twice the size, diagonals smoothed instead of doubled into steps.</summary>
        public static bool[] Scale2x(bool[] mask, int width, int height)
        {
            var output = new bool[width * height * 4];
            int ow = width * 2;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool p = mask[(y * width) + x];
                    bool a = At(mask, width, height, x, y - 1);
                    bool b = At(mask, width, height, x + 1, y);
                    bool c = At(mask, width, height, x - 1, y);
                    bool d = At(mask, width, height, x, y + 1);
                    int o = (y * 2 * ow) + (x * 2);
                    output[o] = c == a && c != d && a != b ? a : p;
                    output[o + 1] = a == b && a != c && b != d ? b : p;
                    output[o + ow] = d == c && d != b && c != a ? c : p;
                    output[o + ow + 1] = b == d && b != a && d != c ? d : p;
                }
            }

            return output;
        }

        private static bool At(bool[] mask, int width, int height, int x, int y) =>
            (uint)x < (uint)width && (uint)y < (uint)height && mask[(y * width) + x];
    }
}
