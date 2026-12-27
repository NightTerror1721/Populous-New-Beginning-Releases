using Populous.Core.Identity;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Applies <see cref="DebugWoodSinkCommand"/> to the debug wood consumers (cheat, plan F8.5): the sink belongs to the acting tribe.</summary>
    public sealed class DebugWoodSinkHandler : CommandHandler<DebugWoodSinkCommand>
    {
        /// <summary>The command's name.</summary>
        public const string CommandName = "debug.wood-sink";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugWoodSinkCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            return context.World.Entities.IsAlive(command.Target) ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in DebugWoodSinkCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            context.World.DebugWoodConsumers.Set(command.Target, tribe, command.Units);
        }
    }
}
