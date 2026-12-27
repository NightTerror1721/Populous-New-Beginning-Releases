using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Queries
{
    /// <summary>
    /// Who uses a guard point: a person whose order list holds a guard or patrol order on a cell (all 8 slots). Read by the
    /// guard post marker's popup and by <see cref="Commands.Selection.SelectGuardsHandler"/> (action 0x66). Pure, no
    /// allocation.
    /// </summary>
    public static class GuardPointQuery
    {
        /// <summary>True when the unit in <paramref name="unitSlot"/> has a guard or patrol order on <paramref name="cell"/>.</summary>
        public static bool Uses(IWorldView world, int unitSlot, CellCoord cell)
        {
            IOrderQueuesView queues = world.OrderQueues;
            MapMetrics metrics = world.Map.Metrics;
            int count = queues.Count(unitSlot);
            for (int i = 0; i < count; i++)
            {
                ref readonly OrderRecord order = ref world.Orders.Get(queues.At(unitSlot, i));
                if ((order.Kind == OrderKind.Guard || order.Kind == OrderKind.Patrol) && metrics.CellOf(order.Point) == cell)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The first living person of <paramref name="tribe"/> using <paramref name="cell"/>, or none.</summary>
        public static EntityId FirstUser(IWorldView world, TribeId tribe, CellCoord cell)
        {
            EntityPoolView<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot) && units.Read(slot).Owner == tribe && Uses(world, slot, cell))
                {
                    return units.IdAt(slot);
                }
            }

            return EntityId.None;
        }

        /// <summary>
        /// The popup of the marker on <paramref name="cell"/> seen by <paramref name="viewer"/>: one slot, its guard in
        /// <paramref name="slotIds"/>[0]. The guard shown before (the slot's id on entry) stays while he is alive, selected and
        /// still uses the point; else the first user is shown.
        /// </summary>
        public static ThingInfo ReadPopup(IWorldView world, TribeId viewer, CellCoord cell, Span<EntityId> slotIds)
        {
            var info = new ThingInfo { Kind = ThingInfoKind.GuardPost, Owner = viewer, Own = true, Slots = 1 };
            if (slotIds.Length == 0)
            {
                return info;
            }

            EntityId shown = slotIds[0];
            if (shown.IsNone || !world.Entities.Units.TryRead(shown, out int slot) || world.Entities.Units.Read(slot).Owner != viewer
                || !world.Selection.IsSelected(shown) || !Uses(world, slot, cell))
            {
                shown = FirstUser(world, viewer, cell);
            }

            slotIds[0] = shown;
            info.Filled = shown.IsNone ? 0 : 1;
            return info;
        }
    }
}
