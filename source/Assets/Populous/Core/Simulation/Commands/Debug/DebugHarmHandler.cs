using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Events;
using Populous.Simulation.Units;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Handles <see cref="DebugHarmCommand"/>.</summary>
    public sealed class DebugHarmHandler : CommandHandler<DebugHarmCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "debug.harm";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugHarmCommand command, in CommandContext context) =>
            command.Target.Kind != EntityKind.Unit || !context.World.Harm.IsHarmable(command.Target) ? CommandRejectReason.WrongTarget : CommandRejectReason.None;

        /// <inheritdoc />
        protected override void Apply(in DebugHarmCommand command, in CommandContext context)
        {
            var source = new DamageSource(context.Origin.Tribe, EntityId.None, command.Death);
            if (command.Amount == 0)
            {
                context.World.Harm.Kill(command.Target, in source);
            }
            else
            {
                context.World.Harm.Damage(command.Target, command.Amount, in source);
            }
        }
    }
}
