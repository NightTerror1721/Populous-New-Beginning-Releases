using System;
using System.Collections.Generic;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The Auto head rules (plan F19.6 §9.2, <c>map-types.json</c> <c>headsAuto</c>, moddable): a spell's power
    /// r = (ln cost − ln costLow) / (ln costHigh − ln costLow), clamped 0-1, or a fixed power per spell (the specials' cost
    /// 999,999 is a placeholder); people and seconds go from min to max with r.
    /// </summary>
    public sealed class HeadAutoRules
    {
        private readonly Dictionary<string, int> _power;

        /// <summary>Rules.</summary>
        /// <param name="costLow">Mana cost of power 0.</param>
        /// <param name="costHigh">Mana cost of power 1 (&gt; costLow, at most 2^24).</param>
        /// <param name="minPeople">People at power 0.</param>
        /// <param name="maxPeople">People at power 1 (≤ 10).</param>
        /// <param name="minSeconds">Seconds at power 0.</param>
        /// <param name="maxSeconds">Seconds at power 1.</param>
        /// <param name="power">Fixed power per spell id, in ‰ (0-1000).</param>
        /// <exception cref="ArgumentException">A value out of range.</exception>
        public HeadAutoRules(int costLow, int costHigh, int minPeople, int maxPeople, int minSeconds, int maxSeconds,
            IReadOnlyDictionary<string, int> power)
        {
            if (costLow < 1 || costHigh <= costLow || costHigh > MaxCost)
            {
                throw new ArgumentException("expected 1 ≤ costLow < costHigh ≤ " + MaxCost, nameof(costHigh));
            }

            if (minPeople < 1 || maxPeople < minPeople || maxPeople > HeadReward.MaxPeople)
            {
                throw new ArgumentException("expected 1 ≤ minPeople ≤ maxPeople ≤ " + HeadReward.MaxPeople, nameof(maxPeople));
            }

            if (minSeconds < HeadReward.MinSeconds || maxSeconds < minSeconds || maxSeconds > HeadReward.MaxSeconds)
            {
                throw new ArgumentException("expected " + HeadReward.MinSeconds + " ≤ minSeconds ≤ maxSeconds ≤ " + HeadReward.MaxSeconds,
                    nameof(maxSeconds));
            }

            _power = new Dictionary<string, int>(StringComparer.Ordinal);
            if (power != null)
            {
                foreach (KeyValuePair<string, int> pair in power)
                {
                    if (pair.Value < 0 || pair.Value > 1000)
                    {
                        throw new ArgumentException("power of \"" + pair.Key + "\" out of 0-1000", nameof(power));
                    }

                    _power[pair.Key] = pair.Value;
                }
            }

            CostLow = costLow;
            CostHigh = costHigh;
            MinPeople = minPeople;
            MaxPeople = maxPeople;
            MinSeconds = minSeconds;
            MaxSeconds = maxSeconds;
        }

        /// <summary>Highest cost the integer log takes (cost × 64 must fit an int).</summary>
        public const int MaxCost = 1 << 24;

        /// <summary>Plan §9.2 values: ghost army (18,000) → 3 people 30 s, volcano (800,000) → 10 people 180 s.</summary>
        public static HeadAutoRules Default { get; } = new HeadAutoRules(18000, 800000, 3, 10, 30, 180,
            new Dictionary<string, int>(StringComparer.Ordinal) { { "bloodlust", 400 }, { "teleport", 300 }, { "armageddon", 1000 } });

        /// <summary>Mana cost of power 0.</summary>
        public int CostLow { get; }

        /// <summary>Mana cost of power 1.</summary>
        public int CostHigh { get; }

        /// <summary>People at power 0.</summary>
        public int MinPeople { get; }

        /// <summary>People at power 1.</summary>
        public int MaxPeople { get; }

        /// <summary>Seconds at power 0.</summary>
        public int MinSeconds { get; }

        /// <summary>Seconds at power 1.</summary>
        public int MaxSeconds { get; }

        /// <summary>Fixed powers in ‰, by spell id.</summary>
        public IReadOnlyDictionary<string, int> Power => _power;

        /// <summary>The fixed power of <paramref name="spell"/> in ‰, if it has one.</summary>
        public bool TryPower(string spell, out int permille) => _power.TryGetValue(spell, out permille);
    }
}
