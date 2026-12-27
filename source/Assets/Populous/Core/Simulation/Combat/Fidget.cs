using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// A standing person's idle fidget: one of its three cheer clips, <see cref="UnitCombat.FidgetTurns"/> long. The fight's
    /// waiter rolls it 1 in 8 per turn, a fight's watcher 1 in 32; the caller rolls the chance and the row. No allocation.
    /// </summary>
    public static class Fidget
    {
        /// <summary>Rows to pick from (rand % 3).</summary>
        public const int Rows = 3;

        /// <summary>Starts fidget <paramref name="row"/> on <paramref name="unit"/>; its turns, 0 when the type has none (the shaman).</summary>
        public static int Start(World world, EntityId unit, int row, long tick)
        {
            ref UnitData u = ref world.Entities.Units.Get(unit);
            int turns = world.Definitions.Unit(u.Definition).Combat.FidgetTurns(row);
            if (turns > 0)
            {
                UnitPoses.Set(ref u, (UnitPose)((int)UnitPose.FidgetA + row), tick);
            }

            return turns;
        }
    }
}
