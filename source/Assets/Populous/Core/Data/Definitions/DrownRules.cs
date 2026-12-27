using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// <c>behaviour.drown</c>: people in the sea. A grounded person off the land starts to drown: each turn it drifts
    /// <see cref="Drift"/> units (on a coast cell along its shore direction, in open water against its heading), comes out if
    /// the drift takes it on land, else sinks <see cref="SinkRate"/>; at <see cref="Depth"/> below sea level it dies. The
    /// people types' <c>DrownRate</c> / <c>DrownAlt</c> are −16 / −256 for every type.
    /// </summary>
    public sealed class DrownRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "drift", "sinkRate", "depth" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public DrownRules(IReadOnlyList<int> values)
            : base("behaviour.drown", KeyNames, values)
        {
        }

        /// <summary>The original's: 0x28 a turn, −16 a turn down to −256.</summary>
        public static DrownRules Original { get; } = new DrownRules(new[] { 0x28, 16, 256 });

        /// <summary>World units a drowning person drifts a turn.</summary>
        public int Drift => Value(0);

        /// <summary>Height units a drowning person sinks a turn.</summary>
        public int SinkRate => Value(1);

        /// <summary>Height below sea level at which it dies.</summary>
        public int Depth => Value(2);
    }
}
