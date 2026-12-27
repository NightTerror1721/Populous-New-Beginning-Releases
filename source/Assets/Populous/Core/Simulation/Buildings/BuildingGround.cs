using System;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The terrain-change hook of buildings (plan F9.11, D23): every refreshed region marks the buildings with a body cell in
    /// it <see cref="BuildingData.Uneven"/> (checked and settled by <c>buildings.ground</c>) and those cells
    /// <see cref="FootprintCellState.GroundChanged"/>, then passes the region on to navigation. As the original's notifier (in
    /// the original: every thing on the square gets TF 4, building cells 0x20000), a building being built counts as much as a
    /// finished one; a plan (a shape thing in the original) and a collapsing building do not.
    /// </summary>
    public sealed class BuildingGround : ITerrainChangeSink
    {
        private readonly World _world;
        private readonly ITerrainChangeSink _next;

        /// <summary>The hook for <paramref name="world"/>, forwarding to <paramref name="next"/> (navigation; may be null).</summary>
        public BuildingGround(World world, ITerrainChangeSink next)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _next = next;
        }

        /// <inheritdoc />
        public void OnTerrainRefreshed(CellRegion cells, CellBlockSet changedBlocks)
        {
            MarkUneven(cells);
            _next?.OnTerrainRefreshed(cells, changedBlocks);
        }

        /// <summary>Marks every built or building building with a body cell in <paramref name="region"/> (grown by one cell: corner points).</summary>
        public void MarkUneven(in CellRegion region)
        {
            MapMetrics metrics = _world.Map.Metrics;
            CellRegion cells = region.Expand(1, metrics);
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            for (int i = 0; i < cells.Count; i++)
            {
                CellCoord cell = cells.CellAt(i, metrics);
                if (_world.Footprints.TryGetBuilding(cell, out int slot) && buildings.IsAliveSlot(slot))
                {
                    ref BuildingData building = ref buildings.AtSlot(slot);
                    if (FollowsGround(building.Phase))
                    {
                        building.Uneven = true;
                        _world.Footprints.SetGroundChanged(cell, true);
                    }
                }
            }
        }

        /// <summary>
        /// True for a building whose ground is checked: under construction or active.
        /// </summary>
        public static bool FollowsGround(BuildingPhase phase) => phase == BuildingPhase.Construction || phase == BuildingPhase.Active;
    }
}
