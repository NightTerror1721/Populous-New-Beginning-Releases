using System.Collections.Generic;
using System.Threading;
using Populous.Conversion.Texts;
using Populous.Formats.Text;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>The strings of the languages the copy or the game has (<see cref="LanguageTextConverter"/>), one entry per language.</summary>
    public sealed class TextsStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Texts;

        /// <inheritdoc/>
        public int Weight => 2;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            for (int i = 0; i < OriginalLanguages.Codes.Length; i++)
            {
                IReadOnlyList<string> strings = LanguageTextConverter.Convert(sources.Files, i, sources.Supplement.Texts);
                if (strings != null)
                {
                    writer.Data(KeyOf(OriginalLanguages.Codes[i]), TextListSerializer.ToBytes(strings));
                }
                else
                {
                    sources.Note("no texts in " + OriginalLanguages.Codes[i]);
                }
            }
        }

        /// <summary>Key of the strings of language <paramref name="code"/> ("en").</summary>
        public static string KeyOf(string code) => "Texts/" + code;
    }
}
