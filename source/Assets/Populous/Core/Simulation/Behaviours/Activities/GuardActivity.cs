using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Guard;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Order <c>Guard</c> (ActivityKind 18): walk to the post; near it, join its <see cref="GuardGroup"/>, whose system walks
    /// it to its slot on the ring. On its slot it stands facing along the ring, where the ring turns to, and hops when a wave
    /// reaches it; pushed far away it walks back. It never ends on its own; when a guard order is appended behind it, the run
    /// becomes a patrol (the order moves to the back of the queue and the next one starts).
    /// </summary>
    public sealed class GuardActivity : IUnitActivityHandler
    {
        /// <summary>Walking to the post.</summary>
        public const byte ToPostStep = 0;

        /// <summary>On the ring, walking to its slot.</summary>
        public const byte RingStep = 1;

        /// <summary>Standing on its slot.</summary>
        public const byte StandStep = 2;

        /// <summary>Hopping on its slot, its turn of a wave.</summary>
        public const byte HopStep = 3;

        /// <summary>A guard belongs to the ring within this many cells of the post on both axes (half the guard area + 1).</summary>
        public const int RingCells = 4;

        /// <summary>On its slot within this many world units on both axes (in the original: under 12).</summary>
        public const int OnSlotUnits = 11;

        /// <summary>Turns between two looks at how far from the post it stands.</summary>
        public const int StrayEveryTurns = 16;

        /// <summary>Farther than this from the post, world units, it walks back to it.</summary>
        public const int StrayUnits = 2048;

        /// <summary>A hop's turns (the 4 frames of the jump clip).</summary>
        public const int HopTurns = 4;

        // Activity.Timer: the slot on the ring in the low byte, the hop's turns left in the high one.
        private const int SlotMask = 0xFF;
        private const int HopShift = 8;

        /// <summary>The slot of a guard that has just come to its ring.</summary>
        internal const int NoSlot = SlotMask;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Guard;

        /// <summary>The guard's slot on its ring.</summary>
        internal static int SlotOf(in UnitActivity activity) => activity.Timer & SlotMask;

        internal static void SetSlot(ref UnitActivity activity, int slot) => activity.Timer = (ushort)((activity.Timer & ~SlotMask) | slot);

        /// <summary>The guard was sent after its slot.</summary>
        internal static void Follow(ref UnitData unit)
        {
            unit.Activity.Step = RingStep;
            SetHop(ref unit.Activity, 0);
        }

        /// <summary>
        /// True for a guard walking to its slot: come to it, it keeps walking on the spot until its next turn, so one the ring
        /// sends on every turn never drops its walk clip (in the original: sub 1 → 2 only stands at the next update).
        /// </summary>
        internal static bool WalksOn(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Guard && unit.Activity.Step == RingStep;

        /// <summary>The wave reaches the guard (in the original: its jump clip, once; with wood it only stands).</summary>
        internal static void Hop(ref UnitData unit, long tick)
        {
            unit.Activity.Step = HopStep;
            SetHop(ref unit.Activity, HopTurns);
            UnitPoses.Set(ref unit, UnitPose.Dancing, tick);
        }

        /// <summary>True when a guard at <paramref name="at"/> is near enough to <paramref name="post"/> to have a slot.</summary>
        internal static bool IsNearPost(World world, WorldCoord at, CellCoord post)
        {
            MapMetrics metrics = world.Map.Metrics;
            return IdleMoves.WithinBox(world, metrics.CellCenter(metrics.CellOf(at)), metrics.CellCenter(post), RingCells * MapMetrics.UnitsPerCell);
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Point = world.Orders.Get(a.Order).Point;
            a.Step = ToPostStep;
            a.SubTimer = 0;
            a.Timer = 0;
            MovementOrders.Begin(world, context.Id, a.Point, context.Tick);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (ActivitySelector.InGuardRun(world, context.Slot))
            {
                world.OrderQueues.CycleCurrent(context.Slot);
                return ActivityResult.Done;
            }

            GuardGroups groups = world.GuardGroups;
            CellCoord post = world.Map.Metrics.CellOf(a.Point);
            bool near = IsNearPost(world, unit.Transform.Position, post);
            if (a.Step == ToPostStep && !near)
            {
                if (!unit.Movement.IsMoving && context.Every(StrayEveryTurns))
                {
                    MovementOrders.Begin(world, context.Id, a.Point, context.Tick);
                }

                return ActivityResult.Continue;
            }

            int group = a.SubTimer - 1;
            if (a.Step == ToPostStep || group < 0 || group >= groups.Capacity || !groups[group].Active)
            {
                a.SubTimer = (ushort)(groups.GetOrAdd(post, unit.Owner) + 1);
                SetSlot(ref a, NoSlot);
                a.Step = a.Step == ToPostStep ? RingStep : a.Step;
            }

            if (context.Every(StrayEveryTurns) && world.Map.Metrics.DistanceUnits(unit.Transform.Position, a.Point) > StrayUnits)
            {
                a.Step = ToPostStep;
                SetHop(ref a, 0);
                MovementOrders.Begin(world, context.Id, a.Point, context.Tick);
                return ActivityResult.Continue;
            }

            switch (a.Step)
            {
                case RingStep:
                    if (!unit.Movement.IsMoving)
                    {
                        Stand(in context, ref unit);
                    }

                    break;
                case HopStep:
                    int left = (a.Timer >> HopShift) - 1;
                    SetHop(ref a, System.Math.Max(0, left));
                    if (left <= 0)
                    {
                        UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
                        a.Step = StandStep;
                    }

                    break;
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.Dancing || (unit.Pose == UnitPose.Walking && !unit.Movement.IsMoving))
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        // It faces a quarter turn from the post: along the ring, the way it turns.
        private static void Stand(in ActivityContext c, ref UnitData unit)
        {
            unit.Activity.Step = StandStep;
            IdleMoves.Stand(in c);
            WorldOffset d = c.World.Map.Metrics.Offset(unit.Transform.Position, unit.Activity.Point);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                MovementOrders.Face(c.World, c.Id, Angle.FromSteps(Angle.Atan2(d).Steps - Angle.QuarterTurn), StrayEveryTurns);
            }
        }

        private static void SetHop(ref UnitActivity activity, int turns) =>
            activity.Timer = (ushort)((activity.Timer & SlotMask) | (turns << HopShift));
    }
}
