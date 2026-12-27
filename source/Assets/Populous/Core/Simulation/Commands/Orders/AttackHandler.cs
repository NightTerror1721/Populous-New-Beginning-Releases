using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Handles <see cref="AttackCommand"/> (plan F11.5): checks the target (an enemy unit that can be attacked, an enemy
    /// building standing or going up) or the area, creates one shared <see cref="OrderKind.Attack"/> order and gives it to the
    /// units. An area attack takes enemy buildings too.
    /// </summary>
    public sealed class AttackHandler : CommandHandler<AttackCommand>
    {
        /// <summary>Registered command name.</summary>
        public const string CommandName = "order.attack";

        /// <summary>Largest area radius, cells.</summary>
        public const int MaxRadiusCells = 32;

        private const OrderFlags KnownFlags = OrderFlags.KeepSelection | OrderFlags.Queue | OrderFlags.Force;

        private readonly EntityId[] _ids = new EntityId[OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in AttackCommand command, in CommandContext context) =>
            CommandRejectReason.InvalidArguments; // never used: the blob overloads handle this command

        /// <inheritdoc />
        protected override void Apply(in AttackCommand command, in CommandContext context)
        {
        }

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in AttackCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            World world = context.World;
            MapMetrics metrics = world.Map.Metrics;
            if ((command.Flags & ~KnownFlags) != 0 || (command.Subject != OrderSubject.Selection && command.Subject != OrderSubject.Listed)
                || command.RadiusCells < 0 || command.RadiusCells > MaxRadiusCells)
            {
                return CommandRejectReason.InvalidArguments;
            }

            if (command.Target.IsNone)
            {
                if (command.RadiusCells < 1 || command.Point.RawX < 0 || command.Point.RawZ < 0 || command.Point.RawX >= metrics.WorldRawSize
                    || command.Point.RawZ >= metrics.WorldRawSize)
                {
                    return CommandRejectReason.InvalidArguments;
                }
            }
            else if (!AttackTargets.IsOrderTarget(world, tribe, command.Target) && !AttackTargets.IsRiderTarget(world, tribe, command.Target))
            {
                return CommandRejectReason.WrongTarget;
            }
            else if (!Visibility.VisibilityGate.MayTarget(world, tribe, command.Target))
            {
                return CommandRejectReason.NotVisible;
            }

            int listed = command.Subject == OrderSubject.Listed ? UnitListBlob.Read(blob, _ids) : 0;
            if (listed < 0)
            {
                return CommandRejectReason.InvalidArguments;
            }

            return OrderSubjects.Count(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed)) > 0
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in AttackCommand command, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int listed = command.Subject == OrderSubject.Listed ? Math.Max(0, UnitListBlob.Read(blob, _ids)) : 0;
            WorldCoord point = command.Target.IsNone ? command.Point : AttackTargets.PositionOf(world, command.Target);
            if (command.Target.Kind == EntityKind.Building
                && SpyOrders.AllSpies(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed)))
            {
                // Only spies: they sabotage it (in the original: command 15 SABOTAGE instead of 19).
                OrderHandle sabotage = world.Orders.Create(OrderRecord.Create(OrderKind.Sabotage, command.Flags, tribe, point, command.Target, context.Tick));
                int saboteurs = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), sabotage, command.Flags,
                    context.Tick, context.Events);
                world.Orders.ReleaseIfUnreferenced(sabotage);
                context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.Sabotage, point, saboteurs));
                if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
                {
                    world.Selection.Clear(tribe);
                }

                return;
            }

            AttackOptions options = command.Target.IsNone ? AttackOptions.Buildings : AttackOptions.None;
            if (command.Target.Kind == EntityKind.Unit
                && !Preaching.IsBeingWonBy(world.Entities, world.Relations, tribe, in world.Entities.Units.Get(command.Target)))
            {
                options |= AttackOptions.SpareListener;
            }

            OrderHandle attack = world.Orders.Create(OrderRecord.Attack(command.Flags, tribe, point, command.Target, command.RadiusCells, options,
                context.Tick));
            int taken = OrderIssue.Issue(world, tribe, command.Subject, new ReadOnlySpan<EntityId>(_ids, 0, listed), attack, command.Flags, context.Tick,
                context.Events);
            world.Orders.ReleaseIfUnreferenced(attack);
            context.Events?.Emit(OrderIssuedEvent.Create(context.Tick, tribe, OrderKind.Attack, point, taken));
            if (command.Subject == OrderSubject.Selection && (command.Flags & OrderFlags.KeepSelection) == 0)
            {
                world.Selection.Clear(tribe);
            }
        }
    }
}
