using Populous.Core.Identity;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.OrderRefused"/> (plan F8, D29): one unit did not take an order.
    /// A = unit id (raw), B = <see cref="OrderKind"/>, C = <see cref="OrderRefusal"/>.
    /// </summary>
    public static class OrderRefusedEvent
    {
        /// <summary>The event for <paramref name="unit"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, EntityId unit, OrderKind kind, OrderRefusal reason) =>
            new SimEvent(tick, SimEventKinds.OrderRefused, (long)unit.Raw, (long)kind, (long)reason, 0);

        /// <summary>The unit.</summary>
        public static EntityId ReadUnit(in SimEvent simEvent) => EntityId.TryFromRaw((ulong)simEvent.A, out EntityId id) ? id : EntityId.None;

        /// <summary>The order's kind.</summary>
        public static OrderKind ReadKind(in SimEvent simEvent) => (OrderKind)simEvent.B;

        /// <summary>Why.</summary>
        public static OrderRefusal ReadReason(in SimEvent simEvent) => (OrderRefusal)simEvent.C;
    }
}
