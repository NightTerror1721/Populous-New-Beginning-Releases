using System;

namespace Populous.Conversion
{
    /// <summary>
    /// Gives the clear pixels of a picture the colour of the drawn ones around them, spreading outwards, their alpha still 0: a
    /// smoothed or shrunk picture would else show a dark rim. Unity does the same to the project's own files on import.
    /// </summary>
    public static class AlphaBleed
    {
        /// <summary><paramref name="image"/> itself when all of it is drawn, or none; else a copy with its clear pixels coloured.</summary>
        public static ImageData Apply(ImageData image)
        {
            byte[] source = image.Rgba;
            int width = image.Width, count = width * image.Height;
            var ring = new int[count]; // 0: no colour yet; n: coloured in round n (1: drawn)
            var queue = new int[count];
            int filled = 0;
            for (int i = 0; i < count; i++)
            {
                if (source[(i * 4) + 3] != 0)
                {
                    ring[i] = 1;
                    queue[filled++] = i;
                }
            }

            if (filled == 0 || filled == count)
            {
                return image;
            }

            var rgba = (byte[])source.Clone();
            for (int next = 0; next < filled; next++)
            {
                int at = queue[next], x = at % width, y = at / width;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy, to = (ny * width) + nx;
                        if (nx < 0 || ny < 0 || nx >= width || ny >= image.Height || ring[to] != 0)
                        {
                            continue;
                        }

                        ring[to] = ring[at] + 1;
                        queue[filled++] = to;
                        Average(rgba, ring, width, image.Height, nx, ny);
                    }
                }
            }

            return new ImageData(width, image.Height, rgba);
        }

        // The mean colour of the neighbours of earlier rounds.
        private static void Average(byte[] rgba, int[] ring, int width, int height, int x, int y)
        {
            int at = (y * width) + x, r = 0, g = 0, b = 0, n = 0;
            for (int ny = Math.Max(0, y - 1); ny <= Math.Min(height - 1, y + 1); ny++)
            {
                for (int nx = Math.Max(0, x - 1); nx <= Math.Min(width - 1, x + 1); nx++)
                {
                    int from = (ny * width) + nx;
                    if (ring[from] == 0 || ring[from] >= ring[at])
                    {
                        continue;
                    }

                    r += rgba[from * 4];
                    g += rgba[(from * 4) + 1];
                    b += rgba[(from * 4) + 2];
                    n++;
                }
            }

            rgba[at * 4] = (byte)(r / n);
            rgba[(at * 4) + 1] = (byte)(g / n);
            rgba[(at * 4) + 2] = (byte)(b / n);
        }
    }
}
