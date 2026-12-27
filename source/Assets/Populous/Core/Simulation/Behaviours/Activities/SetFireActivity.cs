using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>set-fire</c>: a spy walks toward its order's point and, every <c>burnEveryTurns</c>, once within its type's
    /// <c>actionReachUnits</c> (440) of it (sub 0), takes the wood pile on that cell nearest to it, else the first burnable
    /// scenery there (sub 1; none → done), walks within <c>burnReachUnits</c> (111) of it on both axes (sub 2), plays its
    /// fire-setting clip for <c>setFireTurns</c> and sets it alight with the <c>spy-set-fire</c> effect (sub 3), then the order
    /// is done. A target that goes on the way sends it back to sub 0. Burning does not unmask the spy.
    /// <see cref="UnitActivity.Target"/> = the target.
    /// </summary>
    public sealed class SetFireActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>The effect that sets the target alight.</summary>
        public const string FireEffect = "spy-set-fire";

        /// <summary>Walking toward the point until it is within reach (sub 0).</summary>
        public const byte ReachStep = 0;

        /// <summary>Choosing the target (sub 1).</summary>
        public const byte PickStep = 1;

        /// <summary>Walking to the target (sub 2).</summary>
        public const byte WalkStep = 2;

        /// <summary>Setting the fire (sub 3).</summary>
        public const byte FireStep = 3;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.SetFire;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            a.Point = context.World.Orders.Get(a.Order).Point;
            a.Target = EntityId.None;
            a.Timer = 0;
            a.Step = ReachStep;
            MovementOrders.Begin(context.World, context.Id, a.Point, context.Tick);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            switch (a.Step)
            {
                case ReachStep:
                    if (context.TurnIndex % world.Definitions.Source.Behaviour.Spy.BurnEveryTurns == 0
                        && world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, world.Definitions.Unit(unit.Definition).Combat.ActionReachUnits))
                    {
                        ActivityMachine.NextStep(ref a, PickStep);
                    }
                    else if (!unit.Movement.IsMoving)
                    {
                        MovementOrders.Begin(world, context.Id, a.Point, context.Tick);
                    }

                    return ActivityResult.Continue;
                case PickStep:
                    a.Target = Pick(world, in unit, a.Point);
                    if (a.Target.IsNone)
                    {
                        return ActivityResult.Done;
                    }

                    WoodWork.WalkTo(in context, a.Target);
                    ActivityMachine.NextStep(ref a, WalkStep);
                    return ActivityResult.Continue;
                case WalkStep:
                    return Walk(in context, ref unit);
                default:
                    return Fire(in context, ref unit);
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
        /// What a burn order at <paramref name="point"/> sets alight: the wood pile on its cell nearest to
        /// <paramref name="unit"/>, else the first burnable scenery there, else none.
        /// </summary>
        public static EntityId Pick(World world, in UnitData unit, WorldCoord point)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.SceneryIndex;
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            int cell = metrics.CellIndex(metrics.CellOf(point));
            EntityId pile = EntityId.None;
            EntityId burnable = EntityId.None;
            long nearest = long.MaxValue;
            for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                ref SceneryData s = ref scenery.AtSlot(slot);
                SceneryRoles roles = world.Definitions.Scenery(s.Definition).Roles;
                EntityId id = scenery.IdAt(slot);
                if ((roles & SceneryRoles.Pile) != 0)
                {
                    long d = metrics.DistanceSquaredRaw(unit.Transform.Position, s.Transform.Position);
                    if (d < nearest)
                    {
                        nearest = d;
                        pile = id;
                    }
                }
                else if (burnable.IsNone && (roles & SceneryRoles.Burnable) != 0)
                {
                    burnable = id;
                }
            }

            return pile.IsNone ? burnable : pile;
        }

        // Sub 2: walk to it; near enough on both axes → sub 3. A target that is gone → sub 0.
        private static ActivityResult Walk(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!world.Entities.Scenery.IsAlive(a.Target))
            {
                ActivityMachine.NextStep(ref a, ReachStep);
                return ActivityResult.Continue;
            }

            WorldCoord at = world.Entities.Scenery.Get(a.Target).Transform.Position;
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, at);
            int reach = world.Definitions.Source.Behaviour.Spy.BurnReachUnits;
            if (System.Math.Abs((long)d.RawX >> WorldCoord.SubUnitBits) <= reach && System.Math.Abs((long)d.RawZ >> WorldCoord.SubUnitBits) <= reach)
            {
                ActivityMachine.NextStep(ref a, FireStep);
                return ActivityResult.Continue;
            }

            if (!unit.Movement.IsMoving)
            {
                WoodWork.WalkTo(in c, a.Target); // as a gatherer walks to its tree
            }

            return ActivityResult.Continue;
        }

        // Sub 3: stop, face it and play the clip; at its end set it alight (once: a burning target is not lit again).
        private static ActivityResult Fire(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!world.Entities.Scenery.IsAlive(a.Target))
            {
                ActivityMachine.NextStep(ref a, ReachStep);
                return ActivityResult.Continue;
            }

            WorldCoord at = world.Entities.Scenery.Get(a.Target).Transform.Position;
            if (unit.Pose != UnitPose.SettingFire)
            {
                if (unit.Movement.IsMoving)
                {
                    MovementOrders.Stop(world, c.Id, c.Tick);
                }

                WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, at);
                if (d.RawX != 0 || d.RawZ != 0)
                {
                    world.Entities.TurnUnit(c.Id, Angle.Atan2(d), c.Tick);
                }

                UnitPoses.Set(ref unit, UnitPose.SettingFire, c.Tick);
                a.Timer = (ushort)System.Math.Max(1, world.Definitions.Source.Behaviour.Spy.SetFireTurns);
            }

            if (a.Timer > 0 && --a.Timer > 0)
            {
                return ActivityResult.Continue;
            }

            if (!world.Ignition.IsBurning(a.Target) && world.Definitions.Content.TryFindEffect(FireEffect, out int effect))
            {
                world.EffectServices.Spawner.Spawn(effect, new EffectSpawn { Owner = unit.Owner, Target = at, TargetEntity = a.Target, Origin = unit.Transform.Position });
            }

            return ActivityResult.Done;
        }
    }
}
