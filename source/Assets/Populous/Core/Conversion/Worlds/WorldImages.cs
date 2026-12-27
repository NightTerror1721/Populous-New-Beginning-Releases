using System;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Worlds
{
    /// <summary>
    /// Pixels of the generated world images, as RGBA32 rows from the bottom up (the order <c>Texture2D</c> uses), so
    /// the saved PNG shows the original image the right way up. Pure (no Unity API), so the tests check every pixel.
    /// </summary>
    public static class WorldImages
    {
        /// <summary>Light column of the height-colour table that gives unlit ground.</summary>
        public const int NeutralLight = 128;

        /// <summary>Colour height of the sea: height 0 + 75.</summary>
        public const int SeaColourHeight = 75;

        /// <summary>Highest colour height the game uses.</summary>
        public const int MaxColourHeight = 1022;

        /// <summary>The palette as a 256 × 1 image, opaque.</summary>
        public static byte[] PaletteRgba(OriginalPalette palette)
        {
            var rgba = new byte[OriginalPalette.Size * 4];
            for (int i = 0; i < OriginalPalette.Size; i++)
            {
                Put(rgba, i, palette, (byte)i);
            }

            return rgba;
        }

        /// <summary>An indexed image with the palette applied, opaque, rows flipped to bottom-up.</summary>
        public static byte[] IndexedRgba(OriginalIndexedImage image, OriginalPalette palette)
        {
            var rgba = new byte[image.Width * image.Height * 4];
            ReadOnlySpan<byte> pixels = image.Pixels;
            for (int row = 0; row < image.Height; row++)
            {
                int target = (image.Height - 1 - row) * image.Width;
                int source = row * image.Width;
                for (int x = 0; x < image.Width; x++)
                {
                    Put(rgba, target + x, palette, pixels[source + x]);
                }
            }

            return rgba;
        }

        /// <summary>
        /// Palette index of flat, unlit ground at colour height <paramref name="colourHeight"/> and slope
        /// <paramref name="slope"/>, without noise: <c>cliff[slope ÷ 4][bigf[min(colourHeight, 1022)][128]]</c>.
        /// </summary>
        public static byte GroundColour(OriginalWorldTables tables, int colourHeight, int slope)
        {
            int row = Math.Min(colourHeight, MaxColourHeight);
            int code = tables.HeightColours[(row * OriginalWorldTables.LightLevels) + NeutralLight];
            return tables.SlopeColours[((slope >> 2) * OriginalWorldTables.ColourCodes) + code];
        }

        /// <summary>Writes pixel <paramref name="pixel"/> in the colour of <paramref name="index"/>, opaque.</summary>
        public static void Put(byte[] rgba, int pixel, OriginalPalette palette, byte index)
        {
            rgba[pixel * 4] = palette.R(index);
            rgba[(pixel * 4) + 1] = palette.G(index);
            rgba[(pixel * 4) + 2] = palette.B(index);
            rgba[(pixel * 4) + 3] = 255;
        }
    }
}
