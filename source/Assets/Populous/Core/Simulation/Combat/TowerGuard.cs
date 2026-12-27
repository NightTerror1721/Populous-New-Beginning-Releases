using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// The drum tower's shooter (in the original: inside a building only firewarriors look for enemies): every
    /// <c>guardEveryTurns</c> of its own turns a charged ranged unit in a drum tower looks over the square of its tower reach
    /// (idle reach + <c>towerRadiusBonus</c>, / 2 cells) for the first enemy it sees; it turns to it and fires at once from
    /// where it sits (the tower's attach point; the tower's rate and damage), plays its shooting clip, waits
    /// <see cref="AfterShotTurns"/> turns and sits down again. Other occupants never look from inside.
    /// </summary>
    public static class TowerGuard
    {
        /// <summary>Turns it waits after the volley before it sits again (0x28: at most 6 turns while its shot flies).</summary>
        public const int AfterShotTurns = 6;

        private const byte Watching = 0;
        private const byte Shooting = 1;
        private const byte Resting = 2;

        /// <summary>One turn of the occupant <paramref name="c"/>'s unit inside <paramref name="building"/>, an active building.</summary>
        public static void Turn(in ActivityContext c, ref UnitData unit, EntityId building)
        {
            World world = c.World;
            if (!world.Definitions.Building(world.Entities.Buildings.Get(building).Definition).Has(BuildingRoles.Garrison)
                || !RangedAttack.IsShooter(world, in unit))
            {
                return;
            }

            ref UnitActivity a = ref unit.Activity;
            UnitCombat combat = world.Definitions.Unit(unit.Definition).Combat;
            switch (a.Step)
            {
                case Watching:
                    if (!RangedAttack.CanFire(in unit) || combat.GuardEveryTurns <= 0 || c.TurnIndex % combat.GuardEveryTurns != 0)
                    {
                        return;
                    }

                    int cells = RangedAttack.Reach(world, in unit, combat.GuardRadius, true) >> 1;
                    UnitRole role = world.Definitions.Unit(unit.Definition).Role;
                    if (!world.AttackTargets.TryFirst(unit.Owner, role, false, false, AttackOptions.Shoot,
                        world.Map.Metrics.CellOf(unit.Transform.Position), cells, out EntityId target, c.Id))
                    {
                        return;
                    }

                    // 0x2c: faces it, the fire row starts and the volley leaves in the same turn.
                    Face(world, c.Id, in unit, AttackTargets.PositionOf(world, target), c.Tick);
                    if (!RangedAttack.Fire(world, c.Id, ref unit, target, true))
                    {
                        return;
                    }

                    a.Timer = (ushort)System.Math.Max(1, combat.ShootTurns);
                    a.Step = Shooting;
                    UnitPoses.Set(ref unit, UnitPose.Shooting, c.Tick);
                    return;
                case Shooting:
                    if (a.Timer > 0 && --a.Timer > 0)
                    {
                        return;
                    }

                    a.Timer = AfterShotTurns;
                    a.Step = Resting;
                    return;
                default:
                    if (a.Timer > 0 && --a.Timer > 0)
                    {
                        return;
                    }

                    UnitPoses.Set(ref unit, UnitPose.Sitting, c.Tick);
                    a.Step = Watching;
                    return;
            }
        }

        private static void Face(World world, EntityId id, in UnitData unit, WorldCoord at, long tick)
        {
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, at);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                world.Entities.TurnUnit(id, Angle.Atan2(d), tick);
            }
        }
    }
}
