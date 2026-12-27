using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>listen</c> (state 23 BEING_PREACHED): an enemy taken in by a sermon (<see cref="Preaching.Capture"/>;
    /// <see cref="UnitActivity.Target"/> = the preacher) walks to the free seat nearest to it around the preacher
    /// (<see cref="Preaching.FreeSeat"/>; none → it stays where it is), faces the preacher, may sit down (its carried wood
    /// dropped as piles) and listens. Every turn, whatever it does, its countdown (<see cref="UnitActivity.Timer"/>) runs; at 0
    /// one roll in <c>convertChance</c> converts it (<see cref="Preaching.Convert"/>) while the preacher's tribe has room, else
    /// it rolls again in <c>convertTurns</c> ± an eighth; while the preacher's tribe is full a successful roll is tried again
    /// every turn. It leaves (back to its order or idle) when the preacher stops preaching, dies or moves.
    /// <see cref="UnitActivity.SubTimer"/> = its seat + 1.
    /// </summary>
    public sealed class ListenActivity : IUnitActivityHandler
    {
        /// <summary>Choosing a seat (sub 0).</summary>
        public const byte PickSeatStep = 0;

        /// <summary>Walking to it (sub 1).</summary>
        public const byte WalkStep = 1;

        /// <summary>On its seat (or where it stands): facing the preacher (sub 2).</summary>
        public const byte FaceStep = 2;

        /// <summary>Standing, listening (sub 3).</summary>
        public const byte StandStep = 3;

        /// <summary>Sitting down (sub 4).</summary>
        public const byte SitStep = 4;

        /// <summary>Seated (sub 5).</summary>
        public const byte SeatedStep = 5;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Listen;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            unit.Activity.Timer = NextRoll(context.World);
            if (unit.Movement.IsMoving)
            {
                MovementOrders.Stop(context.World, context.Id, context.Tick);
            }

            UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId preacher = a.Target;
            if (!Preaching.IsPreachingSeated(world, preacher) || unit.Movement.IsOffFeet)
            {
                return ActivityResult.Done;
            }

            // The countdown runs in every sub-state.
            if (a.Timer > 0)
            {
                a.Timer--;
            }

            // A tribe that gave up does not hold out: converted at once, even by a full tribe.
            if (world.Tribes[unit.Owner].GaveUp)
            {
                if (Preaching.Convert(in context, ref unit, preacher))
                {
                    return ActivityResult.Continue; // removed
                }
            }
            else if (a.Timer == 0)
            {
                PreachRules rules = world.Definitions.Source.Behaviour.Preach;
                if (world.Rng.NextInt(rules.ConvertChance) == 1)
                {
                    TribeId tribe = world.Entities.Units.Get(preacher).Owner;
                    if (!Preaching.HasRoom(world, tribe))
                    {
                        a.Timer = 1; // the preacher's tribe is full: it keeps listening and rolls again next turn
                    }
                    else if (Preaching.Convert(in context, ref unit, preacher))
                    {
                        return ActivityResult.Continue; // removed
                    }
                }

                if (a.Timer == 0)
                {
                    a.Timer = NextRoll(world);
                }
            }

            switch (a.Step)
            {
                case PickSeatStep:
                    PickSeat(in context, ref unit, preacher);
                    break;
                case WalkStep:
                    Walk(in context, ref unit, preacher);
                    break;
                case FaceStep:
                    Face(world, context.Id, in unit, preacher, context.Tick);
                    ActivityMachine.NextStep(ref a, StandStep);
                    break;
                case StandStep:
                    PreachRules sit = world.Definitions.Source.Behaviour.Preach;
                    if (context.Every(sit.SitEveryTurns) && world.Rng.NextInt(2) == 0)
                    {
                        UnitPoses.Set(ref unit, UnitPose.Sitting, context.Tick);
                        ActivityMachine.NextStep(ref a, SitStep);
                    }

                    break;
                case SitStep:
                    long turns = (context.Tick - unit.PoseSinceTick) / System.Math.Max(1, context.TicksPerTurn);
                    if (turns >= world.Definitions.Source.Behaviour.Preach.SitTurns)
                    {
                        Wood.Drop(world, context.Id, ref unit, unit.Transform.Position, context.Tick, context.Events);
                        ActivityMachine.NextStep(ref a, SeatedStep);
                    }

                    break;
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.Sitting)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        // convertTurns + rand(convertTurns / 8) − convertTurns / 16 (≈ 188 … 212).
        private static ushort NextRoll(World world)
        {
            int turns = world.Definitions.Source.Behaviour.Preach.ConvertTurns;
            int roll = turns + world.Rng.NextInt(System.Math.Max(1, turns >> 3)) - (turns >> 4);
            return (ushort)System.Math.Max(1, System.Math.Min(ushort.MaxValue, roll));
        }

        // Sub 0: the free seat nearest to it, or none (it then stands where it is).
        private static void PickSeat(in ActivityContext c, ref UnitData unit, EntityId preacher)
        {
            World world = c.World;
            int seat = Preaching.FreeSeat(world, preacher, c.Id);
            if (seat < 0)
            {
                unit.Activity.SubTimer = 0;
                MovementOrders.Stop(world, c.Id, c.Tick);
                UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
                ActivityMachine.NextStep(ref unit.Activity, FaceStep);
                return;
            }

            unit.Activity.SubTimer = (ushort)(seat + 1);
            MovementOrders.Begin(world, c.Id, Preaching.SeatPoint(world, world.Entities.Units.Get(preacher).Transform.Position, seat), c.Tick, true);
            ActivityMachine.NextStep(ref unit.Activity, WalkStep);
        }

        // Sub 1: every two turns, near its seat (seatReachUnits on both axes) it takes it, or picks again when another got there first.
        private static void Walk(in ActivityContext c, ref UnitData unit, EntityId preacher)
        {
            World world = c.World;
            if (!c.Every(2))
            {
                return;
            }

            int seat = unit.Activity.SubTimer - 1;
            WorldCoord point = Preaching.SeatPoint(world, world.Entities.Units.Get(preacher).Transform.Position, seat);
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, point);
            int reach = world.Definitions.Source.Behaviour.Preach.SeatReachUnits;
            bool near = System.Math.Abs((long)d.RawX >> WorldCoord.SubUnitBits) <= reach && System.Math.Abs((long)d.RawZ >> WorldCoord.SubUnitBits) <= reach;
            if (!near)
            {
                if (!unit.Movement.IsMoving)
                {
                    ActivityMachine.NextStep(ref unit.Activity, PickSeatStep); // stopped short (blocked): choose again
                }

                return;
            }

            if (Preaching.IsSeatTaken(world, preacher, c.Id, seat))
            {
                ActivityMachine.NextStep(ref unit.Activity, PickSeatStep);
                return;
            }

            MovementOrders.Stop(world, c.Id, c.Tick);
            world.Entities.MoveUnit(c.Id, point, Preaching.GroundAt(world, point), unit.Transform.Heading, c.Tick);
            UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
            ActivityMachine.NextStep(ref unit.Activity, FaceStep);
        }

        private static void Face(World world, EntityId id, in UnitData unit, EntityId preacher, long tick)
        {
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, world.Entities.Units.Get(preacher).Transform.Position);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                world.Entities.TurnUnit(id, Angle.Atan2(d), tick);
            }
        }
    }
}
