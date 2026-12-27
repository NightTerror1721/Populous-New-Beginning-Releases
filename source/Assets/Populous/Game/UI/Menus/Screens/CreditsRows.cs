using Populous.Data.Ui;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The credits' lines as rows for a <see cref="WidgetKind.Roll"/> (bound as <c>credits</c>): columns <c>style</c>
    /// (<c>heading</c>, <c>subheading</c>, <c>section</c>, <c>role</c>, <c>name</c>, <c>blank</c>), <c>key</c>, <c>text</c> and
    /// <c>count</c>.
    /// </summary>
    public sealed class CreditsRows : IMenuRows
    {
        /// <summary>The binding the credits screen's roll reads.</summary>
        public const string Binding = "credits";

        private static readonly string[] Counts = { "0", "1", "2", "3", "4", "5", "6", "7", "8" };

        private Credits _credits = Credits.Empty;

        /// <summary>The lines shown (replaced when a mod adds its own).</summary>
        public Credits Credits
        {
            get => _credits;
            set
            {
                _credits = value ?? Credits.Empty;
                Version++;
            }
        }

        /// <inheritdoc/>
        public int Count => _credits.Lines.Count;

        /// <inheritdoc/>
        public int Version { get; private set; }

        /// <inheritdoc/>
        public string Cell(int row, string column)
        {
            if ((uint)row >= (uint)_credits.Lines.Count)
            {
                return null;
            }

            CreditsLine line = _credits.Lines[row];
            switch (column)
            {
                case "style":
                    return CreditsSerializer.NameOf(line.Style);
                case "key":
                    return line.Key;
                case "text":
                    return line.Text;
                case "count":
                    return line.Style != CreditsLineStyle.Blank ? null
                        : line.Count < Counts.Length ? Counts[line.Count] : line.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                default:
                    return null;
            }
        }

        /// <summary>The style named <paramref name="name"/> (a row's <c>style</c> cell); false when unknown.</summary>
        public static bool TryStyle(string name, out CreditsLineStyle style) => CreditsSerializer.TryStyle(name, out style);
    }
}
