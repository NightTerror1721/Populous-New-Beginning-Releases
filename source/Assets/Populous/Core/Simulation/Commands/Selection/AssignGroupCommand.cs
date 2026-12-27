using System;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.group-assign" (plan F6.6): the acting tribe's command group becomes exactly its selection (Shift + key); an
    /// empty selection empties the group. A = group (1 … the match's command groups).
    /// </summary>
    public struct AssignGroupCommand : ICommand
    {
        /// <summary>The group.</summary>
        public int Group;

        /// <summary>A command.</summary>
        public AssignGroupCommand(int group)
        {
            Group = group;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Group;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Group = SelectionCommandFields.ReadGroup(payload.A);
        }
    }
}
