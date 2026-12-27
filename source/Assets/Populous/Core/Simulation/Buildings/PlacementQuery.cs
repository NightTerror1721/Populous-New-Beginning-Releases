using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>A plan to check (plan F9.5): which building, for which tribe, on which cell, at which quarter turn.</summary>
    public readonly struct PlacementQuery
    {
        /// <summary>A query.</summary>
        public PlacementQuery(DefinitionIndex building, TribeId tribe, CellCoord anchor, int quarter)
        {
            Building = building;
            Tribe = tribe;
            Anchor = anchor;
            Quarter = quarter & 3;
        }

        /// <summary>The building definition.</summary>
        public readonly DefinitionIndex Building;

        /// <summary>The tribe placing it.</summary>
        public readonly TribeId Tribe;

        /// <summary>The cell the building would stand on.</summary>
        public readonly CellCoord Anchor;

        /// <summary>Quarter turns, 0 … 3.</summary>
        public readonly int Quarter;
    }
}
