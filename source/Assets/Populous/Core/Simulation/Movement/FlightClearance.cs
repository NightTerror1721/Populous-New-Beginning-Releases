using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Keeps a flyer clear of the models standing on the land (ours, beyond the original: balloons went through towers,
    /// obelisks and the temple's eaves; <see cref="HeightControl"/>). A building's or worship site's top is its altitude plus
    /// its definition's <c>height</c> (the model's highest point). The target (plans left out: no model yet) is the top of the
    /// 3 × 3 cells around the flyer plus the cruise height, and, ahead along its heading, the same at every half cell less the
    /// climb it still has time for (climb rate × turns to get there), so it starts rising early enough to pass over. -1 when
    /// nothing is near. No allocation.
    /// </summary>
    public static class FlightClearance
    {
        /// <summary>Spacing of the points looked at ahead (units: half a cell).</summary>
        public const int StepUnits = 256;

        /// <summary>Farthest point looked at ahead (units: 8 cells).</summary>
        public const int ReachUnits = 4096;

        /// <summary>The height the flyer must be at now, or -1 when no model is in its way.</summary>
        public static int Target(World world, FlightProfile flight, WorldCoord position, Angle heading, int speedPerTurnUnits)
        {
            MapMetrics metrics = world.Entities.Metrics;
            int best = TopAround(world, metrics.CellOf(position));
            best = best < 0 ? -1 : best + flight.CruiseHeight;
            if (speedPerTurnUnits <= 0 || flight.ClimbRate <= 0)
            {
                return best;
            }

            for (int d = StepUnits; d <= ReachUnits; d += StepUnits)
            {
                long distance = (long)d << WorldCoord.SubUnitBits;
                var offset = WorldOffset.FromRaw((int)((heading.Sin().Raw * distance) >> 16), (int)((heading.Cos().Raw * distance) >> 16));
                int top = TopAround(world, metrics.CellOf(position + offset));
                if (top < 0)
                {
                    continue;
                }

                int need = top + flight.CruiseHeight - (flight.ClimbRate * (d / speedPerTurnUnits));
                if (need > best)
                {
                    best = need;
                }
            }

            return best;
        }

        /// <summary>
        /// True when a model within this turn's step (plus a cell) stands above <paramref name="altitude"/>: the flyer holds
        /// its place this turn and only climbs (it starts too close to clear it in time, e.g. leaving a hut beside a tower).
        /// </summary>
        public static bool MustHold(World world, WorldCoord position, Angle heading, int speedPerTurnUnits, int altitude)
        {
            MapMetrics metrics = world.Entities.Metrics;
            int reach = speedPerTurnUnits + (2 * StepUnits); // a cell of margin: the tower's eaves reach past its cell
            for (int d = StepUnits; d <= reach; d += StepUnits)
            {
                long distance = (long)d << WorldCoord.SubUnitBits;
                var offset = WorldOffset.FromRaw((int)((heading.Sin().Raw * distance) >> 16), (int)((heading.Cos().Raw * distance) >> 16));
                CellCoord cell = metrics.CellOf(position + offset);
                if (cell != metrics.CellOf(position) && TopAt(world, cell) > altitude)
                {
                    return true;
                }
            }

            return false;
        }

        // The highest top on the 3 × 3 cells around a cell (-1: none).
        private static int TopAround(World world, CellCoord cell)
        {
            int best = -1;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int top = TopAt(world, new CellCoord(cell.X + dx, cell.Z + dz));
                    if (top > best)
                    {
                        best = top;
                    }
                }
            }

            return best;
        }

        /// <summary>The highest top of a building body or a scenery with a height on <paramref name="cell"/> (wrapped), or -1.</summary>
        public static int TopAt(World world, CellCoord cell)
        {
            EntityRegistry entities = world.Entities;
            CellCoord at = entities.Metrics.WrapCell(cell.X, cell.Z);
            int best = -1;
            if (world.Footprints.TryGetBuilding(at, out int slot) && entities.Buildings.IsAliveSlot(slot))
            {
                ref readonly BuildingData building = ref entities.Buildings.ReadAtSlot(slot);
                int height = entities.Definitions.Building(building.Definition).Definition.Height;
                if (height > 0 && building.Phase != BuildingPhase.Plan)
                {
                    best = building.Transform.Altitude + height;
                }
            }

            for (int s = entities.FirstSceneryAt(entities.Metrics.CellIndex(at)); s >= 0; s = entities.NextSceneryAt(s))
            {
                ref readonly SceneryData item = ref entities.Scenery.ReadAtSlot(s);
                int height = entities.Definitions.Scenery(item.Definition).Height;
                if (height > 0 && item.Transform.Altitude + height > best)
                {
                    best = item.Transform.Altitude + height;
                }
            }

            return best;
        }
    }
}
