using Populous.Core.Spatial;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>Handler of <see cref="SelectAreaCommand"/>: an empty box leaves the selection as it was.</summary>
    public sealed class SelectAreaHandler : CommandHandler<SelectAreaCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.area";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SelectAreaCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            MapMetrics metrics = context.World.Map.Metrics;
            int half = metrics.WorldRawSize / 2;
            bool diagonalInMap = command.Diagonal.RawX >= -half && command.Diagonal.RawX <= half
                && command.Diagonal.RawZ >= -half && command.Diagonal.RawZ <= half;
            return command.HeadingCorrupt || !diagonalInMap || command.Mode > SelectionMode.Add
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in SelectAreaCommand command, in CommandContext context)
        {
            SelectionModel selection = context.World.Selection;
            MapMetrics metrics = context.World.Map.Metrics;
            GroundBox box = GroundBox.FromDrag(command.Corner, command.Diagonal, command.Heading, selection.Rules.BoxMaxSideUnits, metrics);
            selection.SelectInBox(context.Origin.Tribe, box, command.Mode);
        }
    }
}
