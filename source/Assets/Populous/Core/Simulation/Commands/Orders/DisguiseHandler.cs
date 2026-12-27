using System;
using Populous.Core.Identity;
using Populous.Simulation.Combat;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Handles <see cref="DisguiseCommand"/> (selection or listed subject; plan F11.10, F15.8b). The selection stays.</summary>
    public sealed class DisguiseHandler : CommandHandler<DisguiseCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "order.disguise";

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DisguiseCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in DisguiseCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DisguiseCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed) || command.Tribe.IsNeutral)
            {
                return CommandRejectReason.InvalidArguments;
            }

            int listed = 0;
            if (command.Subject == OrderSubject.Listed)
            {
                listed = UnitListBlob.Read(blob, _ids);
            }

            if (listed < 0)
            {
                return CommandRejectReason.InvalidArguments;
            }

            var count = new SpyCount(context.World);
            OrderSubjects.ForEach(context.World, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), ref count);
            return count.Spies > 0 ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in DisguiseCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            int listed = 0;
            if (command.Subject == OrderSubject.Listed)
            {
                listed = Math.Max(0, UnitListBlob.Read(blob, _ids));
            }

            var apply = new Disguiser(context.World, command.Tribe);
            OrderSubjects.ForEach(context.World, context.Origin.Tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), ref apply);
        }

        private struct SpyCount : IOrderUnitVisitor
        {
            private readonly World _world;

            public SpyCount(World world)
            {
                _world = world;
                Spies = 0;
            }

            public int Spies;

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (Disguise.CanDisguise(_world, in unit))
                {
                    Spies++;
                }
            }
        }

        private readonly struct Disguiser : IOrderUnitVisitor
        {
            private readonly World _world;
            private readonly TribeId _tribe;

            public Disguiser(World world, TribeId tribe)
            {
                _world = world;
                _tribe = tribe;
            }

            public void Visit(EntityId id, ref UnitData unit) => Disguise.Set(_world, id, _tribe);
        }
    }
}
