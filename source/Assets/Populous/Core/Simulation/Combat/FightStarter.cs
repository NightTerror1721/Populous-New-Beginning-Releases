using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// The one way into a fight (<c>World.FightStarter</c>). Orders, auto-guard, guards and rummage call it. Starting a fight
    /// against someone already fighting joins that fight when it is engaged and has room for the attacker's side.
    /// </summary>
    public sealed class FightStarter
    {
        private readonly World _world;

        internal FightStarter(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>
        /// <paramref name="attacker"/> starts a fight with <paramref name="target"/> (both forced into the <c>fight</c> activity, their
        /// orders kept for afterwards). False when either cannot fight, they are not enemies, the attacker never fights in melee
        /// or is fighting already, or the target is in a pre-fight (the original's refusal) or a fight it cannot join.
        /// </summary>
        public bool Start(EntityId attacker, EntityId target, FightStartMode mode)
        {
            if (attacker == target || !CanFight(attacker) || !CanFight(target))
            {
                return false;
            }

            ref UnitData a = ref _world.Entities.Units.Get(attacker);
            ref UnitData t = ref _world.Entities.Units.Get(target);
            if (!_world.Relations.AreEnemies(a.Owner, t.Owner) || Combat(in a).Has(CombatFlags.JoinFightSpecial) || Combat(in a).MeleeDamage <= 0)
            {
                return false;
            }

            FightStore store = _world.Fights;
            if (store.FightOf(attacker) >= 0)
            {
                return false;
            }

            int existing = store.FightOf(target);
            if (existing >= 0)
            {
                return store.Get(existing).Status == FightPhase.Engaged && Join(attacker, existing);
            }

            int fight = store.Open(a.Owner, t.Owner, t.Transform.Position, mode, _world.EffectServices.Seed);
            store.Add(fight, target, mode == FightStartMode.WalkTo ? FighterStep.Wait : FighterStep.Approach);
            store.Add(fight, attacker, FighterStep.Approach);
            store.Get(fight).FormTimer = (short)Math.Min(short.MaxValue, Rules.FormGiveUpTurns);
            FightActivity.Begin(_world, target);
            FightActivity.Begin(_world, attacker);
            _world.Events?.Emit(CombatEvents.Started(_world.Tick, store.Get(fight).Serial, attacker, target));
            return true;
        }

        /// <summary>
        /// <paramref name="unit"/> joins the engaged <paramref name="fight"/>: its tribe must be one of the two sides; a side
        /// has at most <c>maxPerSide</c> fighters, and a joiner of a full side replaces an own fighter of a lower rank, who
        /// leaves. Types that never fight in melee (firewarriors) do not join.
        /// </summary>
        public bool Join(EntityId unit, int fight)
        {
            FightStore store = _world.Fights;
            if (!store.IsActive(fight) || store.Get(fight).Status != FightPhase.Engaged || !CanFight(unit) || store.FightOf(unit) >= 0)
            {
                return false;
            }

            ref UnitData u = ref _world.Entities.Units.Get(unit);
            ref Fight f = ref store.Get(fight);
            if ((u.Owner != f.SideA && u.Owner != f.SideB) || Combat(in u).Has(CombatFlags.JoinFightSpecial) || Combat(in u).MeleeDamage <= 0)
            {
                return false;
            }

            CombatRules rules = Rules;
            int side = 0;
            int weakest = -1;
            int weakestRank = Combat(in u).FightRank;
            for (int i = 0; i < f.Count; i++)
            {
                EntityId other = store.Slot(fight, i).Unit;
                if (other.IsNone || _world.Entities.Units.Get(other).Owner != u.Owner)
                {
                    continue;
                }

                side++;
                int rank = Combat(in _world.Entities.Units.Get(other)).FightRank;
                if (rank < weakestRank)
                {
                    weakestRank = rank;
                    weakest = i;
                }
            }

            EntityId replaced = EntityId.None;
            if (side >= rules.MaxPerSide || f.Count >= rules.MaxFighters)
            {
                if (weakest < 0)
                {
                    return false;
                }

                replaced = store.Slot(fight, weakest).Unit;
                store.Leave(replaced);
                store.Compact(fight);
            }

            if (VanishesOnEngaging(unit))
            {
                return true; // joined and gone at once, the one it replaced already out
            }

            if (store.Add(fight, unit, FighterStep.Approach) < 0)
            {
                return false;
            }

            FightActivity.Begin(_world, unit);
            _world.Events?.Emit(CombatEvents.Joined(_world.Tick, store.Get(fight).Serial, unit, replaced));
            Split(fight);
            return true;
        }

        private void Split(int fight)
        {
            FightStore store = _world.Fights;
            Fight was = store.Get(fight);
            int countA = 0;
            int countB = 0;
            int lastA = -1;
            int lastB = -1;
            for (int i = 0; i < was.Count; i++)
            {
                EntityId other = store.Slot(fight, i).Unit;
                if (other.IsNone)
                {
                    continue;
                }

                TribeId owner = _world.Entities.Units.Get(other).Owner;
                if (owner == was.SideA)
                {
                    countA++;
                    lastA = i;
                }
                else if (owner == was.SideB)
                {
                    countB++;
                    lastB = i;
                }
            }

            if (countA < 2 || countB < 2)
            {
                return;
            }

            EntityId a = store.Slot(fight, lastA).Unit;
            EntityId b = store.Slot(fight, lastB).Unit;
            store.Leave(a);
            store.Leave(b);
            store.Compact(fight);
            int pair = store.Open(was.SideA, was.SideB, was.Centre, FightStartMode.Meet, _world.EffectServices.Seed);
            ref Fight n = ref store.Get(pair);
            n.Status = FightPhase.Engaged;
            n.Angle = FightRandom.Below(ref n.Rng, 360); // rand % 360, as the pre-fight's
            store.Add(pair, a, FighterStep.Approach);
            store.Add(pair, b, FighterStep.Approach);
            _world.Events?.Emit(CombatEvents.Started(_world.Tick, store.Get(pair).Serial, a, b));
        }

        /// <summary>
        /// A ghost entering a fight vanishes before it strikes or is struck: sound 0x22 and the tribe-coloured flash. So a
        /// ghost never deals or takes a blow; the fight it was in is left one fighter short. True when <paramref name="unit"/>
        /// vanished.
        /// </summary>
        public bool VanishesOnEngaging(EntityId unit)
        {
            if (!_world.Harm.IsHarmable(unit) || !_world.Entities.Units.Get(unit).Statuses.Has(Statuses.StatusModifierKind.Ghost))
            {
                return false;
            }

            _world.Harm.Kill(unit, new Units.DamageSource(TribeId.Neutral, EntityId.None, -1));
            return true;
        }

        /// <summary>Takes <paramref name="unit"/> out of its fight (death, conversion, a new order); false when it is in none.</summary>
        public bool Leave(EntityId unit) => _world.Fights.Leave(unit);

        /// <summary>
        /// True when <paramref name="unit"/> can stand in a fight now: alive, outside buildings, on its feet, a walker, and no
        /// flying hunter (and two angels meet in their own fight) nor its victim.
        /// </summary>
        public bool CanFight(EntityId unit)
        {
            if (unit.Kind != EntityKind.Unit || !_world.Harm.IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref _world.Entities.Units.Get(unit);
            ActivityKind kind = data.Activity.Kind;
            return data.Inside.IsNone && !data.Movement.IsOffFeet && kind != ActivityKinds.FlyingHunter && kind != ActivityKinds.Held
                && _world.Definitions.Unit(data.Definition).Role != UnitRole.AngelOfDeath
                && _world.Movers.TryGet(unit, out _, out _);
        }

        private CombatRules Rules => _world.Definitions.Source.Behaviour.Combat;

        private UnitCombat Combat(in UnitData unit) => _world.Definitions.Unit(unit.Definition).Combat;
    }
}
