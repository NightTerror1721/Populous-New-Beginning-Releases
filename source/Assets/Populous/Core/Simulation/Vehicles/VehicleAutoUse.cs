using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Vehicles
{
    /// <summary>
    /// A walker's own choice of a vehicle. Its tribe's <see cref="VehicleUse"/> decides: never; as the original (a goal farther
    /// than <c>autoUseFar</c> takes the nearest usable vehicle within <c>autoUseNear</c>; a goal that cannot be reached on foot
    /// takes one within <c>autoUseNear</c>–<c>autoUseFarthest</c>); or only for a goal that cannot be reached on foot (within
    /// <c>autoUseFarthest</c>). No allocation.
    /// </summary>
    public static class VehicleAutoUse
    {
        /// <summary>How <paramref name="tribe"/>'s people take vehicles by themselves (neutral: never).</summary>
        public static VehicleUse ModeOf(World world, TribeId tribe) =>
            tribe.IsNeutral ? VehicleUse.Never : world.Tribes.VehicleUseOf(tribe, world.Definitions.Source.VehicleRules);

        /// <summary>
        /// The vehicle <paramref name="unit"/> (on foot, at <paramref name="from"/>) takes to walk to <paramref name="goal"/>, if
        /// any. False: it walks.
        /// </summary>
        public static bool TryPick(World world, in UnitData unit, WorldCoord from, WorldCoord goal, out EntityId vehicle)
        {
            vehicle = EntityId.None;
            VehicleUse use = ModeOf(world, unit.Owner);
            if (use == VehicleUse.Never || unit.InVehicle || unit.InBuilding)
            {
                return false;
            }

            VehicleRules rules = world.Definitions.Source.VehicleRules;
            bool onFoot = ReachableOnFoot(world, from, goal);
            if (use == VehicleUse.Smart)
            {
                return !onFoot && TryNearest(world, in unit, from, 0, rules.AutoUseFarthest, out vehicle);
            }

            // The original: far → a vehicle close by; else (or none close by) a goal it cannot walk to → one farther away.
            if (world.Map.Metrics.HalfCellDistanceSquared(from, goal) > rules.AutoUseFar && TryNearest(world, in unit, from, 0, rules.AutoUseNear, out vehicle))
            {
                return true;
            }

            return !onFoot && TryNearest(world, in unit, from, rules.AutoUseNear, rules.AutoUseFarthest, out vehicle);
        }

        /// <summary>
        /// The nearest vehicle whose distance from <paramref name="from"/> is in [<paramref name="min"/>,
        /// <paramref name="max"/>) that <paramref name="unit"/> may board now (in the original: in service, a free seat,
        /// usable, empty or driven by his tribe); the first in slot order wins a tie.
        /// </summary>
        public static bool TryNearest(World world, in UnitData unit, WorldCoord from, int min, int max, out EntityId vehicle)
        {
            vehicle = EntityId.None;
            EntityPool<VehicleData> vehicles = world.Entities.Vehicles;
            long minRaw = (long)min << WorldCoord.SubUnitBits;
            long best = (long)max << WorldCoord.SubUnitBits;
            best *= best;
            minRaw *= minRaw;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = vehicles.IdAt(slot);
                long distance = world.Map.Metrics.DistanceSquaredRaw(from, vehicles.ReadAtSlot(slot).Transform.Position);
                if (distance >= minRaw && distance < best && !vehicles.IsDestroyRequested(id) && world.Crew.CanBoard(world, id, in unit))
                {
                    best = distance;
                    vehicle = id;
                }
            }

            return !vehicle.IsNone;
        }

        /// <summary>True when <paramref name="goal"/> is in the same land region as <paramref name="from"/>.</summary>
        public static bool ReachableOnFoot(World world, WorldCoord from, WorldCoord goal)
        {
            NavLayer land = DisembarkPoint.LandLayer(world);
            NavMetrics nav = world.Navigation.Metrics;
            return land == null || land.Regions.AreConnected(nav.NodeOf(from), nav.NodeOf(goal));
        }
    }
}
