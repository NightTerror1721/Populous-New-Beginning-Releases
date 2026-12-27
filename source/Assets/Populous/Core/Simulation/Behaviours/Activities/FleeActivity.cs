using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>flee</c>: a panicking person runs along a random heading at <c>behaviour.flee.speed</c> for
    /// <c>behaviour.flee.turns</c> turns, then stands and waits where it is. Its order is dropped and it is deselected. Started
    /// by blasts that knock people over, burning buildings and the insect plague.
    /// </summary>
    public sealed class FleeActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Flee;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <summary>Sends <paramref name="unit"/> fleeing (nothing for a unit inside a building or vehicle, held, or not harmable).</summary>
        public static void Begin(World world, EntityId unit)
        {
            if (!world.Harm.IsHarmable(unit) || !world.Entities.Units.Get(unit).Inside.IsNone
                || ActivityMachine.IsLocked(in world.Entities.Units.Get(unit)))
            {
                return;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            world.Harm.Disarm(unit, ref data);
            data = ref world.Entities.Units.Get(unit);
            world.Selection.Deselect(ref data);
            ActivityContext c = ActivityContext.For(world, unit, world.Tick, world.Events);
            ActivityMachine.Change(in c, ref data, ActivityKinds.Flee, OrderHandle.None, ActivityExit.Replaced);
        }

        /// <summary>
        /// Sends <paramref name="unit"/> fleeing along <paramref name="heading"/> instead of a random one (a flying hunter's
        /// dive). Nothing for a unit inside or not harmable.
        /// </summary>
        public static void BeginAway(World world, EntityId unit, Angle heading)
        {
            Begin(world, unit);
            if (!world.Harm.IsHarmable(unit))
            {
                return;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (data.Activity.Kind == ActivityKinds.Flee)
            {
                Aim(world, unit, ref data, heading, world.Tick);
            }
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            Aim(context.World, context.Id, ref unit, Angle.FromSteps(context.World.Rng.NextInt(Angle.StepsPerTurn)), context.Tick);
        }

        // Runs along the heading far enough for its turns at the flee speed.
        private static void Aim(World world, EntityId id, ref UnitData unit, Angle heading, long tick)
        {
            FleeRules rules = world.Definitions.Source.Behaviour.Flee;
            long reach = (long)rules.Speed * rules.Turns;
            var offset = WorldOffset.FromUnits((int)((heading.Sin().Raw * reach) >> 16), (int)((heading.Cos().Raw * reach) >> 16));
            WorldCoord goal = world.Map.Metrics.Wrap(unit.Transform.Position + offset);
            unit.Activity.Timer = (ushort)rules.Turns;
            if (MovementOrders.Begin(world, id, goal, tick, exact: true)
                && world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                MovementStats stats = pool.Stats(slot);
                ref MoverState m = ref pool.Mover(slot);
                m.CruiseSpeed = stats.BaseSpeedPerTurn <= 0 ? stats.BaseSpeed : (int)((long)stats.BaseSpeed * rules.Speed / stats.BaseSpeedPerTurn);
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            // the running person screams (0x51) whenever it is silent, the whole run.
            if (context.World.Definitions.Content.BurningCue >= 0)
            {
                World world = context.World;
                int height = unit.Transform.Altitude - new Populous.Simulation.Terrain.TerrainSampler(world.Map).HeightAt(unit.Transform.Position);
                context.Events.Emit(EffectEvents.CueEvent(world.Tick, context.Id, world.Definitions.Content.BurningCue, height, 0,
                    unit.Transform.Position));
            }

            if (!IdleMoves.CountDown(ref unit.Activity.Timer))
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
