using Populous.Core.Identity;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.OrderCompleted"/> (plan F8, D22): a unit finished (or gave up) the current
    /// order of its queue. A = unit id (raw), B = <see cref="OrderKind"/>, C = 1 when done, 0 when it failed.
    /// </summary>
    public static class OrderCompletedEvent
    {
        /// <summary>The event for <paramref name="unit"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, EntityId unit, OrderKind kind, bool done) =>
            new SimEvent(tick, SimEventKinds.OrderCompleted, (long)unit.Raw, (long)kind, done ? 1 : 0, 0);

        /// <summary>The unit.</summary>
        public static EntityId ReadUnit(in SimEvent simEvent) => EntityId.TryFromRaw((ulong)simEvent.A, out EntityId id) ? id : EntityId.None;

        /// <summary>The order's kind.</summary>
        public static OrderKind ReadKind(in SimEvent simEvent) => (OrderKind)simEvent.B;

        /// <summary>True when the order was done, false when the unit gave up.</summary>
        public static bool ReadDone(in SimEvent simEvent) => simEvent.C != 0;
    }
}
