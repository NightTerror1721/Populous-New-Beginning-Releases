using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// People ordered to a point they cannot reach on foot (<c>behaviour.navFailed</c>; the original
    /// <c>S_PERSON_NAVIGATION_FAILED</c> 33): they stand where they are (arms up; the shaman still) and every
    /// <see cref="EveryTurns"/> turns their counter grows by <see cref="CounterStep"/> until it reaches
    /// <see cref="CounterLimit"/>; from then on each such turn takes <see cref="Damage"/> health until they die, unless a new
    /// order or a changed land frees them. Every key is optional in the file; a missing one keeps the original's value.
    /// </summary>
    public sealed class NavFailedRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "everyTurns", "counterStep", "counterLimit", "damage", "stallTurns" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public NavFailedRules(IReadOnlyList<int> values)
            : base("behaviour.navFailed", KeyNames, values)
        {
            if (EveryTurns < 1)
            {
                throw new System.ArgumentException("behaviour.navFailed: everyTurns ≥ 1");
            }

            if (StallTurns < 0 || StallTurns > ushort.MaxValue)
            {
                throw new System.ArgumentException("behaviour.navFailed: stallTurns 0–65535");
            }
        }

        /// <summary>
        /// <see cref="StallTurns"/> is ours (480 turns: 40 s).
        /// </summary>
        public static NavFailedRules Original { get; } = new NavFailedRules(new[] { 8, 7, 352, 56, 480 });

        /// <summary>Turns between two counter steps (or two hurts).</summary>
        public int EveryTurns => Value(0);

        /// <summary>What the counter grows by each step.</summary>
        public int CounterStep => Value(1);

        /// <summary>The counter's value from which it hurts.</summary>
        public int CounterLimit => Value(2);

        /// <summary>Health taken each step once the counter is full (0 = never hurts).</summary>
        public int Damage => Value(3);

        /// <summary>
        /// Turns a tribe person may keep trying to get somewhere (a walking activity, its point more than two cells away, not
        /// in a waiting slot) without leaving its cell before it stands lost like an order it cannot reach (0 = never; ours: no
        /// unit stays stuck for ever, whatever it was doing).
        /// </summary>
        public int StallTurns => Value(4);
    }
}
