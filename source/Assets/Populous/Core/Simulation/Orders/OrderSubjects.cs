using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// The units an order is for (plan F6.5): the acting tribe's selection, or the listed ids that still name a live unit
    /// of the tribe whose destruction was not requested, and never a dead one (<see cref="LifeMachine.CanTakeOrders"/>). Listed ids that died or changed hands between the submit and the
    /// tick are skipped, not refused, and a duplicate is visited once. No allocation.
    /// </summary>
    public static class OrderSubjects
    {
        /// <summary>How many units the order would reach (the same rule as <see cref="ForEach{TVisitor}"/>).</summary>
        public static int Count(World world, TribeId tribe, OrderSubject subject, ReadOnlySpan<EntityId> listed)
        {
            var counter = new Counter();
            return ForEach(world, tribe, subject, listed, ref counter);
        }

        /// <summary>Calls <paramref name="visitor"/> for each unit of the subject; returns how many were visited.</summary>
        public static int ForEach<TVisitor>(World world, TribeId tribe, OrderSubject subject, ReadOnlySpan<EntityId> listed,
            ref TVisitor visitor) where TVisitor : struct, IOrderUnitVisitor
        {
            if (world == null || tribe.IsNeutral)
            {
                return 0;
            }

            EntityPool<UnitData> units = world.Entities.Units;
            int visited = 0;
            if (subject == OrderSubject.Selection)
            {
                foreach (int slot in units.Slots)
                {
                    ref UnitData unit = ref units.AtSlot(slot);
                    if (unit.Selected && unit.Owner == tribe && !units.IsDestroyRequested(units.IdAt(slot)) && LifeMachine.CanTakeOrders(in unit))
                    {
                        visitor.Visit(units.IdAt(slot), ref unit);
                        visited++;
                    }
                }

                return visited;
            }

            if (subject != OrderSubject.Listed)
            {
                return 0;
            }

            // A listed id can repeat: only its first appearance counts.
            for (int i = 0; i < listed.Length; i++)
            {
                EntityId id = listed[i];
                if (id.Kind != EntityKind.Unit || !units.IsAlive(id) || units.IsDestroyRequested(id) || IsEarlier(listed, i))
                {
                    continue;
                }

                ref UnitData unit = ref units.Get(id);
                if (unit.Owner == tribe && LifeMachine.CanTakeOrders(in unit))
                {
                    visitor.Visit(id, ref unit);
                    visited++;
                }
            }

            return visited;
        }

        // True when the id at "index" already appeared before it. Lists are at most OrderLimits.MaxListedUnits long and
        // come from scripts or the AI, so the quadratic check stays small and needs no buffer.
        private static bool IsEarlier(ReadOnlySpan<EntityId> listed, int index)
        {
            EntityId id = listed[index];
            for (int i = 0; i < index; i++)
            {
                if (listed[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        private struct Counter : IOrderUnitVisitor
        {
            public void Visit(EntityId id, ref UnitData unit)
            {
            }
        }
    }
}
