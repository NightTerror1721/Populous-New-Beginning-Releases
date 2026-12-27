using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The per-step check of each domain (plan F7.9). Land: the layer's node flags (no-access, steep, structure) and the
    /// original's land test at the point (<see cref="ShoreLand"/>). Sea: the sea layer's node usable (water and hull clearance;
    /// any water node on an approach leg). Air: never blocked. A mover standing where its domain cannot be (medium lost, D18)
    /// may take any step that leads to a node it can use, so it can always get out.
    /// </summary>
    public readonly struct MoveRules
    {
        private readonly NavLayers _layers;
        private readonly MapGrid _map;

        /// <summary>Rules over <paramref name="layers"/> and the ground of their map.</summary>
        public MoveRules(NavLayers layers, TerrainSampler ground)
        {
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _map = ground.Grid;
        }

        /// <summary>Whether a mover of <paramref name="domain"/> on layer <paramref name="layer"/> may step from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public MoveBlock Check(MovementDomain domain, int layer, bool approachLeg, WorldCoord from, WorldCoord to)
        {
            if (domain == MovementDomain.Air || layer < 0)
            {
                return MoveBlock.None;
            }

            NavGrid grid = _layers[layer].Grid;
            int target = _layers.Metrics.NodeOf(to);
            int source = _layers.Metrics.NodeOf(from);
            if (domain == MovementDomain.Sea)
            {
                // A boat never sails onto a land-class cell, not even to land its riders; there it would be stranded. Out of
                // one (thrown ashore) any step is fine.
                if (IsLandCell(to) && !IsLandCell(from))
                {
                    return MoveBlock.NotWater;
                }

                bool ok = grid.IsUsable(target) || (approachLeg && grid.HasMedium(target));
                if (ok)
                {
                    return MoveBlock.None;
                }

                // Escape: a vessel off its water may go anywhere that has water; one left too close to the shore (a pick-up
                // or landing on the approach leg) may go anywhere with water no closer to the land, back out to open water.
                bool escape = !grid.IsUsable(source) && grid.HasMedium(target)
                    && (!grid.HasMedium(source) || grid.Clearance(target) >= grid.Clearance(source));
                return escape ? MoveBlock.None : MoveBlock.NotWater;
            }

            NavNodeFlags flags = grid.FlagsOf(target);
            MoveBlock block = MoveBlock.None;
            if ((flags & NavNodeFlags.Structure) != 0)
            {
                block = MoveBlock.Structure;
            }
            else if (!ShoreLand.IsLandAt(_map, to))
            {
                block = MoveBlock.NotLand;
            }
            else if ((flags & NavNodeFlags.Land) != 0 && (flags & NavNodeFlags.Usable) == 0)
            {
                // A blocking scenery's cell is out of the walk bitmaps, as a steep one (in the original: code 3).
                block = (flags & (NavNodeFlags.Steep | NavNodeFlags.Obstacle)) != 0 ? MoveBlock.TooSteep : MoveBlock.NoAccess;
            }

            // Off a node it cannot use, a step onto a usable one, or, standing in the water, within the node it stands on (left on a
            // sea node by a landing boat, short steps toward the shore stay inside it: blocked, it would never get out; navigation
            // stalls, Phase 3). On a coast's land strip it keeps to the land.
            if (block != MoveBlock.None && !grid.IsUsable(source) && (grid.IsUsable(target) || (target == source && !ShoreLand.IsLandAt(_map, from))))
            {
                return MoveBlock.None;
            }

            if (block != MoveBlock.None && !grid.IsUsable(source) && (flags & NavNodeFlags.Land) != 0)
            {
                // Escape from a node it cannot use (a cliff raised under it): any land step out.
                return MoveBlock.None;
            }

            return block;
        }

        /// <summary>
        /// Whether a body off its feet bounces off the node at <paramref name="at"/> on layer <paramref name="layer"/>: a
        /// building's or a blocking scenery's. Nothing else stops it.
        /// </summary>
        public bool Bounces(int layer, WorldCoord at)
        {
            if (layer < 0)
            {
                return false;
            }

            NavGrid grid = _layers[layer].Grid;
            return (grid.FlagsOf(_layers.Metrics.NodeOf(at)) & (NavNodeFlags.Structure | NavNodeFlags.Obstacle)) != 0;
        }

        private bool IsLandCell(WorldCoord at) =>
            ShoreShapes.ClassOf(_map.Cells[_map.Metrics.CellOf(at)].Shore) == TerrainClass.Land;
    }
}
