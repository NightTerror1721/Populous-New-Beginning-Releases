using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Events;
using Populous.Simulation.Units;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Handles <see cref="DebugEffectCommand"/>.</summary>
    public sealed class DebugEffectHandler : CommandHandler<DebugEffectCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "debug.effect";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugEffectCommand command, in CommandContext context)
        {
            var content = context.World.Definitions.Content;
            int count = command.CueOnly ? content.Tables.Cues.Count : content.Effects.Count;
            return (uint)command.Index >= (uint)count ? CommandRejectReason.InvalidArguments : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in DebugEffectCommand command, in CommandContext context)
        {
            WorldCoord at = context.World.Map.Metrics.Wrap(command.At);
            if (command.CueOnly)
            {
                context.Events.Emit(EffectEvents.CueEvent(context.Tick, EntityId.None, command.Index, command.Height, 0, at));
                return;
            }

            var spawn = new EffectSpawn { Owner = context.Origin.Tribe, Target = at, Height = command.Height };
            context.World.EffectServices.Spawner.Spawn(command.Index, in spawn);
        }
    }
}
