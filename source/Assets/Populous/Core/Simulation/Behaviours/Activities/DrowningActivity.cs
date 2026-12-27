using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>drowning</c> (the original person state 2 DROWNING): a person standing in the sea. Each person turn
    /// (<see cref="ActivitySystem"/>) one on its feet (not inside, dying, held, carried, knocked off its feet, in the air or in
    /// a trance, and not an angel: the type's NON_DROWNABLE, ours: a mover off the land domain) on a point that is not land
    /// starts drowning. Entry: its order is dropped, it is deselected, stops (its height kept), runs no command meanwhile
    /// (<see cref="Orders.OrderIssue.RunsNoCommand"/>); its cry (sound 0x11) and a splash (effect 0x41). Each turn: it drifts
    /// <c>behaviour.drown.drift</c> toward the open sea on a coast cell (the shore's orientation), straight back in open sea;
    /// on land again it is rescued (back to its default activity), else it goes <c>sinkRate</c> down and at <c>depth</c> below
    /// sea level it dies the <c>drowned</c> death (state 3: sound 0x10, a shaman's 0xf). Its look is the panic run (anim row
    /// 26: 156 … 160, the wild and the shaman walk), as the burning.
    /// </summary>
    public sealed class DrowningActivity : IUnitActivityHandler
    {
        /// <summary>The death of the drowned.</summary>
        public const string DeathId = "drowned";

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Drowning;

        /// <summary>
        /// True when <paramref name="unit"/> should start drowning now. One that jumped off a vehicle does not drown on a coast
        /// cell until it has stood on land (<see cref="UnitData.WadingAshore"/>, cleared here then).
        /// </summary>
        public static bool ShouldDrown(World world, EntityId id, ref UnitData unit)
        {
            ActivityKind kind = unit.Activity.Kind;
            if (!unit.Inside.IsNone || unit.Life == Populous.Simulation.Units.UnitLife.Dying || CastActivity.IsInTrance(in unit) || kind == ActivityKinds.Drowning
                || kind == ActivityKinds.Held || kind == ActivityKinds.FlyingHunter
                || unit.Movement.IsOffFeet)
            {
                return false;
            }

            // On its feet (not airborne) it stands on the ground: a standing person's altitude is not kept when the land under it
            // goes down, so the original's altitude ≤ ground test is the mover's state here.
            if (ShoreLand.IsLandAt(world.Map, unit.Transform.Position))
            {
                unit.WadingAshore = false;
                return false;
            }

            if (unit.WadingAshore && unit.Inside.IsNone && ShoreLand.IsCoastAt(world.Map, unit.Transform.Position))
            {
                return false;
            }

            return world.Movers.TryGet(id, out IMoverPool pool, out int slot) && pool.Stats(slot).Domain == MovementDomain.Land
                && !world.Carries.IsCarried(id); // off its feet is unit.Movement.IsOffFeet: a fall's record is dropped a turn later
        }

        /// <summary>Sets <paramref name="unit"/> drowning. False when it is not harmable.</summary>
        public static bool Begin(World world, EntityId unit)
        {
            if (!world.Harm.IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            world.Harm.Disarm(unit, ref data);
            data = ref world.Entities.Units.Get(unit);
            world.Selection.Deselect(ref data);
            ActivityContext c = ActivityContext.For(world, unit, world.Tick, world.Events);
            ActivityMachine.Change(in c, ref data, ActivityKinds.Drowning, OrderHandle.None, ActivityExit.Replaced);
            return true;
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            IdleMoves.Stand(in context);
            World world = context.World;
            if (world.Movers.TryGet(context.Id, out IMoverPool pool, out int slot))
            {
                BodyMachine.TakeSettle(ref pool.Mover(slot)); // TF 2: no grounding while it drowns (MoverGround)
            }

            WorldCoord at = unit.Transform.Position;
            int ground = new TerrainSampler(world.Map).HeightAt(at);
            if (unit.Transform.Altitude > ground)
            {
                world.Entities.MoveUnit(context.Id, at, ground, unit.Transform.Heading, context.Tick);
            }

            DrowningCues cues = context.World.Definitions.Content.DrowningCues;
            Cue(context.World, context.Id, cues.Cry, unit.Transform.Position);
            Cue(context.World, context.Id, cues.Splash, unit.Transform.Position);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            MapGrid map = world.Map;
            DrownRules rules = world.Definitions.Source.Behaviour.Drown;
            EntityTransform place = unit.Transform;
            Angle heading = place.Heading;
            Angle drift = Arrival.ShoreDirection(map, map.Metrics.CellOf(place.Position), heading + Angle.HalfTurn);
            var step = WorldOffset.FromUnits((int)(((long)drift.Sin().Raw * rules.Drift) >> 16), (int)(((long)drift.Cos().Raw * rules.Drift) >> 16));
            WorldCoord at = map.Metrics.Wrap(place.Position + step);
            if (ShoreLand.IsLandAt(map, at))
            {
                // Washed onto land: rescued, back to its type's default state.
                world.Entities.MoveUnit(context.Id, at, new TerrainSampler(map).HeightAt(at), heading, context.Tick);
                return ActivityResult.Done;
            }

            int altitude = place.Altitude - rules.SinkRate;
            world.Entities.MoveUnit(context.Id, at, altitude, heading, context.Tick);
            if (altitude > -rules.Depth)
            {
                return ActivityResult.Continue;
            }

            // Under: state 3 (dying), its sound.
            DrowningCues cues = world.Definitions.Content.DrowningCues;
            bool shaman = world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman;
            Cue(world, context.Id, shaman ? cues.ShamanDeath : cues.Death, at); // still alive this tick
            int death = world.Definitions.Content.TryFindDeath(DeathId, out int found) ? found : -1; // −1: the default death
            world.Harm.Kill(context.Id, new DamageSource(TribeId.Neutral, EntityId.None, death, forced: true));
            return ActivityResult.Continue; // it died: its activity is over already
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        private static void Cue(World world, EntityId unit, int cue, WorldCoord at)
        {
            if (world.Events != null && cue >= 0)
            {
                world.Events.Emit(EffectEvents.CueEvent(world.Tick, unit, cue, 0, 0, at)); // on the person: its tribe picks the clips
            }
        }
    }
}
