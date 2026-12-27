using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>wild-drink</c> (the original GOTO_AND_DRINK): walks to the coast cell (the stare check meanwhile, gives up after
    /// <c>gotoTimeoutTurns</c>); within <c>drinkReachUnits</c> on each axis thirst becomes max/2 + rand(max/2), it stops, faces
    /// the water (<see cref="IdleSearches.WaterHeading"/>) and drinks for <c>drinkTurns</c> + rand <c>drinkRandomTurns</c>
    /// turns, switching between drinking and kneeling after <c>kneelFirstTurns</c>, then every <c>kneelEveryTurns</c> + rand
    /// <c>kneelRandomTurns</c>. A push ends it.
    /// </summary>
    public sealed class WildDrinkActivity : IUnitActivityHandler
    {
        /// <summary>Walking to the water.</summary>
        public const byte GotoStep = 0;

        /// <summary>Drinking.</summary>
        public const byte DrinkStep = 1;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.WildDrink;

        /// <summary>Sets up the walk to <paramref name="water"/> right after the change to this activity.</summary>
        public static void Start(in ActivityContext context, ref UnitData unit, WorldCoord water, WildRules rules)
        {
            unit.Activity.Point = water;
            unit.Activity.Step = GotoStep;
            unit.Activity.Timer = (ushort)rules.GotoTimeoutTurns;
            MovementOrders.Begin(context.World, context.Id, water, context.Tick, exact: true);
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
            if (a.Step == DrinkStep)
            {
                if (IdleMoves.IsPushed(in unit.Movement) || IdleMoves.CountDown(ref a.Timer))
                {
                    return ActivityResult.Done;
                }

                // Every 8 + rand 12 turns (25 the first time) it switches between drinking and kneeling.
                if (IdleMoves.CountDown(ref a.SubTimer))
                {
                    a.SubTimer = (ushort)(rules.KneelEveryTurns + world.Rng.NextInt(rules.KneelRandomTurns));
                    UnitPoses.Set(ref unit, unit.Pose == UnitPose.Drinking ? UnitPose.Kneeling : UnitPose.Drinking, context.Tick);
                }

                Units.PersonSoundCues.Emit(world, world.Definitions.Content.PersonSounds.WildDrink, context.Id); // 4 or 0xbf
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

            if (IdleMoves.WithinBox(world, unit.Transform.Position, a.Point, rules.DrinkReachUnits))
            {
                int half = rules.ThirstMax / 2;
                unit.Needs.Thirst = (byte)System.Math.Min(byte.MaxValue, half + world.Rng.NextInt(half));
                ActivityMachine.NextStep(ref a, DrinkStep);
                a.Timer = (ushort)(rules.DrinkTurns + world.Rng.NextInt(rules.DrinkRandomTurns));
                a.SubTimer = (ushort)rules.KneelFirstTurns;
                IdleMoves.Stand(in context);
                MovementOrders.Face(world, context.Id, IdleSearches.WaterHeading(world, unit.Transform.Position, unit.Movement.BodyHeading), 4);
                UnitPoses.Set(ref unit, UnitPose.Drinking, context.Tick);
                return ActivityResult.Continue;
            }

            if (context.Every(rules.RegotoEveryTurns) && !unit.Movement.IsMoving)
            {
                MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if ((unit.Pose == UnitPose.Drinking || unit.Pose == UnitPose.Kneeling) && reason != ActivityExit.Destroyed)
            {
                UnitPoses.Set(ref unit, unit.Movement.IsMoving ? UnitPose.Walking : UnitPose.Standing, context.Tick);
            }
        }
    }
}
