using System;
using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Applies <c>order.leave</c>: every selected person of the acting tribe inside a building (or every listed one) comes out
    /// where it went in and walks out through the door (<see cref="HutOccupancy.Leave"/>).
    /// </summary>
    public sealed class LeaveBuildingHandler : CommandHandler<LeaveBuildingCommand>
    {
        /// <summary>The command name.</summary>
        public const string CommandName = "order.leave";

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in LeaveBuildingCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in LeaveBuildingCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in LeaveBuildingCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (command.Subject == OrderSubject.Selection)
            {
                return CommandRejectReason.None;
            }

            return command.Subject == OrderSubject.Listed && UnitListBlob.Read(blob, _ids) > 0
                ? CommandRejectReason.None
                : CommandRejectReason.InvalidArguments;
        }

        /// <inheritdoc />
        protected override void Apply(in LeaveBuildingCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            EntityPool<UnitData> units = world.Entities.Units;
            if (command.Subject == OrderSubject.Listed)
            {
                int listed = Math.Max(0, UnitListBlob.Read(blob, _ids));
                for (int i = 0; i < listed; i++)
                {
                    EntityId id = _ids[i];
                    if (units.IsAlive(id) && units.Get(id).Owner == tribe && units.Get(id).InBuilding)
                    {
                        HutOccupancy.Leave(world, id, context.Tick, context.Events);
                    }
                }

                return;
            }

            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Selected && unit.Owner == tribe && unit.InBuilding)
                {
                    HutOccupancy.Leave(world, units.IdAt(slot), context.Tick, context.Events);
                }
            }
        }
    }
}
