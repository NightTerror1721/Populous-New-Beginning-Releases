using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.guard</c> section: the guard area, the ring the guards walk on (it turns and breathes) and how long a
    /// post marker lasts unvisited.
    /// </summary>
    public sealed class GuardRules : IntRuleSet
    {
        /// <summary>Key names, in order.</summary>
        public static readonly string[] KeyNames = { "areaCells", "ringMax", "ringMin", "ringStep", "ringTurn", "ringHold", "markerTurns" };

        /// <summary>Rules from values in <see cref="KeyNames"/> order.</summary>
        public GuardRules(IReadOnlyList<int> values)
            : base("economy.guard", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static GuardRules Original { get; } = new GuardRules(new[] { 6, 608, 152, 57, 45, 6, 3000 });

        /// <summary>Side of the guarded area in cells (where F11 looks for intruders).</summary>
        public int AreaCells => Value(0);

        /// <summary>Ring radius at full, world units.</summary>
        public int RingMax => Value(1);

        /// <summary>Smallest ring radius, world units.</summary>
        public int RingMin => Value(2);

        /// <summary>Radius change per update, world units.</summary>
        public int RingStep => Value(3);

        /// <summary>Ring turn per update, in 2,048ths of a turn.</summary>
        public int RingTurn => Value(4);

        /// <summary>Updates the ring holds at full radius.</summary>
        public int RingHold => Value(5);

        /// <summary>Turns a post marker lasts without a visit (view).</summary>
        public int MarkerTurns => Value(6);
    }
}
