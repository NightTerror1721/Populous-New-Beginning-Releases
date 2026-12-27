using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Worshippers around the shaman: <c>behaviour.worship</c>.
    /// </summary>
    public sealed class WorshipRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "everyTurns", "perCheck", "cells", "prayTurns", "keepWithinUnits", "refaceEveryTurns" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public WorshipRules(IReadOnlyList<int> values)
            : base("behaviour.worship", KeyNames, values)
        {
        }

        /// <summary>The original's: every 8 of her turns, 1 follower in her 3 × 3 cells, 32 turns, renewed within 2,360 u, re-face every 4.</summary>
        public static WorshipRules Original { get; } = new WorshipRules(new[] { 8, 1, 1, 32, 2360, 4 });

        /// <summary>Her turns between draws (a power of two).</summary>
        public int EveryTurns => Value(0);

        /// <summary>Followers who start praying per draw.</summary>
        public int PerCheck => Value(1);

        /// <summary>Cells around hers (1 = 3 × 3).</summary>
        public int Cells => Value(2);

        /// <summary>Turns of one prayer.</summary>
        public int PrayTurns => Value(3);

        /// <summary>The prayer goes on while she is this close on each axis (world units).</summary>
        public int KeepWithinUnits => Value(4);

        /// <summary>Turns between re-facing her (a power of two).</summary>
        public int RefaceEveryTurns => Value(5);
    }
}
