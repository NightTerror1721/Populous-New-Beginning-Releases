using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// A guard order in a run of two or more (ActivityKind 19): walk to the post, then the order moves to the back of the queue
    /// and the next post starts, so the unit walks the posts in click order and starts over.
    /// </summary>
    public sealed class PatrolActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Turns between two looks at whether the post is reached.</summary>
        public const int CheckEveryTurns = 4;

        /// <summary>Turns into a leg, and between tries, before a patroller looks for company (<see cref="PatrolGroups"/>).</summary>
        public const int JoinEveryTurns = 24;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Patrol;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            a.Point = context.World.Orders.Get(a.Order).Point;
            a.Timer = 0;
            MovementOrders.Begin(context.World, context.Id, a.Point, context.Tick);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Timer = a.Timer < ushort.MaxValue ? (ushort)(a.Timer + 1) : a.Timer;
            if (a.Timer % JoinEveryTurns == 0)
            {
                PatrolGroups.TryJoin(world, context.Id, ref unit, context.Tick);
            }

            if (unit.Movement.IsMoving && !context.Every(CheckEveryTurns))
            {
                return ActivityResult.Continue;
            }

            // Within its type's reach on both axes.
            int reach = System.Math.Max(1, world.Definitions.Unit(unit.Definition).Combat.ActionReachUnits) - 1;
            bool reached = IdleMoves.WithinBox(world, unit.Transform.Position, a.Point, reach);
            if (!reached && unit.Movement.IsMoving)
            {
                return ActivityResult.Continue;
            }

            if (reached)
            {
                context.Events.Emit(PatrolPointReachedEvent.Create(context.Tick, unit.Owner, unit.Activity.Point));
            }

            // Reached, or the walk ended short of it: on to the next post.
            world.OrderQueues.CycleCurrent(context.Slot);
            return ActivityResult.Done;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }
    }
}
