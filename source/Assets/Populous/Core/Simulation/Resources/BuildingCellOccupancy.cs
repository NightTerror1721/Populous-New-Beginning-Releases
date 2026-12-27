using System;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Cell occupancy from the footprint map: a building's body or margin, or a reincarnation site area.
    /// </summary>
    public sealed class BuildingCellOccupancy : ICellOccupancy
    {
        private readonly FootprintMap _footprints;

        /// <summary>Occupancy over <paramref name="footprints"/>.</summary>
        public BuildingCellOccupancy(FootprintMap footprints)
        {
            _footprints = footprints ?? throw new ArgumentNullException(nameof(footprints));
        }

        /// <inheritdoc />
        public bool IsOccupied(CellCoord cell)
        {
            ref readonly FootprintCellState state = ref _footprints[cell];
            return state.Building != 0 || state.Margins != 0 || !state.SiteOwner.IsNeutral;
        }
    }
}
