using System;

namespace Populous.UI.Text
{
    /// <summary>
    /// The texts the UI shows, in the chosen language (plan F13.2): a lookup by key, cached per language so a view reads its
    /// strings without allocating; views keep the string and read it again when <see cref="Version"/> moves (or on
    /// <see cref="LanguageChanged"/>), which is how a language switch updates every text live.
    /// </summary>
    public interface ITextSource
    {
        /// <summary>The language code in use (<c>en</c>, <c>es</c>, <c>ja</c>…).</summary>
        string Language { get; }

        /// <summary>Grows on every language switch.</summary>
        int Version { get; }

        /// <summary>Raised after a language switch.</summary>
        event Action LanguageChanged;

        /// <summary>The text of <paramref name="key"/>, or its entry name when the table has none.</summary>
        string Get(TextKey key);

        /// <summary>Switches to <paramref name="language"/>; false when it is not available (nothing changes).</summary>
        bool SetLanguage(string language);
    }
}
