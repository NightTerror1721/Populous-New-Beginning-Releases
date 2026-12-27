using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Every key is optional in the file; a missing one keeps the original's value.
    /// </summary>
    public sealed class SpyRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "disguiseTurns", "sameCellEveryTurns", "towerEveryTurns", "burnEveryTurns", "burnReachUnits", "setFireTurns",
            "sabotageReachUnits", "lookTurns", "lookEveryTurns", "lookAngle", "backTurns", "backAngle", "waitTurns", "sparkUnits",
            "nearCells", "sabotageSpotPercent",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public SpyRules(IReadOnlyList<int> values)
            : base("behaviour.spy", KeyNames, values)
        {
            if (SameCellEveryTurns < 1 || TowerEveryTurns < 1 || BurnEveryTurns < 1 || LookEveryTurns < 1)
            {
                throw new System.ArgumentException("behaviour.spy: sameCellEveryTurns, towerEveryTurns, burnEveryTurns and lookEveryTurns ≥ 1");
            }

            if (DisguiseTurns > 255 || SabotageSpotPercent > 100)
            {
                throw new System.ArgumentException("behaviour.spy: disguiseTurns ≤ 255, sabotageSpotPercent ≤ 100");
            }
        }

        /// <summary>The original's numbers.</summary>
        public static SpyRules Original { get; } = new SpyRules(new[]
        {
            63, 4, 16, 2, 111, 26, 11, 10, 4, 341, 8, 1024, 24, 80, 1, 0,
        });

        /// <summary>Turns before a new disguise shows (<c>SPY_DISGUISE_DELAY</c> 63; the original caps it at 63).</summary>
        public int DisguiseTurns => Value(0);

        /// <summary>Every this many of its turns a spy unmasks the other tribes' spies on its cell (in the original:
        /// 4).</summary>
        public int SameCellEveryTurns => Value(1);

        /// <summary>Every this many of its turns a disguised spy may be caught by a drum tower (in the original: 16).</summary>
        public int TowerEveryTurns => Value(2);

        /// <summary>A burn order checks its reach every this many turns (in the original: 2).</summary>
        public int BurnEveryTurns => Value(3);

        /// <summary>The spy sets fire once this close to the target on both axes (0x6f = 111 world units).</summary>
        public int BurnReachUnits => Value(4);

        /// <summary>Turns of the fire-setting clip (anim 0x65 <c>SPY_SET_FIRE</c>, clip <c>set-fire</c>: (12 + 1) frames × 2 turns).</summary>
        public int SetFireTurns => Value(5);

        /// <summary>The saboteur stops this close to the building's side point (11 world units).</summary>
        public int SabotageReachUnits => Value(6);

        /// <summary>Turns it looks around before setting the fire (10).</summary>
        public int LookTurns => Value(7);

        /// <summary>It turns its head every this many turns while looking around (4).</summary>
        public int LookEveryTurns => Value(8);

        /// <summary>How far it turns each way from the building's spawn point, of 2,048 (0x155 = 341).</summary>
        public int LookAngle => Value(9);

        /// <summary>Turns it backs off after the spark (8).</summary>
        public int BackTurns => Value(10);

        /// <summary>Heading it backs off with, from facing the building, of 2,048 (0x400: away).</summary>
        public int BackAngle => Value(11);

        /// <summary>Turns it waits by the burning building before the order ends (24).</summary>
        public int WaitTurns => Value(12);

        /// <summary>The spark starts this far from the spy toward the building's spawn point (0x50 = 80 world units).</summary>
        public int SparkUnits => Value(13);

        /// <summary>
        /// While looking around and setting the fire, a person of the tribe it imitates within this many cells unmasks it (in
        /// the original: 1, the 3 × 3 cells; 0 = never).
        /// </summary>
        public int NearCells => Value(14);

        /// <summary>
        /// Chance in 100 that a saboteur is found out when the fire is set, whatever its tribe (human spies only; every tribe
        /// now plays by the same rules). 0 = never.
        /// </summary>
        public int SabotageSpotPercent => Value(15);
    }
}
