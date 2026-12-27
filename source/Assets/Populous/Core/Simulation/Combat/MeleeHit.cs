using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Statuses;
using Populous.Simulation.Units;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// A blow in a fight: each side's damage is its type's melee damage × health / max health, at least <c>minDamage</c>, × its
    /// damage percent (bloodlust 300 %); the victim takes the striker's, and the striker the victim's too unless the move is
    /// the special one. Through <see cref="UnitHarm.Damage"/> as forced damage (shields do not stop fights; bloodlust's
    /// toughness divides it). A kill credits the striker's tribe with the victim's kill credit.
    /// </summary>
    public static class MeleeHit
    {
        /// <summary>The damage <paramref name="unit"/> deals with one blow now.</summary>
        public static int DamageOf(World world, in UnitData unit, CombatRules rules)
        {
            UnitCombat combat = world.Definitions.Unit(unit.Definition).Combat;
            int life = unit.MaxHealth;
            if (life <= 0)
            {
                life = Math.Max(1, world.Definitions.Unit(unit.Definition).Life);
            }
            long damage = Math.Max(rules.MinDamage, (long)combat.MeleeDamage * Math.Max(0, unit.Health) / life);
            if (unit.Statuses.Has(StatusModifierKind.DamagePercent))
            {
                damage = damage * world.Statuses.Percent(in unit, StatusModifierKind.DamagePercent) / 100;
            }

            return (int)Math.Min(int.MaxValue, damage);
        }

        /// <summary>
        /// <paramref name="striker"/> hits <paramref name="victim"/>; with <paramref name="special"/> only the victim is hurt.
        /// Both damages are worked out before either is applied. <paramref name="death"/> is the death they die (−1: the default).
        /// </summary>
        public static void Strike(World world, EntityId striker, EntityId victim, bool special, CombatRules rules, int death)
        {
            if (!world.Harm.IsHarmable(striker) || !world.Harm.IsHarmable(victim))
            {
                return;
            }

            UnitData s = world.Entities.Units.Get(striker);
            UnitData v = world.Entities.Units.Get(victim);
            if (s.Life != UnitLife.Alive || v.Life != UnitLife.Alive || s.Health <= 0 || v.Health <= 0)
            {
                return; // a lifeless body (death put off in the air) neither strikes nor is struck again
            }

            int byStriker = DamageOf(world, in s, rules);
            int byVictim = special ? 0 : DamageOf(world, in v, rules);
            Hurt(world, victim, byStriker, s.Owner, striker, death);
            if (byVictim > 0)
            {
                Hurt(world, striker, byVictim, v.Owner, victim, death);
            }
        }

        private static void Hurt(World world, EntityId unit, int amount, TribeId by, EntityId byUnit, int death)
        {
            if (!world.Harm.IsHarmable(unit))
            {
                return;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (data.Life != UnitLife.Alive || data.Health <= 0)
            {
                return;
            }

            world.Harm.Damage(unit, amount, new DamageSource(by, byUnit, death, forced: true));
            bool dead = !world.Harm.IsHarmable(unit) || world.Entities.Units.Get(unit).Life != UnitLife.Alive
                || world.Entities.Units.Get(unit).Health <= 0; // credited once: only the blow that takes it from alive to dead
            if (dead && !by.IsNeutral)
            {
                world.Events?.Emit(new SimEvent(world.Tick, CombatEvents.FightKilled, world.Entities.Units.Get(unit).Owner.Raw, by.Raw, 0, 0));
                world.CombatStats.Killed(by, world.Definitions.Unit(world.Entities.Units.Get(unit).Definition).Combat.KillCredit);
            }
        }
    }
}
