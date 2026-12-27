using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Populous.UI.Text
{
    /// <summary>
    /// Our rich-text tags → TMP rich text. A whitelist: TMP's own formatting tags pass through; ours (<c>c tribe tribename
    /// tribal icon key mouse var goto</c>) are replaced from an <see cref="IRichTextContext"/>; anything else, and an unknown
    /// name or value, stays as plain text (its <c>&lt;</c> escaped), so a stray "&lt;" in a text never breaks the layout.
    /// <c>&lt;noparse&gt;</c> runs are copied as they are. Pure; one builder reused, one string a call.
    /// </summary>
    public sealed class RichText
    {
        /// <summary>The escaped "&lt;" (TMP shows it as text).</summary>
        public const string EscapedAngle = "<noparse><</noparse>";

        /// <summary>The link id prefix of <c>&lt;goto=x,z&gt;</c>: <c>goto:x,z</c> (cells).</summary>
        public const string GotoLink = "goto:";

        private static readonly HashSet<string> TmpTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "b", "i", "u", "s", "size", "color", "alpha", "mark", "sprite", "link", "br", "sup", "sub", "uppercase", "lowercase",
            "smallcaps", "nobr", "voffset", "cspace", "line-height", "indent", "align", "margin", "font-weight", "allcaps",
            "font", "style", "gradient", "pos", "space", "mspace", "width", "rotate", "material", "page", "line-indent",
            "margin-left", "margin-right", "strikethrough", "underline",
        };

        private static readonly char[] NameEnd = { '=', ' ' };

        private readonly IRichTextContext _context;
        private readonly Func<string, bool> _sprites;
        private readonly StringBuilder _out = new StringBuilder(256);

        /// <summary>
        /// A formatter looking up in <paramref name="context"/> (null: our tags that need it stay as text); an icon is drawn only
        /// when <paramref name="sprites"/> makes its sprite available in the labels' sprite asset (null: every name is taken).
        /// </summary>
        public RichText(IRichTextContext context, Func<string, bool> sprites = null)
        {
            _context = context;
            _sprites = sprites;
        }

        /// <summary>
        /// The TMP text of <paramref name="source"/>; <c>&lt;var=N&gt;</c> takes <paramref name="args"/>[N], or the value of an
        /// argument written <c>name=value</c> for <c>&lt;var=name&gt;</c>.
        /// </summary>
        public string Format(string source, IReadOnlyList<string> args = null)
        {
            if (string.IsNullOrEmpty(source))
            {
                return string.Empty;
            }

            if (source.IndexOf('<') < 0)
            {
                return source;
            }

            _out.Clear();
            int i = 0;
            while (i < source.Length)
            {
                char ch = source[i];
                if (ch != '<')
                {
                    _out.Append(ch);
                    i++;
                    continue;
                }

                int end = source.IndexOf('>', i + 1);
                int nextOpen = source.IndexOf('<', i + 1);
                if (end < 0 || (nextOpen >= 0 && nextOpen < end))
                {
                    _out.Append(EscapedAngle); // no tag: a "<" of the text
                    i++;
                    continue;
                }

                string tag = source.Substring(i + 1, end - i - 1);
                if (string.Equals(tag, "noparse", StringComparison.OrdinalIgnoreCase))
                {
                    int close = source.IndexOf("</noparse>", end + 1, StringComparison.OrdinalIgnoreCase);
                    int stop = close < 0 ? source.Length : close + "</noparse>".Length;
                    _out.Append(source, i, stop - i);
                    if (close < 0)
                    {
                        _out.Append("</noparse>");
                    }

                    i = stop;
                    continue;
                }

                if (!Tag(tag, args))
                {
                    _out.Append(EscapedAngle).Append(tag).Append('>'); // unknown: shown as typed
                }

                i = end + 1;
            }

            return _out.ToString();
        }

        /// <summary>Appends <paramref name="text"/> as plain text (its "&lt;" escaped).</summary>
        public static void AppendPlain(StringBuilder into, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '<')
                {
                    into.Append(EscapedAngle);
                }
                else
                {
                    into.Append(text[i]);
                }
            }
        }

        /// <summary><paramref name="text"/> as plain text (its "&lt;" escaped).</summary>
        public static string Plain(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0)
            {
                return text ?? string.Empty;
            }

            var sb = new StringBuilder(text.Length + 32);
            AppendPlain(sb, text);
            return sb.ToString();
        }

        /// <summary>The TMP colour value of 0xRRGGBB (<c>#RRGGBB</c>).</summary>
        public static string Hex(uint rgb) => "#" + (rgb & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);

        /// <summary>Parses a <c>goto:x,z</c> link id into cells.</summary>
        public static bool TryGoto(string linkId, out int x, out int z)
        {
            x = z = 0;
            if (linkId == null || !linkId.StartsWith(GotoLink, StringComparison.Ordinal))
            {
                return false;
            }

            return TryPair(linkId.Substring(GotoLink.Length), out x, out z);
        }

        private bool Tag(string tag, IReadOnlyList<string> args)
        {
            bool closing = tag.Length > 0 && tag[0] == '/';
            string body = closing ? tag.Substring(1) : tag;
            int cut = body.IndexOfAny(NameEnd);
            string name = cut < 0 ? body : body.Substring(0, cut);
            string value = cut >= 0 && body[cut] == '=' ? Unquote(body.Substring(cut + 1)) : null;
            if (name.Length == 0)
            {
                return false;
            }

            if (TmpTags.Contains(name))
            {
                _out.Append('<').Append(tag).Append('>');
                return true;
            }

            switch (name.ToLowerInvariant())
            {
                case "c":
                    if (closing)
                    {
                        _out.Append("</color>");
                        return true;
                    }

                    if (value != null && _context != null && _context.TryColour(value, out uint rgb))
                    {
                        _out.Append("<color=").Append(Hex(rgb)).Append('>');
                        return true;
                    }

                    return false;
                case "tribe":
                    if (closing)
                    {
                        _out.Append("</color>");
                        return true;
                    }

                    if (TryInt(value, out int tribe) && _context != null && _context.TryTribeColour(tribe, out uint tribeRgb))
                    {
                        _out.Append("<color=").Append(Hex(tribeRgb)).Append('>');
                        return true;
                    }

                    return false;
                case "tribename":
                    if (closing || !TryInt(value, out int named) || _context == null)
                    {
                        return closing; // a stray closing tag is dropped
                    }

                    string tribeName = _context.TribeName(named);
                    if (tribeName == null)
                    {
                        return false;
                    }

                    AppendPlain(_out, tribeName);
                    return true;
                case "tribal":
                    if (closing || !TryInt(value, out int tribalOf) || _context == null)
                    {
                        return closing;
                    }

                    string tribal = _context.TribalName(tribalOf);
                    if (tribal == null)
                    {
                        return false;
                    }

                    AppendPlain(_out, tribal);
                    return true;
                case "icon":
                    return !closing && Icon(value);
                case "key":
                    if (closing || value == null || _context == null)
                    {
                        return closing;
                    }

                    string keys = _context.KeyText(value);
                    if (keys == null)
                    {
                        return false;
                    }

                    _out.Append("<b>[");
                    AppendPlain(_out, keys);
                    _out.Append("]</b>");
                    return true;
                case "mouse":
                    if (closing)
                    {
                        return true;
                    }

                    if (string.Equals(value, "left", StringComparison.OrdinalIgnoreCase))
                    {
                        _out.Append(MouseGlyphs.LeftTag);
                        return true;
                    }

                    if (string.Equals(value, "right", StringComparison.OrdinalIgnoreCase))
                    {
                        _out.Append(MouseGlyphs.RightTag);
                        return true;
                    }

                    return false;
                case "var":
                    if (closing)
                    {
                        return true;
                    }

                    if (TryArg(args, value, out string arg))
                    {
                        AppendPlain(_out, arg); // an argument is data: never markup
                        return true;
                    }

                    return false;
                case "goto":
                    if (closing)
                    {
                        _out.Append("</u></link>");
                        return true;
                    }

                    if (TryPair(value, out int x, out int z))
                    {
                        _out.Append("<link=\"").Append(GotoLink).Append(x.ToString(CultureInfo.InvariantCulture)).Append(',')
                            .Append(z.ToString(CultureInfo.InvariantCulture)).Append("\"><u>");
                        return true;
                    }

                    return false;
                default:
                    return false;
            }
        }

        private bool Icon(string value)
        {
            int colon = value != null ? value.IndexOf(':') : -1;
            if (colon <= 0 || colon == value.Length - 1 || _context == null)
            {
                return false;
            }

            string sprite = _context.IconSprite(value.Substring(0, colon).ToLowerInvariant(), value.Substring(colon + 1));
            if (string.IsNullOrEmpty(sprite) || sprite.IndexOf('"') >= 0 || (_sprites != null && !_sprites(sprite)))
            {
                return false;
            }

            _out.Append("<sprite name=\"").Append(sprite).Append("\">");
            return true;
        }

        /// <summary>args[N] for a number, else the value of an argument written <c>key=value</c>.</summary>
        internal static bool TryArg(IReadOnlyList<string> args, string key, out string value)
        {
            value = null;
            if (args == null || key == null)
            {
                return false;
            }

            if (TryInt(key, out int index))
            {
                if (index < 0 || index >= args.Count || args[index] == null)
                {
                    return false;
                }

                value = args[index];
                return true;
            }

            for (int i = 0; i < args.Count; i++)
            {
                string a = args[i];
                if (a != null && a.Length > key.Length && a[key.Length] == '=' && a.StartsWith(key, StringComparison.Ordinal))
                {
                    value = a.Substring(key.Length + 1);
                    return true;
                }
            }

            return false;
        }

        private static bool TryInt(string text, out int value) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

        private static bool TryPair(string text, out int x, out int z)
        {
            x = z = 0;
            int comma = text != null ? text.IndexOf(',') : -1;
            return comma > 0 && TryInt(text.Substring(0, comma).Trim(), out x) && TryInt(text.Substring(comma + 1).Trim(), out z);
        }

        private static string Unquote(string value)
        {
            value = value.Trim();
            return value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"' ? value.Substring(1, value.Length - 2) : value;
        }
    }
}
