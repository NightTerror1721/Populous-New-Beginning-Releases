using System.Collections.Generic;

namespace Populous.UI.Text
{
    /// <summary>Where <see cref="LocalizedTextSource"/> reads whole tables from (Unity Localization in the game, a dictionary in tests).</summary>
    public interface ITextTables
    {
        /// <summary>The language codes with tables.</summary>
        IReadOnlyList<string> Languages { get; }

        /// <summary>Copies every entry of <paramref name="table"/> in <paramref name="language"/> into <paramref name="into"/>.</summary>
        void Load(string table, string language, IDictionary<string, string> into);
    }
}
