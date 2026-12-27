using System;
using System.Collections.Generic;
using System.Text;
using Populous.Formats.Text;

namespace Populous.Conversion.Texts
{
    /// <summary>
    /// The hover tooltips of own buildings and people (<see cref="LanguageFileReader.Tooltips"/>) in English and Spanish as
    /// <c>id TAB text</c> lines in our text format, from the copy or from our own texts (<see cref="LanguageStrings"/>).
    /// </summary>
    public static class TooltipTextConverter
    {
        /// <summary>Folder of the texts.</summary>
        public const string Folder = "Resources/Ui/Text";

        private static readonly string[] Languages = { "en", "es" };

        /// <summary>The files (path → content) of the languages the copy or <paramref name="own"/> has.</summary>
        public static IReadOnlyDictionary<string, string> Convert(IOriginalFiles files, OwnTexts own = null)
        {
            var texts = new Dictionary<string, string>();
            foreach (string code in Languages)
            {
                IReadOnlyList<string> strings = LanguageStrings.Read(files, Array.IndexOf(OriginalLanguages.Codes, code), own);
                if (strings == null)
                {
                    continue;
                }

                var lines = new StringBuilder();
                foreach (KeyValuePair<string, int> pair in LanguageFileReader.Tooltips)
                {
                    if (pair.Value < strings.Count)
                    {
                        lines.Append(pair.Key).Append('\t').Append(TextOf(strings[pair.Value])).Append('\n');
                    }
                }

                if (lines.Length > 0)
                {
                    texts[Folder + "/tooltips-" + code + ".txt"] = lines.ToString();
                }
            }

            return texts;
        }

        // They take no arguments, so the converter's doubled literal braces go back to single ones.
        private static string TextOf(string original) =>
            OriginalTextConverter.Convert(original.Replace('\n', ' ')).Replace("{{", "{").Replace("}}", "}");
    }
}
