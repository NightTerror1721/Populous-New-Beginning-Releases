using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Triggers
{
    /// <summary>
    /// Handler of <see cref="LandRewardCommand"/>: brings the reveal's <c>grantTurns</c> down to its current phase age, so the
    /// grant step runs on the effect's next turn. Only the beneficiary may land it, only before the grant and after the
    /// announcement; any effect with the parameter qualifies (data, no effect id in code).
    /// </summary>
    public sealed class LandRewardHandler : CommandHandler<LandRewardCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "reward.land";

        /// <summary>The effect parameter giving the grant turn.</summary>
        public const string GrantParam = "grantTurns";

        /// <summary>The effect parameter giving the announcement turn (the landing never comes before it).</summary>
        public const string RevealParam = "revealTurns";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in LandRewardCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            return Slot(context.World, command.Effect, tribe, out _) ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in LandRewardCommand command, in CommandContext context)
        {
            World world = context.World;
            if (!Slot(world, command.Effect, context.Origin.Tribe, out int offset))
            {
                return;
            }

            int age = world.Entities.Effects.Get(command.Effect).PhaseAge;
            world.EffectServices.Arena.Slice(offset, 1)[0] = Math.Max(age, 0);
        }

        // The arena word of the effect's grant turn, when the tribe may still land it.
        private static bool Slot(World world, EntityId effect, TribeId tribe, out int offset)
        {
            offset = -1;
            EntityPool<EffectData> pool = world.Entities.Effects;
            if (effect.IsNone || !pool.IsAlive(effect))
            {
                return false;
            }

            ref EffectData data = ref pool.Get(effect);
            if (data.Beneficiary != tribe || data.Phase != 0 || data.ArgsOffset < 0 || (data.Flags & EffectFlags.Ending) != 0)
            {
                return false;
            }

            CompiledEffect compiled = world.EffectServices.Content.Effects[data.Definition.Value];
            int grant = Array.IndexOf(compiled.ParamNames, GrantParam);
            if (grant < 0)
            {
                return false;
            }

            EffectStateArena arena = world.EffectServices.Arena;
            int reveal = Array.IndexOf(compiled.ParamNames, RevealParam);
            int revealAt = reveal >= 0 ? arena.Slice(data.ArgsOffset + reveal, 1)[0] : 0;
            int grantAt = arena.Slice(data.ArgsOffset + grant, 1)[0];
            if (data.PhaseAge <= revealAt || data.PhaseAge >= grantAt)
            {
                return false; // not announced yet, or already granted
            }

            offset = data.ArgsOffset + grant;
            return true;
        }
    }
}
