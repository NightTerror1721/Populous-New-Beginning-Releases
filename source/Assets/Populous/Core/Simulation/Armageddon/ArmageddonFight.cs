using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;
using Populous.Simulation.Spells;
using Populous.Simulation.Units;

namespace Populous.Simulation.Armageddon
{
    /// <summary>
    /// Armageddon's fight (plan F11.5.6): the charge, the leash and the shamans' duel.
    /// </summary>
    internal static class ArmageddonFight
    {
        /// <summary>
        /// Every fighter (not shamans) of each tribe in leaves its rank with a guard order on the arena's centre (area
        /// <c>chargeCells</c>). The shamans stay on their places.
        /// </summary>
        internal static void Charge(World world, ArmageddonState state, ArmageddonRules rules, long tick, ISimEventWriter events, bool timedOut)
        {
            state.Charged = true;
            state.CryTurns = rules.CryTurns;
            var orders = new OrderHandle[TribeId.MaxTribes + 1];
            int tribes = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (state.OrderOf(TribeId.FromRaw(raw)) >= 0)
                {
                    orders[raw] = world.Orders.Create(OrderRecord.Create(OrderKind.Guard, OrderFlags.None, TribeId.FromRaw(raw), state.Centre,
                        EntityId.None, tick));
                    tribes++;
                }
            }

            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Owner.IsNeutral || orders[unit.Owner.Raw].IsNone || units.IsDestroyRequested(id) || unit.Life != UnitLife.Alive
                    || world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
                {
                    continue;
                }

                ActivityContext c = ActivityContext.For(world, id, tick, events);
                if (unit.Activity.Kind == ActivityKinds.ArmageddonReady)
                {
                    ActivityMachine.End(in c, ref unit, ActivityExit.Replaced);
                }

                OrderIssue.IssueOne(world, id, ref unit, orders[unit.Owner.Raw], OrderKind.Guard, false, tick, events, out _);
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (!orders[raw].IsNone)
                {
                    world.Orders.ReleaseIfUnreferenced(orders[raw]);
                }
            }

            events?.Emit(new SimEvent(tick, ArmageddonEvents.Charge, tribes, timedOut ? 1 : 0, 0, 0));
        }

        /// <summary>After the charge a fighter (not a shaman) of a tribe in farther than <c>leash</c> from the centre dies.</summary>
        internal static void Leash(World world, ArmageddonState state, ArmageddonRules rules)
        {
            var metrics = world.Map.Metrics;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Owner.IsNeutral || state.OrderOf(unit.Owner) < 0 || unit.Life != UnitLife.Alive
                    || metrics.IsWithinUnits(state.Centre, unit.Transform.Position, rules.Leash)
                    || world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
                {
                    continue;
                }

                world.Harm.Kill(units.IdAt(slot), new DamageSource(TribeId.Neutral, EntityId.None, -1, true));
            }
        }

        /// <summary>
        /// One duel round over L = the tribes in with a shaman (in tribe order): with fewer than 2, nothing. Each shaman is
        /// shielded while her tribe has <c>minPeopleForShield</c> people, else her shield goes (and with it all but 1 health).
        /// For each target t in L the caster is the first of L after the last caster that is not t nor allied to it; of the
        /// targets that have one the least peopled is hit: <c>shielded</c> spell when shielded, else <c>open</c>. False when
        /// no target has a caster (then the mode ends: only allies are left).
        /// </summary>
        internal static bool Duel(World world, ArmageddonState state, ArmageddonRules rules, long tick, ISimEventWriter events)
        {
            Span<int> list = stackalloc int[TribeId.MaxTribes];
            Span<EntityId> shamans = stackalloc EntityId[TribeId.MaxTribes];
            int count = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (state.OrderOf(tribe) < 0 || !world.Tribes.IsStanding(tribe))
                {
                    continue;
                }

                EntityId shaman = world.ShamanLife.ShamanOf(tribe);
                if (!shaman.IsNone)
                {
                    list[count] = raw;
                    shamans[count++] = shaman;
                }
            }

            if (count < 2)
            {
                return true;
            }

            Pieces.PieceContent content = world.Definitions.Content;
            int shield = content != null && content.TryFindStatus(rules.ShieldStatus, out int s) ? s : -1;
            for (int i = 0; i < count; i++)
            {
                if (shield < 0)
                {
                    break;
                }

                ref UnitData her = ref world.Entities.Units.Get(shamans[i]);
                bool shielded = her.Statuses.IndexOf(DefinitionIndex.FromInt(shield)) >= 0;
                if (world.Tribes[TribeId.FromRaw(list[i])].People < rules.MinPeopleForShield)
                {
                    if (shielded)
                    {
                        world.Statuses.Remove(shamans[i], shield);
                        world.Entities.Units.Get(shamans[i]).Health = 1;
                    }
                }
                else
                {
                    world.Statuses.Apply(shamans[i], shield, TribeId.FromRaw(list[i]), rules.ShieldTurns);
                }
            }

            int target = -1;
            int caster = -1;
            int fewest = int.MaxValue;
            int last = state.LastCaster;
            for (int t = 0; t < count; t++)
            {
                for (int k = 0; k < count; k++)
                {
                    int i = (int)((uint)(last + 1 + k) % (uint)count);
                    if (i == t || world.Relations.IsAllied(TribeId.FromRaw(list[i]), TribeId.FromRaw(list[t])))
                    {
                        continue;
                    }

                    int people = world.Tribes[TribeId.FromRaw(list[t])].People;
                    if (people < fewest)
                    {
                        fewest = people;
                        target = t;
                        caster = i;
                    }

                    break;
                }
            }

            if (target < 0)
            {
                return false;
            }

            ref UnitData victim = ref world.Entities.Units.Get(shamans[target]);
            bool hasShield = shield >= 0 && victim.Statuses.IndexOf(DefinitionIndex.FromInt(shield)) >= 0;
            int spell = SpellIndex(content, hasShield ? rules.ShieldedSpell : rules.OpenSpell);
            state.LastCaster = caster;
            if (spell >= 0)
            {
                Casting.Launch(world, TribeId.FromRaw(list[caster]), spell, shamans[caster], victim.Transform.Position, shamans[target], true);
                events?.Emit(new SimEvent(tick, ArmageddonEvents.DuelCast, list[caster], unchecked((long)shamans[target].Raw), spell, 0));
            }

            return true;
        }

        private static int SpellIndex(Pieces.PieceContent content, string id)
        {
            if (content == null)
            {
                return -1;
            }

            for (int i = 0; i < content.SpellIds.Count; i++)
            {
                if (content.SpellIds[i] == id)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
