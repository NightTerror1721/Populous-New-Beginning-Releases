using System;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>"selection.clear" (plan F6.2): the acting tribe deselects every unit (a right-click with nothing to query). No fields.</summary>
    public struct ClearSelectionCommand : ICommand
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
