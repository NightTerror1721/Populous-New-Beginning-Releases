using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Spells
{
    /// <summary>Handles <see cref="MoveSiteCommand"/>: the shaman gets a <see cref="OrderKind.MoveSite"/> order (plan F9.15b D8).</summary>
    public sealed class MoveSiteHandler : CommandHandler<MoveSiteCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "shaman.move-site";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in MoveSiteCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (context.World.Definitions.Source.SpellRules.PlayerCanMoveSite == 0 || !context.World.Sites.IsEnabled(tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            return context.World.ShamanLife.ShamanOf(tribe).IsNone || !context.World.Sites[tribe].Active
                ? CommandRejectReason.WrongTarget
                : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in MoveSiteCommand command, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord point = metrics.CellCenter(metrics.WrapCell(command.Cell.X, command.Cell.Z));
            Span<EntityId> shaman = stackalloc EntityId[1];
            shaman[0] = world.ShamanLife.ShamanOf(tribe);
            OrderHandle order = world.Orders.Create(OrderRecord.Create(OrderKind.MoveSite, OrderFlags.None, tribe, point, EntityId.None, context.Tick));
            OrderIssue.Issue(world, tribe, OrderSubject.Listed, shaman, order, OrderFlags.None, context.Tick, context.Events);
            world.Orders.ReleaseIfUnreferenced(order);
        }
    }
}
