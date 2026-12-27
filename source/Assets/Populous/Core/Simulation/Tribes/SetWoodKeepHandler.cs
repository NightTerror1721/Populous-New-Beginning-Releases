using System;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Tribes
{
    /// <summary>Handles <see cref="SetWoodKeepCommand"/>.</summary>
    public sealed class SetWoodKeepHandler : CommandHandler<SetWoodKeepCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "tribe.wood-keep";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SetWoodKeepCommand command, in CommandContext context) =>
            SelectionCommandFields.TryActingTribe(context, out _) ? CommandRejectReason.None : CommandRejectReason.NotAllowed;

        /// <inheritdoc />
        protected override void Apply(in SetWoodKeepCommand command, in CommandContext context) =>
            context.World.Tribes[context.Origin.Tribe].WoodKeep = (byte)Math.Max(0, Math.Min(TribeEconomyState.MaxWoodKeep, command.Keep));
    }
}
