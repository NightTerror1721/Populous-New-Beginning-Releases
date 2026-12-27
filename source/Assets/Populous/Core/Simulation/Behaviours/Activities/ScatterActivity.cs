using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>scatter</c>: the person walks along a random heading at its walking speed (base + rand(base / 4), the movement's own
    /// roll) for <c>behaviour.scatter.turns</c> turns, drawn running, then stops where it is. Its orders stay in its queue: the
    /// next activity takes the current one up again (the type's default state), else it waits where it stopped.
    /// </summary>
    public sealed class ScatterActivity : IUnitActivityHandler
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Scatter;

        /// <summary>
        /// Sends <paramref name="unit"/> scattering: false for one that cannot (<see cref="CanScatter"/>).
        /// </summary>
        public static bool Begin(World world, EntityId unit)
        {
            if (unit.Kind != EntityKind.Unit || !world.Entities.Units.IsAlive(unit) || world.Entities.Units.IsDestroyRequested(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (!CanScatter(in data))
            {
                return false;
            }

            ActivityContext c = ActivityContext.For(world, unit, world.Tick, world.Events);
            ActivityMachine.Change(in c, ref data, ActivityKinds.Scatter, OrderHandle.None, ActivityExit.Replaced);
            return true;
        }

        /// <summary>
        /// True when <paramref name="unit"/> may scatter: alive, on its feet, outside, not fighting and not in a state the
        /// original's action skips (fight 25, pre-fight 29; ours also: held, carried, drowning, burning, fleeing, dancing, imprisoned).
        /// </summary>
        public static bool CanScatter(in UnitData unit)
        {
            ActivityKind kind = unit.Activity.Kind;
            return unit.Life == Units.UnitLife.Alive && unit.Inside.IsNone && !unit.Movement.IsOffFeet
                && kind != ActivityKinds.Fight && kind != ActivityKinds.Held && kind != ActivityKinds.FlyingHunter
                && kind != ActivityKinds.Drowning && kind != ActivityKinds.Burning && kind != ActivityKinds.Flee
                && kind != ActivityKinds.VictoryDance && kind != ActivityKinds.Imprisoned;
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            int turns = context.World.Definitions.Source.Behaviour.Scatter.Turns;
            unit.Activity.Timer = (ushort)System.Math.Min(ushort.MaxValue, turns);
            IdleMoves.RandomLeg(in context, ref unit, turns);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            if (!IdleMoves.CountDown(ref unit.Activity.Timer) && unit.Movement.IsMoving)
            {
                return ActivityResult.Continue;
            }

            IdleMoves.Stand(in context);
            return ActivityResult.Done;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }
    }
}
