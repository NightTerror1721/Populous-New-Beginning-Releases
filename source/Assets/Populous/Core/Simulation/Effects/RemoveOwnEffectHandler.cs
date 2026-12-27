using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// Handles <see cref="RemoveOwnEffectCommand"/>: ends the effect found and plays its definition's removal cue at its cell
    /// centre (the swamp: local effect 61 sparkle and sound 0x6a).
    /// </summary>
    public sealed class RemoveOwnEffectHandler : CommandHandler<RemoveOwnEffectCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "effect.remove-own";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in RemoveOwnEffectCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            return OwnEffects.FindRemovable(context.World, tribe, command.Point).IsNone ? CommandRejectReason.WrongTarget : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in RemoveOwnEffectCommand command, in CommandContext context)
        {
            World world = context.World;
            EntityId effect = OwnEffects.FindRemovable(world, context.Origin.Tribe, command.Point);
            if (effect.IsNone)
            {
                return;
            }

            ref EffectData data = ref world.Entities.Effects.Get(effect);
            int cue = world.Definitions.Content.Effects[data.Definition.Value].OwnerRemovalCue;
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord centre = metrics.CellCenter(metrics.CellOf(data.Transform.Position));
            world.EffectServices.End(effect);
            world.EffectServices.Cue(effect, cue, centre);
        }
    }
}
