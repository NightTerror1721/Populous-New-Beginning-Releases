using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// A cell is checked again whenever scenery comes to it or leaves it. Also holds the ground of a
    /// <see cref="SceneryRoles.LevelGround"/> scenery's cell level while it stands there (the worship sites:
    /// <see cref="Terrain.HeightLayer.PinCell"/>). No allocation.
    /// </summary>
    internal sealed class SceneryObstacles : ISceneryListener
    {
        private readonly FootprintMap _footprints;
        private readonly EntityRegistry _entities;
        private readonly Terrain.MapGrid _map;
        private readonly Terrain.HeightLayer _heights;

        internal SceneryObstacles(FootprintMap footprints, EntityRegistry entities, Terrain.MapGrid map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _heights = map.Heights;
            _footprints = footprints ?? throw new ArgumentNullException(nameof(footprints));
            _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        }

        /// <inheritdoc />
        public void OnSceneryCreated(int slot, in SceneryData scenery)
        {
            if (Blocks(scenery))
            {
                _footprints.SetObstacle(_entities.Metrics.CellOf(scenery.Transform.Position), true);
            }

            if (HoldsGround(scenery))
            {
                Hold(_entities.Metrics.CellOf(scenery.Transform.Position), scenery.Transform.Position);
            }
        }

        /// <inheritdoc />
        public void OnSceneryMoved(int slot, CellCoord from, CellCoord to)
        {
            if (Blocks(_entities.Scenery.AtSlot(slot)))
            {
                Refresh(from, -1);
                _footprints.SetObstacle(to, true);
            }

            if (HoldsGround(_entities.Scenery.AtSlot(slot)))
            {
                _heights.PinCell(from, false);
                Hold(to, _entities.Scenery.AtSlot(slot).Transform.Position);
            }
        }

        /// <inheritdoc />
        public void OnSceneryReleasing(int slot, in SceneryData scenery)
        {
            if (Blocks(scenery))
            {
                Refresh(_entities.Metrics.CellOf(scenery.Transform.Position), slot);
            }

            if (HoldsGround(scenery))
            {
                _heights.PinCell(_entities.Metrics.CellOf(scenery.Transform.Position), false);
            }
        }

        // Levels the cell to the ground at the scenery's place (Krampus: uneven ground under a site is levelled when it comes,
        // at level start too), then holds it there.
        private void Hold(CellCoord cell, Core.Spatial.WorldCoord at)
        {
            _heights.LevelCell(cell, new Terrain.TerrainSampler(_map).HeightAt(at));
            _heights.PinCell(cell, true);
        }

        private bool HoldsGround(in SceneryData scenery) => (_entities.Definitions.Scenery(scenery.Definition).Roles & SceneryRoles.LevelGround) != 0;

        private bool Blocks(in SceneryData scenery) => (_entities.Definitions.Scenery(scenery.Definition).Roles & SceneryRoles.BlocksWalking) != 0;

        // The flag from what stands on the cell now, leaving out the slot being released.
        private void Refresh(CellCoord cell, int skipSlot)
        {
            bool blocked = false;
            for (int slot = _entities.SceneryIndex.First(_entities.Metrics.CellIndex(cell)); slot >= 0 && !blocked; slot = _entities.SceneryIndex.Next(slot))
            {
                blocked = slot != skipSlot && Blocks(_entities.Scenery.AtSlot(slot));
            }

            _footprints.SetObstacle(cell, blocked);
        }
    }
}
