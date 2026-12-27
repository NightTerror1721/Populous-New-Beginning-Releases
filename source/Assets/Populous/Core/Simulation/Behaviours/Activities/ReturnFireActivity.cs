using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>return-fire</c> (ActivityKind 31; the original state 0x24): a ranged unit that landed after a shot shoots back once:
    /// it turns to its attacker (sub-step 0), stops and fires a volley in its shooting pose (1), waits for the clip to end (2),
    /// then ends; what it did before starts again. Its target is <see cref="UnitActivity.Target"/>.
    /// </summary>
    public sealed class ReturnFireActivity : IUnitActivityHandler
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.ReturnFire;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            unit.Activity.Step = 0;
            unit.Activity.Timer = 0;
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            switch (a.Step)
            {
                case 0:
                    if (!world.Entities.Units.IsAlive(a.Target))
                    {
                        return ActivityResult.Done;
                    }

                    Face(world, context.Id, in unit, world.Entities.Units.Get(a.Target).Transform.Position);
                    a.Step = 1;
                    return ActivityResult.Continue;
                case 1:
                    if (unit.Movement.IsMoving)
                    {
                        MovementOrders.Stop(world, context.Id, context.Tick);
                    }

                    if (!world.Entities.Units.IsAlive(a.Target) || !world.Harm.IsHarmable(a.Target)
                        || Preaching.IsBeingWonBy(world.Entities, world.Relations, unit.Owner, in world.Entities.Units.Get(a.Target)))
                    {
                        return ActivityResult.Done;
                    }

                    UnitPoses.Set(ref unit, UnitPose.Shooting, context.Tick);
                    RangedAttack.Fire(world, context.Id, ref unit, a.Target, RangedAttack.InTower(world, in unit));
                    a.Timer = (ushort)System.Math.Max(1, world.Definitions.Unit(unit.Definition).Combat.ShootTurns);
                    a.Step = 2;
                    return ActivityResult.Continue;
                default:
                    if (a.Timer > 0 && --a.Timer > 0)
                    {
                        return ActivityResult.Continue;
                    }

                    UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
                    return ActivityResult.Done;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.Shooting)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        private static void Face(World world, EntityId id, in UnitData unit, WorldCoord at)
        {
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, at);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                MovementOrders.Face(world, id, Angle.Atan2(d), 1);
            }
        }
    }
}
