using System;
using System.Collections.Generic;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>
    /// A font's atlas: the signed distance field of every glyph (<see cref="SignedDistanceField"/>) on one 8-bit sheet, packed
    /// in shelves, each with <see cref="Padding"/> pixels of margin.
    /// </summary>
    public sealed class GlyphSheet
    {
        /// <summary>Width of a sheet.</summary>
        public const int Width = 1024;

        /// <summary>Margin of a glyph: room for the menu texts' long shadows (underlay up to ~0.9 × 25 texels).</summary>
        public const int Padding = 24;

        internal GlyphSheet(string name, GlyphSet set, (int X, int Y)[] places, int height, byte[] pixels)
        {
            Name = name;
            Set = set;
            Places = places;
            Height = height;
            Pixels = pixels;
        }

        /// <summary>The font's name ("FrontEnd-we").</summary>
        public string Name { get; }

        /// <summary>The glyphs and the font's metrics.</summary>
        public GlyphSet Set { get; }

        /// <summary>The ink's bottom-left corner of each glyph on the sheet, from the bottom left (0, 0 for one without ink).</summary>
        public IReadOnlyList<(int X, int Y)> Places { get; }

        /// <summary>Rows of the sheet (a power of two).</summary>
        public int Height { get; }

        /// <summary>One byte a pixel, bottom row first.</summary>
        public byte[] Pixels { get; }

        /// <summary>Packs and renders the glyphs of <paramref name="set"/>.</summary>
        public static GlyphSheet Render(string name, GlyphSet set)
        {
            const int Margin = 2 * Padding;
            var cells = new (int X, int Y)[set.Glyphs.Count]; // from the top left, margins included
            int x = 0, y = 0, shelf = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                GlyphBitmap g = set.Glyphs[i];
                if (g.Width == 0)
                {
                    continue;
                }

                if (x + g.Width + Margin > Width)
                {
                    x = 0;
                    y += shelf;
                    shelf = 0;
                }

                cells[i] = (x, y);
                x += g.Width + Margin;
                shelf = Math.Max(shelf, g.Height + Margin);
            }

            int height = 1;
            while (height < y + shelf)
            {
                height *= 2;
            }

            var pixels = new byte[Width * height];
            var places = new (int X, int Y)[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                GlyphBitmap g = set.Glyphs[i];
                if (g.Width == 0)
                {
                    continue;
                }

                byte[] field = SignedDistanceField.Generate(g.Mask, g.Width, g.Height, Padding);
                int fieldWidth = g.Width + Margin;
                for (int row = 0; row < g.Height + Margin; row++)
                {
                    Array.Copy(field, row * fieldWidth, pixels, ((height - 1 - (cells[i].Y + row)) * Width) + cells[i].X, fieldWidth);
                }

                places[i] = (cells[i].X + Padding, height - (cells[i].Y + Padding + g.Height));
            }

            return new GlyphSheet(name, set, places, height, pixels);
        }
    }
}
