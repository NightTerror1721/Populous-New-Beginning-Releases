using System.Diagnostics;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// A unit's own turn (plan F8, D4): it acts on the ticks where <c>(tick + seed) % ticksPerTurn == 0</c>, and every
    /// "every n turns" gate counts its own turn index, so units are spread over the ticks of a turn and their gates are
    /// staggered like the original's per-thing turn counters.
    /// </summary>
    public static class UnitTurn
    {
        /// <summary>True when the unit with <paramref name="seed"/> acts on <paramref name="tick"/>.</summary>
        public static bool IsTurnTick(long tick, byte seed, int ticksPerTurn) => ((tick + seed) % ticksPerTurn) == 0;

        /// <summary>The unit's turn number at <paramref name="tick"/>.</summary>
        public static long TurnIndex(long tick, byte seed, int ticksPerTurn) => (tick + seed) / ticksPerTurn;

        /// <summary>True every <paramref name="period"/> turns (a power of two).</summary>
        public static bool Every(long turnIndex, int period)
        {
            Debug.Assert(period > 0 && (period & (period - 1)) == 0, "the period must be a power of two");
            return (turnIndex & (period - 1)) == 0;
        }
    }
}
