using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "order.guard" (plan F9.14, D25): the subject's followers guard cell <see cref="Cell"/> (a guard post); with the queue
    /// flag the order is appended, and two or more guard orders in a row make a patrol. A = cell x | z &lt;&lt; 16, B =
    /// subject | flags &lt;&lt; 8; a listed subject carries its ids in the blob (<see cref="UnitListBlob"/>).
    /// </summary>
    public struct GuardCommand : ICommand
    {
        /// <summary>The post's cell.</summary>
        public CellCoord Cell;

        /// <summary>Who the order is for.</summary>
        public OrderSubject Subject;

        /// <summary>Its options (Ctrl queue, Shift force, keep selection).</summary>
        public OrderFlags Flags;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>An order for the acting tribe's selection.</summary>
        public static GuardCommand ForSelection(CellCoord cell, OrderFlags flags) => new GuardCommand
        {
            Cell = cell,
            Subject = OrderSubject.Selection,
            Flags = flags,
        };

        /// <summary>An order for the first <paramref name="count"/> ids of <paramref name="units"/>.</summary>
        public static GuardCommand ForUnits(CellCoord cell, EntityId[] units, int count, OrderFlags flags = OrderFlags.None) => new GuardCommand
        {
            Cell = cell,
            Subject = OrderSubject.Listed,
            Flags = flags,
            Units = units,
            Count = count,
        };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (Cell.X & 0xFFFF) | ((long)(Cell.Z & 0xFFFF) << 16);
            payload.B = (long)(byte)Subject | ((long)(byte)Flags << 8);
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            bool corruptCell = payload.A < 0 || payload.A > 0xFFFFFFFFL;
            Cell = corruptCell ? new CellCoord(-1, -1) : new CellCoord((short)(payload.A & 0xFFFF), (short)((payload.A >> 16) & 0xFFFF));
            bool corrupt = payload.B < 0 || payload.B > 0xFFFF;
            Subject = corrupt ? MoveCommand.InvalidSubject : (OrderSubject)(payload.B & 0xFF);
            Flags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.B >> 8) & 0xFF);
            Units = null;
            Count = 0;
        }
    }
}
