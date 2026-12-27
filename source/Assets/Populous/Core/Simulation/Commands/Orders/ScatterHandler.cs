using System;
using Populous.Core.Identity;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Handles <see cref="ScatterCommand"/> (selection or listed subject; plan F11.11, F15.8b). The selection stays.</summary>
    public sealed class ScatterHandler : CommandHandler<ScatterCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "order.scatter";

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in ScatterCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in ScatterCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in ScatterCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed)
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

            var count = new Count();
            OrderSubjects.ForEach(context.World, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), ref count);
            return count.Able > 0 ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in ScatterCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            int listed = 0;
            if (command.Subject == OrderSubject.Listed)
            {
                listed = Math.Max(0, UnitListBlob.Read(blob, _ids));
            }

            var scatter = new Scatterer(context.World);
            OrderSubjects.ForEach(context.World, context.Origin.Tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), ref scatter);
        }

        private struct Count : IOrderUnitVisitor
        {
            public int Able;

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (ScatterActivity.CanScatter(in unit))
                {
                    Able++;
                }
            }
        }

        private readonly struct Scatterer : IOrderUnitVisitor
        {
            private readonly World _world;

            public Scatterer(World world) => _world = world;

            public void Visit(EntityId id, ref UnitData unit) => ScatterActivity.Begin(_world, id);
        }
    }
}
