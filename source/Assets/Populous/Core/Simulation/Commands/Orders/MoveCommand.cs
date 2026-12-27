using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "order.move" (plan F6.5): the subject's units walk to <see cref="Destination"/> (in a straight line until F7 brings
    /// paths). A = destination raw x, B = destination raw z, C = subject | flags &lt;&lt; 8. A
    /// <see cref="OrderSubject.Listed"/> order carries its ids in the blob (<see cref="UnitListBlob"/>).
    /// </summary>
    /// <remarks>
    /// Submitting a listed order reads <see cref="Count"/> ids from <see cref="Units"/>, a buffer the caller owns and
    /// reuses (no allocation per command). The handler reads the ids from the blob, never from these fields.
    /// </remarks>
    public struct MoveCommand : ICommand
    {
        /// <summary>A subject value no handler accepts (what a corrupt field reads as).</summary>
        internal const OrderSubject InvalidSubject = (OrderSubject)byte.MaxValue;

        /// <summary>Where the units go (wrapped when applied).</summary>
        public WorldCoord Destination;

        /// <summary>Who the order is for.</summary>
        public OrderSubject Subject;

        /// <summary>Its options.</summary>
        public OrderFlags Flags;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>An order for the acting tribe's selection.</summary>
        public static MoveCommand ForSelection(WorldCoord destination, OrderFlags flags) => new MoveCommand
        {
            Destination = destination,
            Subject = OrderSubject.Selection,
            Flags = flags,
        };

        /// <summary>An order for the first <paramref name="count"/> ids of <paramref name="units"/> (scripts, AI).</summary>
        public static MoveCommand ForUnits(WorldCoord destination, EntityId[] units, int count) => new MoveCommand
        {
            Destination = destination,
            Subject = OrderSubject.Listed,
            Units = units,
            Count = count,
        };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Destination.RawX;
            payload.B = Destination.RawZ;
            payload.C = (long)(byte)Subject | ((long)(byte)Flags << 8);
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Destination = WorldCoord.FromRaw(unchecked((int)payload.A), unchecked((int)payload.B));
            bool corrupt = payload.C < 0 || payload.C > 0xFFFF;
            Subject = corrupt ? InvalidSubject : (OrderSubject)(payload.C & 0xFF);
            Flags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.C >> 8) & 0xFF);
            Units = null;
            Count = 0;
        }
    }
}
