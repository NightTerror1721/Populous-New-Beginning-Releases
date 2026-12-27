using System;
using System.Collections.Generic;
using Populous.Formats.Graphics;
using Populous.Formats.Text;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>
    /// The glyphs of a front-end sprite font in one charset (plan F13.2, D18), metrics in pixels of the (scaled) glyphs, y up
    /// from the baseline. Cells are top-aligned, as the original draws them; the baseline sits under the ink of <c>H</c>;
    /// a glyph's advance is its cell's width.
    /// </summary>
    public sealed class GlyphSet
    {
        private readonly List<GlyphBitmap> _glyphs = new List<GlyphBitmap>();

        internal GlyphSet(int lineHeight, int ascent, int capLine, IEnumerable<GlyphBitmap> glyphs)
            : this(lineHeight, ascent, capLine)
        {
            _glyphs.AddRange(glyphs);
        }

        private GlyphSet(int lineHeight, int ascent, int capLine)
        {
            LineHeight = lineHeight;
            Ascent = ascent;
            CapLine = capLine;
        }

        /// <summary>The cells' height (point size of the font).</summary>
        public int LineHeight { get; }

        /// <summary>Top of the cells above the baseline.</summary>
        public int Ascent { get; }

        /// <summary>Top of the capitals above the baseline.</summary>
        public int CapLine { get; }

        /// <summary>Glyphs, in byte order.</summary>
        public IReadOnlyList<GlyphBitmap> Glyphs => _glyphs;

        /// <summary>The glyphs of <paramref name="bank"/> in <paramref name="charset"/>, smoothed by <paramref name="doublings"/> Scale2x passes.</summary>
        public static GlyphSet Read(OriginalSpriteBank bank, FrontEndCharset charset, int doublings)
        {
            int skip = FrontEndFontMap.Skip(bank.Count);
            int scale = 1 << doublings;
            OriginalSprite reference = bank[skip + ('H' - FrontEndFontMap.FirstByte)];
            InkRows(reference, out int capTop, out int capBottom);
            int baseline = (capBottom + 1) * scale;
            var set = new GlyphSet(reference.Height * scale, baseline, baseline - (capTop * scale));
            for (int k = 0; k < FrontEndFontMap.GlyphCount && skip + k < bank.Count; k++)
            {
                char c = FrontEndFontMap.CharOf(k, charset);
                if (c == '\0')
                {
                    continue;
                }

                OriginalSprite sprite = bank[skip + k];
                int w = sprite.Width;
                int h = sprite.Height;
                var mask = new bool[w * h];
                for (int i = 0; i < mask.Length; i++)
                {
                    mask[i] = sprite.IsOpaque(i % w, i / w);
                }

                for (int i = 0; i < doublings; i++)
                {
                    mask = SignedDistanceField.Scale2x(mask, w, h);
                    w *= 2;
                    h *= 2;
                }

                set._glyphs.Add(Trim(c, mask, w, h, baseline));
            }

            return set;
        }

        /// <summary>First and last row with ink of a sprite (the whole sprite when it has none).</summary>
        internal static void InkRows(OriginalSprite sprite, out int top, out int bottom)
        {
            top = sprite.Height;
            bottom = -1;
            for (int y = 0; y < sprite.Height; y++)
            {
                for (int x = 0; x < sprite.Width; x++)
                {
                    if (sprite.IsOpaque(x, y))
                    {
                        top = Math.Min(top, y);
                        bottom = y;
                        break;
                    }
                }
            }

            if (bottom < 0)
            {
                top = 0;
                bottom = sprite.Height - 1;
            }
        }

        private static GlyphBitmap Trim(char c, bool[] mask, int w, int h, int baseline)
        {
            int left = w, right = -1, top = h, bottom = -1;
            for (int i = 0; i < mask.Length; i++)
            {
                if (mask[i])
                {
                    left = Math.Min(left, i % w);
                    right = Math.Max(right, i % w);
                    top = Math.Min(top, i / w);
                    bottom = i / w;
                }
            }

            if (right < 0)
            {
                return new GlyphBitmap(c, w, 0, 0, 0, 0, Array.Empty<bool>());
            }

            int width = right - left + 1;
            var ink = new bool[width * (bottom - top + 1)];
            for (int y = top; y <= bottom; y++)
            {
                Array.Copy(mask, (y * w) + left, ink, (y - top) * width, width);
            }

            return new GlyphBitmap(c, w, left, baseline - top, width, bottom - top + 1, ink);
        }
    }
}
