using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Orders;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Auto-occupy: one idle own person near the door is sent in. Housing takes a brave from the 3 × 3 cells one cell in front
    /// of the door; a garrison (the drum tower) takes a non-brave standing on the door cell.
    /// </summary>
    public static class BuildingAutoOccupy
    {
        /// <summary>Sends one idle own person near <paramref name="id"/>'s door in; false when nobody fitted.</summary>
        public static bool Try(World world, EntityId id, in BuildingData building, bool garrison, SimContext context)
        {
            BuildingPoints.DoorPoints(world.Entities, id, out WorldCoord door, out WorldCoord drop);
            MapMetrics metrics = world.Map.Metrics;
            CellCoord centre = metrics.CellOf(garrison ? door : drop);
            int reach = garrison ? 0 : 1;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            long idleSince = context.Tick - ((long)world.Definitions.Source.Economy.Huts.OccupyIdleTurns * world.ActivityTicksPerTurn);
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref UnitData unit = ref units.AtSlot(slot);
                        EntityId unitId = units.IdAt(slot);
                        if (unit.Owner != building.Owner || units.IsDestroyRequested(unitId) || !Idle(world, slot, in unit, idleSince)
                            || (world.Definitions.Unit(unit.Definition).Role == UnitRole.Brave) == garrison)
                        {
                            continue;
                        }

                        OrderHandle enter = world.Orders.Create(OrderRecord.Create(OrderKind.EnterBuilding, OrderFlags.None, building.Owner, door, id,
                            context.Tick));
                        OrderIssue.IssueOne(world, unitId, ref unit, enter, OrderKind.EnterBuilding, false, context.Tick, context.Events, out _);
                        world.Orders.ReleaseIfUnreferenced(enter);
                        return true;
                    }
                }
            }

            return false;
        }

        // The original's "no order, idle more than 16 turns, not busy": no order, its idle activity, standing still for
        // occupyIdleTurns, carrying nothing.
        private static bool Idle(World world, int slot, in UnitData unit, long idleSince) =>
            world.OrderQueues.Count(slot) == 0 && unit.Activity.Kind == world.ActivitySelector.Idle(unit.Definition) && !unit.Movement.IsMoving
            && unit.Pose == UnitPose.Standing && unit.PoseSinceTick <= idleSince && unit.CarriedWood == 0;
    }
}
