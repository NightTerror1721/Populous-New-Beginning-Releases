using Populous.Core.Identity;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Spells
{
    /// <summary>Handles <see cref="GrantAllSpellsCommand"/> (a cheat).</summary>
    public sealed class GrantAllSpellsHandler : CommandHandler<GrantAllSpellsCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "debug.spell-grant-all";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in GrantAllSpellsCommand command, in CommandContext context) =>
            SelectionCommandFields.TryActingTribe(context, out _) ? CommandRejectReason.None : CommandRejectReason.NotAllowed;

        /// <inheritdoc />
        protected override void Apply(in GrantAllSpellsCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            World world = context.World;
            if (command.Mode == GrantAllSpellsMode.Off)
            {
                world.Spells.SetInfinite(tribe, false);
                return;
            }

            world.Spells.GrantAll(tribe);
            world.Tribes.AddMana(tribe, world.Tribes.Rules.MaxMana);
            if (command.Mode == GrantAllSpellsMode.Infinite)
            {
                world.Spells.SetInfinite(tribe, true);
            }
        }
    }
}
