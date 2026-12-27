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
    /// A shooter riding a vehicle (in the original: in a vehicle only firewarriors look for enemies, people in vehicles too):
    /// every <c>guardEveryTurns</c> of its own turns a charged ranged rider looks over the square of its reach (idle or
    /// under-order radius × the altitude band of its seat, / 2 cells) for the first enemy it sees, turns to it and fires from
    /// its seat (the vehicle goes on); it shows its shooting clip for <c>shootTurns</c>. Other riders never fight aboard
    /// (<see cref="AutoGuard"/> skips anyone inside). Uses the riding activity's <see cref="UnitActivity.Timer"/> for the clip.
    /// </summary>
    public static class RiderGuard
    {
        /// <summary>One turn of the rider <paramref name="c"/>'s unit (riding, its vehicle not wrecked).</summary>
        public static void Turn(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.Timer > 0)
            {
                if (--a.Timer == 0)
                {
                    UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
                }

                return;
            }

            if (unit.Owner.IsNeutral || !RangedAttack.IsShooter(world, in unit) || !RangedAttack.CanFire(in unit))
            {
                return;
            }

            Definitions.UnitStats definition = world.Definitions.Unit(unit.Definition);
            UnitCombat combat = definition.Combat;
            if (combat.GuardEveryTurns <= 0 || c.TurnIndex % combat.GuardEveryTurns != 0 || !AutoGuard.Allowed(world, c.Slot, in unit, out bool underOrder))
            {
                return;
            }

            int radius = underOrder ? combat.GuardRadiusOrder : combat.GuardRadius;
            int cells = RangedAttack.Reach(world, in unit, radius, false) >> 1;
            if (radius <= 0 || !world.AttackTargets.TryFirst(unit.Owner, definition.Role, false, false, AttackOptions.Shoot,
                world.Map.Metrics.CellOf(unit.Transform.Position), cells, out EntityId target, c.Id))
            {
                return;
            }

            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, AttackTargets.PositionOf(world, target));
            if (d.RawX != 0 || d.RawZ != 0)
            {
                world.Entities.TurnUnit(c.Id, Angle.Atan2(d), c.Tick);
            }

            if (RangedAttack.Fire(world, c.Id, ref unit, target, false))
            {
                a.Timer = (ushort)System.Math.Max(1, combat.ShootTurns);
                UnitPoses.Set(ref unit, UnitPose.Shooting, c.Tick);
            }
        }
    }
}
