using System;
using System.Collections.Generic;

namespace Populous.UI.Text
{
    /// <summary>
    /// <see cref="ITextSource"/> over <see cref="ITextTables"/> (plan F13.2, D9): a table is read whole the first time one of
    /// its keys is asked for in a language and kept, so lookups are dictionary reads with no allocation; a language switch
    /// drops the cache, moves <see cref="Version"/> and raises <see cref="LanguageChanged"/>.
    /// </summary>
    public sealed class LocalizedTextSource : ITextSource
    {
        /// <summary>The language used when the asked one has no tables.</summary>
        public const string Fallback = "en";

        private readonly ITextTables _tables;
        private readonly Dictionary<string, Dictionary<string, string>> _loaded = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        /// <summary>A source over <paramref name="tables"/> in <paramref name="language"/> (or <see cref="Fallback"/>).</summary>
        public LocalizedTextSource(ITextTables tables, string language)
        {
            _tables = tables ?? throw new ArgumentNullException(nameof(tables));
            Language = Has(language) ? language : Fallback;
        }

        /// <inheritdoc/>
        public string Language { get; private set; }

        /// <inheritdoc/>
        public int Version { get; private set; }

        /// <inheritdoc/>
        public event Action LanguageChanged;

        /// <inheritdoc/>
        public string Get(TextKey key)
        {
            if (key.IsEmpty)
            {
                return string.Empty;
            }

            string table = key.Table ?? TextKey.UiTable;
            if (!_loaded.TryGetValue(table, out Dictionary<string, string> entries))
            {
                entries = new Dictionary<string, string>(StringComparer.Ordinal);
                _tables.Load(table, Language, entries);
                _loaded[table] = entries;
            }

            return entries.TryGetValue(key.Entry, out string text) ? text : key.Entry;
        }

        /// <inheritdoc/>
        public bool SetLanguage(string language)
        {
            if (!Has(language))
            {
                return false;
            }

            if (string.Equals(language, Language, StringComparison.Ordinal))
            {
                return true;
            }

            Language = language;
            _loaded.Clear();
            Version++;
            LanguageChanged?.Invoke();
            return true;
        }

        private bool Has(string language)
        {
            if (language == null)
            {
                return false;
            }

            IReadOnlyList<string> languages = _tables.Languages;
            for (int i = 0; i < languages.Count; i++)
            {
                if (string.Equals(languages[i], language, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
