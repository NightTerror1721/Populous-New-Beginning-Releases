using System;
using System.Collections.Generic;
using Populous.Conversion.Worlds;
using Populous.Formats.Graphics;

namespace Populous.Editor.Graphics
{
    /// <summary>
    /// One image that shows every original world side by side, to choose their names (plan F3.4, Q16). Six tiles per
    /// row, in landscape order (0-9, then A-Z); each tile, top to bottom: a strip of the sky, the 256 palette entries,
    /// flat ground from sea level to the highest point, and the same heights as a steep slope. Pure (no Unity API).
    /// </summary>
    internal static class WorldPreviewSheet
    {
        /// <summary>Tiles per row.</summary>
        public const int Columns = 6;

        /// <summary>Tile width (one pixel per palette entry).</summary>
        public const int TileWidth = 256;

        /// <summary>Rows of the sky strip.</summary>
        public const int SkyRows = 64;

        /// <summary>Rows of the palette band.</summary>
        public const int PaletteRows = 16;

        /// <summary>Rows of each ground ramp.</summary>
        public const int RampRows = 24;

        /// <summary>Slope of the second ramp (a steep cliff).</summary>
        public const int SteepSlope = 96;

        /// <summary>Gap between tiles, in pixels.</summary>
        public const int Gap = 8;

        /// <summary>Tile height.</summary>
        public const int TileHeight = SkyRows + PaletteRows + (2 * RampRows);

        /// <summary>The sheet: its size and RGBA32 pixels, rows bottom-up.</summary>
        public static byte[] Build(IReadOnlyList<OriginalWorldSource> worlds, out int width, out int height)
        {
            if (worlds == null || worlds.Count == 0)
            {
                throw new ArgumentException("no worlds", nameof(worlds));
            }

            int rows = (worlds.Count + Columns - 1) / Columns;
            width = Gap + (Columns * (TileWidth + Gap));
            height = Gap + (rows * (TileHeight + Gap));
            var topDown = new byte[width * height * 4];
            for (int i = 0; i < topDown.Length; i += 4)
            {
                topDown[i] = 32;
                topDown[i + 1] = 32;
                topDown[i + 2] = 32;
                topDown[i + 3] = 255;
            }

            for (int w = 0; w < worlds.Count; w++)
            {
                int left = Gap + ((w % Columns) * (TileWidth + Gap));
                int top = Gap + ((w / Columns) * (TileHeight + Gap));
                DrawTile(topDown, width, left, top, worlds[w]);
            }

            return FlipRows(topDown, width, height);
        }

        private static void DrawTile(byte[] image, int width, int left, int top, OriginalWorldSource world)
        {
            OriginalPalette palette = world.Palette;
            OriginalIndexedImage sky = world.Sky;
            int skyTop = (sky.Height - (SkyRows * 2)) / 2;
            for (int y = 0; y < SkyRows; y++)
            {
                for (int x = 0; x < TileWidth; x++)
                {
                    byte index = sky.Pixels[((skyTop + (y * 2)) * sky.Width) + (x * sky.Width / TileWidth)];
                    WorldImages.Put(image, ((top + y) * width) + left + x, palette, index);
                }
            }

            for (int y = 0; y < PaletteRows; y++)
            {
                for (int x = 0; x < TileWidth; x++)
                {
                    WorldImages.Put(image, ((top + SkyRows + y) * width) + left + x, palette, (byte)x);
                }
            }

            // Ground heights 0 … 1,020 across the tile: colour height h + 75 when flat, h + 150 on a slope.
            int flatTop = top + SkyRows + PaletteRows;
            for (int x = 0; x < TileWidth; x++)
            {
                int groundHeight = x * 4;
                byte flat = WorldImages.GroundColour(world.Tables, groundHeight + WorldImages.SeaColourHeight, 0);
                byte steep = WorldImages.GroundColour(world.Tables, groundHeight + (2 * WorldImages.SeaColourHeight), SteepSlope);
                for (int y = 0; y < RampRows; y++)
                {
                    WorldImages.Put(image, ((flatTop + y) * width) + left + x, palette, flat);
                    WorldImages.Put(image, ((flatTop + RampRows + y) * width) + left + x, palette, steep);
                }
            }
        }

        private static byte[] FlipRows(byte[] topDown, int width, int height)
        {
            var flipped = new byte[topDown.Length];
            int stride = width * 4;
            for (int row = 0; row < height; row++)
            {
                Buffer.BlockCopy(topDown, row * stride, flipped, (height - 1 - row) * stride, stride);
            }

            return flipped;
        }
    }
}
