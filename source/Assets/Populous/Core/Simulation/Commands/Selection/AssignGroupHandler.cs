using Populous.Core.Identity;
using Populous.Simulation.Events;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// Handler of <see cref="AssignGroupCommand"/>: acts on the origin tribe's units only (plan F6, D3 and D20: a human
    /// seat, the AI or a tribe script). A group with members afterwards raises <c>selection.group-shown</c> (D19).
    /// </summary>
    public sealed class AssignGroupHandler : CommandHandler<AssignGroupCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.group-assign";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in AssignGroupCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            return context.World.Selection.Rules.IsGroup(command.Group) ? CommandRejectReason.None : CommandRejectReason.InvalidArguments;
        }

        /// <inheritdoc />
        protected override void Apply(in AssignGroupCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            int members = context.World.Selection.AssignGroup(tribe, command.Group);
            if (members > 0)
            {
                context.Events?.Emit(GroupShownEvent.Create(context.Tick, tribe, command.Group, GroupShownKind.Assigned, members));
            }
        }
    }
}
