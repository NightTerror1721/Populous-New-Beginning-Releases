using System;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "order.guard-shaman" (the original's key <c>G</c>): with followers selected besides the shaman, they drop their orders
    /// and guard the tribe's living shaman (order <c>GuardShaman</c>); with none selected, every follower guarding her stops.
    /// Without a shaman nothing happens. A = subject | flags &lt;&lt; 8.
    /// </summary>
    public struct GuardShamanCommand : ICommand
    {
        /// <summary>Who (the selection only).</summary>
        public OrderSubject Subject;

        /// <summary>Its options (keep selection).</summary>
        public OrderFlags Flags;

        /// <summary>The selection guards the shaman (or, with none selected besides her, the guards stop).</summary>
        public static GuardShamanCommand ForSelection(OrderFlags flags = OrderFlags.None) =>
            new GuardShamanCommand { Subject = OrderSubject.Selection, Flags = flags };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = (byte)Subject | ((long)(byte)Flags << 8);

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            bool corrupt = payload.A < 0 || payload.A > 0xFFFF;
            Subject = corrupt ? MoveCommand.InvalidSubject : (OrderSubject)(payload.A & 0xFF);
            Flags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.A >> 8) & 0xFF);
        }
    }
}
