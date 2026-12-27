using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// A building's dismantle mode. Turned on, the flag is set, every live build or go-in order on the building becomes a
    /// dismantle order (the units carrying one out start over as dismantlers), each occupant comes out with one shared
    /// dismantle order (braves take the building apart, the others just leave:
    /// <see cref="Behaviours.Activities.DismantleActivity"/>) and <c>building.dismantle</c> (on) tells the owner's view to show
    /// message <see cref="OnMessage"/>. Turned off, the flag is cleared and every dismantle order on it is cancelled. Later
    /// build and go-in orders on a building in this mode become dismantle orders (<see cref="Converts"/>). No allocation.
    /// </summary>
    public static class BuildingDismantle
    {
        /// <summary>The message the owner gets when the mode is turned on (lang00 0x252).</summary>
        public const int OnMessage = 0x252;

        /// <summary>True when an own build or go-in order on <paramref name="building"/> becomes a dismantle order.</summary>
        public static bool Converts(World world, EntityId building)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            return building.Kind == EntityKind.Building && buildings.IsAlive(building) && !buildings.IsDestroyRequested(building)
                && buildings.Get(building).DismantleMode && buildings.Get(building).Phase != BuildingPhase.Collapsing;
        }

        /// <summary>The point a dismantle order on <paramref name="building"/> holds: the centre of its door's cell.</summary>
        public static WorldCoord OrderPoint(World world, EntityId building)
        {
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord door = BuildingPoints.Door(world.Definitions, metrics, in world.Entities.Buildings.Get(building));
            return metrics.CellCenter(metrics.CellOf(door));
        }

        /// <summary>Turns <paramref name="building"/>'s dismantle mode <paramref name="on"/> or off.</summary>
        internal static void SetMode(World world, EntityId building, bool on, long tick, ISimEventWriter events)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            ISimEventWriter writer = events ?? NullEventWriter.Instance;
            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            data.DismantleMode = on;
            if (on)
            {
                RewriteOrders(world, building);
                RestartCarriers(world, building, tick, writer);
                OrderOccupants(world, building, tick, writer);
            }
            else
            {
                CancelOrders(world, building);
            }

            data = ref world.Entities.Buildings.Get(building);
            writer.Emit(BuildingEvents.Dismantle(tick, building, in data, on));
        }

        private static void RewriteOrders(World world, EntityId building)
        {
            OrderStore orders = world.Orders;
            WorldCoord point = OrderPoint(world, building);
            for (int slot = 0; slot < orders.HighWater; slot++)
            {
                OrderHandle handle = orders.HandleAt(slot);
                if (handle.IsNone)
                {
                    continue;
                }

                ref OrderRecord record = ref orders.Get(handle);
                if ((record.Kind == OrderKind.Build || record.Kind == OrderKind.EnterBuilding) && record.Target == building)
                {
                    record.Kind = OrderKind.Dismantle;
                    record.Point = point;
                }
            }
        }

        // The people running one of those orders start it over as a dismantle.
        private static void RestartCarriers(World world, EntityId building, long tick, ISimEventWriter events)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                ref UnitData unit = ref units.AtSlot(slot);
                OrderHandle order = unit.Activity.Order;
                if (units.IsDestroyRequested(id) || order.IsNone || unit.Activity.Kind == ActivityKinds.Dismantle || !world.Orders.IsLive(order))
                {
                    continue;
                }

                OrderRecord record = world.Orders.Get(order);
                if (record.Kind == OrderKind.Dismantle && record.Target == building)
                {
                    ActivityContext c = ActivityContext.For(world, id, tick, events);
                    ActivityMachine.Change(in c, ref unit, ActivityKinds.Dismantle, order, ActivityExit.Replaced);
                }
            }
        }

        // One new dismantle order; each occupant is put out and takes it.
        private static void OrderOccupants(World world, EntityId building, long tick, ISimEventWriter events)
        {
            if (world.Rosters.Count(building.Index, RosterKind.Occupants) == 0)
            {
                return;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            OrderHandle order = world.Orders.Create(OrderRecord.Create(OrderKind.Dismantle, OrderFlags.None, data.Owner, OrderPoint(world, building),
                building, tick));
            EntityPool<UnitData> units = world.Entities.Units;
            for (int guard = 0; guard < world.Rosters.PerRun; guard++)
            {
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
                if (occupants.Length == 0)
                {
                    break;
                }

                EntityId id = occupants[occupants.Length - 1];
                if (!units.IsAlive(id) || units.Get(id).Inside != building)
                {
                    world.Rosters.Remove(building.Index, RosterKind.Occupants, id);
                    continue;
                }

                HutOccupancy.Leave(world, id, tick, events);
                ref UnitData unit = ref units.Get(id);
                OrderIssue.IssueOne(world, id, ref unit, order, OrderKind.Dismantle, false, tick, events, out _);
            }

            world.Orders.ReleaseIfUnreferenced(order);
        }

        // Every dismantle order on the building is cancelled (byte1 |= 1): its dismantlers stop on their next turn.
        private static void CancelOrders(World world, EntityId building)
        {
            OrderStore orders = world.Orders;
            for (int slot = 0; slot < orders.HighWater; slot++)
            {
                OrderHandle handle = orders.HandleAt(slot);
                if (handle.IsNone)
                {
                    continue;
                }

                ref OrderRecord record = ref orders.Get(handle);
                if (record.Kind == OrderKind.Dismantle && record.Target == building)
                {
                    record.Flags |= OrderFlags.Cancelled;
                }
            }
        }
    }
}
