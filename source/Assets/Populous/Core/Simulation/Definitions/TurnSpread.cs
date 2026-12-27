namespace Populous.Simulation.Definitions
{
    /// <summary>
    /// Splits a per-turn amount over the ticks of the turn (plan F7, §3.4, D34): tick k of n gets ⌊a(k+1)/n⌋ − ⌊ak/n⌋,
    /// so the ticks add up to the original's amount at every turn boundary (45 over 4 ticks → 11, 11, 11, 12) and
    /// negative amounts mirror positive ones.
    /// </summary>
    public static class TurnSpread
    {
        /// <summary>The share of tick <paramref name="k"/> (0 … <paramref name="ticks"/> − 1) of <paramref name="amount"/>.</summary>
        public static int Share(int amount, int k, int ticks)
        {
            if (ticks <= 1)
            {
                return amount;
            }

            if (amount < 0)
            {
                return -Share(-amount, k, ticks);
            }

            long a = amount;
            return (int)(((a * (k + 1)) / ticks) - ((a * k) / ticks));
        }
    }
}
