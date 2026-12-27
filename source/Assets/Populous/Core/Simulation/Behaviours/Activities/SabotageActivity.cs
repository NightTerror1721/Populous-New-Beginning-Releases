using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Combat;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>sabotage</c>: a spy sets fire to the building of its order (<see cref="UnitActivity.Target"/>; gone → done). It walks
    /// to the building's side point (<see cref="SidePoint"/>, within <c>sabotageReachUnits</c> on both axes; sub 0), looks
    /// around for <c>lookTurns</c>, turning every <c>lookEveryTurns</c> to the building's spawn point ± <c>lookAngle</c> (sub
    /// 1), faces the building and plays its fire-setting clip, then the spark (<c>spy-sabotage</c>: big fire and sound 0x36)
    /// starts <c>sparkUnits</c> toward the spawn point (sub 2); while it looks and sets the fire a person of the tribe it
    /// imitates within <c>nearCells</c> unmasks it. After <c>backTurns</c> (sub 3) the building is set on fire (in the
    /// original: not a fireproof one or one burning already); it waits <c>waitTurns</c> (sub 4), a human's spy found out with
    /// <c>sabotageSpotPercent</c>, and shows itself again (in the original: not invisible).
    /// </summary>
    public sealed class SabotageActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>The spark's effect.</summary>
        public const string SparkEffect = "spy-sabotage";

        public const string InvisibleStatus = "invisible";

        /// <summary>Walking to the side point (sub 0).</summary>
        public const byte GoStep = 0;

        /// <summary>Looking around (sub 1).</summary>
        public const byte LookStep = 1;

        /// <summary>Setting the fire: the clip, then the spark (sub 2).</summary>
        public const byte SparkStep = 2;

        /// <summary>Backing off before the building catches (sub 3).</summary>
        public const byte BackStep = 3;

        /// <summary>Waiting by the burning building (sub 4).</summary>
        public const byte WaitStep = 4;

        // Into the side cell toward the spawn point (in the original: 0x20 or 0x1e0 from the cell's low edge, the centre being
        // 0x100).
        private const int SideInset = 0xe0;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Sabotage;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            a.Target = context.World.Orders.Get(a.Order).Target;
            a.Step = GoStep;
            a.Timer = 0;
            if (Alive(context.World, a.Target))
            {
                a.Point = SidePoint(context.World, a.Target);
                MovementOrders.Begin(context.World, context.Id, a.Point, context.Tick, true);
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (!Alive(world, a.Target))
            {
                return ActivityResult.Done;
            }

            SpyRules rules = world.Definitions.Source.Behaviour.Spy;
            switch (a.Step)
            {
                case GoStep:
                    return Go(in context, ref unit, rules);
                case LookStep:
                    Look(in context, ref unit, rules);
                    return ActivityResult.Continue;
                case SparkStep:
                    Spark(in context, ref unit, rules);
                    return ActivityResult.Continue;
                case BackStep:
                    if (a.Timer > 0 && --a.Timer > 0)
                    {
                        return ActivityResult.Continue;
                    }

                    Face(world, context.Id, in unit, world.Entities.Buildings.Get(a.Target).Transform.Position, context.Tick);
                    world.Ignition.Ignite(a.Target, 0, -1, unit.Owner);
                    ActivityMachine.NextStep(ref a, WaitStep);
                    a.Timer = (ushort)System.Math.Max(1, rules.WaitTurns);
                    Waits(in context, ref unit, rules);
                    return ActivityResult.Continue;
                default:
                    return a.Timer > 0 && --a.Timer > 0 ? ActivityResult.Continue : ActivityResult.Done;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.SettingFire)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        /// <summary>
        /// Where a saboteur stands: in the building's door cell, <see cref="SideInset"/> from its centre toward the building's
        /// spawn point along the axis that points closest to it.
        /// </summary>
        public static WorldCoord SidePoint(World world, EntityId building)
        {
            MapMetrics metrics = world.Map.Metrics;
            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            WorldCoord cell = metrics.CellCenter(metrics.CellOf(BuildingPoints.Door(world.Definitions, metrics, in data)));
            WorldOffset toward = metrics.Offset(cell, BuildingPoints.Spawn(world.Definitions, metrics, in data));
            WorldOffset step = System.Math.Abs(toward.RawX) > System.Math.Abs(toward.RawZ)
                ? WorldOffset.FromUnits(toward.RawX < 0 ? -SideInset : SideInset, 0)
                : WorldOffset.FromUnits(0, toward.RawZ < 0 ? -SideInset : SideInset);
            return metrics.Wrap(cell + step);
        }

        // A sabotage target: a building still standing.
        private static bool Alive(World world, EntityId building) =>
            building.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(building) && !world.Entities.Buildings.IsDestroyRequested(building);

        // Sub 0: near the side point on both axes → stop and look around; a walk that ended short fails the order.
        private static ActivityResult Go(in ActivityContext c, ref UnitData unit, SpyRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, a.Point);
            int reach = rules.SabotageReachUnits;
            if (System.Math.Abs((long)d.RawX >> WorldCoord.SubUnitBits) <= reach && System.Math.Abs((long)d.RawZ >> WorldCoord.SubUnitBits) <= reach)
            {
                MovementOrders.Stop(world, c.Id, c.Tick);
                ActivityMachine.NextStep(ref a, LookStep);
                a.Timer = (ushort)System.Math.Max(1, rules.LookTurns);
                Look(in c, ref unit, rules, true);
                return ActivityResult.Continue;
            }

            return unit.Movement.IsMoving ? ActivityResult.Continue : ActivityResult.Failed;
        }

        // Sub 1: every lookEveryTurns (and at once) it turns to the spawn point ± lookAngle, by turns; then the clip.
        private static void Look(in ActivityContext c, ref UnitData unit, SpyRules rules, bool first = false)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!first && (a.Timer == 0 || --a.Timer == 0))
            {
                Face(world, c.Id, in unit, world.Entities.Buildings.Get(a.Target).Transform.Position, c.Tick);
                UnitPoses.Set(ref unit, UnitPose.SettingFire, c.Tick);
                ActivityMachine.NextStep(ref a, SparkStep);
                a.Timer = (ushort)System.Math.Max(1, rules.SetFireTurns);
            }
            else if (first || c.TurnIndex % rules.LookEveryTurns == 0)
            {
                WorldCoord spawn = BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.Get(a.Target));
                WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, spawn);
                Angle toward = d.RawX != 0 || d.RawZ != 0 ? Angle.Atan2(d) : unit.Transform.Heading;
                world.Entities.TurnUnit(c.Id, (c.TurnIndex & 4) == 0 ? toward - rules.LookAngle : toward + rules.LookAngle, c.Tick);
            }

            SpottedNear(world, c.Id, in unit, rules);
        }

        // Sub 2: the clip runs out → the spark toward the spawn point and back off.
        private static void Spark(in ActivityContext c, ref UnitData unit, SpyRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.Timer > 0 && --a.Timer > 0)
            {
                SpottedNear(world, c.Id, in unit, rules);
                return;
            }

            WorldCoord spawn = BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.Get(a.Target));
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, spawn);
            Angle toward = d.RawX != 0 || d.RawZ != 0 ? Angle.Atan2(d) : unit.Transform.Heading;
            WorldCoord at = world.Map.Metrics.Wrap(unit.Transform.Position + WorldOffset.FromHeading(toward, Fixed32.FromInt(rules.SparkUnits)));
            if (world.Definitions.Content.TryFindEffect(SparkEffect, out int effect))
            {
                world.EffectServices.Spawner.Spawn(effect, new EffectSpawn { Owner = unit.Owner, Target = at, Origin = unit.Transform.Position });
            }

            UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
            world.Entities.TurnUnit(c.Id, toward + rules.BackAngle, c.Tick);
            ActivityMachine.NextStep(ref a, BackStep);
            a.Timer = (ushort)System.Math.Max(1, rules.BackTurns);
            SpottedNear(world, c.Id, in unit, rules);
        }

        // Sub 4's start: the spy may be found out (the building owner's chance; the original spared the computer's spies, every
        // tribe's now), then it shows itself again.
        private static void Waits(in ActivityContext c, ref UnitData unit, SpyRules rules)
        {
            World world = c.World;
            if (rules.SabotageSpotPercent > 0 && !unit.Owner.IsNeutral
                && world.Rng.NextInt(100) < rules.SabotageSpotPercent)
            {
                Disguise.Unmask(world, c.Id);
            }

            if (world.Definitions.Content.TryFindStatus(InvisibleStatus, out int invisible))
            {
                world.Statuses.Remove(c.Id, invisible);
            }
        }

        // A person of the tribe it imitates close by unmasks it.
        private static void SpottedNear(World world, EntityId id, in UnitData unit, SpyRules rules)
        {
            if (rules.NearCells > 0 && !unit.DisguisedAs.IsNeutral
                && Disguise.TribeNear(world, unit.DisguisedAs, world.Map.Metrics.CellOf(unit.Transform.Position), rules.NearCells))
            {
                Disguise.Unmask(world, id);
            }
        }

        private static void Face(World world, EntityId id, in UnitData unit, WorldCoord point, long tick)
        {
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, point);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                world.Entities.TurnUnit(id, Angle.Atan2(d), tick);
            }
        }
    }
}
