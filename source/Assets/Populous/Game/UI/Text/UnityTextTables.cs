using System.Collections.Generic;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Populous.UI.Text
{
    /// <summary>
    /// <see cref="ITextTables"/> over Unity Localization (plan F13.2, D9): the locales of the project's
    /// <c>LocalizationSettings</c> (made by <c>Populous &gt; Import &gt; Original texts</c>) and their string tables, read
    /// whole and synchronously when a table is first needed in a language (a frame's hitch at a language switch, none after).
    /// </summary>
    public sealed class UnityTextTables : ITextTables
    {
        private readonly List<string> _languages = new List<string>();

        /// <summary>Reads the available locales (waits for the localization system to start).</summary>
        public UnityTextTables()
        {
            if (LocalizationSettings.Instance == null)
            {
                return;
            }

            LocalizationSettings.InitializationOperation.WaitForCompletion();
            foreach (Locale locale in LocalizationSettings.AvailableLocales.Locales)
            {
                _languages.Add(locale.Identifier.Code);
            }
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> Languages => _languages;

        /// <inheritdoc/>
        public void Load(string table, string language, IDictionary<string, string> into)
        {
            Locale locale = LocalizationSettings.AvailableLocales.GetLocale(language);
            if (locale == null)
            {
                return;
            }

            StringTable strings = LocalizationSettings.StringDatabase.GetTableAsync(table, locale).WaitForCompletion();
            if (strings == null)
            {
                return;
            }

            foreach (KeyValuePair<long, StringTableEntry> pair in strings)
            {
                StringTableEntry entry = pair.Value;
                if (entry != null && entry.Key != null)
                {
                    into[entry.Key] = entry.Value ?? string.Empty;
                }
            }
        }
    }
}
