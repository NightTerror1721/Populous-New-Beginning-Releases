using Populous.Core.Identity;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using Populous.Simulation.Units;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Handles <see cref="ReleaseGuardsCommand"/>. Found, the slots before it are released and it begins. A guard with only
    /// guard posts queued keeps guarding. The selection is not involved.
    /// </summary>
    public sealed class ReleaseGuardsHandler : CommandHandler<ReleaseGuardsCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "order.release-guards";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in ReleaseGuardsCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            return Release(context, tribe, false) > 0 ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in ReleaseGuardsCommand command, in CommandContext context) =>
            Release(context, context.Origin.Tribe, true);

        // The guards of the tribe that have a next order; with apply, each drops its guard orders and starts it.
        private static int Release(in CommandContext context, TribeId tribe, bool apply)
        {
            World world = context.World;
            EntityPool<UnitData> units = world.Entities.Units;
            OrderQueues queues = world.OrderQueues;
            int released = 0;
            foreach (int slot in units.Slots)
            {
                ref UnitData unit = ref units.AtSlot(slot);
                EntityId id = units.IdAt(slot);
                if (unit.Owner != tribe || units.IsDestroyRequested(id) || !LifeMachine.CanTakeOrders(in unit))
                {
                    continue;
                }

                int next = NextOrder(world, slot, in unit);
                if (next <= 0)
                {
                    continue;
                }

                released++;
                if (!apply)
                {
                    continue;
                }

                ActivityContext c = ActivityContext.For(world, id, context.Tick, context.Events);
                ActivityMachine.End(in c, ref unit, ActivityExit.Replaced);
                for (int i = 0; i < next; i++)
                {
                    queues.CompleteCurrent(slot);
                }

                OrderHandle order = queues.Current(slot);
                ActivityKind activity = ActivitySelector.ForUnitOrder(in unit, world.Orders.Get(order).Kind);
                if (!activity.IsNone && world.Activities.Contains(activity))
                {
                    ActivityMachine.Change(in c, ref unit, activity, order, ActivityExit.Replaced);
                }
            }

            return released;
        }

        // The queue position of the first order after the current guard / patrol that is neither; 0 when the unit is not
        // guarding or has none.
        private static int NextOrder(World world, int slot, in UnitData unit)
        {
            OrderQueues queues = world.OrderQueues;
            int count = queues.Count(slot);
            if (count < 2 || ActivityMachine.IsLocked(in unit) || unit.Activity.Order.IsNone || unit.Activity.Order != queues.Current(slot)
                || !IsGuard(world.Orders.Get(queues.Current(slot)).Kind))
            {
                return 0;
            }

            for (int i = 1; i < count; i++)
            {
                if (!IsGuard(world.Orders.Get(queues.At(slot, i)).Kind))
                {
                    return i;
                }
            }

            return 0;
        }

        private static bool IsGuard(OrderKind kind) => kind == OrderKind.Guard || kind == OrderKind.Patrol;
    }
}
