using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// Mana per unit: the rows of <c>economy.mana</c> looked up once per unit definition; a unit is busy while it has an order
    /// or is inside a building (preachers only while preaching, F11.9). The sum per tribe is scaled by
    /// <c>rules.manaAdjustPercent</c>, the same for every tribe.
    /// </summary>
    public sealed class ManaRates
    {
        private readonly int[] _idle;
        private readonly int[] _busy;
        private readonly bool[] _preaching;

        /// <summary>Rates for the units of <paramref name="definitions"/> from <paramref name="rules"/>.</summary>
        public ManaRates(MatchDefinitions definitions, ManaRules rules)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _idle = new int[definitions.UnitCount];
            _busy = new int[definitions.UnitCount];
            _preaching = new bool[definitions.UnitCount];
            foreach (ManaRow row in rules.Rows)
            {
                if (definitions.TryFindUnit(row.Unit, out DefinitionIndex unit))
                {
                    _idle[unit.Value] = row.Idle;
                    _busy[unit.Value] = row.Busy;
                    _preaching[unit.Value] = row.BusyWhen == ManaBusyWhen.Preaching;
                }
            }
        }

        /// <summary>The rules.</summary>
        public ManaRules Rules { get; }

        /// <summary>The mana one unit makes per update; none under a <c>no-mana</c> status.</summary>
        public int RateOf(in UnitData unit, bool hasOrder)
        {
            int definition = unit.Definition.Value;
            if (definition >= _idle.Length || unit.Statuses.Has(Statuses.StatusModifierKind.NoMana))
            {
                return 0;
            }

            bool busy = _preaching[definition]
                ? unit.Activity.Kind == Behaviours.ActivityKinds.Preach // busy only while preaching (F11.9)
                : hasOrder || !unit.Inside.IsNone;
            return busy ? _busy[definition] : _idle[definition];
        }

        /// <summary>
        /// Adds one mana update to every tribe in play: Σ rates of its units × <c>rules.manaAdjustPercent</c> / 100 × the tribe's income handicap / 100, clamped
        /// by <see cref="TribeEconomy.AddMana"/>.
        /// </summary>
        public void Update(TribeEconomy tribes, EntityRegistry entities, OrderQueues queues, Span<long> sums)
        {
            sums.Clear();
            EntityPool<UnitData> units = entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.ReadAtSlot(slot);
                int tribe = unit.Owner.Raw;
                if (tribe < sums.Length)
                {
                    sums[tribe] += RateOf(in unit, queues.Count(slot) > 0);
                }
            }

            for (int t = 0; t < sums.Length; t++)
            {
                TribeId tribe = TribeId.FromRaw((byte)t);
                if (tribe.IsNeutral || !tribes[tribe].InPlay || sums[t] == 0)
                {
                    continue;
                }

                long amount = sums[t] * tribes.Rules.ManaAdjustPercent * tribes.IncomePercent(tribe) / 10000;
                tribes.AddIncome(tribe, (int)Math.Min(int.MaxValue, amount));
            }
        }
    }
}
