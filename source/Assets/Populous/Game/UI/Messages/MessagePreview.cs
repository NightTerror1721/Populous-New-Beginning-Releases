using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Populous.UI.Messages
{
    /// <summary>
    /// The hover tooltip's extra lines (plan F13.11.7b, E6): the first line of a message's text, cut to a few visible
    /// characters, and its age. Pure: the result is still rich-text source (the tooltip view formats it).
    /// </summary>
    public static class MessagePreview
    {
        /// <summary>Visible characters kept of the first line.</summary>
        public const int MaxChars = 48;

        /// <summary>Under this many seconds the age reads "just now".</summary>
        public const int NowSeconds = 10;

        private const string Ellipsis = "…";

        /// <summary>
        /// The first line of <paramref name="raw"/> with its <c>&lt;var&gt;</c> tags replaced by <paramref name="args"/> (as
        /// plain text), cut after <paramref name="max"/> visible characters (never inside a tag) with "…"; empty when none.
        /// </summary>
        public static string FirstLine(string raw, IReadOnlyList<string> args, int max = MaxChars)
        {
            if (string.IsNullOrEmpty(raw) || max <= 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(Math.Min(raw.Length, max * 2) + 8);
            int visible = 0;
            int i = 0;
            while (i < raw.Length)
            {
                char ch = raw[i];
                if (ch == '\n' || ch == '\r')
                {
                    break;
                }

                if (ch == '<')
                {
                    int end = raw.IndexOf('>', i + 1);
                    int next = raw.IndexOf('<', i + 1);
                    if (end > i && (next < 0 || next > end))
                    {
                        string tag = raw.Substring(i + 1, end - i - 1);
                        if (TryVar(tag, args, out string arg))
                        {
                            if (!AppendPlain(sb, arg, ref visible, max))
                            {
                                return Cut(sb);
                            }
                        }
                        else
                        {
                            sb.Append(raw, i, end - i + 1); // a tag: no width
                        }

                        i = end + 1;
                        continue;
                    }
                }

                if (visible >= max)
                {
                    return Cut(sb);
                }

                sb.Append(ch);
                visible++;
                i++;
            }

            return sb.ToString().Trim();
        }

        /// <summary>
        /// <paramref name="seconds"/> as one of three texts: <paramref name="now"/> under <see cref="NowSeconds"/>, else
        /// <paramref name="secondsFormat"/> or (from a minute) <paramref name="minutesFormat"/> with the number as {0}.
        /// </summary>
        public static string Age(int seconds, string now, string secondsFormat, string minutesFormat)
        {
            if (seconds < NowSeconds)
            {
                return now ?? string.Empty;
            }

            string format = seconds < 60 ? secondsFormat : minutesFormat;
            int value = seconds < 60 ? seconds : seconds / 60;
            return string.IsNullOrEmpty(format) || format.IndexOf("{0}", StringComparison.Ordinal) < 0
                ? (format ?? string.Empty)
                : string.Format(CultureInfo.CurrentCulture, format, value);
        }

        private static string Cut(StringBuilder sb) => sb.ToString().TrimEnd() + Ellipsis;

        // An argument is data: its '<' are escaped, never markup.
        private static bool AppendPlain(StringBuilder sb, string arg, ref int visible, int max)
        {
            if (string.IsNullOrEmpty(arg))
            {
                return true;
            }

            int room = max - visible;
            bool fits = arg.Length <= room;
            string kept = fits ? arg : arg.Substring(0, Math.Max(0, room));
            visible += kept.Length;
            Populous.UI.Text.RichText.AppendPlain(sb, kept); // every '<' escaped: no markup can come in
            return fits;
        }

        private static bool TryVar(string tag, IReadOnlyList<string> args, out string value)
        {
            value = null;
            if (args == null || !tag.StartsWith("var=", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return Populous.UI.Text.RichText.TryArg(args, tag.Substring(4).Trim('"'), out value);
        }
    }
}
