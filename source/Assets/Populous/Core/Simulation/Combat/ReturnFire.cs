using Populous.Core.Identity;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// A ranged unit shoots back at whoever shot it: a shooter hit while it is alive, idle (no order of its own) and charged
    /// remembers its attacker; when it lands from the blast's push, and the attacker is still alive and in sight (its sight
    /// reach + <c>returnFireRange</c>) and it can fire, it turns and fires one volley
    /// (<see cref="Behaviours.Activities.ReturnFireActivity"/>), then goes back to what it did.
    /// </summary>
    public static class ReturnFire
    {
        /// <summary>Marks <paramref name="attacker"/> as the one <paramref name="unit"/> shoots back at when it lands, when it may.</summary>
        public static void Mark(World world, EntityId unit, EntityId attacker)
        {
            if (unit.Kind != EntityKind.Unit || attacker.Kind != EntityKind.Unit || !world.Entities.Units.IsAlive(unit))
            {
                return;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (data.Life != Units.UnitLife.Alive || data.Health <= 0 || !RangedAttack.IsShooter(world, in data) || !RangedAttack.CanFire(in data)
                || !world.OrderQueues.Current(unit.Index).IsNone)
            {
                return;
            }

            data.ReturnFireAt = attacker;
        }

        /// <summary>
        /// The unit landed: its mark is cleared, and it shoots back when its attacker is alive, an enemy, in sight and it can
        /// fire. True when it set out to shoot.
        /// </summary>
        public static bool Landed(in ActivityContext c, ref UnitData unit)
        {
            EntityId attacker = unit.ReturnFireAt;
            if (attacker.IsNone)
            {
                return false;
            }

            unit.ReturnFireAt = EntityId.None;
            World world = c.World;
            if (!world.Entities.Units.IsAlive(attacker) || !world.Harm.IsHarmable(attacker)
                || !world.Relations.AreEnemies(unit.Owner, world.Entities.Units.Get(attacker).Owner) || !RangedAttack.CanFire(in unit)
                || !RangedAttack.InSight(world, in unit, attacker, world.Definitions.Source.Behaviour.Combat.ReturnFireRange))
            {
                return false;
            }

            if (!ActivityMachine.Change(in c, ref unit, ActivityKinds.ReturnFire, OrderHandle.None, ActivityExit.Replaced))
            {
                return false;
            }

            unit.Activity.Target = attacker;
            return true;
        }
    }
}
