using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Idle braves going to build by themselves (<c>behaviour.autoBuild</c>): a brave that has waited <see cref="IdleTurns"/>
    /// turns with no order goes to a site of its tribe within <see cref="RangeCells"/> cells that has room for a builder; with
    /// none it looks again every <see cref="RecheckTurns"/> turns. The original's computer players looked 48 cells away: every
    /// tribe plays by its human's rules. Every key is optional in the file; a missing one keeps the original's value.
    /// </summary>
    public sealed class AutoBuildRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "idleTurns", "recheckTurns", "rangeCells" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public AutoBuildRules(IReadOnlyList<int> values)
            : base("behaviour.autoBuild", KeyNames, values)
        {
            if (IdleTurns < 1 || RecheckTurns < 1)
            {
                throw new System.ArgumentException("behaviour.autoBuild: idleTurns and recheckTurns ≥ 1");
            }
        }

        public static AutoBuildRules Original { get; } = new AutoBuildRules(new[] { 256, 128, 16 });

        /// <summary>Turns the brave must have waited.</summary>
        public int IdleTurns => Value(0);

        /// <summary>Turns between looks once it has waited (the counter goes back to 0x80).</summary>
        public int RecheckTurns => Value(1);

        /// <summary>How far a site may be, in whole cells; 0 = braves never go by themselves.</summary>
        public int RangeCells => Value(2);

        /// <summary>False when the definitions switch the rule off (<see cref="RangeCells"/> 0; the original's game flag 4).</summary>
        public bool IsEnabled => RangeCells > 0;
    }
}
