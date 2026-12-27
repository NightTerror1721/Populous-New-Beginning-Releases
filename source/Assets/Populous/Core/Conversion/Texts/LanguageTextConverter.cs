using System.Collections.Generic;

namespace Populous.Conversion.Texts
{
    /// <summary>The strings of a language (<see cref="LanguageStrings"/>) in our text format (<see cref="OriginalTextConverter"/>), by the original's string number.</summary>
    public static class LanguageTextConverter
    {
        /// <summary>The strings of language <paramref name="index"/>, or null when neither the copy nor <paramref name="own"/> has it.</summary>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static IReadOnlyList<string> Convert(IOriginalFiles files, int index, OwnTexts own = null)
        {
            IReadOnlyList<string> raw = LanguageStrings.Read(files, index, own);
            if (raw == null)
            {
                return null;
            }

            var strings = new List<string>(raw.Count);
            foreach (string s in raw)
            {
                strings.Add(OriginalTextConverter.Convert(s));
            }

            return strings;
        }
    }
}
