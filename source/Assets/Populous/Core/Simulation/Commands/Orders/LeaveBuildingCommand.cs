using System;
using Populous.Core.Identity;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "order.leave": the acting tribe's selected people inside buildings come out; a listed subject (the AI, scripts: plan
    /// F15.5) names them instead. A = subject (0 = selection, so a default command is the player's); a listed subject carries
    /// its ids in the blob (<see cref="UnitListBlob"/>).
    /// </summary>
    public struct LeaveBuildingCommand : ICommand
    {
        /// <summary>Who the order is for.</summary>
        public OrderSubject Subject;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>The first <paramref name="count"/> ids of <paramref name="units"/> come out of their buildings.</summary>
        public static LeaveBuildingCommand ForUnits(EntityId[] units, int count) =>
            new LeaveBuildingCommand { Subject = OrderSubject.Listed, Units = units, Count = count };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (byte)Subject;
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Subject = payload.A < 0 || payload.A > byte.MaxValue ? MoveCommand.InvalidSubject : (OrderSubject)payload.A;
            Units = null;
            Count = 0;
        }
    }
}
