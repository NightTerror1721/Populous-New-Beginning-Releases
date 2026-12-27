using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The scatter order (plan F11.11, <c>behaviour.scatter</c>): the selected people walk along a random heading, then take up
    /// their orders again. Every key is optional in the file.
    /// </summary>
    public sealed class ScatterRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "turns" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public ScatterRules(IReadOnlyList<int> values)
            : base("behaviour.scatter", KeyNames, values)
        {
            if (Turns < 1)
            {
                throw new System.ArgumentException("behaviour.scatter: turns ≥ 1");
            }
        }

        /// <summary>The original's: 12 turns.</summary>
        public static ScatterRules Original { get; } = new ScatterRules(new[] { 12 });

        /// <summary>Turns spent walking away.</summary>
        public int Turns => Value(0);
    }
}
