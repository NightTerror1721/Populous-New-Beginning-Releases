using System;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.shaman": the acting tribe adds its shaman to the selection, from her panel portrait (person type 7; so never
    /// a ghost). No fields.
    /// </summary>
    public struct SelectShamanCommand : ICommand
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
