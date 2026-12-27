using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Creates and removes plans (plan F9.6, F9.7, D5): a plan is a building entity in <see cref="BuildingPhase.Plan"/> on
    /// its anchor cell, its footprint stamped (not blocking yet), its target height the ground at the anchor (Q12).
    /// Callers check <see cref="PlacementRules"/> first.
    /// </summary>
    public static class BuildingSpawner
    {
        /// <summary>A new plan; false when the buildings pool is full.</summary>
        public static bool PlacePlan(World world, DefinitionIndex building, TribeId tribe, CellCoord anchor, int quarter, long tick,
            ISimEventWriter events, out EntityId id)
        {
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord position = metrics.CellCenter(metrics.WrapCell(anchor.X, anchor.Z));
            // The plan's height: the ground point at its anchor (the original keeps the plan thing's height, Q12).
            CellCoord cell = metrics.WrapCell(anchor.X, anchor.Z);
            int ground = world.Map.Heights[cell.X, cell.Z];
            if (!world.Entities.TryCreateBuilding(building, tribe, position, Angle.FromSteps((quarter & 3) * Angle.QuarterTurn), ground, 0, out id,
                BuildingPhase.Plan))
            {
                return false;
            }

            world.Tribes.NotePlanPlaced(tribe);
            ref BuildingData data = ref world.Entities.Buildings.Get(id);
            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingPlaced, id, data));
            return true;
        }

        /// <summary>Removes a plan or building at the end of the tick (cancelled, expired): <c>building.removed</c>.</summary>
        public static bool Remove(World world, EntityId id, long tick, ISimEventWriter events)
        {
            if (!world.Entities.Buildings.IsAlive(id) || world.Entities.Buildings.IsDestroyRequested(id))
            {
                return false;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(id);
            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingRemoved, id, data));
            HutOccupancy.EjectAll(world, id, tick, events);
            world.Rosters.Clear(id.Index);
            return world.Entities.RequestDestroy(id);
        }
    }
}
