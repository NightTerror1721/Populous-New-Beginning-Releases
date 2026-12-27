using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Conversion.Pack;
using Populous.Conversion.Pack.Steps;
using Populous.Conversion.Texts;
using Populous.UI.Text;

namespace Populous.App.Original
{
    /// <summary>
    /// Our tables, and the original's strings from a pack. Its languages are the ones the copy has: a clean GOG copy is only in
    /// English.
    /// </summary>
    internal sealed class PackTextTables : ITextTables
    {
        private readonly ITextTables _shipped;
        private readonly PackFamilyReader _family;
        private readonly List<string> _languages = new List<string>();

        /// <summary>The tables of <paramref name="shipped"/> with the original's from <paramref name="family"/>.</summary>
        public PackTextTables(ITextTables shipped, PackFamilyReader family)
        {
            _shipped = shipped ?? throw new ArgumentNullException(nameof(shipped));
            _family = family;
            foreach (string code in shipped.Languages)
            {
                if (family.Contains(TextsStep.KeyOf(code), PackEntryKind.Data))
                {
                    _languages.Add(code);
                }
            }
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> Languages => _languages;

        /// <inheritdoc/>
        public void Load(string table, string language, IDictionary<string, string> into)
        {
            if (table != TextKey.OriginalTable)
            {
                _shipped.Load(table, language, into);
                return;
            }

            string key = TextsStep.KeyOf(language);
            if (!_family.Contains(key, PackEntryKind.Data))
            {
                return;
            }

            IReadOnlyList<string> strings = TextListSerializer.FromBytes(_family.Data(key));
            for (int id = 0; id < strings.Count; id++)
            {
                into[OriginalText.Prefix + id.ToString(CultureInfo.InvariantCulture)] = strings[id];
            }
        }
    }
}
