using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;

namespace Populous.Audio.Music
{
    /// <summary>
    /// The music's fight level of one world update: 2 when a fight has the tribe on a side, else 1 when one of its people runs
    /// the attack command, else 0. Pure.
    /// </summary>
    public static class FightLevel
    {
        /// <summary>The level for <paramref name="tribe"/>.</summary>
        public static int Of(IWorldView world, TribeId tribe)
        {
            if (world == null || tribe.IsNeutral)
            {
                return 0;
            }

            var fights = world.Fights;
            for (int f = 0; fights != null && f < fights.Capacity; f++)
            {
                if (fights.IsActive(f))
                {
                    ref readonly var fight = ref fights.Get(f);
                    if (fight.SideA == tribe || fight.SideB == tribe)
                    {
                        return 2;
                    }
                }
            }

            EntityPoolView<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot))
                {
                    ref readonly UnitData unit = ref units.Read(slot);
                    if (unit.Owner == tribe && unit.Activity.Kind == ActivityKinds.Attack)
                    {
                        return 1;
                    }
                }
            }

            return 0;
        }
    }
}
