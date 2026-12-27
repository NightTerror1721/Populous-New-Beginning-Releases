using System;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Spells;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The charge plan (plan F15.9b, design part ChargeScheduler): every think, unless the last <c>chargePlanning</c> roll (one
    /// per <c>chargePlanningRoll</c>) failed (then the needs are ignored and it charges as with none), it lists the charge
    /// needs (the defence reserve of each spell with the defence role, due now while a threat stands inside the defence radius;
    /// the wants of other modules and scripts, <see cref="Want"/>, dropped once their deadline passes), adds them up per spell
    /// (capped at the maximum charges; charges held count first) and orders them: those with a deadline by deadline, then by
    /// value per mana still missing. Only the head charges, plus the next ones while what the chosen ones still lack fits in
    /// one update's income (so nothing is wasted), at most <c>maxCharging</c>. A new head replaces the one charging only with
    /// an earlier deadline or <c>chargeHysteresis</c> percent more value per mana, never when the current one fills within an
    /// update. Without needs it charges the most useful spell below its maximum (damage or conversion, best value per mana,
    /// then cheapest, less dear the more the tribe likes it), more only while the income would be wasted; once the useful ones
    /// are full, the others the same way; nothing when the income is negative or everything is full. Never every spell at once.
    /// Changes go out as the player's own <see cref="SetSpellChargingCommand"/> toggles; full spells are left as they are.
    /// </summary>
    public sealed partial class SpellsModule
    {
        /// <summary>Most wants kept at once.</summary>
        public const int MaxWants = 16;

        private readonly ChargeWant[] _wants = new ChargeWant[MaxWants];
        private readonly int[] _needCharges;
        private readonly long[] _needDeadline;
        private readonly long[] _needValue;
        private readonly int[] _order;
        private readonly bool[] _on;
        private int _wantCount;
        private int _head = -1;
        private bool _planned;
        private long _nextRoll = long.MinValue;

        /// <summary>The spell at the head of the charge plan after the last think; -1 = none.</summary>
        public int ChargeHead => _head;

        /// <summary>Wants kept.</summary>
        public int WantCount => _wantCount;

        /// <summary>Whether <paramref name="source"/> wants a charge of <paramref name="spell"/> (inspector, tests).</summary>
        public bool Wants(int spell, AiModuleId source)
        {
            for (int i = 0; i < _wantCount; i++)
            {
                if (_wants[i].Spell == spell && _wants[i].Source == source)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The deadline of <paramref name="source"/>'s want for <paramref name="spell"/>; −1 when it wants none.</summary>
        public long WantBy(int spell, AiModuleId source)
        {
            for (int i = 0; i < _wantCount; i++)
            {
                if (_wants[i].Spell == spell && _wants[i].Source == source)
                {
                    return _wants[i].ByTick;
                }
            }

            return -1;
        }

        /// <summary>
        /// Asks for <paramref name="charges"/> charges of <paramref name="spell"/> by tick <paramref name="byTick"/>
        /// (<see cref="long.MaxValue"/> = no deadline), worth <paramref name="value"/> ME, for <paramref name="source"/>; replaces the
        /// same source's want for that spell, 0 charges drops it. False when the list is full.
        /// </summary>
        public bool Want(int spell, int charges, long byTick, long value, AiModuleId source)
        {
            if (spell < 0 || spell >= _on.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(spell));
            }

            if (charges < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(charges));
            }

            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            for (int i = 0; i < _wantCount; i++)
            {
                if (_wants[i].Spell == spell && _wants[i].Source == source)
                {
                    if (charges == 0)
                    {
                        _wants[i] = _wants[--_wantCount];
                    }
                    else
                    {
                        _wants[i] = new ChargeWant(spell, charges, byTick, value, source);
                    }

                    return true;
                }
            }

            if (charges == 0)
            {
                return true;
            }

            if (_wantCount == _wants.Length)
            {
                return false;
            }

            _wants[_wantCount++] = new ChargeWant(spell, charges, byTick, value, source);
            return true;
        }

        private void PlanCharging(in AiContext context)
        {
            IWorldView view = context.View;
            AiSpellParameters ids = _ai.SpellParameters;
            Array.Clear(_on, 0, _on.Length);
            int income = view.SpellCharging.LastIncome(context.Tribe);
            if (context.Tick >= _nextRoll)
            {
                _planned = context.Rng.Chance(context.Parameters.Get(ids.ChargePlanning));
                _nextRoll = context.Tick + context.Parameters.Get(ids.ChargePlanningRoll);
            }

            if (!_planned)
            {
                // A failed roll plans badly, never everything at once: the generally most useful spell, needs ignored.
                if (income > 0)
                {
                    PlanIdle(context, income);
                }
                else
                {
                    _head = -1;
                }
            }
            else
            {
                int count = CollectNeeds(context);
                if (count > 0)
                {
                    PlanNeeds(context, count, Math.Max(0, income));
                }
                else if (income > 0)
                {
                    PlanIdle(context, income);
                }
                else
                {
                    _head = -1;
                }
            }

            Apply(context);
        }

        // Needs per spell into _need*, the open ones (wanting more than held) ordered into _order; returns how many.
        private int CollectNeeds(in AiContext context)
        {
            IWorldView view = context.View;
            AiContentIndex content = _ai.Shared.Content;
            Array.Clear(_needCharges, 0, _needCharges.Length);
            Array.Clear(_needValue, 0, _needValue.Length);
            for (int s = 0; s < _needDeadline.Length; s++)
            {
                _needDeadline[s] = long.MaxValue;
            }

            int reserve = context.Parameters.Get(_ai.SpellParameters.ReserveCharges);
            long reserveDeadline = long.MaxValue;
            if (ThreatInBase(context))
            {
                reserveDeadline = context.Tick;
            }

            for (int s = 0; s < _on.Length && reserve > 0; s++)
            {
                if (Usable(view, context, s) && (content.Spell(s).Roles & AiRoles.Defence) != 0 && WeightOf(context, s) > 0)
                {
                    AddNeed(view, s, reserve, reserveDeadline, (long)_ai.Valuation.SpellValue(s) * 2);
                }
            }

            for (int i = _wantCount - 1; i >= 0; i--)
            {
                if (_wants[i].ByTick < context.Tick)
                {
                    _wants[i] = _wants[--_wantCount]; // its deadline passed: the source asks again if it still needs it
                }
            }

            for (int i = 0; i < _wantCount; i++)
            {
                ref readonly ChargeWant want = ref _wants[i];
                if (Usable(view, context, want.Spell))
                {
                    AddNeed(view, want.Spell, want.Charges, want.ByTick, want.Value);
                }
            }

            int count = 0;
            for (int s = 0; s < _on.Length; s++)
            {
                if (_needCharges[s] > Held(view, context, s))
                {
                    int at = count++;
                    while (at > 0 && Before(view, context, s, _order[at - 1]))
                    {
                        _order[at] = _order[at - 1];
                        at--;
                    }

                    _order[at] = s;
                }
            }

            return count;
        }

        private void AddNeed(IWorldView view, int spell, int charges, long deadline, long value)
        {
            int max = view.Definitions.Source.Spells[spell].MaxCharges;
            _needCharges[spell] = Math.Min(max, _needCharges[spell] + charges);
            _needDeadline[spell] = Math.Min(_needDeadline[spell], deadline);
            _needValue[spell] += value;
        }

        // Whether spell a goes before spell b: a deadline first (earliest), else the higher value per mana still missing.
        private bool Before(IWorldView view, in AiContext context, int a, int b)
        {
            long da = _needDeadline[a];
            long db = _needDeadline[b];
            if (da != db)
            {
                return da < db;
            }

            return ValuePerLack(view, context, a) > ValuePerLack(view, context, b);
        }

        private long ValuePerLack(IWorldView view, in AiContext context, int spell) => _needValue[spell] * 1000 / Math.Max(1L, Lack(view, context, spell));

        // Mana spell still lacks to reach its needed charges (at least 1).
        private long Lack(IWorldView view, in AiContext context, int spell)
        {
            ref readonly TribeSpellState state = ref view.Spells.State(context.Tribe, spell);
            int missing = Math.Max(0, _needCharges[spell] - Held(view, context, spell));
            long lack = ((long)missing * view.Definitions.Source.Spells[spell].ManaCost) - state.Progress;
            return Math.Max(1L, lack);
        }

        private void PlanNeeds(in AiContext context, int count, int income)
        {
            IWorldView view = context.View;
            int head = _order[0];
            int previous = _head;
            if (previous >= 0 && previous != head && IsOpen(view, context, previous, count) && !Replaces(view, context, head, previous, income))
            {
                head = previous;
            }

            _head = head;
            _on[head] = true;
            long lacking = Lack(view, context, head);
            int max = MaxOn(context);
            int on = 1;
            for (int i = 0; i < count && lacking <= income && (max == 0 || on < max); i++)
            {
                int spell = _order[i];
                if (_on[spell])
                {
                    continue;
                }

                _on[spell] = true;
                on++;
                lacking += Lack(view, context, spell);
            }
        }

        // Whether `head` takes over from `current`: never when current fills within an update; with an earlier deadline or
        // chargeHysteresis percent more value per mana still missing.
        private bool Replaces(IWorldView view, in AiContext context, int head, int current, int income)
        {
            if (Lack(view, context, current) <= income)
            {
                return false;
            }

            if (_needDeadline[head] != _needDeadline[current])
            {
                return _needDeadline[head] < _needDeadline[current];
            }

            long margin = 100 + context.Parameters.Get(_ai.SpellParameters.ChargeHysteresis);
            return ValuePerLack(view, context, head) * 100 > ValuePerLack(view, context, current) * margin;
        }

        private bool IsOpen(IWorldView view, in AiContext context, int spell, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_order[i] == spell)
                {
                    return true;
                }
            }

            return false;
        }

        // Useful when idle: a damage spell, or a conversion spell while wildmen are known.
        private static bool IsUseful(AiTraits traits, bool wild) =>
            !traits.Effect.IsNone || (wild && (traits.Roles & AiRoles.Conversion) != 0);

        // No needs: the most useful spell below its maximum (damage or conversion while wildmen are known, never without; conversion
        // first while the tribe needs people, else best value per mana, then cheapest), more
        // while the income would be wasted; every spell when all useful ones are full.
        private void PlanIdle(in AiContext context, int income)
        {
            IWorldView view = context.View;
            AiContentIndex content = _ai.Shared.Content;
            int count = 0;
            bool anyUseful = false;
            IEconomyFacts economy = context.Ai.Ports.Economy;
            bool wild = economy != null && economy.KnowsWild;
            bool convertFirst = wild && economy.NeedsPeople; // strategy bible O1/M2: convert while people are needed, then damage
            bool siegeFirst = SavesForSiege(context);
            for (int s = 0; s < _on.Length && !anyUseful; s++)
            {
                anyUseful = Usable(view, context, s) && !IsFull(view, context, s) && WeightOf(context, s) > 0 && IsUseful(content.Spell(s), wild);
            }

            for (int s = 0; s < _on.Length; s++)
            {
                AiTraits traits = content.Spell(s);
                if (!Usable(view, context, s) || IsFull(view, context, s) || WeightOf(context, s) == 0 || (anyUseful && !IsUseful(traits, wild))
                    || ((traits.Roles & AiRoles.Conversion) != 0 && !wild)
                    || (traits.SpellRole == AiSpellRole.Endgame && context.Parameters.Get(_ai.SpellParameters.Armageddon) == 0))
                {
                    continue; // the useful spells first; once they are full, the others one by one (armageddon only while allowed)
                }

                int at = count++;
                while (at > 0 && Useful(context, _order[at - 1], s, convertFirst, siegeFirst))
                {
                    _order[at] = _order[at - 1];
                    at--;
                }

                _order[at] = s;
            }

            if (count == 0)
            {
                _head = -1; // everything full: nothing charges
                return;
            }

            _head = _order[0];
            long lacking = 0;
            int max = MaxOn(context);
            for (int i = 0; i < count && (i == 0 || (lacking <= income && (max == 0 || i < max))); i++)
            {
                int spell = _order[i];
                _on[spell] = true;
                ref readonly TribeSpellState state = ref view.Spells.State(context.Tribe, spell);
                lacking += Math.Max(1L, (long)view.Definitions.Source.Spells[spell].ManaCost - state.Progress);
            }
        }

        // Whether spell b is more useful than spell a when idle: a conversion spell first while convertFirst, then what razes a base while
        // siegeFirst, then higher value per mana, then cheaper; one that the tribe likes twice as much counts as half as dear.
        private bool Useful(in AiContext context, int a, int b, bool convertFirst, bool siegeFirst)
        {
            if (convertFirst)
            {
                bool convertA = (_ai.Shared.Content.Spell(a).Roles & AiRoles.Conversion) != 0;
                bool convertB = (_ai.Shared.Content.Spell(b).Roles & AiRoles.Conversion) != 0;
                if (convertA != convertB)
                {
                    return convertB;
                }
            }

            if (siegeFirst && LikedRank(context, a) != LikedRank(context, b))
            {
                return LikedRank(context, b) > LikedRank(context, a);
            }

            int costA = Math.Max(1, _ai.Valuation.ManaCost(a));
            int costB = Math.Max(1, _ai.Valuation.ManaCost(b));
            long perA = (long)_ai.Valuation.SpellValue(a) * 1000 / costA;
            long perB = (long)_ai.Valuation.SpellValue(b) * 1000 / costB;
            if (perA != perB)
            {
                return perB > perA;
            }

            // Not the one it likes most before any other: the cheap ones (blast), which it casts most, would hardly be charged.
            return (long)costB * WeightOf(context, a) < (long)costA * WeightOf(context, b);
        }

        private int MaxOn(in AiContext context) => context.Parameters.Get(_ai.SpellParameters.MaxCharging);

        // Sends a toggle for every usable spell below its maximum whose charging differs from the plan.
        private void Apply(in AiContext context)
        {
            IWorldView view = context.View;
            for (int s = 0; s < _on.Length; s++)
            {
                if (!Usable(view, context, s) || IsFull(view, context, s))
                {
                    continue;
                }

                bool charging = !view.Spells.State(context.Tribe, s).Paused;
                if (charging != _on[s])
                {
                    context.Orders.Send(new SetSpellChargingCommand(s, SpellChargingScope.One, _on[s]), Tasks.AiTaskId.None);
                }
            }
        }

        private bool ThreatInBase(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            if (!layout.HasCentre)
            {
                return false;
            }

            ThreatList threats = _ai.Threats;
            for (int i = 0; i < threats.Count; i++)
            {
                ref readonly Threat threat = ref threats.At(i);
                // In the base circle, on the territory, or a group of people in the warning ring (P3: charge before it comes in).
                if (DefenceModule.Answers(threat.Kind) && (threat.InTerritory || (threat.Warned && threat.Attackers.Count > 0)
                    || layout.IsWithin(context.View.Map.Metrics, threat.Centre, layout.DefenceRadius)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Usable(IWorldView view, in AiContext context, int spell)
        {
            SpellDefinition definition = view.Definitions.Source.Spells[spell];
            return view.Spells.State(context.Tribe, spell).Availability != SpellAvailability.None && definition.Enabled && definition.ManaCost > 0;
        }

        // Every usable spell full: the tribe's mana charges nothing, so it is wasted until a shot is spent.
        private bool AllFull(IWorldView view, in AiContext context)
        {
            for (int s = 0; s < _on.Length; s++)
            {
                if (Usable(view, context, s) && !IsFull(view, context, s))
                {
                    return false;
                }
            }

            return true;
        }

        // Full = every shot held, bonus ones included (as the simulation's charging): a full spell does not charge.
        internal static bool IsFull(IWorldView view, in AiContext context, int spell) =>
            view.Spells.State(context.Tribe, spell).IsFull(view.Definitions.Source.Spells[spell].MaxCharges);

        private static int Held(IWorldView view, in AiContext context, int spell)
        {
            ref readonly TribeSpellState state = ref view.Spells.State(context.Tribe, spell);
            return state.Charges + state.BonusCharges;
        }

        private void AppendChargingTo(ref StateHasher hasher)
        {
            hasher.Add(_head);
            hasher.Add(IntMath.Bit(_planned));
            hasher.Add(_nextRoll);
            hasher.Add(_wantCount);
            for (int i = 0; i < _wantCount; i++)
            {
                ref readonly ChargeWant want = ref _wants[i];
                hasher.Add(want.Spell);
                hasher.Add(want.Charges);
                hasher.Add(want.ByTick);
                hasher.Add(want.Value);
                hasher.Add((int)want.Source.Value);
            }
        }

        private readonly struct ChargeWant
        {
            public ChargeWant(int spell, int charges, long byTick, long value, AiModuleId source)
            {
                Spell = spell;
                Charges = charges;
                ByTick = byTick;
                Value = value;
                Source = source;
            }

            public int Spell { get; }

            public int Charges { get; }

            public long ByTick { get; }

            public long Value { get; }

            public AiModuleId Source { get; }
        }
    }
}
