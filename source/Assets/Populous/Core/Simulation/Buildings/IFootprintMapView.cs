using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>Which building covers each cell and the site areas, read only (what presentation, UI and the console see of <see cref="FootprintMap"/>).</summary>
    public interface IFootprintMapView
    {
        /// <inheritdoc cref="FootprintMap.Metrics"/>
        MapMetrics Metrics { get; }

        /// <inheritdoc cref="FootprintMap.Overlaps"/>
        int Overlaps { get; }

        /// <summary>The state of <paramref name="cell"/>.</summary>
        ref readonly FootprintCellState this[CellCoord cell] { get; }

        /// <inheritdoc cref="FootprintMap.TryGetBuilding"/>
        bool TryGetBuilding(CellCoord cell, out int buildingSlot);

        /// <inheritdoc cref="FootprintMap.AnchorOf"/>
        CellCoord AnchorOf(WorldCoord position);
    }
}
