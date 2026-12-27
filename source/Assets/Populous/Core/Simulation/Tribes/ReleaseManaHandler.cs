using Populous.Core.Identity;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Tribes
{
    /// <summary>Handler of <see cref="ReleaseManaCommand"/>: only the acting tribe's own slow mana, only while it waits.</summary>
    public sealed class ReleaseManaHandler : CommandHandler<ReleaseManaCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "mana.release";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in ReleaseManaCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            return context.World.Tribes.PendingMana(tribe) > 0 && context.World.Tribes.PendingManaDelay(tribe) > 0
                ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in ReleaseManaCommand command, in CommandContext context) =>
            context.World.Tribes.ReleaseMana(context.Origin.Tribe);
    }
}
