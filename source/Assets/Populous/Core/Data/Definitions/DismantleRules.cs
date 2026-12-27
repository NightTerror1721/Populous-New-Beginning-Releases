using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Times in the brave's own turns, distances in world units per axis. The work point's radius is the building definition's
    /// work radius and the load the unit definition's wood carry (WOOD_BRAVE).
    /// </summary>
    public sealed class DismantleRules : IntRuleSet
    {
        /// <summary>Key names, in order.</summary>
        public static readonly string[] KeyNames = { "workTurns", "workRandom", "doorReach", "spawnReach", "pointReach" };

        /// <summary>Rules from values in <see cref="KeyNames"/> order.</summary>
        public DismantleRules(IReadOnlyList<int> values)
            : base("economy.dismantle", KeyNames, values)
        {
        }

        /// <summary>The original's numbers (in the original: 0x20 + (rand &amp; 0x1f), 0x6f, 0x237, 0x6f).</summary>
        public static DismantleRules Original { get; } = new DismantleRules(new[] { 32, 32, 111, 567, 111 });

        /// <summary>Least turns of one work spell at the building (sub-state 3: 0x20).</summary>
        public int WorkTurns => Value(0);

        /// <summary>Random extra work turns, 0 … this − 1 (sub-state 3: rand &amp; 0x1f).</summary>
        public int WorkRandom => Value(1);

        /// <summary>How near the door counts as there, where the carried wood is dropped (sub-state 1: 0x6f).</summary>
        public int DoorReach => Value(2);

        /// <summary>How near the building's spawn point the straight walk in ends (sub-state 2: 0x237).</summary>
        public int SpawnReach => Value(3);

        /// <summary>How near the work point counts as there (sub-state 5: 0x6f).</summary>
        public int PointReach => Value(4);
    }
}
