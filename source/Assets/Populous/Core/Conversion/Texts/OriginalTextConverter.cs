using System.Text;

namespace Populous.Conversion.Texts
{
    /// <summary>
    /// Turns an original string (<c>lang*.dat</c>) into our text format (plan F13.2): the game font's mouse glyphs
    /// <c>{}</c> (left button) and <c>|}</c> (right) become TMP sprite tags (<c>MouseGlyphs</c> of the UI), and the printf
    /// arguments <c>%s %d %i %u</c> become indexed placeholders <c>{0} {1}…</c> in order (<c>%%</c> becomes <c>%</c>, a literal brace is doubled; a space flag is not taken, so "100% sure" stays text), filled
    /// by the UI's <c>TextFormatter</c> without allocating. Pure.
    /// </summary>
    public static class OriginalTextConverter
    {
        /// <summary>What the left button's glyph becomes (the UI's <c>MouseGlyphs.LeftTag</c>).</summary>
        public const string LeftButtonTag = "<sprite name=\"mouse-left\">";

        /// <summary>What the right button's glyph becomes (the UI's <c>MouseGlyphs.RightTag</c>).</summary>
        public const string RightButtonTag = "<sprite name=\"mouse-right\">";

        /// <summary>The converted text of <paramref name="original"/>.</summary>
        public static string Convert(string original)
        {
            if (string.IsNullOrEmpty(original))
            {
                return string.Empty;
            }

            var text = new StringBuilder(original.Length + 16);
            int argument = 0;
            for (int i = 0; i < original.Length; i++)
            {
                char c = original[i];
                char next = i + 1 < original.Length ? original[i + 1] : '\0';
                if (c == '{' && next == '}')
                {
                    text.Append(LeftButtonTag);
                    i++;
                }
                else if (c == '|' && next == '}')
                {
                    text.Append(RightButtonTag);
                    i++;
                }
                else if (c == '%' && next == '%')
                {
                    text.Append('%');
                    i++;
                }
                else if (c == '%' && IsArgument(original, i + 1, out int length))
                {
                    text.Append('{').Append(argument++).Append('}');
                    i += length;
                }
                else if (c == '{' || c == '}')
                {
                    text.Append(c).Append(c); // a literal brace, escaped for TextFormatter
                }
                else
                {
                    text.Append(c);
                }
            }

            return text.ToString();
        }

        // %[-+0#]*[0-9]*[l|h]?[sdiuc]: returns the length after the '%'.
        private static bool IsArgument(string s, int start, out int length)
        {
            int i = start;
            while (i < s.Length && "-+0#".IndexOf(s[i]) >= 0)
            {
                i++;
            }

            while (i < s.Length && char.IsDigit(s[i]))
            {
                i++;
            }

            if (i < s.Length && (s[i] == 'l' || s[i] == 'h'))
            {
                i++;
            }

            if (i < s.Length && "sdiuc".IndexOf(s[i]) >= 0)
            {
                length = i - start + 1;
                return true;
            }

            length = 0;
            return false;
        }
    }
}
