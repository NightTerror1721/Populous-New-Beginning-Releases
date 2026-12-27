using System;
using System.Collections.Generic;
using Populous.Data.Levels;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// The spells a level's triggers can give (any owner, permanent and one-shot alike). Ours: a <c>spell-permanent</c> or
    /// <c>spell-charges</c> reward of any trigger action, directly or in a <c>give-rewards</c> list.
    /// </summary>
    public static class SpellDiscoveries
    {
        /// <summary>The reward piece that makes a spell available.</summary>
        public const string PermanentPiece = "spell-permanent";

        /// <summary>The reward piece that gives bonus charges.</summary>
        public const string ChargesPiece = "spell-charges";

        private const string SpellKey = "spell";

        /// <summary>Sets <paramref name="into"/>[s] for every spell s the <paramref name="triggers"/> can give (index by <paramref name="book"/>).</summary>
        public static void Mark(IReadOnlyList<LevelTrigger> triggers, SpellBook book, Span<bool> into)
        {
            if (book == null)
            {
                throw new ArgumentNullException(nameof(book));
            }

            Populous.Simulation.Triggers.RewardDiscoveries.Mark(triggers, PermanentPiece, ChargesPiece, SpellKey, book.IndexOf, into);
        }
    }
}
