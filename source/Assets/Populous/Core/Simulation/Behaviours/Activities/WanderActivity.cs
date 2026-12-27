using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>wander</c> (WANDER / BASE_WANDER, dead states in the original): legs of <c>legTurns</c> + rand <c>legRandomTurns</c>
    /// turns along a random heading. With an anchor (<see cref="Anchor"/>), every <c>anchorCheckTurns</c> a person more than
    /// <c>anchorCells</c> cells away walks back to it. Not anyone's default in F8: F9 huts and scripts use it.
    /// </summary>
    public sealed class WanderActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Free legs.</summary>
        public const byte FreeStep = 0;

        /// <summary>Legs around <see cref="UnitActivity.Point"/>.</summary>
        public const byte AnchoredStep = 1;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Wander;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <summary>Keeps the wander around <paramref name="anchor"/> (right after the change to this activity).</summary>
        public static void Anchor(ref UnitData unit, WorldCoord anchor)
        {
            unit.Activity.Step = AnchoredStep;
            unit.Activity.Point = anchor;
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            unit.Activity.Step = FreeStep;
            unit.Activity.Timer = 0;
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            WanderRules rules = world.Definitions.Source.Behaviour.Wander;
            ref UnitActivity a = ref unit.Activity;
            if (a.Timer == 0)
            {
                a.Timer = (ushort)(rules.LegTurns + world.Rng.NextInt(rules.LegRandomTurns));
                IdleMoves.RandomLeg(in context, ref unit, a.Timer);
            }
            else
            {
                a.Timer--;
            }

            if (a.Step == AnchoredStep && context.Every(rules.AnchorCheckTurns))
            {
                MapMetrics map = world.Map.Metrics;
                CellCoord here = map.CellOf(unit.Transform.Position);
                CellCoord home = map.CellOf(a.Point);
                int dx = System.Math.Abs(WrappedDelta(here.X - home.X, map.CellsPerSide));
                int dz = System.Math.Abs(WrappedDelta(here.Z - home.Z, map.CellsPerSide));
                if (System.Math.Max(dx, dz) > rules.AnchorCells)
                {
                    MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true);
                }
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        private static int WrappedDelta(int delta, int side)
        {
            int half = side / 2;
            delta %= side;
            if (delta > half)
            {
                delta -= side;
            }
            else if (delta < -half)
            {
                delta += side;
            }

            return delta;
        }
    }
}
