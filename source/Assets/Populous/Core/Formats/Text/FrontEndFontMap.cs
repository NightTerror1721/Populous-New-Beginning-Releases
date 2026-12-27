namespace Populous.Formats.Text
{
    /// <summary>
    /// Which character each glyph of an original front-end sprite font draws (advance = glyph width). The fonts hold
    /// <see cref="GlyphCount"/> glyphs for 0x20 … 0xFF; a bank with more (the unused hi-res <c>*66we</c> files carry one extra)
    /// has the extras first. Pure.
    /// </summary>
    public static class FrontEndFontMap
    {
        /// <summary>Glyphs of a font: bytes 0x20 … 0xFF.</summary>
        public const int GlyphCount = 224;

        /// <summary>The byte of glyph 0.</summary>
        public const int FirstByte = 0x20;

        /// <summary>Leading glyphs to skip in a bank of <paramref name="bankCount"/> sprites.</summary>
        public static int Skip(int bankCount) => bankCount > GlyphCount ? bankCount - GlyphCount : 0;

        /// <summary>The file-name suffix of <paramref name="charset"/> (<c>we</c>, <c>ee</c>, <c>ru</c>; files are matched in any case).</summary>
        public static string Suffix(FrontEndCharset charset) =>
            charset == FrontEndCharset.EastEuropean ? "ee" : charset == FrontEndCharset.Cyrillic ? "ru" : "we";

        /// <summary>
        /// The character glyph <paramref name="index"/> draws in <paramref name="charset"/>, or <c>'\0'</c> when it stands for
        /// a control byte (0x7F, 0x80 … 0x9F in Latin-1) or a byte its code page leaves undefined.
        /// </summary>
        public static char CharOf(int index, FrontEndCharset charset)
        {
            if ((uint)index >= GlyphCount)
            {
                return '\0';
            }

            char b = (char)(FirstByte + index);
            if (b == 0x7f)
            {
                return '\0';
            }

            int codePage = charset == FrontEndCharset.EastEuropean ? LegacyCodePages.CentralEuropean
                : charset == FrontEndCharset.Cyrillic ? LegacyCodePages.Cyrillic : 0;
            if (codePage == 0)
            {
                return b >= 0x80 && b < 0xa0 ? '\0' : b;
            }

            char c = LegacyCodePages.Map(b, codePage);
            return c == '�' ? '\0' : c;
        }
    }
}
