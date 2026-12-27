using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>imprisoned</c>: a shaman held in a prison (<see cref="UnitActivity.Target"/>, set by
    /// <see cref="Prison.HoldIfOnPrison"/>). She stands a while (sub 0), walks slowly across the prison to a point
    /// <c>walkUnits</c> beyond its centre (sub 1), stands again (sub 2), paces fast to one of four points <c>paceUnits</c> from
    /// the centre (sub 3); while the prison is under attack she goes straight to the pacing. Once the prison is gone she is
    /// freed (event 722): she walks out to the cell before its door (sub 4) and waits <c>exitWaitTurns</c> (sub 5), drawing
    /// worshippers by the crowd meanwhile, then she is free (the activity ends; orders given while she was held start then).
    /// </summary>
    public sealed class ImprisonedActivity : IUnitActivityHandler
    {
        /// <summary>Standing (sub 0).</summary>
        public const byte StandStep = 0;

        /// <summary>Walking across the prison (sub 1).</summary>
        public const byte WalkStep = 1;

        /// <summary>Standing again (sub 2).</summary>
        public const byte RestStep = 2;

        /// <summary>Pacing fast (sub 3).</summary>
        public const byte PaceStep = 3;

        /// <summary>Freed, walking out (sub 4).</summary>
        public const byte OutStep = 4;

        /// <summary>Out, waiting (sub 5).</summary>
        public const byte WaitStep = 5;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Imprisoned;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            // The prison comes from the caller (Target, after the change); the way out is fixed on her first turn.
            unit.Activity.Point = default;
            ActivityMachine.NextStep(ref unit.Activity, StandStep);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            PrisonRules rules = world.Definitions.Source.Behaviour.Prison;
            if (a.Step < OutStep)
            {
                if (!Prison.IsPrison(world, a.Target))
                {
                    world.Events?.Emit(CombatEvents.Freed(context.Tick, context.Id));
                    ActivityMachine.NextStep(ref a, OutStep);
                }
                else if (a.Point.RawX == 0 && a.Point.RawZ == 0)
                {
                    a.Point = HutOccupancy.FrontCell(world, a.Target);
                }
            }

            bool attacked = a.Step < OutStep && world.Entities.Buildings.Get(a.Target).AttackedTurns > 0;
            switch (a.Step)
            {
                case StandStep:
                case RestStep:
                    if (!a.StepEntered)
                    {
                        a.StepEntered = true;
                        Stand(in context, ref unit);
                        a.Timer = (ushort)(rules.IdleTurns + world.Rng.NextInt(rules.IdleRandomTurns));
                    }

                    if (a.Timer <= 1)
                    {
                        ActivityMachine.NextStep(ref a, a.Step == RestStep || attacked ? PaceStep : WalkStep);
                    }
                    else
                    {
                        a.Timer--;
                    }

                    break;
                case WalkStep:
                    Walk(in context, ref unit, rules, attacked);
                    break;
                case PaceStep:
                    Pace(in context, ref unit, rules, attacked);
                    break;
                case OutStep:
                    if (!a.StepEntered)
                    {
                        a.StepEntered = true;
                        MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
                    }

                    if (IdleMoves.WithinBox(world, unit.Transform.Position, a.Point, rules.ExitReachUnits) || !unit.Movement.IsMoving)
                    {
                        ActivityMachine.NextStep(ref a, WaitStep);
                    }

                    Worshippers.Draw(in context, in unit, world.Definitions.Source.Behaviour.Worship, rules.ExitWorshippers);
                    break;
                default:
                    if (!a.StepEntered)
                    {
                        a.StepEntered = true;
                        Stand(in context, ref unit);
                        a.Timer = (ushort)System.Math.Max(1, rules.ExitWaitTurns);
                    }

                    Worshippers.Draw(in context, in unit, world.Definitions.Source.Behaviour.Worship, rules.ExitWorshippers);
                    if (a.Timer <= 1)
                    {
                        return ActivityResult.Done;
                    }

                    a.Timer--;
                    break;
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        // Sub 1: a slow walk to walkUnits beyond the prison's centre (first a random heading, then across from where she is).
        private static void Walk(in ActivityContext c, ref UnitData unit, PrisonRules rules, bool attacked)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            WorldCoord centre = Centre(world, a.Target);
            bool first = !a.StepEntered;
            if (first)
            {
                a.StepEntered = true;
                a.Timer = (ushort)(rules.WalkTurns + world.Rng.NextInt(rules.WalkRandomTurns));
            }

            WorldCoord goal = unit.Movement.RequestedGoal;
            if (first || IdleMoves.WithinBox(world, unit.Transform.Position, goal, rules.ReachUnits) || !unit.Movement.IsMoving)
            {
                WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, centre);
                Angle heading = first || (d.RawX == 0 && d.RawZ == 0) ? Angle.FromSteps(world.Rng.NextInt(Angle.StepsPerTurn)) : Angle.Atan2(d);
                GoTo(in c, ref unit, world.Map.Metrics.Wrap(centre + WorldOffset.FromHeading(heading, Fixed32.FromInt(rules.WalkUnits))),
                    rules.WalkSpeedPercent);
            }

            if (a.Timer <= 1 || attacked)
            {
                ActivityMachine.NextStep(ref a, attacked ? PaceStep : RestStep);
            }
            else
            {
                a.Timer--;
            }
        }

        // Sub 3: fast to one of four points paceUnits from the centre; there she faces out and stands again (sub 2 while
        // the prison is under attack, else sub 0).
        private static void Pace(in ActivityContext c, ref UnitData unit, PrisonRules rules, bool attacked)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            WorldCoord centre = Centre(world, a.Target);
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                Angle heading = Angle.FromSteps((world.Rng.NextInt(4) & 3) << 9);
                GoTo(in c, ref unit, world.Map.Metrics.Wrap(centre + WorldOffset.FromHeading(heading, Fixed32.FromInt(rules.PaceUnits))),
                    rules.PaceSpeedPercent);
                return;
            }

            if (!IdleMoves.WithinBox(world, unit.Transform.Position, unit.Movement.RequestedGoal, rules.PaceReachUnits) && unit.Movement.IsMoving)
            {
                return;
            }

            WorldOffset outward = world.Map.Metrics.Offset(centre, unit.Transform.Position);
            Stand(in c, ref unit);
            if (outward.RawX != 0 || outward.RawZ != 0)
            {
                world.Entities.TurnUnit(c.Id, Angle.Atan2(outward), c.Tick);
            }

            ActivityMachine.NextStep(ref a, attacked ? RestStep : StandStep);
        }

        // A straight walk inside the prison at percent of her rolled speed.
        private static void GoTo(in ActivityContext c, ref UnitData unit, WorldCoord point, int percent)
        {
            World world = c.World;
            UnitPoses.Set(ref unit, UnitPose.Walking, c.Tick);
            if (MovementOrders.BeginStraight(world, c.Id, point, c.Tick) && percent != 100 && world.Movers.TryGet(c.Id, out IMoverPool pool, out int slot))
            {
                ref MoverState m = ref pool.Mover(slot);
                m.CruiseSpeed = (int)System.Math.Max(1, (long)m.CruiseSpeed * percent / 100);
            }
        }

        private static void Stand(in ActivityContext c, ref UnitData unit)
        {
            MovementOrders.Stop(c.World, c.Id, c.Tick);
            UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
        }

        // The centre of the prison's cell.
        private static WorldCoord Centre(World world, EntityId prison)
        {
            MapMetrics metrics = world.Map.Metrics;
            return metrics.CellCenter(metrics.CellOf(world.Entities.Buildings.Get(prison).Transform.Position));
        }
    }
}
