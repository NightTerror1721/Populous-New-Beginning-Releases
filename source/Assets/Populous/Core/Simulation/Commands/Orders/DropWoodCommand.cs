using System;
using Populous.Core.Identity;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>"order.drop-wood" (plan F8.5, D18): the subject's units drop the wood they carry as piles where they stand. A = subject | flags &lt;&lt; 8.</summary>
    public struct DropWoodCommand : ICommand
    {
        /// <summary>Who the order is for.</summary>
        public OrderSubject Subject;

        /// <summary>Its options.</summary>
        public OrderFlags Flags;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>An order for the acting tribe's selection.</summary>
        public static DropWoodCommand ForSelection(OrderFlags flags) => new DropWoodCommand { Subject = OrderSubject.Selection, Flags = flags };

        /// <summary>An order for the first <paramref name="count"/> ids of <paramref name="units"/>.</summary>
        public static DropWoodCommand ForUnits(EntityId[] units, int count) =>
            new DropWoodCommand { Subject = OrderSubject.Listed, Units = units, Count = count };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (long)(byte)Subject | ((long)(byte)Flags << 8);
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            bool corrupt = payload.A < 0 || payload.A > 0xFFFF;
            Subject = corrupt ? MoveCommand.InvalidSubject : (OrderSubject)(payload.A & 0xFF);
            Flags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.A >> 8) & 0xFF);
            Units = null;
            Count = 0;
        }
    }
}
