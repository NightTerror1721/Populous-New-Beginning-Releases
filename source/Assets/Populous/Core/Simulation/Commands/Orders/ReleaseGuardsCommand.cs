using System;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// The player releases its guards (key N): every person of its tribe now guarding or patrolling that has a later queued
    /// order of another kind drops the guard orders before it and starts it (<see cref="ReleaseGuardsHandler"/>). No arguments.
    /// </summary>
    public struct ReleaseGuardsCommand : ICommand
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
