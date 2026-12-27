using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>burning</c> (the original person state 31 ON_FIRE): a person on fire. A ghost set on fire is deleted at once.
    /// Otherwise its order is dropped, it is deselected and it runs at <c>behaviour.burning.speed</c> on a random heading, a
    /// new one every <c>headingEvery</c> turns; each turn its smoke trail is kept at <c>smokeTurns</c>, it screams (the
    /// <see cref="ScreamCue"/>, sound 0x51 when none plays) and loses its type's full life &gt;&gt; <c>lifeShift</c>
    /// (bloodlust's toughness divides it: the bloodlusted live through it; the shield does not stop it), credited to whoever
    /// set it on fire; with no life left it dies that fire's death, else after <c>turns</c> turns it goes back to its default
    /// activity where it stands. The burning animation (in the original: anims 156 … 160, the shaman's 26) is not imported: it
    /// shows its running clip. Activity fields: Timer = turns left, SubTimer = the death + 1, Step = the credited tribe.
    /// </summary>
    public sealed class BurningActivity : IUnitActivityHandler
    {
        /// <summary>Cue played on a burning person each turn (its scream, sound 0x51).</summary>
        public const string ScreamCue = "on-fire-scream";

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Burning;

        /// <summary>True when <paramref name="unit"/> burns.</summary>
        public static bool IsBurning(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Burning;

        /// <summary>
        /// Sets <paramref name="unit"/> on fire for <paramref name="credit"/>, to die <paramref name="death"/> (−1: the
        /// default) when it burns out of life; nothing for a unit inside a building or vehicle, one not harmable or one already
        /// burning; a ghost is deleted instead. True when it caught.
        /// </summary>
        public static bool Begin(World world, EntityId unit, TribeId credit, int death)
        {
            if (!world.Harm.IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (!data.Inside.IsNone || IsBurning(in data) || ActivityMachine.IsLocked(in data))
            {
                return false; // a flying hunter's victim (state 40) has no fire check: it burns once thrown or let go
            }

            if (data.Statuses.Has(StatusModifierKind.Ghost))
            {
                return world.Harm.Kill(unit, new DamageSource(credit, EntityId.None, death));
            }

            world.Harm.Disarm(unit, ref data);
            data = ref world.Entities.Units.Get(unit);
            world.Selection.Deselect(ref data);
            ActivityContext c = ActivityContext.For(world, unit, world.Tick, world.Events);
            ActivityMachine.Change(in c, ref data, ActivityKinds.Burning, OrderHandle.None, ActivityExit.Replaced);

            data = ref world.Entities.Units.Get(unit);
            data.Activity.Step = (byte)credit.Raw;
            data.Activity.SubTimer = (ushort)(death < 0 ? 0 : death + 1);
            return true;
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            unit.Activity.Timer = (ushort)context.World.Definitions.Source.Behaviour.Burning.Turns;
            RunOff(in context, ref unit);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            BurningRules rules = world.Definitions.Source.Behaviour.Burning;
            int burnt = rules.Turns - unit.Activity.Timer;
            if (burnt > 0 && rules.HeadingEvery > 0 && burnt % rules.HeadingEvery == 0)
            {
                RunOff(in context, ref unit);
            }

            SmokeTrails.Start(ref unit, rules.SmokeTurns);
            if (world.Events != null)
            {
                int height = unit.Transform.Altitude - new TerrainSampler(world.Map).HeightAt(unit.Transform.Position);
                // the scream on the person, only while it is silent
                world.Events.Emit(EffectEvents.CueEvent(world.Tick, context.Id, world.Definitions.Content.BurningCue, height, 0, unit.Transform.Position));
            }

            int loss = world.Definitions.Unit(unit.Definition).Life >> rules.LifeShift;
            var source = new DamageSource(TribeId.FromRaw(unit.Activity.Step), EntityId.None, unit.Activity.SubTimer - 1, forced: true);
            world.Harm.Damage(context.Id, loss, in source);
            if (!world.Harm.IsHarmable(context.Id))
            {
                return ActivityResult.Continue; // it died: its activity is over already
            }

            if (unit.Activity.Timer == 0)
            {
                IdleMoves.Stand(in context);
                return ActivityResult.Done; // the timer below 0, back to the type's default state
            }

            unit.Activity.Timer--;
            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        // A new random heading at the burning speed, far enough for the turns until the next one.
        private static void RunOff(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            BurningRules rules = world.Definitions.Source.Behaviour.Burning;
            Angle heading = Angle.FromSteps(world.Rng.NextInt(Angle.StepsPerTurn));
            long reach = (long)rules.Speed * (rules.HeadingEvery > 0 ? rules.HeadingEvery : rules.Turns);
            var offset = WorldOffset.FromUnits((int)((heading.Sin().Raw * reach) >> 16), (int)((heading.Cos().Raw * reach) >> 16));
            WorldCoord goal = world.Map.Metrics.Wrap(unit.Transform.Position + offset);
            if (MovementOrders.Begin(world, context.Id, goal, context.Tick, exact: true)
                && world.Movers.TryGet(context.Id, out IMoverPool pool, out int slot))
            {
                MovementStats stats = pool.Stats(slot);
                ref MoverState m = ref pool.Mover(slot);
                m.CruiseSpeed = stats.BaseSpeedPerTurn <= 0 ? stats.BaseSpeed : (int)((long)stats.BaseSpeed * rules.Speed / stats.BaseSpeedPerTurn);
            }
        }
    }
}
