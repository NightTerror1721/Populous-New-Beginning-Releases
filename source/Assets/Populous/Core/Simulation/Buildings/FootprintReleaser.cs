using System;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Stamps a new building's footprint and clears a released one's (plan F9.4); empties its roster both times (F9.7); holds a
    /// <see cref="Populous.Data.Definitions.BuildingRoles.LevelGround"/> building's ground level while it stands.
    /// </summary>
    internal sealed class FootprintReleaser : IBuildingReleaseListener
    {
        private readonly FootprintMap _footprints;
        private readonly EntityRegistry _entities;
        private readonly BuildingRosters _rosters;

        internal FootprintReleaser(FootprintMap footprints, EntityRegistry entities, BuildingRosters rosters)
        {
            _rosters = rosters ?? throw new ArgumentNullException(nameof(rosters));
            _footprints = footprints ?? throw new ArgumentNullException(nameof(footprints));
            _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        }

        /// <inheritdoc />
        public void OnBuildingCreated(int slot, in BuildingData building)
        {
            _rosters.Clear(slot);
            _footprints.Stamp(slot, building.Owner, _footprints.AnchorOf(building.Transform.Position), FootprintMap.CellsOf(_entities.Definitions, building),
                building.Phase != BuildingPhase.Plan);
            if (HoldsGround(in building))
            {
                _footprints.PinGround(_footprints.AnchorOf(building.Transform.Position), FootprintMap.CellsOf(_entities.Definitions, building), true,
                    building.Transform.Altitude);
            }
        }

        /// <inheritdoc />
        public void OnBuildingReleasing(int slot, in BuildingData building)
        {
            _rosters.Clear(slot);
            _footprints.Clear(slot, _footprints.AnchorOf(building.Transform.Position), FootprintMap.CellsOf(_entities.Definitions, building));
            if (HoldsGround(in building))
            {
                _footprints.PinGround(_footprints.AnchorOf(building.Transform.Position), FootprintMap.CellsOf(_entities.Definitions, building), false);
            }
        }

        private bool HoldsGround(in BuildingData building) =>
            building.Phase != BuildingPhase.Plan && _entities.Definitions.Building(building.Definition).Has(Populous.Data.Definitions.BuildingRoles.LevelGround);
    }
}
