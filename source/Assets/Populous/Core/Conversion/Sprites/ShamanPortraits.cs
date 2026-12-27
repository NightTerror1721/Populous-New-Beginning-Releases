using System;
using System.Collections.Generic;
using System.Globalization;

namespace Populous.Conversion.Sprites
{
    /// <summary>
    /// The skirmish shaman picker's portraits (plan F19.5.6): a design's standing frame, facing the viewer, cut from its sheet
    /// into two HUD sprites: <c>shaman-portrait-N</c> (the art without its tribe pixels) and <c>shaman-portrait-N-tint</c> (the
    /// tribe pixels in grey, drawn tinted with the seat's colour).
    /// </summary>
    public static class ShamanPortraits
    {
        /// <summary>Width of a stand cell (people.json).</summary>
        public const int CellWidth = 28;

        /// <summary>Height of a stand cell.</summary>
        public const int CellHeight = 37;

        /// <summary>Path of design <paramref name="design"/>'s sheet (1 …), as people.json names it.</summary>
        public static string SheetOf(int design) => "Art/People/shaman/stand_D" + design.ToString(CultureInfo.InvariantCulture) + ".png";

        /// <summary>Path of its shade mask.</summary>
        public static string MaskOf(int design) => "Art/People/shaman/stand_D" + design.ToString(CultureInfo.InvariantCulture) + ShadeMaskFiles.Suffix;

        /// <summary>The two sprites of a design for HUD look <paramref name="look"/>, from its sheet and mask.</summary>
        /// <exception cref="ArgumentException">The pictures do not match or are smaller than a cell.</exception>
        public static IReadOnlyList<ConvertedImage> Of(int design, ImageData sheet, ImageData mask, string look)
        {
            if (sheet.Width != mask.Width || sheet.Height != mask.Height || sheet.Width < CellWidth || sheet.Height < CellHeight)
            {
                throw new ArgumentException("design " + design + ": a " + sheet.Width + " × " + sheet.Height + " sheet with a " + mask.Width + " × "
                    + mask.Height + " mask");
            }

            int brightest = 1;
            foreach (int o in Cell(sheet))
            {
                if (mask.Rgba[o] > 0 && sheet.Rgba[o + 3] > 0)
                {
                    brightest = Math.Max(brightest, Brightness(sheet.Rgba, o));
                }
            }

            var plain = new byte[CellWidth * CellHeight * 4];
            var tint = new byte[plain.Length];
            int to = 0;
            foreach (int o in Cell(sheet))
            {
                byte alpha = sheet.Rgba[o + 3];
                if (mask.Rgba[o] > 0 && alpha > 0)
                {
                    // Grey by brightness, the brightest tribe pixel white: tinted, it keeps the art's shading.
                    tint[to] = tint[to + 1] = tint[to + 2] = (byte)Math.Min(255, Brightness(sheet.Rgba, o) * 255 / brightest);
                    tint[to + 3] = alpha;
                }
                else
                {
                    Buffer.BlockCopy(sheet.Rgba, o, plain, to, 4);
                }

                to += 4;
            }

            string name = HudSpriteConverter.FolderOf(look) + "/shaman-portrait-" + design.ToString(CultureInfo.InvariantCulture);
            return new[]
            {
                new ConvertedImage(name + ".png", HudSpriteConverter.Scaled(new ImageData(CellWidth, CellHeight, plain), look)),
                new ConvertedImage(name + "-tint.png", HudSpriteConverter.Scaled(new ImageData(CellWidth, CellHeight, tint), look)),
            };
        }

        // Byte offsets of the sheet's first cell (top-left: facing the viewer), bottom row first.
        private static IEnumerable<int> Cell(ImageData sheet)
        {
            int bottom = sheet.Height - CellHeight;
            for (int y = 0; y < CellHeight; y++)
            {
                for (int x = 0; x < CellWidth; x++)
                {
                    yield return (((bottom + y) * sheet.Width) + x) * 4;
                }
            }
        }

        private static int Brightness(byte[] rgba, int o) => Math.Max(rgba[o], Math.Max(rgba[o + 1], rgba[o + 2]));
    }
}
