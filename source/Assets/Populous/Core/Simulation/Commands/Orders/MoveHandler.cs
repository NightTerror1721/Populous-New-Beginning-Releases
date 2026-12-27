using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Handler of <see cref="MoveCommand"/> (plan F6.5, F8.3). The acting tribe is the origin's (a neutral origin is refused).
    /// One shared move record is made for the command and given to each unit of the subject through its order queue
    /// (<see cref="OrderIssue"/>): a plain order replaces the queue and the unit starts walking now (its <c>move-order</c>
    /// activity); with <see cref="OrderFlags.Queue"/> (Ctrl) it is appended and walks when its turn comes; a full queue refuses
    /// it for that unit (<c>order.refused</c>). Units that start now walk in groups as in F7. Then <c>order.issued</c> reports
    /// the order with the units that took it, and a selection order without <see cref="OrderFlags.KeepSelection"/> clears the
    /// tribe's selection, as the original does after an accepted order. An order that reaches no unit (an empty selection, a
    /// list of dead or foreign ids) is refused, so it changes nothing.
    /// </summary>
    public sealed class MoveHandler : CommandHandler<MoveCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "order.move";

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in MoveCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads below handle this command

        /// <inheritdoc />
        protected override void Apply(in MoveCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in MoveCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~KnownFlags) != 0)
            {
                return CommandRejectReason.InvalidArguments;
            }

            int listed = 0;
            switch (command.Subject)
            {
                case OrderSubject.Selection:
                    break;
                case OrderSubject.Listed:
                    listed = UnitListBlob.Read(blob, _ids);
                    if (listed < 0)
                    {
                        return CommandRejectReason.InvalidArguments;
                    }

                    break;
                default:
                    return CommandRejectReason.InvalidArguments;
            }

            return OrderSubjects.Count(context.World, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed)) > 0
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in MoveCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? UnitListBlob.Read(blob, _ids) : 0;
            WorldCoord destination = context.World.Entities.Metrics.Wrap(command.Destination);
            World world = context.World;
            OrderHandle order = world.Orders.Create(OrderRecord.Create(OrderKind.Move, command.Flags, tribe, destination, EntityId.None,
                context.Tick));
            var walk = new Walk(world, context.Tick, world.Entities.Definitions.Source.Avoidance.MaxGroupMembers);
            int count = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, Math.Max(listed, 0)), order,
                command.Flags, context.Tick, context.Events, ref walk);
            world.Orders.ReleaseIfUnreferenced(order);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.Move, destination, count));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                context.World.Selection.Clear(tribe);
            }
        }

        // The units that start walking now (their move-order activity began the walk): those of one order walk in groups of up
        // to 12 at the pace of the group's first member × 17/16 (no slowest-member rule, the original has none).
        private struct Walk : IOrderUnitVisitor
        {
            private readonly World _world;
            private readonly long _tick;
            private readonly int _groupSize;
            private int _member;
            private int _pace;
            private int _formation;

            public Walk(World world, long tick, int groupSize)
            {
                _world = world;
                _tick = tick;
                _groupSize = groupSize;
                _member = 0;
                _pace = 0;
                _formation = -1;
            }

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (!_world.Movers.TryGet(id, out _, out _))
                {
                    return;
                }

                var stats = _world.Entities.Definitions.UnitMovement(unit.Definition);
                if (_member % _groupSize == 0)
                {
                    _pace = (int)((long)stats.BaseSpeed * stats.Profile.GroupPaceNumerator / 16);
                    _formation = -1;
                }

                unit.Movement.CruiseSpeed = _pace;
                unit.Movement.Speed = _pace;

                // People walking somewhere form a group 24 turns into the walk; the shaman ordered next to where she stands
                // stays put and is not part of it.
                if (stats.Domain == Populous.Data.Definitions.MovementDomain.Land && unit.Movement.IsMoving)
                {
                    if (_formation < 0)
                    {
                        _formation = _world.Formations.Create(unit.Movement.Goal, _pace,
                            _tick + (Movement.FormationRules.FormAfterTurns * stats.TicksPerTurn));
                    }

                    if (_formation >= 0)
                    {
                        _world.Formations.Add(_formation, id, ref unit.Movement);
                    }
                }

                _member++;
            }
        }
    }
}
