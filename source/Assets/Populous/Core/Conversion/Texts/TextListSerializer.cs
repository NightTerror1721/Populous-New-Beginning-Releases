using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Conversion.Texts
{
    /// <summary>A list of strings as bytes: one bare BinJson2 array.</summary>
    public static class TextListSerializer
    {
        /// <summary>Writes the strings.</summary>
        public static byte[] ToBytes(IReadOnlyList<string> strings)
        {
            using (var writer = new BJWriter())
            {
                writer.BeginArray(strings.Count);
                for (int i = 0; i < strings.Count; i++)
                {
                    writer.Write(strings[i]);
                }

                writer.EndArray();
                return writer.ToArray();
            }
        }

        /// <summary>Reads what <see cref="ToBytes"/> wrote.</summary>
        /// <exception cref="ContentFormatException">It did not write this.</exception>
        public static IReadOnlyList<string> FromBytes(byte[] bytes)
        {
            try
            {
                BJArray array = new BJReader(bytes, ContentLimits.For(ContentTrust.Official)).ReadValue().AsArray();
                var strings = new string[array.Count];
                for (int i = 0; i < strings.Length; i++)
                {
                    strings[i] = array[i].AsString();
                }

                return strings;
            }
            catch (Exception e) when (e is BJFormatException || e is InvalidOperationException)
            {
                throw new ContentFormatException(string.Empty, "not a list of texts: " + e.Message, e);
            }
        }
    }
}
