using System;
using System.Collections.Generic;
using Populous.Formats.Text;

namespace Populous.Conversion.Texts
{
    /// <summary>
    /// The strings of a language as the original writes them, from the copy and from our own texts. A copy's own language comes
    /// first and ours only fills its gaps; for a language the copy lacks, ours over the English ones. A clean copy has only its
    /// own language: the other files are stubs of 3 bytes.
    /// </summary>
    public static class LanguageStrings
    {
        private const int StubBytes = 3;

        /// <summary>The strings of language <paramref name="index"/> (0 … 10, <see cref="OriginalLanguages"/>), or null when neither the copy nor we have it.</summary>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static IReadOnlyList<string> Read(IOriginalFiles files, int index, OwnTexts own = null)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            own ??= OwnTexts.None;
            IReadOnlyDictionary<int, string> ours = own.Of(OriginalLanguages.Codes[index]);
            IReadOnlyList<string> theirs = Copy(files, index);
            if (theirs != null)
            {
                return Filled(theirs, ours, replace: false);
            }

            if (ours.Count == 0 || index == 0)
            {
                return null;
            }

            IReadOnlyList<string> english = Read(files, 0, own);
            return english == null ? null : Filled(english, ours, replace: true);
        }

        private static IReadOnlyList<string> Copy(IOriginalFiles files, int index)
        {
            byte[] file = files.ReadOrNull("language/" + OriginalLanguages.FileName(index));
            if (file == null || file.Length <= StubBytes)
            {
                return null;
            }

            int codePage = LegacyCodePages.OfLanguageFile(index);
            var strings = new List<string>(LanguageFileReader.Read(file));
            for (int i = 0; i < strings.Count; i++)
            {
                strings[i] = LegacyCodePages.Fix(strings[i], codePage);
            }

            return strings;
        }

        private static IReadOnlyList<string> Filled(IReadOnlyList<string> strings, IReadOnlyDictionary<int, string> ours, bool replace)
        {
            if (ours.Count == 0)
            {
                return strings;
            }

            var filled = new List<string>(strings);
            foreach (KeyValuePair<int, string> text in ours)
            {
                while (filled.Count <= text.Key)
                {
                    filled.Add(string.Empty);
                }

                if (replace || filled[text.Key].Length == 0)
                {
                    filled[text.Key] = text.Value;
                }
            }

            return filled;
        }
    }
}
