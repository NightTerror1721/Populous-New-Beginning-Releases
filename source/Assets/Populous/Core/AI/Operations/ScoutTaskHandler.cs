using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Scout"/> (plan F15.5c, design module <c>scouting</c>): the units the task holds go to
    /// <see cref="AiTask.TargetPoint"/>, exploring on the way (what they see is explored for their tribe, as for a player). There = any of them
    /// within <see cref="ArriveCells"/> of it. With a vehicle in <see cref="AiTask.TargetEntity"/> they board it first, unless they are aboard.
    /// <para>
    /// A tour (<see cref="AiTask.Tours"/>) does not end there: it waits (<see cref="Waiting"/>) until the Scouting manager gives it the next
    /// place (<see cref="SetOff"/>) or lets it go (<see cref="Released"/>); a place it could not get to is told by
    /// <see cref="AiFailReason.Unreachable"/>. In a vehicle it explores from aboard: a driver who got off by a shore boards again.
    /// Any other scout task succeeds there and fails where it stops short.
    /// </para>
    /// </summary>
    public sealed class ScoutTaskHandler : IAiTaskHandler
    {
        /// <summary>Distance to the target that counts as there, in cells.</summary>
        public const int ArriveCells = 3;

        /// <summary>Longest life of a scout task that does not tour, in AI turns.</summary>
        public const int WalkTurns = 900;

        /// <summary>Longest wait for the units to get aboard, in ticks (30 s), besides the walk to the vehicle.</summary>
        public const long BoardTicks = 48 * 30;

        /// <summary>Phase of a unit on its way, on foot or in its vehicle.</summary>
        internal const byte OnItsWay = 0;

        /// <summary>Phase of a unit getting aboard.</summary>
        internal const byte Boarding = 1;

        /// <summary>Phase of a tour that got to its place (or could not) and waits for the next one.</summary>
        internal const byte Waiting = 2;

        /// <summary>Phase of a tour with a new place in <see cref="AiTask.TargetPoint"/>, not yet ordered.</summary>
        internal const byte SetOff = 3;

        /// <summary>Phase of a tour with nowhere left to go: it succeeds.</summary>
        internal const byte Released = 4;

        // Longest walk to the vehicle, in ticks a cell (2 s: twice what a brave needs on flat land).
        private const long BoardTicksPerCell = 96;

        // Times the units of a tour get aboard on the way to one place (they get off by themselves near a shore).
        private const int MostBoardings = 4;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];

        /// <summary>For scouts, or for other people on the same kind of ride (<see cref="AiTaskKind.Ferry"/>: the settlers).</summary>
        public ScoutTaskHandler(AiTaskKind kind = AiTaskKind.Scout) => Kind = kind;

        /// <inheritdoc />
        public AiTaskKind Kind { get; }

        /// <inheritdoc />
        public int DefaultTimeoutTurns => WalkTurns;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (!HasVehicle(in task))
            {
                return Go(ref task, context, count);
            }

            return Aboard(context.View, count) == count && count > 0
                ? Go(ref task, context, count) // his own vehicle: nobody has to board
                : GetAboard(ref task, context, count);
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            int count = TaskUnits.Collect(context, task, _units);
            if (count == 0)
            {
                return Lost(ref task);
            }

            switch (task.Phase)
            {
                case Boarding:
                    return Board(ref task, context, count);
                case Waiting:
                    return AiTaskStatus.Running;
                case SetOff:
                    task.FailReason = AiFailReason.None;
                    task.Refusals = 0;
                    task.Amount = 0;
                    return HasVehicle(in task) && Aboard(context.View, count) < count ? GetAboard(ref task, context, count) : Go(ref task, context, count);
                case Released:
                    return AiTaskStatus.Succeeded;
                default:
                    return Watch(ref task, context, count);
            }
        }

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
        }

        private static bool HasVehicle(in AiTask task) => task.TargetEntity.Kind == EntityKind.Vehicle && !task.TargetEntity.IsNone;

        private static AiTaskStatus Lost(ref AiTask task)
        {
            task.FailReason = AiFailReason.Lost;
            return AiTaskStatus.Failed;
        }

        // Orders the units to the target: those aboard steer their vehicle, the rest walk.
        private AiTaskStatus Go(ref AiTask task, in AiContext context, int count)
        {
            task.Phase = OnItsWay;
            if (HasVehicle(in task) && Aboard(context.View, count) == count)
            {
                MoveCommand ride = MoveCommand.ForUnits(task.TargetPoint, _units, count);
                if (!task.Tours)
                {
                    ride.Flags = OrderFlags.Force; // one way: a boat's riders jump out at the coast and walk on, a balloon's at the end
                }

                context.Orders.Send(ride, task.Id);
                return AiTaskStatus.Running;
            }

            return TaskUnits.MoveAll(context, task, task.TargetPoint, _units) == 0 ? Lost(ref task) : AiTaskStatus.Running;
        }

        private AiTaskStatus Watch(ref AiTask task, in AiContext context, int count)
        {
            bool moving = false;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.TryPosition(context.View, _units[i], out WorldCoord at)
                    && context.View.Map.Metrics.IsWithinUnits(at, task.TargetPoint, ArriveCells * MapMetrics.UnitsPerCell))
                {
                    return Reached(ref task);
                }

                moving |= !IsStill(context.View, _units[i]);
            }

            if (task.Tours && HasVehicle(in task) && Aboard(context.View, count) < count && task.Amount < MostBoardings)
            {
                return GetAboard(ref task, context, count); // a shore was near and he got off to walk on: he would lose the boat, and his life
            }

            if (moving)
            {
                return AiTaskStatus.Running;
            }

            // Stopped short (blocked path, refused order): the place was not reached.
            task.FailReason = AiFailReason.Unreachable;
            if (!task.Tours)
            {
                return AiTaskStatus.Failed;
            }

            task.Phase = Waiting;
            return AiTaskStatus.Running;
        }

        private static AiTaskStatus Reached(ref AiTask task)
        {
            if (!task.Tours)
            {
                return AiTaskStatus.Succeeded;
            }

            task.Phase = Waiting;
            return AiTaskStatus.Running;
        }

        // Orders the units aboard, with time for the walk to the vehicle.
        private AiTaskStatus GetAboard(ref AiTask task, in AiContext context, int count)
        {
            IWorldView view = context.View;
            if (count == 0 || !view.Entities.Vehicles.TryRead(task.TargetEntity, out int slot))
            {
                return Lost(ref task);
            }

            long walk = 0;
            if (TaskUnits.TryPosition(view, _units[0], out WorldCoord from))
            {
                walk = view.Map.Metrics.DistanceUnits(from, view.Entities.Vehicles.Read(slot).Transform.Position) / MapMetrics.UnitsPerCell;
            }

            context.Orders.Send(BoardCommand.ForUnits(task.TargetEntity, _units, count), task.Id);
            task.Phase = Boarding;
            task.Amount++;
            task.Timer = context.Tick + context.Clock.Ticks(BoardTicks + (walk * BoardTicksPerCell));
            return AiTaskStatus.Running;
        }

        // Everybody aboard: off to the target. The vehicle gone or the wait over: lost.
        private AiTaskStatus Board(ref AiTask task, in AiContext context, int count)
        {
            if (Aboard(context.View, count) == count)
            {
                return Go(ref task, context, count);
            }

            if (context.Tick > task.Timer || !context.View.Entities.Vehicles.TryRead(task.TargetEntity, out _))
            {
                return Lost(ref task);
            }

            if (AnyIdle(context.View, count))
            {
                // Refused (a boat still under way) or cut short: again.
                context.Orders.Send(BoardCommand.ForUnits(task.TargetEntity, _units, count), task.Id);
            }

            return AiTaskStatus.Running;
        }

        private bool AnyIdle(IWorldView view, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdle(view, _units[i]) && view.Entities.Units.TryRead(_units[i], out int slot) && !view.Entities.Units.Read(slot).InVehicle)
                {
                    return true;
                }
            }

            return false;
        }

        private int Aboard(IWorldView view, int count)
        {
            int aboard = 0;
            for (int i = 0; i < count; i++)
            {
                if (view.Entities.Units.TryRead(_units[i], out int slot) && view.Entities.Units.Read(slot).InVehicle)
                {
                    aboard++;
                }
            }

            return aboard;
        }

        // Nothing ordered: on foot, idle; aboard, no order left and the vehicle at rest.
        private static bool IsStill(IWorldView view, EntityId unit)
        {
            if (!view.Entities.Units.TryRead(unit, out int slot) || !view.Entities.Units.Read(slot).InVehicle)
            {
                return TaskUnits.IsIdle(view, unit);
            }

            return view.OrderQueues.Count(slot) == 0
                && (!view.Entities.Vehicles.TryRead(view.Entities.Units.Read(slot).Inside, out int craft) || !view.Entities.Vehicles.Read(craft).Movement.IsMoving);
        }
    }
}
