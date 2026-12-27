using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// Applies <see cref="SelectShamanCommand"/>: the tribe's living shaman (<see cref="Spells.ShamanLife.ShamanOf"/>, ghosts
    /// left out) joins the selection, inside a building too (<see cref="Simulation.Selection.SelectionModel.SelectShaman"/>).
    /// Refused when the tribe has none or she may not be picked (imprisoned, sealed in the vault, dying).
    /// </summary>
    public sealed class SelectShamanHandler : CommandHandler<SelectShamanCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.shaman";

        /// <inheritdoc/>
        public override string Name => CommandName;

        /// <inheritdoc/>
        protected override CommandRejectReason Validate(in SelectShamanCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            World world = context.World;
            return world.Selection.IsShamanSelectable(world.ShamanLife.ShamanOf(tribe), tribe) ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc/>
        protected override void Apply(in SelectShamanCommand command, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            world.Selection.SelectShaman(tribe, world.ShamanLife.ShamanOf(tribe));
        }
    }
}
