namespace Populous.Conversion.FrontEnd
{
    /// <summary>One glyph of a front-end font: its character, advance and inked rectangle.</summary>
    public readonly struct GlyphBitmap
    {
        /// <summary>A glyph; an empty <paramref name="mask"/> with no size has no ink.</summary>
        public GlyphBitmap(char unicode, int advance, int bearingX, int bearingY, int width, int height, bool[] mask)
        {
            Unicode = unicode;
            Advance = advance;
            BearingX = bearingX;
            BearingY = bearingY;
            Width = width;
            Height = height;
            Mask = mask;
        }

        /// <summary>The character.</summary>
        public char Unicode { get; }

        /// <summary>Pixels to the next glyph.</summary>
        public int Advance { get; }

        /// <summary>Left of the ink from the pen.</summary>
        public int BearingX { get; }

        /// <summary>Top of the ink above the baseline.</summary>
        public int BearingY { get; }

        /// <summary>Width of the ink (0: a space).</summary>
        public int Width { get; }

        /// <summary>Height of the ink.</summary>
        public int Height { get; }

        /// <summary>The ink, rows from the top.</summary>
        public bool[] Mask { get; }
    }
}
