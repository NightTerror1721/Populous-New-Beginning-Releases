using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Huts: occupants, growth and upgrade: <c>economy.huts</c>. Times in the building's turns. Used from F9.9; every value is
    /// data so mods change it.
    /// </summary>
    public sealed class HutRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "occupyEveryTurns", "occupyIdleTurns", "sprogEveryTurns", "sprogPerOccupant", "upgradeEveryTurns", "upgradePerOccupant",
            "upgradeFetchFromPercent", "upgradeFetchEveryTurns", "baseHousing", "enterReach", "queueJoinReach", "queueStep", "queueSlotReach", "queueMoveUpTurns", "doorBusyQueueTurns", "doorBusyLeaveTurns",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public HutRules(IReadOnlyList<int> values)
            : base("economy.huts", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static HutRules Original { get; } = new HutRules(new[] { 16, 16, 4, 2, 16, 8, 75, 128, 6, 111, 1336, 128, 12, 2, 16, 12 });

        /// <summary>Turns between auto-occupy checks.</summary>
        public int OccupyEveryTurns => Value(0);

        /// <summary>A brave idle this long at the door goes in.</summary>
        public int OccupyIdleTurns => Value(1);

        /// <summary>Turns between growth steps.</summary>
        public int SprogEveryTurns => Value(2);

        /// <summary>Growth points per step and occupant (plus one).</summary>
        public int SprogPerOccupant => Value(3);

        /// <summary>Turns between upgrade steps.</summary>
        public int UpgradeEveryTurns => Value(4);

        /// <summary>Upgrade progress per step and occupant.</summary>
        public int UpgradePerOccupant => Value(5);

        /// <summary>From this share of the upgrade an occupant fetches the next level's wood.</summary>
        public int UpgradeFetchFromPercent => Value(6);

        /// <summary>Turns between those fetch checks.</summary>
        public int UpgradeFetchEveryTurns => Value(7);

        /// <summary>
        /// Room every tribe has on top of its huts (in the original: cap = min(200, 6 + Σ huts); the 1.5 keeps the 6).
        /// </summary>
        public int BaseHousing => Value(8);

        /// <summary>
        /// How near the door, and then the spawn point, counts as there for one going in (world units per axis; in the
        /// original: 0x6f).
        /// </summary>
        public int EnterReach => Value(9);

        /// <summary>
        /// How near the door (world units per axis) one walking in joins a door queue that is there or a full room (in the
        /// original: 0x538). See <c>DoorQueue</c>.
        /// </summary>
        public int QueueJoinReach => Value(10);

        /// <summary>World units between two door-queue slots along the building's outline (in the original: 0x80).</summary>
        public int QueueStep => Value(11);

        /// <summary>How near its slot (world units per axis) a waiter stands still and faces the one ahead (in the original:
        /// 0xc).</summary>
        public int QueueSlotReach => Value(12);

        /// <summary>
        /// Turns a waiter waits, once the one ahead has stepped up, before it steps up too, so a queue moves up one person
        /// after the other.
        /// </summary>
        public int QueueMoveUpTurns => Value(13);

        /// <summary>The door stays busy this many turns after the queue's head goes in.</summary>
        public int DoorBusyQueueTurns => Value(14);

        /// <summary>The door stays busy this many turns after someone comes out (in the original: 0xc).</summary>
        public int DoorBusyLeaveTurns => Value(15);
    }
}
