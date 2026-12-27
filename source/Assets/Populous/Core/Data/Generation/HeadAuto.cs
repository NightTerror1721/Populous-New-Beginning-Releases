namespace Populous.Data.Generation
{
    /// <summary>
    /// The Auto reward of a head (plan F19.6 §9.2): charges = the spell's max charges; people and seconds scale with its power
    /// (<see cref="HeadAutoRules"/>). Integer maths only (Q16 log2), so the same on every machine.
    /// </summary>
    public static class HeadAuto
    {
        /// <summary>The power of <paramref name="spell"/>, Q16 in 0-1.</summary>
        public static int Power(HeadSpell spell, HeadAutoRules rules)
        {
            if (rules.TryPower(spell.Id, out int permille))
            {
                return (int)(((long)permille << 16) / 1000);
            }

            int cost = spell.ManaCost <= rules.CostLow ? rules.CostLow : spell.ManaCost >= rules.CostHigh ? rules.CostHigh : spell.ManaCost;

            // ln a / ln b = log2 a / log2 b; costs × 64 keep the Q16 log2 argument in an int (the ×64 cancels in the difference).
            long low = Fx.Log2(rules.CostLow << 6);
            long span = Fx.Log2(rules.CostHigh << 6) - low;
            return Fx.Clamp01((int)(((Fx.Log2(cost << 6) - low) << 16) / span));
        }

        /// <summary>The Auto reward of <paramref name="spell"/> with <paramref name="uses"/> uses.</summary>
        public static HeadReward For(HeadSpell spell, HeadAutoRules rules, int uses)
        {
            int r = Power(spell, rules);
            int people = rules.MinPeople + Round(r, rules.MaxPeople - rules.MinPeople);
            int seconds = rules.MinSeconds + Round(r, rules.MaxSeconds - rules.MinSeconds);
            int charges = spell.MaxCharges < 1 ? 1 : spell.MaxCharges > HeadReward.MaxCharges ? HeadReward.MaxCharges : spell.MaxCharges;
            return new HeadReward(spell.Id, charges, seconds, people, uses);
        }

        private static int Round(int q16, int span) => (int)((((long)q16 * span) + (1 << 15)) >> 16);
    }
}
