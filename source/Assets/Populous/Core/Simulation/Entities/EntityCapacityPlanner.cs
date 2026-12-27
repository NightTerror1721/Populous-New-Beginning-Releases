using System;
using Populous.Core.Identity;
using Populous.Data.Levels;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// The capacities of a level's pools (plan F5, D2): (placements of the kind × <see cref="Headroom"/>, at least
    /// <see cref="MinimumInitial"/>) rounded up to whole pages; the ceiling is the id space. Room for the level's natural
    /// growth without a page added in the first minutes; never a gameplay limit.
    /// </summary>
    public static class EntityCapacityPlanner
    {
        /// <summary>Initial slots per placement of the kind.</summary>
        public const int Headroom = 2;

        /// <summary>Fewest initial slots of a pool (before rounding to a page).</summary>
        public const int MinimumInitial = 256;

        /// <summary>The capacities for <paramref name="level"/>, with pages of <paramref name="pageSize"/> slots.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="level"/> is null.</exception>
        public static EntityCapacities For(LevelDefinition level, int pageSize = EntityPoolSettings.DefaultPageSize)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            int units = 0;
            int buildings = 0;
            int scenery = 0;
            int vehicles = 0;
            int effects = 0;
            for (int i = 0; i < level.Placements.Count; i++)
            {
                switch (level.Placements[i].Kind)
                {
                    case EntityKind.Unit:
                        units++;
                        break;
                    case EntityKind.Building:
                        buildings++;
                        break;
                    case EntityKind.Scenery:
                        scenery++;
                        break;
                    case EntityKind.Vehicle:
                        vehicles++;
                        break;
                    case EntityKind.Effect:
                        effects++;
                        break;
                }
            }

            return new EntityCapacities(Settings(units, pageSize), Settings(buildings, pageSize), Settings(scenery, pageSize),
                new EntityPoolSettings(Math.Max(64, vehicles * Headroom), EntityPoolSettings.IdSpace, pageSize), Settings(effects, pageSize));
        }

        private static EntityPoolSettings Settings(int placements, int pageSize) =>
            new EntityPoolSettings(Math.Max(MinimumInitial, placements * Headroom), EntityPoolSettings.IdSpace, pageSize);
    }
}
