using System.Collections.Generic;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>A front-end font family: a glyph sheet per charset (the first one's fallbacks follow it) and its text roles.</summary>
    public sealed class FrontEndFont
    {
        internal FrontEndFont(string family, IReadOnlyList<GlyphSheet> sheets, IReadOnlyList<ColourRamp> roles)
        {
            Family = family;
            Sheets = sheets;
            Roles = roles;
        }

        /// <summary>"FrontEnd" or "Tooltip".</summary>
        public string Family { get; }

        /// <summary>Western, East European and Cyrillic.</summary>
        public IReadOnlyList<GlyphSheet> Sheets { get; }

        /// <summary>The colours of its text roles.</summary>
        public IReadOnlyList<ColourRamp> Roles { get; }
    }
}
