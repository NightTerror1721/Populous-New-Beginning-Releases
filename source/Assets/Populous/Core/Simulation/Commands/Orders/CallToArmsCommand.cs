using System;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// The player sounds the call to arms: every drum tower of its tribe held by a warrior that sees an enemy sends the tribe's
    /// people around it to attack (<see cref="Combat.CallToArms"/>). No arguments.
    /// </summary>
    public struct CallToArmsCommand : ICommand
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
