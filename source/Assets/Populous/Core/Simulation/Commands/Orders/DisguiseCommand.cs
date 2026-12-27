using System;
using Populous.Core.Identity;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// The selected spies disguise as a tribe (the original command 16, given by clicking a tribe's icon with only spies
    /// selected): the disguise shows after <c>behaviour.spy.disguiseTurns</c>. Their own tribe takes the disguise off. Other
    /// units of the selection are left as they are. A listed subject carries its ids in the blob (<see cref="UnitListBlob"/>).
    /// </summary>
    public struct DisguiseCommand : ICommand
    {
        /// <summary>The tribe to look like (the acting tribe: show their own again).</summary>
        public TribeId Tribe;

        /// <summary>Who.</summary>
        public OrderSubject Subject;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>The selection disguises as <paramref name="tribe"/>.</summary>
        public static DisguiseCommand ForSelection(TribeId tribe) => new DisguiseCommand { Tribe = tribe, Subject = OrderSubject.Selection };

        /// <summary>The spies among the first <paramref name="count"/> ids of <paramref name="units"/> disguise as <paramref name="tribe"/> (plan F15.8b).</summary>
        public static DisguiseCommand ForUnits(TribeId tribe, EntityId[] units, int count) =>
            new DisguiseCommand { Tribe = tribe, Subject = OrderSubject.Listed, Units = units, Count = count };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Tribe.Raw;
            payload.B = (byte)Subject;
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            bool corrupt = payload.A < 0 || payload.A > TribeId.MaxTribes || payload.B < 0 || payload.B > 0xFF;
            Tribe = corrupt ? TribeId.Neutral : TribeId.FromRaw((int)payload.A);
            Subject = corrupt ? MoveCommand.InvalidSubject : (OrderSubject)payload.B;
            Units = null;
            Count = 0;
        }
    }
}
