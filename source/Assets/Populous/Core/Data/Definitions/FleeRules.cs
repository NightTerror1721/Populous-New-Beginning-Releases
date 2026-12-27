using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// People running away in a panic (the original person state 26): <c>behaviour.flee</c>. Blasts that knock people over,
    /// burning buildings and the insect plague send people this way.
    /// </summary>
    public sealed class FleeRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "turns", "speed" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public FleeRules(IReadOnlyList<int> values)
            : base("behaviour.flee", KeyNames, values)
        {
        }

        /// <summary>The original's: 64 turns along a random heading at speed 110.</summary>
        public static FleeRules Original { get; } = new FleeRules(new[] { 64, 110 });

        /// <summary>Turns spent running before standing again.</summary>
        public int Turns => Value(0);

        /// <summary>Running speed (world units per turn, like a unit's speed).</summary>
        public int Speed => Value(1);
    }
}
