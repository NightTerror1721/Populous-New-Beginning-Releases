using Populous.Core.Identity;
using Populous.Simulation.Events;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// Handler of <see cref="SelectGroupCommand"/>: the origin tribe's group only (D3, D20). Replace clears the selection
    /// only when a member can be selected (the original's rule); members selected raise <c>selection.group-shown</c> (D19).
    /// </summary>
    public sealed class SelectGroupHandler : CommandHandler<SelectGroupCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.group-select";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SelectGroupCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            return command.Mode <= SelectionMode.Add && context.World.Selection.Rules.IsGroup(command.Group)
                ? CommandRejectReason.None
                : CommandRejectReason.InvalidArguments;
        }

        /// <inheritdoc />
        protected override void Apply(in SelectGroupCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            int selected = context.World.Selection.SelectGroup(tribe, command.Group, command.Mode);
            if (selected > 0)
            {
                context.Events?.Emit(GroupShownEvent.Create(context.Tick, tribe, command.Group, GroupShownKind.Recalled, selected));
            }
        }
    }
}
