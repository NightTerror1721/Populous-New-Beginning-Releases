using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Spells
{
    /// <summary>Handles <see cref="DebugSpellCommand"/>.</summary>
    public sealed class DebugSpellHandler : CommandHandler<DebugSpellCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "debug.spell";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugSpellCommand command, in CommandContext context) =>
            command.Action > DebugSpellAction.RevokeAll
            || (command.Action != DebugSpellAction.Fill && command.Action != DebugSpellAction.RevokeAll && command.Spell >= context.World.Spells.SpellCount)
                ? CommandRejectReason.InvalidArguments : CommandRejectReason.None;

        /// <inheritdoc />
        protected override void Apply(in DebugSpellCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            switch (command.Action)
            {
                case DebugSpellAction.Grant:
                    context.World.Spells.Grant(tribe, command.Spell, SpellAvailability.ThisLevel);
                    break;
                case DebugSpellAction.Fill:
                    context.World.Spells.FillAll(tribe);
                    break;
                case DebugSpellAction.Revoke:
                    context.World.Spells.Revoke(tribe, command.Spell);
                    break;
                case DebugSpellAction.RevokeAll:
                    for (int spell = 0; spell < context.World.Spells.SpellCount; spell++)
                    {
                        context.World.Spells.Revoke(tribe, spell);
                    }

                    break;
                default:
                    context.World.Spells.AddBonusCharges(tribe, command.Spell, command.Count);
                    break;
            }
        }
    }
}
