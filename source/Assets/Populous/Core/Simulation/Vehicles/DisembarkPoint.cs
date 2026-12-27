using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Vehicles
{
    /// <summary>
    /// Where riders jump out to and boarders walk to. On a coast cell the point is on the shore side of the cell (by the coast
    /// shape's orientation: one of eight spots 128 outside a corner or 256 past a side), else <c>disembarkAhead</c> ahead of
    /// the vehicle; when that point cannot be stood on, the next <c>disembarkTries</c> headings <c>disembarkTryStep</c> apart,
    /// <c>disembarkRetryAhead</c> away, starting from the side facing the shore (coast) or the heading. A standable point is on
    /// a land or coast cell, not on a building or a no-access cell, and all four land nodes of its cell are walkable. None
    /// found: the vehicle's own position, invalid.
    /// </summary>
    public static class DisembarkPoint
    {
        private const int Half = MapMetrics.UnitsPerCell / 2;        // 0x100
        private const int Outside = MapMetrics.UnitsPerCell / 4;     // 0x80
        private const int Far = (MapMetrics.UnitsPerCell * 5) / 4;   // 0x280

        /// <summary>The disembark point of <paramref name="vehicle"/>; false (point = its position) when none is standable.</summary>
        public static bool Find(World world, in VehicleData vehicle, out WorldCoord point)
        {
            VehicleDefinition definition = world.Definitions.Vehicle(vehicle.Definition).Definition;
            VehicleRules rules = world.Definitions.Source.VehicleRules;
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord at = vehicle.Transform.Position;
            CellCoord cell = metrics.CellOf(at);
            int heading = vehicle.Transform.Heading.Steps;
            byte orientation = Arrival.ShoreOrientationOf(world.Map, cell);
            if (orientation == 255)
            {
                point = metrics.Wrap(at + Ahead(heading, definition.DisembarkAhead));
            }
            else
            {
                point = metrics.Wrap(ShoreSpot(cell, orientation));
                heading = ((orientation + 4) & 7) << 8;
            }

            if (IsStandable(world, point))
            {
                return true;
            }

            for (int i = 0; i < rules.DisembarkTries; i++)
            {
                heading = (heading + rules.DisembarkTryStep) & Angle.StepMask;
                point = metrics.Wrap(at + Ahead(heading, definition.DisembarkRetryAhead));
                if (IsStandable(world, point))
                {
                    return true;
                }
            }

            point = at;
            return false;
        }

        /// <summary>True when <paramref name="cell"/> is a coast cell whose shore spot (where riders jump out) can be stood on.</summary>
        public static bool HasStandableShoreSpot(World world, CellCoord cell)
        {
            byte orientation = Arrival.ShoreOrientationOf(world.Map, cell);
            return orientation != 255 && IsStandable(world, world.Map.Metrics.Wrap(ShoreSpot(cell, orientation)));
        }

        /// <summary>True when a person can stand at <paramref name="point"/>.</summary>
        public static bool IsStandable(World world, WorldCoord point)
        {
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(point);
            CellTerrain terrain = world.Map.Cells[cell];
            if ((terrain.Flags & CellTerrainFlags.NoAccess) != 0 || ShoreShapes.ClassOf(terrain.Shore) == TerrainClass.Sea
                || world.Footprints.TryGetBuilding(cell, out _))
            {
                return false;
            }

            NavLayer land = LandLayer(world);
            if (land == null)
            {
                return true;
            }

            NavMetrics nav = world.Navigation.Metrics;
            int nodesPerCell = MapMetrics.UnitsPerCell / NavMetrics.UnitsPerNode;
            int x = cell.X * nodesPerCell;
            int z = cell.Z * nodesPerCell;
            NavGrid grid = land.Grid;
            return grid.HasMedium(nav.Wrap(x, z)) && grid.HasMedium(nav.Wrap(x + 1, z)) && grid.HasMedium(nav.Wrap(x, z + 1))
                && grid.HasMedium(nav.Wrap(x + 1, z + 1));
        }

        /// <summary><paramref name="distance"/> world units along <paramref name="heading"/> (steps; 0 = +z).</summary>
        public static WorldOffset Ahead(int heading, int distance)
        {
            Angle angle = Angle.FromSteps(heading & Angle.StepMask);
            return WorldOffset.FromUnits((int)(((long)angle.Sin().Raw * distance) >> 16), (int)(((long)angle.Cos().Raw * distance) >> 16));
        }

        private static WorldCoord ShoreSpot(CellCoord cell, byte orientation)
        {
            int x = cell.X * MapMetrics.UnitsPerCell;
            int z = cell.Z * MapMetrics.UnitsPerCell;
            switch (orientation)
            {
                case 1:
                    return WorldCoord.FromUnits(x - Outside, z - Outside);
                case 2:
                    return WorldCoord.FromUnits(x - Outside, z + Half);
                case 3:
                    return WorldCoord.FromUnits(x - Outside, z + Far);
                case 4:
                    return WorldCoord.FromUnits(x + Half, z + Far);
                case 5:
                    return WorldCoord.FromUnits(x + Far, z + Far);
                case 6:
                    return WorldCoord.FromUnits(x + Far, z + Half);
                case 7:
                    return WorldCoord.FromUnits(x + Far, z - Outside); // falls through to case 0's z − 0x180 in the original
                default:
                    return WorldCoord.FromUnits(x + Half, z - Outside);
            }
        }

        /// <summary>The first land layer of the match (the people's), or null.</summary>
        internal static NavLayer LandLayer(World world)
        {
            NavLayers layers = world.Navigation;
            for (int i = 0; i < layers.Count; i++)
            {
                if (layers[i].Definition.Medium == NavMedium.Land)
                {
                    return layers[i];
                }
            }

            return null;
        }
    }
}
