using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Simulation.Buildings;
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
    /// <c>held</c> (the original person state 40): a person a flying hunter grabbed. Taken out of its building (if it was in
    /// one), deselected, its order and route dropped and its velocity zeroed (its building loses a unit of wood); while held
    /// its hunter puts it at its hand each turn, and nothing else may change its state (<see cref="ActivityMachine.IsLocked"/>:
    /// no order, the computer's included, takes it out of the hand). When thrown (400 along the hunter's heading, 0x8a up) it
    /// burns in the air (the burning cue and smoke trail: state 31 ON_FIRE) and, when it lands, loses its whole health,
    /// credited to the hunter's tribe (bloodlust's toughness leaves it 7/8, BLOODLUST_HEALTH_X 3): with none left it dies, else
    /// it burns on (<see cref="BurningActivity"/>). A ghost vanishes instead. When its hunter goes without throwing it, it is
    /// let go and burns. Activity fields: Target = the hunter, Step = 1 once thrown | the credited tribe &lt;&lt; 1, Timer =
    /// turns in the air, SubTimer = the death + 1.
    /// </summary>
    public sealed class HeldActivity : IUnitActivityHandler
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Held;

        /// <summary>True when <paramref name="unit"/> is held or thrown by a hunter.</summary>
        public static bool IsHeld(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Held;

        /// <summary>True when <paramref name="unit"/> is in a hunter's hand (held, not thrown yet).</summary>
        public static bool IsInHand(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Held && (unit.Activity.Step & 1) == 0;

        /// <summary>True when <paramref name="unit"/> is in the hand of <paramref name="hunter"/> (held by it, not thrown yet).</summary>
        public static bool IsHeldBy(in UnitData unit, EntityId hunter) =>
            unit.Activity.Kind == ActivityKinds.Held && unit.Activity.Target == hunter && (unit.Activity.Step & 1) == 0;

        /// <summary>
        /// <paramref name="hunter"/> grabs <paramref name="unit"/>: out of its building, disarmed, deselected, still. Its
        /// victims die <paramref name="death"/> (−1: the default). False when it cannot be harmed or is held or thrown already
        /// (by this or another hunter).
        /// </summary>
        public static bool Begin(World world, EntityId unit, EntityId hunter, int death)
        {
            if (!world.Harm.IsHarmable(unit) || IsHeld(in world.Entities.Units.Get(unit)))
            {
                return false;
            }

            ref UnitData before = ref world.Entities.Units.Get(unit);
            if (before.InBuilding)
            {
                // Torn out of its building, which loses a unit of wood: its damage meter is set past the type's limit, so its
                // next meter turn takes the wood.
                EntityId building = before.Inside;
                HutOccupancy.Leave(world, unit, world.Tick, world.Events);
                BuildingDamage.PastLimit(world, building, world.Definitions.Source.Behaviour.Hunter.GrabBuildingDamage);
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            world.Harm.Disarm(unit, ref data);
            data = ref world.Entities.Units.Get(unit);
            world.Selection.Deselect(ref data);
            world.Falls.Forget(unit);
            if (world.Movers.TryGet(unit, out IMoverPool pool, out int slot))
            {
                ref MoverState m = ref pool.Mover(slot);
                m.PushX = 0;
                m.PushY = 0;
                m.PushZ = 0;
                m.Spin = 0;
                BodyMachine.Grab(ref m, world.Tick); // in the hand: on no ground, its push gone (state 40)
            }

            ActivityContext c = ActivityContext.For(world, unit, world.Tick, world.Events);
            ActivityMachine.Change(in c, ref data, ActivityKinds.Held, OrderHandle.None, ActivityExit.Replaced);
            data = ref world.Entities.Units.Get(unit);
            data.Activity.Target = hunter;
            data.Activity.Step = (byte)(world.Entities.Units.Get(hunter).Owner.Raw << 1);
            data.Activity.SubTimer = (ushort)(death < 0 ? 0 : death + 1);
            return true;
        }

        /// <summary>
        /// Throws <paramref name="unit"/>: <paramref name="speed"/> along <paramref name="heading"/> and <paramref name="up"/>
        /// up; it lands burning and dies of it. False when it is not held.
        /// </summary>
        public static bool Throw(World world, EntityId unit, Angle heading, int speed, int up)
        {
            if (!world.Harm.IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (!IsHeld(in data))
            {
                return false;
            }

            data.Activity.Step |= 1;
            data.Activity.Timer = 0;
            data.Activity.SleepUntilTurn = 0;
            MoverPush.Apply(world, unit, (int)(((long)speed * heading.Sin().Raw) >> 16), up, (int)(((long)speed * heading.Cos().Raw) >> 16));
            return true;
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            TribeId credit = TribeId.FromRaw(unit.Activity.Step >> 1);
            int death = unit.Activity.SubTimer - 1;
            bool ghost = unit.Statuses.Has(StatusModifierKind.Ghost);
            if ((unit.Activity.Step & 1) == 0)
            {
                EntityId hunter = unit.Activity.Target;
                if (world.Hunters.IsHunter(hunter) && world.Harm.IsHarmable(hunter) && world.Hunters.Of(hunter).Prey == context.Id)
                {
                    return ActivityResult.Continue; // its hunter holds it
                }

                // Let go without a throw (in the original: the hunter gone): a ghost vanishes, anyone else burns where it
                // falls.
                if (ghost)
                {
                    world.Harm.Kill(context.Id, new DamageSource(credit, EntityId.None, death));
                    return ActivityResult.Continue;
                }

                world.Entities.MoveUnit(context.Id, unit.Transform.Position, new TerrainSampler(world.Map).HeightAt(unit.Transform.Position),
                    unit.Transform.Heading, world.Tick);
                ActivityMachine.End(in context, ref unit, ActivityExit.Finished);
                BurningActivity.Begin(world, context.Id, credit, death);
                return ActivityResult.Continue;
            }

            if (ghost)
            {
                world.Harm.Kill(context.Id, new DamageSource(credit, EntityId.None, death)); // a ghost thrown is deleted
                return ActivityResult.Continue;
            }

            // In the air: on fire (state 31), no death test while it flies.
            if (unit.Activity.Timer < ushort.MaxValue)
            {
                unit.Activity.Timer++;
            }

            SmokeTrails.Start(ref unit, world.Definitions.Source.Behaviour.Burning.SmokeTurns);
            int height = unit.Transform.Altitude - new TerrainSampler(world.Map).HeightAt(unit.Transform.Position);
            context.Events.Emit(EffectEvents.CueEvent(world.Tick, context.Id, world.Definitions.Content.BurningCue, height, 0, unit.Transform.Position));
            bool flying = world.Movers.TryGet(context.Id, out IMoverPool pool, out int slot) && pool.Mover(slot).Body == BodyState.Airborne;
            if (flying || unit.Activity.Timer <= 1)
            {
                return ActivityResult.Continue;
            }

            // Landed: its life goes (life −= life; bloodlust's toughness divides it), credited to the hunter's tribe.
            world.Harm.Damage(context.Id, unit.Health, new DamageSource(credit, EntityId.None, death, forced: true));
            if (world.Harm.IsHarmable(context.Id))
            {
                ActivityMachine.End(in context, ref world.Entities.Units.Get(context.Id), ActivityExit.Finished);
                BurningActivity.Begin(world, context.Id, credit, death);
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            BodyMachine.LetGo(ref unit.Movement); // out of the hand (let go, disarmed, released); a thrown body is already off its feet
        }
    }
}
