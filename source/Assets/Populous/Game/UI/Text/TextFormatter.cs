using System;

namespace Populous.UI.Text
{
    /// <summary>
    /// Fills a text's indexed placeholders <c>{0}</c>, <c>{1}</c>… with whole numbers (or texts) into a char buffer (plan F13.2): no
    /// string and no boxing, so a counter like "Total Followers (12 of 40)" updates every frame for free (TMP
    /// <c>SetText(char[], int, int)</c>). <c>{{</c> and <c>}}</c> are single braces; a placeholder without an argument is left
    /// out. Writes at most the buffer's length.
    /// </summary>
    public static class TextFormatter
    {
        /// <summary>Writes <paramref name="template"/> with <paramref name="args"/> into <paramref name="into"/>; returns the length.</summary>
        public static int Format(string template, ReadOnlySpan<int> args, Span<char> into) =>
            Format(template, args, ReadOnlySpan<string>.Empty, into);

        /// <summary>As the int form, with text arguments (the original's <c>%s</c>: names, already localised).</summary>
        public static int Format(string template, ReadOnlySpan<string> args, Span<char> into) =>
            Format(template, ReadOnlySpan<int>.Empty, args, into);

        private static int Format(string template, ReadOnlySpan<int> numbers, ReadOnlySpan<string> texts, Span<char> into)
        {
            int n = 0;
            if (template == null)
            {
                return 0;
            }

            for (int i = 0; i < template.Length && n < into.Length; i++)
            {
                char c = template[i];
                if ((c == '{' || c == '}') && i + 1 < template.Length && template[i + 1] == c)
                {
                    into[n++] = c;
                    i++;
                    continue;
                }

                if (c == '{')
                {
                    int close = template.IndexOf('}', i + 1);
                    if (close > i + 1 && int.TryParse(template.AsSpan(i + 1, close - i - 1), out int index))
                    {
                        if ((uint)index < (uint)numbers.Length)
                        {
                            n += WriteInt(numbers[index], into.Slice(n));
                        }
                        else if ((uint)index < (uint)texts.Length && texts[index] != null)
                        {
                            int count = Math.Min(texts[index].Length, into.Length - n);
                            texts[index].AsSpan(0, count).CopyTo(into.Slice(n));
                            n += count;
                        }

                        i = close;
                        continue;
                    }
                }

                into[n++] = c;
            }

            return n;
        }

        private static int WriteInt(int value, Span<char> into)
        {
            Span<char> digits = stackalloc char[11];
            int count = 0;
            long v = value;
            bool negative = v < 0;
            if (negative)
            {
                v = -v;
            }

            do
            {
                digits[count++] = (char)('0' + (int)(v % 10));
                v /= 10;
            }
            while (v != 0);

            int n = 0;
            if (negative && n < into.Length)
            {
                into[n++] = '-';
            }

            while (count > 0 && n < into.Length)
            {
                into[n++] = digits[--count];
            }

            return n;
        }
    }
}
