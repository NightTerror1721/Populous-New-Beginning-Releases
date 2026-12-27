using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// How far a drum tower sees: for a garrison building with occupants, the tower sight of its last occupant's type
    /// (<c>towerSightCells</c>, <c>*_DT_RADIUS</c>: brave 5, warrior 8, preacher 5, spy 10, firewarrior 8, shaman 5) + that ×
    /// the tower's ground height / 2048 (the original loops over the occupants and keeps the last one's value). 0 when it is
    /// empty, not a garrison or not finished. For the map's reveal (fog of war) and the spies' unmasking (F11.10).
    /// </summary>
    public static class TowerSight
    {
        /// <summary>The height that adds one whole tower sight to the radius.</summary>
        public const int HeightPerSight = 2048;

        /// <summary>The sight radius of <paramref name="building"/>, cells.</summary>
        public static int RadiusCells(World world, EntityId building)
        {
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building))
            {
                return 0;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            if (data.Phase != BuildingPhase.Active || !world.Definitions.Building(data.Definition).Has(BuildingRoles.Garrison))
            {
                return 0;
            }

            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
            if (occupants.Length == 0 || !world.Entities.Units.IsAlive(occupants[occupants.Length - 1]))
            {
                return 0;
            }

            int sight = world.Definitions.Unit(world.Entities.Units.Get(occupants[occupants.Length - 1]).Definition).Combat.TowerSightCells;
            int height = Math.Max(0, new TerrainSampler(world.Map).HeightAt(data.Transform.Position));
            return sight + (int)((long)sight * height / HeightPerSight);
        }

        /// <summary>The sight radius of the building in pool slot <paramref name="slot"/>, cells (read-only, for the views).</summary>
        public static int RadiusOf(IWorldView world, int slot, TerrainSampler sampler)
        {
            EntityPoolView<BuildingData> buildings = world.Entities.Buildings;
            if (!buildings.IsAliveSlot(slot))
            {
                return 0;
            }

            ref readonly BuildingData data = ref buildings.Read(slot);
            if (data.Phase != BuildingPhase.Active || !world.Definitions.Building(data.Definition).Has(BuildingRoles.Garrison))
            {
                return 0;
            }

            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(slot, RosterKind.Occupants);
            if (occupants.Length == 0 || !world.Entities.Units.TryRead(occupants[occupants.Length - 1], out int occupant))
            {
                return 0;
            }

            int sight = world.Definitions.Unit(world.Entities.Units.Read(occupant).Definition).Combat.TowerSightCells;
            int height = Math.Max(0, sampler.HeightAt(data.Transform.Position));
            return sight + (int)((long)sight * height / HeightPerSight);
        }
    }
}
