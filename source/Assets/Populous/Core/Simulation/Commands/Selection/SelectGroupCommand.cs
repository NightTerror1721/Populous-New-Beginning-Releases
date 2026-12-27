using System;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.group-select" (plan F6.6): the acting tribe selects the members of a command group (key: Replace; Ctrl + key:
    /// Add; Alt + key: Replace after the camera jumps). A = group, B = mode (Toggle is refused).
    /// </summary>
    public struct SelectGroupCommand : ICommand
    {
        /// <summary>The group.</summary>
        public int Group;

        /// <summary>Replace or Add.</summary>
        public SelectionMode Mode;

        /// <summary>A command.</summary>
        public SelectGroupCommand(int group, SelectionMode mode)
        {
            Group = group;
            Mode = mode;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Group;
            payload.B = (long)Mode;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Group = SelectionCommandFields.ReadGroup(payload.A);
            Mode = SelectionCommandFields.ReadMode(payload.B);
        }
    }
}
