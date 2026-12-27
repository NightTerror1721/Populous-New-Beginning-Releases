using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Queries;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>Applies <see cref="SelectGuardsCommand"/>. Grows its id buffer only when the tribe grows.</summary>
    public sealed class SelectGuardsHandler : CommandHandler<SelectGuardsCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.guards";

        private EntityId[] _ids = new EntityId[64];

        /// <inheritdoc/>
        public override string Name => CommandName;

        /// <inheritdoc/>
        protected override CommandRejectReason Validate(in SelectGuardsCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            int side = context.World.Map.Metrics.CellsPerSide;
            return command.Cell.X < 0 || command.Cell.Z < 0 || command.Cell.X >= side || command.Cell.Z >= side
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;
        }

        /// <inheritdoc/>
        protected override void Apply(in SelectGuardsCommand command, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            EntityPool<UnitData> units = world.Entities.Units;
            int found = 0;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot) || units.AtSlot(slot).Owner != tribe || !GuardPointQuery.Uses(world, slot, command.Cell))
                {
                    continue;
                }

                if (!command.Select)
                {
                    world.Selection.Deselect(ref units.AtSlot(slot));
                    continue;
                }

                EntityId id = units.IdAt(slot);
                if (!world.Selection.IsSelectable(id, tribe))
                {
                    continue;
                }

                if (found == _ids.Length)
                {
                    Array.Resize(ref _ids, _ids.Length * 2);
                }

                _ids[found++] = id;
            }

            if (found > 0)
            {
                world.Selection.SelectListed(tribe, new ReadOnlySpan<EntityId>(_ids, 0, found), SelectionMode.Add);
            }
        }
    }
}
