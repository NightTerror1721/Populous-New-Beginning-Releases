using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>wild-eat</c>: walks to the food (again every <c>regotoEveryTurns</c>, the stare check meanwhile, gives up after
    /// <c>gotoTimeoutTurns</c>); within <c>eatReachUnits</c> on each axis hunger becomes max/2 + rand(max/2), it stops, faces
    /// the food and eats for <c>eatTurns</c> + rand <c>eatRandomTurns</c> turns, and the food loses <c>eatWood</c> wood. Food
    /// gone or a push ends it.
    /// </summary>
    public sealed class WildEatActivity : IUnitActivityHandler
    {
        /// <summary>Walking to the food.</summary>
        public const byte GotoStep = 0;

        /// <summary>Eating.</summary>
        public const byte EatStep = 1;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.WildEat;

        /// <summary>Sets up the walk to <paramref name="food"/> right after the change to this activity.</summary>
        public static void Start(in ActivityContext context, ref UnitData unit, EntityId food, WildRules rules)
        {
            unit.Activity.Target = food;
            unit.Activity.Step = GotoStep;
            unit.Activity.Timer = (ushort)rules.GotoTimeoutTurns;
            if (IdleMoves.TryPosition(context.World, food, out WorldCoord at))
            {
                unit.Activity.Point = at;
                MovementOrders.Begin(context.World, context.Id, at, context.Tick, exact: true);
            }
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            WildRules rules = world.Definitions.Source.Behaviour.Wild;
            ref UnitActivity a = ref unit.Activity;
            if (!IdleMoves.TryPosition(world, a.Target, out WorldCoord food))
            {
                return ActivityResult.Done;
            }

            if (a.Step == EatStep)
            {
                if (IdleMoves.IsPushed(in unit.Movement) || IdleMoves.CountDown(ref a.Timer))
                {
                    return ActivityResult.Done;
                }

                Units.PersonSoundCues.Emit(world, world.Definitions.Content.PersonSounds.WildEat, context.Id); // 3 or 0xbe
                return ActivityResult.Continue;
            }

            if (WildRoamActivity.TryStare(in context, ref unit, rules))
            {
                return ActivityResult.Continue;
            }

            if (IdleMoves.CountDown(ref a.Timer))
            {
                return ActivityResult.Failed;
            }

            if (IdleMoves.WithinBox(world, unit.Transform.Position, food, rules.EatReachUnits))
            {
                int half = rules.HungerMax / 2;
                unit.Needs.Hunger = (byte)System.Math.Min(byte.MaxValue, half + world.Rng.NextInt(half));
                ActivityMachine.NextStep(ref a, EatStep);
                a.Timer = (ushort)(rules.EatTurns + world.Rng.NextInt(rules.EatRandomTurns));
                IdleMoves.Stand(in context);
                IdleMoves.FaceTowards(in context, in unit, food, 1);
                UnitPoses.Set(ref unit, UnitPose.Eating, context.Tick);
                Bite(world, a.Target, rules.EatWood, context.Tick, context.Events);
                return ActivityResult.Continue;
            }

            if (context.Every(rules.RegotoEveryTurns) && !unit.Movement.IsMoving)
            {
                MovementOrders.Begin(world, context.Id, food, context.Tick, exact: true);
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.Eating && reason != ActivityExit.Destroyed)
            {
                UnitPoses.Set(ref unit, unit.Movement.IsMoving ? UnitPose.Walking : UnitPose.Standing, context.Tick);
            }
        }

        // The food loses growth points, a unit at a time (plan F8, D12: Wood.Eat; a 1-unit plant lasts 100 bites).
        private static void Bite(World world, EntityId food, int points, long tick, Events.ISimEventWriter events) =>
            Resources.Wood.Eat(world, food, points, tick, events);
    }
}
