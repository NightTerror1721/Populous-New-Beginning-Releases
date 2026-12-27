using System;

namespace Populous.Simulation.Loop
{
    /// <summary>
    /// "Every <c>period</c> ticks, at a phase": how rules the original runs once per game turn (a chance, a
    /// multiplicative factor) keep their numbers at our higher tick rate (plan F4, D3). A 10 % chance per turn is rolled
    /// every 4 ticks, never turned into 2.5 % per tick. The phase spreads the work of many entities over the period.
    /// Stateless helpers.
    /// </summary>
    public static class TickCadence
    {
        /// <summary>True on the ticks where (tick + phase) mod period is 0: once every <paramref name="period"/> ticks.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> is less than 1.</exception>
        public static bool IsDue(long tick, int period, int phase)
        {
            if (period < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(period), period, "a period is at least one tick");
            }

            long remainder = (tick + phase) % period;
            return remainder == 0;
        }

        /// <summary>A phase in 0 … period − 1 for the entity at <paramref name="index"/> (index mod period, never negative).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> is less than 1.</exception>
        public static int PhaseFor(int index, int period)
        {
            if (period < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(period), period, "a period is at least one tick");
            }

            int phase = index % period;
            return phase < 0 ? phase + period : phase;
        }
    }
}
