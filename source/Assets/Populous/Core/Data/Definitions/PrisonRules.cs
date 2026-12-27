using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A shaman held in a prison and the prison's attackers (plan F11.12, <c>behaviour.prison</c>). Every key is optional in
    /// the file.
    /// </summary>
    public sealed class PrisonRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "idleTurns", "idleRandomTurns", "walkTurns", "walkRandomTurns", "walkUnits", "walkSpeedPercent", "paceUnits",
            "paceSpeedPercent", "reachUnits", "paceReachUnits", "exitReachUnits", "exitWaitTurns", "exitWorshippers",
            "attackedTurns", "attackUnits", "attackStepUnits",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public PrisonRules(IReadOnlyList<int> values)
            : base("behaviour.prison", KeyNames, values)
        {
            if (IdleTurns < 1 || WalkTurns < 1 || AttackStepUnits < 1 || AttackedTurns > 255)
            {
                throw new System.ArgumentException("behaviour.prison: idleTurns, walkTurns and attackStepUnits ≥ 1, attackedTurns ≤ 255");
            }
        }

        /// <summary>The original's numbers.</summary>
        public static PrisonRules Original { get; } = new PrisonRules(new[]
        {
            16, 32, 64, 128, 200, 25, 360, 162, 6, 11, 56, 32, 200, 6, 360, 32,
        });

        /// <summary>She stands still at least this many turns (sub 0 / 2: 16 + rand &amp; 0x1f).</summary>
        public int IdleTurns => Value(0);

        /// <summary>The random part of the still time (32).</summary>
        public int IdleRandomTurns => Value(1);

        /// <summary>She walks about at most this many turns at least (sub 1: 64 + rand &amp; 0x7f).</summary>
        public int WalkTurns => Value(2);

        /// <summary>The random part of the walk time (128).</summary>
        public int WalkRandomTurns => Value(3);

        /// <summary>Her walks end this far from the prison's centre.</summary>
        public int WalkUnits => Value(4);

        /// <summary>Her walking speed, percent of her own (sub 1: speed / 4).</summary>
        public int WalkSpeedPercent => Value(5);

        /// <summary>While the prison is attacked she paces to points this far from its centre.</summary>
        public int PaceUnits => Value(6);

        /// <summary>Her pacing speed, percent of her own (sub 3: speed × 13 / 8 ≈ 162).</summary>
        public int PaceSpeedPercent => Value(7);

        /// <summary>A walk point is reached this close on both axes.</summary>
        public int ReachUnits => Value(8);

        /// <summary>A pacing point is reached this close on both axes (0xb).</summary>
        public int PaceReachUnits => Value(9);

        /// <summary>Freed, the way out is reached this close on both axes (0x38 = 56).</summary>
        public int ExitReachUnits => Value(10);

        /// <summary>Freed and out, she waits this many turns before she is free (sub 5: 0x20).</summary>
        public int ExitWaitTurns => Value(11);

        /// <summary>Freed, she draws up to this many worshippers per check.</summary>
        public int ExitWorshippers => Value(12);

        /// <summary>A hit leaves a building "under attack" this many turns.</summary>
        public int AttackedTurns => Value(13);

        /// <summary>A prison's attackers stand this far from its centre.</summary>
        public int AttackUnits => Value(14);

        /// <summary>… stepped out by this much until off the building (32).</summary>
        public int AttackStepUnits => Value(15);
    }
}
