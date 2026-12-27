using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// The credits screen's lines, top to bottom (<c>Content/Ui/credits.json</c>): our own block, then the original's
    /// <c>data/credits.txt</c> (roles are its language texts 1071 + n). A mod appends its own block with <see cref="Append"/>.
    /// </summary>
    public sealed class Credits
    {
        private readonly List<CreditsLine> _lines;

        /// <summary>Credits of <paramref name="lines"/>, in order.</summary>
        public Credits(IEnumerable<CreditsLine> lines)
        {
            _lines = lines != null ? new List<CreditsLine>(lines) : new List<CreditsLine>();
        }

        /// <summary>No lines.</summary>
        public static Credits Empty => new Credits(null);

        /// <summary>The lines in order.</summary>
        public IReadOnlyList<CreditsLine> Lines => _lines;

        /// <summary>These lines followed by <paramref name="more"/>'s (a mod's or a campaign's credits).</summary>
        public Credits Append(Credits more)
        {
            var lines = new List<CreditsLine>(_lines);
            if (more != null)
            {
                lines.AddRange(more._lines);
            }

            return new Credits(lines);
        }
    }
}
