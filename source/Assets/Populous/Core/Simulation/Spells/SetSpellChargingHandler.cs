using Populous.Core.Identity;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Spells
{
    /// <summary>Handles <see cref="SetSpellChargingCommand"/>.</summary>
    public sealed class SetSpellChargingHandler : CommandHandler<SetSpellChargingCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "spell.charging";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SetSpellChargingCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            return command.Scope != SpellChargingScope.All && command.Spell >= context.World.Spells.SpellCount
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in SetSpellChargingCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            SpellBook book = context.World.Spells;
            switch (command.Scope)
            {
                case SpellChargingScope.One:
                    book.SetCharging(tribe, command.Spell, command.On);
                    break;
                case SpellChargingScope.All:
                    book.SetChargingAll(tribe, command.On);
                    break;
                default:
                    book.ToggleChargingOnly(tribe, command.Spell);
                    break;
            }
        }
    }
}
