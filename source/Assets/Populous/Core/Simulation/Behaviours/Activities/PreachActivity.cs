using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Combat;
using Populous.Simulation.Events;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>preach</c> (commands 17 / 32): the preacher takes a cell of its own (the F7 seat: one preacher per cell, at its
    /// centre, ring search of 16 cells; in a drum tower it is already seated on the tower's spawn point, BLDG_PREACH 31,
    /// <see cref="Preaching.PreachInTower"/>), opens its book (<c>openBookTurns</c>) and preaches for <c>preachTurns</c> (840),
    /// then opens the book again, for ever, unless another order waits behind (then the order is done). While the book is open,
    /// every <c>captureEveryTurns</c> it takes in the eligible people of the square of <c>captureSize</c> cells around it as
    /// listeners (<see cref="Preaching.Capture"/>); with few listeners it faces one, with many it fidgets; every
    /// <c>gestureEveryTurns</c> it may gesture, speaking when it has listeners. An instant sermon (the original's
    /// AUTO_RELIGIOUS_PREACH, <see cref="OrderFlags.Auto"/>) ends after <c>instantAloneTurns</c> of preaching with nobody.
    /// <see cref="UnitActivity.SubTimer"/> holds the listener count; <see cref="UnitActivity.Timer"/> the book's countdown,
    /// then the sermon's turns.
    /// </summary>
    public sealed class PreachActivity : IUnitActivityHandler
    {
        /// <summary>Walking to its seat (sub 1).</summary>
        public const byte SeatStep = 0;

        /// <summary>Opening the book (sub 2).</summary>
        public const byte OpenBookStep = 1;

        /// <summary>Preaching (sub 3).</summary>
        public const byte PreachStep = 2;

        // Within this of its cell's centre, on its own claimed cell, it is seated (in the original: 11 units).
        private const int SeatedUnits = 11;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Preach;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            WorldCoord point = world.Orders.Get(unit.Activity.Order).Point;
            unit.Activity.Point = point;
            if (unit.InBuilding || (!unit.Movement.IsMoving && IsSeated(world, context.Id, in unit)))
            {
                ActivityMachine.NextStep(ref unit.Activity, OpenBookStep);
                return;
            }

            // The F7 arrival gives a preacher a cell of its own at its centre (OwnCellCentre).
            if (!MovementOrders.Begin(world, context.Id, point, context.Tick))
            {
                ActivityMachine.NextStep(ref unit.Activity, OpenBookStep);
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            PreachRules rules = world.Definitions.Source.Behaviour.Preach;
            switch (a.Step)
            {
                case SeatStep:
                    if (unit.Movement.IsMoving)
                    {
                        return ActivityResult.Continue;
                    }

                    if (unit.Movement.Status == MoveStatus.Failed)
                    {
                        return ActivityResult.Failed;
                    }

                    ActivityMachine.NextStep(ref a, OpenBookStep);
                    return ActivityResult.Continue;
                case OpenBookStep:
                    if (!a.StepEntered)
                    {
                        a.StepEntered = true;
                        a.Timer = (ushort)System.Math.Max(1, rules.OpenBookTurns);
                        UnitPoses.Set(ref unit, UnitPose.OpeningBook, context.Tick);
                    }

                    Listen(in context, ref unit, rules);
                    if (a.Timer > 0 && --a.Timer > 0)
                    {
                        return ActivityResult.Continue;
                    }

                    ActivityMachine.NextStep(ref a, PreachStep);
                    return ActivityResult.Continue;
                default:
                    return Preach(in context, ref unit, rules);
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            UnitPose pose = unit.Pose;
            if (pose == UnitPose.OpeningBook || pose == UnitPose.Preaching || pose == UnitPose.PreachGestureOne || pose == UnitPose.PreachGestureTwo)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        /// <summary>True when the unit stands on the centre of a cell it holds as its own (a preacher's seat).</summary>
        public static bool IsSeated(World world, EntityId id, in UnitData unit)
        {
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(unit.Transform.Position);
            return world.Waiting.PreacherAt(metrics.CellIndex(cell)) == id
                && metrics.IsWithinUnits(unit.Transform.Position, metrics.CellCenter(cell), SeatedUnits);
        }

        // Sub 3: the sermon's turns, gestures and fidgets; at its end the book again, or the next order.
        private static ActivityResult Preach(in ActivityContext c, ref UnitData unit, PreachRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.Timer = 0;
                UnitPoses.Set(ref unit, UnitPose.Preaching, c.Tick);
            }

            if (!Listen(in c, ref unit, rules))
            {
                return ActivityResult.Done; // an instant sermon nobody listens to
            }

            if (unit.Movement.IsMoving || unit.Movement.IsOffFeet)
            {
                return ActivityResult.Continue;
            }

            if (a.Timer < ushort.MaxValue)
            {
                a.Timer++;
            }

            Gesture(in c, ref unit, rules);
            if (a.Timer < rules.PreachTurns)
            {
                return ActivityResult.Continue;
            }

            // Sub 4: another order waits → this one is done (its listeners leave); otherwise the book again.
            if (world.OrderQueues.Count(c.Slot) > 1)
            {
                return ActivityResult.Done;
            }

            ActivityMachine.NextStep(ref a, OpenBookStep);
            return ActivityResult.Continue;
        }

        // Every captureEveryTurns with the book open: the capture; faces a listener when it has few. False when an instant sermon
        // ends (nobody for instantAloneTurns of preaching).
        private static bool Listen(in ActivityContext c, ref UnitData unit, PreachRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!c.Every(rules.CaptureEveryTurns))
            {
                return true;
            }

            int size = rules.CaptureSize + (unit.Inside.IsNone ? 0 : rules.CaptureSizeInside);
            int count = Preaching.Capture(in c, in unit, size, out EntityId first);
            a.SubTimer = (ushort)System.Math.Min(count, ushort.MaxValue);
            if (count > 0 && count < rules.FewListeners)
            {
                WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, world.Entities.Units.Get(first).Transform.Position);
                if (d.RawX != 0 || d.RawZ != 0)
                {
                    world.Entities.TurnUnit(c.Id, Angle.Atan2(d), c.Tick);
                }
            }

            bool instant = (world.Orders.Get(a.Order).Flags & OrderFlags.Auto) != 0;
            return !(instant && count == 0 && a.Step == PreachStep && a.Timer > rules.InstantAloneTurns);
        }

        // Every gestureEveryTurns: half the time a gesture (its voice only with listeners); with many listeners a fidget.
        private static void Gesture(in ActivityContext c, ref UnitData unit, PreachRules rules)
        {
            World world = c.World;
            long turns = (c.Tick - unit.PoseSinceTick) / System.Math.Max(1, c.TicksPerTurn);
            if ((unit.Pose == UnitPose.PreachGestureOne && turns >= rules.GestureOneTurns)
                || (unit.Pose == UnitPose.PreachGestureTwo && turns >= rules.GestureTwoTurns))
            {
                UnitPoses.Set(ref unit, UnitPose.Preaching, c.Tick);
            }

            if (c.TurnIndex % rules.GestureEveryTurns != 0)
            {
                return;
            }

            if (unit.Pose == UnitPose.Preaching)
            {
                int r = world.Rng.NextInt(4);
                if (r < 2)
                {
                    UnitPoses.Set(ref unit, r == 0 ? UnitPose.PreachGestureTwo : UnitPose.PreachGestureOne, c.Tick);
                    if (unit.Activity.SubTimer > 0 && world.Events != null)
                    {
                        world.Events.Emit(EffectEvents.CueEvent(world.Tick, c.Id, world.Definitions.Content.PreachVoiceCue, 0, 0,
                            unit.Transform.Position));
                    }
                }
            }

            if (unit.Activity.SubTimer < rules.FewListeners)
            {
                return;
            }

            // Fidgets (b2 bit 2 clear): a slow turn, or a new heading at once.
            int fidget = world.Rng.NextInt(4);
            if (fidget == 1)
            {
                int steps = rules.FidgetTurns / System.Math.Max(1, rules.FidgetTurnEveryTurns);
                MovementOrders.Face(world, c.Id, unit.Transform.Heading + Angle.FromSteps(steps * rules.FidgetTurnStep), rules.FidgetTurns);
            }
            else if (fidget == 2)
            {
                world.Entities.TurnUnit(c.Id, Angle.FromSteps(world.Rng.NextInt(Angle.StepsPerTurn)), c.Tick);
            }
        }
    }
}
