using System;

namespace Populous.Simulation.Matches
{
    /// <summary>
    /// Choices made with the match (not game rules, not player settings): every machine of the match and every replay
    /// use the same values, so they are written in the replay header (plan F6, D24). Immutable.
    /// </summary>
    public sealed class MatchOptions
    {
        /// <summary>Options.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative box limit.</exception>
        public MatchOptions(int? selectionBoxMaxSideUnits = null)
        {
            if (selectionBoxMaxSideUnits < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(selectionBoxMaxSideUnits), selectionBoxMaxSideUnits, "0 (no limit) or more");
            }

            SelectionBoxMaxSideUnits = selectionBoxMaxSideUnits;
        }

        /// <summary>The game's rules for everything.</summary>
        public static MatchOptions Default { get; } = new MatchOptions();

        /// <summary>Longest side of a selection box in world units, replacing the rule's; 0 = no limit; null = the rule's.</summary>
        public int? SelectionBoxMaxSideUnits { get; }
    }
}
