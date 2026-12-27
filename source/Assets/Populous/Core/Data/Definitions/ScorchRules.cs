using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.scorch</c> section: scorched land under a destroyed building and its smoke.
    /// </summary>
    public sealed class ScorchRules : IntRuleSet
    {
        /// <summary>Key names, in order.</summary>
        public static readonly string[] KeyNames = { "value", "fadeStep", "clearBelow", "holdTurns", "everyTurns", "maxRegions", "smokeTurns", "smokeExtraTurns" };

        /// <summary>Rules from values in <see cref="KeyNames"/> order.</summary>
        public ScorchRules(IReadOnlyList<int> values)
            : base("economy.scorch", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static ScorchRules Original { get; } = new ScorchRules(new[] { 127, 2, 93, 6000, 16, 100, 6000, 256 });

        /// <summary>Value a scorched cell starts with (BUILDING_BURN_TIME).</summary>
        public int Value => Value(0);

        /// <summary>Value lost per fade step.</summary>
        public int FadeStep => Value(1);

        /// <summary>Below this the destroyed-land flag clears.</summary>
        public int ClearBelow => Value(2);

        /// <summary>Turns before the fading starts.</summary>
        public int HoldTurns => Value(3);

        /// <summary>Turns between two updates of the queue.</summary>
        public int EveryTurns => Value(4);

        /// <summary>Scorched regions kept at once (full: the oldest is cleared).</summary>
        public int MaxRegions => Value(5);

        /// <summary>Turns the damaged-building smoke lasts (view).</summary>
        public int SmokeTurns => Value(6);

        /// <summary>Random extra turns of that smoke (view).</summary>
        public int SmokeExtraTurns => Value(7);
    }
}
