using System;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The shaman-death sparkles landed on the local tribe's shaman: its waiting slow mana (a killed shaman's share) starts to
    /// flow now ("mana.release"; not in network games).
    /// </summary>
    public struct ReleaseManaCommand : ICommand
    {
        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
        }
    }
}
