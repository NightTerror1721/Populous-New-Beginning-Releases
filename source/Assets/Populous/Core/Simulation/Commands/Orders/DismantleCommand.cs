using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "order.dismantle" (the original's network action 0x40): turns the acting tribe's building's dismantle mode on or off.
    /// The info popup's house sends it with <see cref="On"/> = not in the mode now. A = building id (raw), B = 1 on / 0 off.
    /// </summary>
    public struct DismantleCommand : ICommand
    {
        /// <summary>The building.</summary>
        public EntityId Building;

        /// <summary>True to turn the mode on, false to turn it off.</summary>
        public bool On;

        /// <summary>A command turning <paramref name="building"/>'s dismantle mode <paramref name="on"/> or off.</summary>
        public DismantleCommand(EntityId building, bool on)
        {
            Building = building;
            On = on;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Building.Raw);
            payload.B = On ? 1 : 0;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Building = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            On = payload.B != 0;
        }
    }
}
