using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The generic wander (BASE_WANDER): <c>behaviour.wander</c>.
    /// </summary>
    public sealed class WanderRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "legTurns", "legRandomTurns", "anchorCells", "anchorCheckTurns" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public WanderRules(IReadOnlyList<int> values)
            : base("behaviour.wander", KeyNames, values)
        {
        }

        /// <summary>The original's: legs of 32 + rand 64 turns; back to the anchor beyond 9 cells, checked every 8 turns.</summary>
        public static WanderRules Original { get; } = new WanderRules(new[] { 32, 64, 9, 8 });

        /// <summary>Shortest leg (turns).</summary>
        public int LegTurns => Value(0);

        /// <summary>Random extra turns of a leg.</summary>
        public int LegRandomTurns => Value(1);

        /// <summary>Farthest from the anchor before walking back (cells).</summary>
        public int AnchorCells => Value(2);

        /// <summary>Turns between anchor checks (a power of two).</summary>
        public int AnchorCheckTurns => Value(3);
    }
}
