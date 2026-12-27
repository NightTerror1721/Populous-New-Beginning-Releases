using System;
using System.Collections.Generic;
using Populous.Formats.Binary;

namespace Populous.Formats.Constants
{
    /// <summary>
    /// Parser of <c>constant.dat</c>: decodes it when it carries the "@~" marker, then reads one
    /// <c>P3CONST_NAME = integer</c> per line. Text after <c>#</c> is a comment, blank lines are skipped, and any other
    /// line is an error (so a format change is noticed, not silently ignored). A name written twice is kept twice
    /// (<see cref="OriginalConstantSet.DuplicateNames"/>), the first value winning as in the game.
    /// </summary>
    public static class ConstantsReader
    {
        /// <summary>The prefix every constant name carries in the file.</summary>
        public const string Prefix = "P3CONST_";

        /// <summary>Decodes (if needed) and parses the file.</summary>
        /// <exception cref="OriginalFormatException">A line is not a constant or a value is not an integer.
        /// The offset of the exception is the byte offset of the line in the file (the 2-byte marker of an encoded file included); the message names the 1-based line.</exception>
        public static OriginalConstantSet Read(ReadOnlySpan<byte> file, string sourceName)
        {
            byte[] plain = ConstantsCipher.Decode(file);
            string text = LittleEndianReader.Latin1(plain);
            var constants = new List<OriginalConstant>(256);

            int lineNumber = 0;
            int start = 0;
            while (start <= text.Length)
            {
                int end = text.IndexOf('\n', start);
                if (end < 0)
                {
                    end = text.Length;
                }

                lineNumber++;
                int lineStart = start;
                string line = text.Substring(start, end - start);
                start = end + 1;

                int comment = line.IndexOf('#');
                if (comment >= 0)
                {
                    line = line.Substring(0, comment);
                }

                line = line.Trim();   // also drops '\r', tabs and the spaces left by the marker
                if (line.Length == 0)
                {
                    continue;
                }

                if (!line.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    throw LineError(sourceName, lineStart, lineNumber, "expected a line \"" + Prefix + "NAME = value\", got \"" + line + "\"");
                }

                int equals = line.IndexOf('=');
                if (equals < 0)
                {
                    throw LineError(sourceName, lineStart, lineNumber, "missing '=' in \"" + line + "\"");
                }

                string name = line.Substring(Prefix.Length, equals - Prefix.Length).Trim();
                if (name.Length == 0)
                {
                    throw LineError(sourceName, lineStart, lineNumber, "empty constant name");
                }

                if (!TryParseInt(line.Substring(equals + 1).Trim(), out int value))
                {
                    throw LineError(sourceName, lineStart, lineNumber, "value of " + name + " is not an integer: \"" + line.Substring(equals + 1).Trim() + "\"");
                }

                constants.Add(new OriginalConstant(name, value, lineNumber));
            }

            return new OriginalConstantSet(constants);
        }

        /// <summary>Parses an optionally signed decimal integer with no culture rules; rejects anything else and overflow.</summary>
        internal static bool TryParseInt(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            int i = 0;
            bool negative = false;
            if (text[0] == '-' || text[0] == '+')
            {
                negative = text[0] == '-';
                i = 1;
            }

            if (i == text.Length)
            {
                return false;
            }

            long accumulator = 0;
            for (; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9')
                {
                    return false;
                }

                accumulator = (accumulator * 10) + (c - '0');
                if (accumulator > (long)int.MaxValue + 1)
                {
                    return false;
                }
            }

            if (negative)
            {
                accumulator = -accumulator;
            }

            if (accumulator > int.MaxValue || accumulator < int.MinValue)
            {
                return false;
            }

            value = (int)accumulator;
            return true;
        }

        private static OriginalFormatException LineError(string sourceName, int lineStart, int line, string message) =>
            new OriginalFormatException(sourceName, lineStart, "line " + line + ": " + message);
    }
}
