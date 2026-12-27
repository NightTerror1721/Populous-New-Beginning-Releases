using System;
using Populous.Core.Identity;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "order.enter" (plan F9.9): the subject's units go into the own finished building <see cref="Source"/> while it has
    /// room (the original's GO_IN). A = building id (raw), B = subject | flags &lt;&lt; 8; a listed
    /// subject carries its ids in the blob (<see cref="UnitListBlob"/>).
    /// </summary>
    public struct EnterBuildingCommand : ICommand
    {
        /// <summary>The building.</summary>
        public EntityId Source;

        /// <summary>Who the order is for.</summary>
        public OrderSubject Subject;

        /// <summary>Its options (Ctrl queue, Shift force, keep selection).</summary>
        public OrderFlags Flags;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>An order for the acting tribe's selection.</summary>
        public static EnterBuildingCommand ForSelection(EntityId source, OrderFlags flags) => new EnterBuildingCommand
        {
            Source = source,
            Subject = OrderSubject.Selection,
            Flags = flags,
        };

        /// <summary>An order for the first <paramref name="count"/> ids of <paramref name="units"/>.</summary>
        public static EnterBuildingCommand ForUnits(EntityId source, EntityId[] units, int count, OrderFlags flags = OrderFlags.None) =>
            new EnterBuildingCommand
            {
                Source = source,
                Subject = OrderSubject.Listed,
                Flags = flags,
                Units = units,
                Count = count,
            };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Source.Raw);
            payload.B = (long)(byte)Subject | ((long)(byte)Flags << 8);
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Source = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            bool corrupt = payload.B < 0 || payload.B > 0xFFFF;
            Subject = corrupt ? MoveCommand.InvalidSubject : (OrderSubject)(payload.B & 0xFF);
            Flags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.B >> 8) & 0xFF);
            Units = null;
            Count = 0;
        }
    }
}
