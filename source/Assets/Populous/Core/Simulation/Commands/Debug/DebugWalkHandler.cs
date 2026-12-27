using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Handler of <see cref="DebugWalkCommand"/> (cheat): sets the units walking towards the destination;
    /// <see cref="StraightLineMovementSystem"/> moves them in the same tick and the next ones.
    /// </summary>
    public sealed class DebugWalkHandler : CommandHandler<DebugWalkCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "debug.walk";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugWalkCommand command, in CommandContext context)
        {
            if (command.Tribe < 1 || command.Tribe > TribeId.MaxTribes)
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (command.Unit == EntityId.None)
            {
                return CommandRejectReason.None;
            }

            EntityRegistry entities = context.World.Entities;
            var owner = TribeId.FromRaw(command.Tribe);
            bool ok = command.Unit.Kind == EntityKind.Unit
                ? entities.Units.IsAlive(command.Unit) && entities.Units.Get(command.Unit).Owner == owner
                : command.Unit.Kind == EntityKind.Vehicle && entities.Vehicles.IsAlive(command.Unit);
            return ok ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in DebugWalkCommand command, in CommandContext context)
        {
            EntityRegistry entities = context.World.Entities;
            var destination = entities.Metrics.Wrap(command.Destination);
            var tribe = TribeId.FromRaw(command.Tribe);
            if (command.Unit != EntityId.None)
            {
                Movement.MovementOrders.Begin(context.World, command.Unit, destination, context.Tick);
                return;
            }

            foreach (int slot in entities.Units.Slots)
            {
                if (entities.Units.AtSlot(slot).Owner == tribe)
                {
                    Movement.MovementOrders.Begin(context.World, entities.Units.IdAt(slot), destination, context.Tick);
                }
            }
        }
    }
}
