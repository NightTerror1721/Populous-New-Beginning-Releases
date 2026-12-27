using System;
using System.Collections.Generic;
using Populous.Formats.Graphics;
using Populous.Formats.Text;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>The colours of a text role (plan F13.2): its glyphs' mean colour by row, capital tops to baseline, and a dark one for the outline.</summary>
    public sealed class ColourRamp
    {
        internal ColourRamp(string name, ImageData face, (byte R, byte G, byte B) outline)
        {
            Name = name;
            Face = face;
            Outline = outline;
        }

        /// <summary>The role's name ("FrontEnd-hi").</summary>
        public string Name { get; }

        /// <summary>One pixel wide; the top row is the capitals' tops.</summary>
        public ImageData Face { get; }

        /// <summary>Mean colour of the darkest tenth of the glyphs' pixels.</summary>
        public (byte R, byte G, byte B) Outline { get; }

        /// <summary>The ramp of the glyphs <c>A</c> … <c>Z</c> of <paramref name="bank"/>.</summary>
        public static ColourRamp Sample(string name, OriginalSpriteBank bank, OriginalPalette palette)
        {
            int skip = FrontEndFontMap.Skip(bank.Count);
            GlyphSet.InkRows(bank[skip + ('H' - FrontEndFontMap.FirstByte)], out int top, out int bottom);
            int rows = bottom - top + 1;
            var sums = new long[rows, 4];
            var lumas = new List<(int Luma, byte Index)>();
            for (char c = 'A'; c <= 'Z'; c++)
            {
                OriginalSprite sprite = bank[skip + (c - FrontEndFontMap.FirstByte)];
                for (int y = top; y <= bottom && y < sprite.Height; y++)
                {
                    for (int x = 0; x < sprite.Width; x++)
                    {
                        if (!sprite.IsOpaque(x, y))
                        {
                            continue;
                        }

                        byte i = sprite.IndexAt(x, y);
                        sums[y - top, 0] += palette.R(i);
                        sums[y - top, 1] += palette.G(i);
                        sums[y - top, 2] += palette.B(i);
                        sums[y - top, 3]++;
                        lumas.Add(((palette.R(i) * 3) + (palette.G(i) * 6) + palette.B(i), i));
                    }
                }
            }

            var rgba = new byte[rows * 4];
            for (int r = 0; r < rows; r++)
            {
                long n = Math.Max(1, sums[r, 3]);
                int o = (rows - 1 - r) * 4; // bottom-up
                rgba[o] = (byte)(sums[r, 0] / n);
                rgba[o + 1] = (byte)(sums[r, 1] / n);
                rgba[o + 2] = (byte)(sums[r, 2] / n);
                rgba[o + 3] = 255;
            }

            return new ColourRamp(name, new ImageData(1, rows, rgba), Darkest(lumas, palette));
        }

        private static (byte R, byte G, byte B) Darkest(List<(int Luma, byte Index)> lumas, OriginalPalette palette)
        {
            // By index too, so colours of the same brightness always come out in the same order.
            lumas.Sort((a, b) => a.Luma != b.Luma ? a.Luma.CompareTo(b.Luma) : a.Index.CompareTo(b.Index));
            int dark = Math.Max(1, lumas.Count / 10);
            long r = 0, g = 0, b2 = 0;
            for (int i = 0; i < dark && i < lumas.Count; i++)
            {
                r += palette.R(lumas[i].Index);
                g += palette.G(lumas[i].Index);
                b2 += palette.B(lumas[i].Index);
            }

            return ((byte)(r / dark), (byte)(g / dark), (byte)(b2 / dark));
        }
    }
}
