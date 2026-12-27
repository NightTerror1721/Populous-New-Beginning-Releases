using System;
using Populous.Core.Identity;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// The selected people scatter: each walks off along a random heading for <c>behaviour.scatter.turns</c> turns, then takes
    /// its orders up again. People inside, fighting or not on their feet stay. A listed subject carries its ids in the blob
    /// (<see cref="UnitListBlob"/>).
    /// </summary>
    public struct ScatterCommand : ICommand
    {
        /// <summary>Who.</summary>
        public OrderSubject Subject;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>The selection scatters.</summary>
        public static ScatterCommand ForSelection() => new ScatterCommand { Subject = OrderSubject.Selection };

        /// <summary>The first <paramref name="count"/> ids of <paramref name="units"/> scatter (plan F15.8b: the AI's listed orders).</summary>
        public static ScatterCommand ForUnits(EntityId[] units, int count) =>
            new ScatterCommand { Subject = OrderSubject.Listed, Units = units, Count = count };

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
            Subject = payload.A < 0 || payload.A > 0xFF ? MoveCommand.InvalidSubject : (OrderSubject)payload.A;
            Units = null;
            Count = 0;
        }
    }
}
