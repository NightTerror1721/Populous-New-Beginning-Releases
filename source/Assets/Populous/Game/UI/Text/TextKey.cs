using System;

namespace Populous.UI.Text
{
    /// <summary>A localized text by table and entry (plan F13.2, D9): <c>Original/orig.753</c>, <c>Ui/ui.panel.spells</c>.</summary>
    public readonly struct TextKey : IEquatable<TextKey>
    {
        /// <summary>The original game's texts (imported from <c>lang*.dat</c>, key <c>orig.&lt;id&gt;</c>).</summary>
        public const string OriginalTable = "Original";

        /// <summary>Our texts.</summary>
        public const string UiTable = "Ui";

        /// <summary>A key of <paramref name="entry"/> in <paramref name="table"/>.</summary>
        public TextKey(string table, string entry)
        {
            Table = table;
            Entry = entry;
        }

        /// <summary>The string table.</summary>
        public string Table { get; }

        /// <summary>The entry's key.</summary>
        public string Entry { get; }

        /// <summary>True for the default (no text).</summary>
        public bool IsEmpty => string.IsNullOrEmpty(Entry);

        /// <summary>A key of our own <see cref="UiTable"/>.</summary>
        public static TextKey Ui(string entry) => new TextKey(UiTable, entry);

        /// <inheritdoc/>
        public bool Equals(TextKey other) => string.Equals(Table, other.Table, StringComparison.Ordinal) && string.Equals(Entry, other.Entry, StringComparison.Ordinal);

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is TextKey other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            int table = Table != null ? StringComparer.Ordinal.GetHashCode(Table) : 0;
            int entry = Entry != null ? StringComparer.Ordinal.GetHashCode(Entry) : 0;
            return (table * 397) ^ entry;
        }

        /// <inheritdoc/>
        public override string ToString() => Table + "/" + Entry;
    }
}
