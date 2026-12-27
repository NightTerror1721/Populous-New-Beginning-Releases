using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// Handler of <see cref="SelectUnitsCommand"/>: decodes the ids into its own buffer (allocated once) and selects those
    /// that are selectable for the acting tribe; dead, foreign and duplicate ids are skipped, and a list with none left
    /// leaves the selection as it was.
    /// </summary>
    public sealed class SelectUnitsHandler : CommandHandler<SelectUnitsCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.units";

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SelectUnitsCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads below handle this command

        /// <inheritdoc />
        protected override void Apply(in SelectUnitsCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SelectUnitsCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            return command.Mode > SelectionMode.Add || SelectUnitsCommand.ReadUnits(blob, _ids) < 0
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in SelectUnitsCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            int count = SelectUnitsCommand.ReadUnits(blob, _ids);
            context.World.Selection.SelectListed(context.Origin.Tribe, new ReadOnlySpan<EntityId>(_ids, 0, count), command.Mode);
        }
    }
}
