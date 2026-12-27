using System;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// How fast a hut grows a new brave: every growth update the counter gains <c>sprogPerOccupant</c> × (occupants + 1); a
    /// brave appears when it reaches the hut's growth time scaled by the tribe's population band.
    /// </summary>
    public static class HutGrowth
    {
        /// <summary>Counter gain per growth update.</summary>
        public static int Step(int perOccupant, int occupants) => perOccupant * (occupants + 1);

        /// <summary>
        /// The counter value that grows a brave: <paramref name="sprogTurns"/> × the band's 8.8 fraction / 256 (in the
        /// original: the file's percent becomes percent × 256 / 100, truncated, when constant.dat loads).
        /// <paramref name="people"/> is the growth count.
        /// </summary>
        public static int Threshold(int sprogTurns, int people, GrowthBands bands) =>
            (int)((long)sprogTurns * Fraction256(bands.PercentFor(people)) / 256);

        /// <summary>
        /// The counter a finished building starts with (on entering state 2, built or upgraded): its threshold less
        /// <see cref="BuildingDefinition.SprogStartShort"/> for the growing kinds, else 0.
        /// </summary>
        public static int StartCounter(BuildingDefinition definition, int people, GrowthBands bands) =>
            definition.SprogTurns <= 0 || definition.SprogStartShort <= 0
                ? 0
                : Math.Max(0, Threshold(definition.SprogTurns, people, bands) - definition.SprogStartShort);

        /// <summary>
        /// Level buildings are created finished: each one starts its counter with the head start. Run once the tribes are
        /// counted.
        /// </summary>
        public static void StartLevelBuildings(World world)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            GrowthBands bands = world.Definitions.Source.Economy.GrowthBands;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref BuildingData building = ref buildings.AtSlot(slot);
                if (building.Phase == BuildingPhase.Active)
                {
                    building.SprogCounter = StartCounter(world.Definitions.Building(building.Definition).Definition,
                        world.Tribes[building.Owner].GrowthPeople, bands);
                }
            }
        }

        /// <summary>A file percent as the original's 8.8 fraction: percent × 256 / 100, truncated.</summary>
        public static int Fraction256(int percent) => (int)((long)percent * 256 / 100);
    }
}
