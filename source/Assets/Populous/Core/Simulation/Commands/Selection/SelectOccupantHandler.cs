using System;
using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Queries;
using Populous.Simulation.Selection;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// Applies <c>selection.occupant</c> (plan F9.16): <see cref="SelectionModel.SelectInBuilding"/>; for a vehicle (F12) its riders; for a worship site (plan
    /// F12.5.7: a head, totem, obelisk, gargoyle or the vault) <see cref="SelectionModel.SelectAmong"/> the people its popup lists.
    /// </summary>
    public sealed class SelectOccupantHandler : CommandHandler<SelectOccupantCommand>
    {
        private EntityId[] _listed = new EntityId[64];

        /// <summary>The command name.</summary>
        public const string CommandName = "selection.occupant";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in SelectOccupantCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (command.Mode > SelectionMode.Toggle)
            {
                return CommandRejectReason.InvalidArguments;
            }

            World world = context.World;
            return (command.Building.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(command.Building))
                || (command.Building.Kind == EntityKind.Vehicle && world.Entities.Vehicles.IsAlive(command.Building))
                || WorshipSites.DefinitionOf(world, command.Building) != null
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in SelectOccupantCommand command, in CommandContext context)
        {
            World world = context.World;
            if (command.Building.Kind == EntityKind.Vehicle)
            {
                // A vehicle's popup (F12): its riders, as listed.
                int riders = world.Crew.RidersOf(command.Building, _listed);
                world.Selection.SelectAmong(context.Origin.Tribe, new ReadOnlySpan<EntityId>(_listed, 0, riders), command.Unit, command.Mode);
                return;
            }

            if (WorshipSites.DefinitionOf(world, command.Building) == null)
            {
                int slot = command.Building.Index;
                if (command.Building.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(command.Building)
                    && ThingInfoQuery.ListedRoster(in world.Entities.Buildings.Get(command.Building)) == RosterKind.Builders)
                {
                    // A plan's or a construction site's popup lists its builders.
                    world.Selection.SelectAmong(context.Origin.Tribe, world.Rosters.Of(slot, RosterKind.Builders), command.Unit, command.Mode);
                    return;
                }

                world.Selection.SelectInBuilding(context.Origin.Tribe, command.Building, command.Unit, command.Mode);
                return;
            }

            int need = Math.Max(_listed.Length, world.Entities.Units.HighWater);
            if (_listed.Length < need)
            {
                _listed = new EntityId[need]; // grows with the units' high water, rarely
            }

            int n = WorshipSites.ListShown(world, command.Building, context.Origin.Tribe, _listed);
            world.Selection.SelectAmong(context.Origin.Tribe, new ReadOnlySpan<EntityId>(_listed, 0, n), command.Unit, command.Mode);
        }
    }
}
