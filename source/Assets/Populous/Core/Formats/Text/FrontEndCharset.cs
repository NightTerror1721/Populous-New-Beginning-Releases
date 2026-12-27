namespace Populous.Formats.Text
{
    /// <summary>
    /// The character set of an original front-end sprite font (<c>data/fenew/*{we,ee,ru}.spr</c>): glyph <c>k</c> stands for
    /// byte <c>0x20 + k</c> of Latin-1 (Western), code page 1250 (East European) or 1251 (Cyrillic).
    /// </summary>
    public enum FrontEndCharset
    {
        /// <summary>Western (<c>we</c>): Latin-1.</summary>
        Western = 0,

        /// <summary>East European (<c>ee</c>): code page 1250.</summary>
        EastEuropean = 1,

        /// <summary>Cyrillic (<c>ru</c>): code page 1251.</summary>
        Cyrillic = 2,
    }
}
