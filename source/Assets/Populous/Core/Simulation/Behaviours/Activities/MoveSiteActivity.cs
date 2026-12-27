using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Projectiles;
using Populous.Simulation.Terrain;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// The shaman moves her tribe's reincarnation site. She walks until she is within <c>moveReachUnits</c> of the new centre
    /// on both axes, levitates <c>movePoseTurns</c>, starts the move wave there (<c>waves.move</c>, at the moved height) and
    /// waits at least <c>moveWaveMinTurns</c> and until it ends; then the site swaps to the new centre and she shoots one
    /// <c>moveShot</c> every <c>moveShotTurns</c>, facing it, to each pillar slot from the last to the first; where a shot
    /// lands <c>pillarLanding</c> replaces that slot's pillar. Pushed out of reach before the wave, she walks back; stopping
    /// short of an unreachable centre <c>MaxWalks</c> times ends the order. The order's point is the new centre's cell centre;
    /// <see cref="UnitActivity.SubTimer"/> counts the walks, then keeps the moved height, then counts the turns between shots.
    /// The level start gives every free shaman this order to her own site (<see cref="Tribes.ShamanInitialOrder"/>): that is
    /// how a site gets its wave and pillars. Interrupted (death, a new order), what was started goes on as in the original: a
    /// running wave still levels the new centre, and after the swap the slots not shot keep their old pillars.
    /// </summary>
    public sealed class MoveSiteActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Walking to the new centre.</summary>
        public const byte WalkStep = 0;

        /// <summary>Levitating.</summary>
        public const byte LevitateStep = 1;

        /// <summary>Waiting for the wave.</summary>
        public const byte WaveStep = 2;

        /// <summary>Shooting to the pillar slots (<see cref="UnitActivity.Timer"/> = the next slot).</summary>
        public const byte ShootStep = 3;

        // Times she starts walking again after stopping short of the centre before the order ends.
        private const int MaxWalks = 3;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.MoveSite;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <summary>
        /// True while she makes the site (levitating, the wave, the shots): she cannot be selected nor pointed at until she is
        /// done (from the 1.5). Walking there she can.
        /// </summary>
        public static bool IsMaking(in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.MoveSite && unit.Activity.Step >= LevitateStep && unit.Activity.Step <= ShootStep;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            a.Point = context.World.Orders.Get(a.Order).Point;
            a.Target = EntityId.None;
            a.Step = WalkStep;
            a.Timer = 0;
            a.SubTimer = 0;
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ReincarnationSites sites = world.Sites;
            ReincarnationRules rules = sites.Rules;
            ref UnitActivity a = ref unit.Activity;
            if (unit.Owner.IsNeutral || !sites[unit.Owner].Active || !sites.IsEnabled(unit.Owner))
            {
                return ActivityResult.Failed;
            }

            CellCoord centre = world.Map.Metrics.CellOf(a.Point);
            switch (a.Step)
            {
                case WalkStep:
                    if (!InReach(world, in unit, a.Point, rules.MoveReachUnits))
                    {
                        if (unit.Movement.IsMoving)
                        {
                            return ActivityResult.Continue;
                        }

                        // Stopped short (an unreachable centre: water, another island): a few new tries, then the order ends. The walk
                        // is exact: an arrival slot of the cell can lie beyond moveReachUnits (a skirmish start 140 units off).
                        return ++a.SubTimer > MaxWalks || !MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true)
                            ? ActivityResult.Failed
                            : ActivityResult.Continue;
                    }

                    MovementOrders.Stop(world, context.Id, context.Tick);
                    UnitPoses.Set(ref unit, UnitPose.Levitating, context.Tick);
                    a.Step = LevitateStep;
                    a.Timer = (ushort)Math.Max(0, rules.MovePoseTurns);
                    return ActivityResult.Continue;
                case LevitateStep:
                    if (!IdleMoves.CountDown(ref a.Timer))
                    {
                        return ActivityResult.Continue;
                    }

                    if (!InReach(world, in unit, a.Point, rules.MoveReachUnits))
                    {
                        UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
                        a.Step = WalkStep; // out of range, back to walking
                        return ActivityResult.Continue;
                    }

                    // Ordered to its own site (the level-start order): the site keeps its height, rounded by the wave (102 → 128
                    // on campaign 1, measured in the 1.5 with Script4 on 2026-12-02). Elsewhere: the average of the area.
                    ref readonly ReincarnationSite current = ref sites[unit.Owner];
                    int height = current.Active && current.Centre == centre ? sites.RoundHeight(current.Height) : sites.MovedHeightAt(centre);
                    if (!sites.StartWave(unit.Owner, rules.MoveWave, centre, height) && sites.IsWaveRunning(unit.Owner))
                    {
                        return ActivityResult.Continue; // another wave of the tribe still runs: she levitates until it ends
                    }

                    // She keeps levitating (anim 0x5d loops) until the last shot; from here SubTimer keeps the height.
                    a.SubTimer = (ushort)height;
                    a.Step = WaveStep;
                    a.Timer = (ushort)Math.Max(0, rules.MoveWaveMinTurns);
                    return ActivityResult.Continue;
                case WaveStep:
                    if (!IdleMoves.CountDown(ref a.Timer) || sites.IsWaveRunning(unit.Owner))
                    {
                        return ActivityResult.Continue;
                    }

                    if (!sites.Move(unit.Owner, centre, a.SubTimer))
                    {
                        return ActivityResult.Failed;
                    }

                    if (!sites.TryGetMoveShot(out _, out _))
                    {
                        sites.Pillars.RaiseAll(unit.Owner, centre); // a content without the shot or its landing: the pillars rise at once
                        return ActivityResult.Done;
                    }

                    a.Step = ShootStep;
                    a.Timer = (ushort)Math.Max(0, sites.Pillars.PerTribe - 1);
                    a.SubTimer = 0; // from here the turns to the next shot
                    return sites.Pillars.PerTribe > 0 ? Shoot(in context, ref unit, centre) : ActivityResult.Done;
                default:
                    return Shoot(in context, ref unit, centre);
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Activity.Step >= LevitateStep && reason != ActivityExit.Destroyed)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        // One shot every moveShotTurns, facing it, to the slot in Timer (in the original: slots 7 … 0, every other turn);
        // SubTimer counts the turns to the next one; done after slot 0.
        private static ActivityResult Shoot(in ActivityContext context, ref UnitData unit, CellCoord centre)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.SubTimer > 0)
            {
                a.SubTimer--;
                return ActivityResult.Continue;
            }

            a.SubTimer = (ushort)Math.Max(0, world.Sites.Rules.MoveShotTurns - 1);
            int slot = a.Timer;
            if (world.Sites.TryGetMoveShot(out int projectile, out int landing) && slot < world.Sites.Rules.Pillars.Count)
            {
                MapMetrics metrics = world.Map.Metrics;
                CellCoord offset = world.Sites.Rules.Pillars[slot];
                WorldCoord to = metrics.CellCenter(metrics.WrapCell(centre.X + offset.X, centre.Z + offset.Z));
                IdleMoves.FaceTowards(in context, in unit, to, 1);
                var sampler = new TerrainSampler(world.Map);
                int from = Math.Max(unit.Transform.Altitude, sampler.HeightAt(unit.Transform.Position))
                    + world.Definitions.Source.Projectiles[projectile].StartHeight;
                int ground = sampler.HeightAt(to);
                world.Projectiles.Shoot(world, projectile, unit.Owner, context.Id, unit.Transform.Position, from, to, ground, EntityId.None, landing,
                    new ShotArgs(slot));
            }

            if (slot == 0)
            {
                return ActivityResult.Done;
            }

            a.Timer = (ushort)(slot - 1);
            return ActivityResult.Continue;
        }

        // arrived when within the reach on both axes.
        private static bool InReach(World world, in UnitData unit, WorldCoord point, int reach)
        {
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, point);
            long raw = (long)reach * WorldCoord.SubUnitsPerUnit;
            return Math.Abs((long)d.RawX) <= raw && Math.Abs((long)d.RawZ) <= raw;
        }
    }
}
