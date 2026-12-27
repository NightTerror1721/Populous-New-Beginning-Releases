using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Converted people going home (<c>behaviour.homecoming</c>): a person converted by a preacher, the Convert spell or a site
    /// wave that has waited <see cref="IdleTurns"/> turns walks, once, to the door of its tribe's nearest guard tower, else to
    /// its reincarnation site, when that point is at least <see cref="FarCells"/> cells away. Every key is optional in the
    /// file; a missing one keeps the original's value.
    /// </summary>
    public sealed class HomecomingRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "idleTurns", "farCells" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public HomecomingRules(IReadOnlyList<int> values)
            : base("behaviour.homecoming", KeyNames, values)
        {
            if (IdleTurns < 1)
            {
                throw new System.ArgumentException("behaviour.homecoming: idleTurns ≥ 1");
            }
        }

        public static HomecomingRules Original { get; } = new HomecomingRules(new[] { 256, 16 });

        /// <summary>Turns the person must have waited.</summary>
        public int IdleTurns => Value(0);

        /// <summary>It walks only when the point is this many cells away or more.</summary>
        public int FarCells => Value(1);
    }
}
