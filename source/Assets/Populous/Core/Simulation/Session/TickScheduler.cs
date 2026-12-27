using System;
using Populous.Data.Timing;

namespace Populous.Simulation.Session
{
    /// <summary>
    /// The fixed-step accumulator, in integers (plan F4, D5). Real time enters in microseconds; the accumulator holds
    /// "microseconds × ticks per second", so one tick costs exactly 1,000,000 whatever the rate (48 Hz is
    /// 20,833.33 µs, which no integer period represents). The remainder is carried to the next frame and gives the
    /// interpolation factor. At most <c>maxCatchUp</c> of real time is caught up per call; the rest is dropped, so a
    /// long hitch slows the game down instead of freezing it in a "spiral of death".
    /// </summary>
    public sealed class TickScheduler
    {
        /// <summary>Default catch-up limit: 250 ms of real time per frame.</summary>
        public const long DefaultMaxCatchUpMicroseconds = 250_000;

        /// <summary>What one tick costs in the accumulator: one second in microseconds.</summary>
        public const long TickCost = 1_000_000;

        private readonly int _ticksPerSecond;
        private readonly long _maxCatchUpMicroseconds;
        private long _accumulator;

        /// <summary>A scheduler for <paramref name="rate"/> with the given catch-up limit.</summary>
        /// <exception cref="ArgumentException">The rate is <c>default</c>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The limit is not positive.</exception>
        public TickScheduler(TickRate rate, long maxCatchUpMicroseconds = DefaultMaxCatchUpMicroseconds)
        {
            if (!rate.IsValid)
            {
                throw new ArgumentException("the tick rate is not valid", nameof(rate));
            }

            if (maxCatchUpMicroseconds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCatchUpMicroseconds), maxCatchUpMicroseconds, "the catch-up limit is positive");
            }

            _ticksPerSecond = rate.TicksPerSecond;
            _maxCatchUpMicroseconds = maxCatchUpMicroseconds;
        }

        /// <summary>The remainder as a fraction of a tick in 1/65,536 (0 … 65,535): presentation's alpha.</summary>
        public int AlphaQ16 => (int)((_accumulator << 16) / TickCost);

        /// <summary>Real time thrown away by the catch-up limit since the scheduler was made (stats).</summary>
        public long DroppedMicroseconds { get; private set; }

        /// <summary>
        /// Adds <paramref name="elapsedMicroseconds"/> of real time at <paramref name="speed"/> and returns how many
        /// ticks are due now (0 … the catch-up limit's worth); keeps the remainder. Negative time counts as 0.
        /// </summary>
        public int Advance(long elapsedMicroseconds, GameSpeed speed)
        {
            if (elapsedMicroseconds <= 0)
            {
                return 0;
            }

            long perMicrosecond = (long)_ticksPerSecond * speed.Multiplier;
            long cap = _maxCatchUpMicroseconds * perMicrosecond;
            long accumulator = _accumulator + (elapsedMicroseconds * perMicrosecond);
            if (accumulator > cap)
            {
                DroppedMicroseconds += (accumulator - cap) / perMicrosecond;
                accumulator = cap;
            }

            long ticks = accumulator / TickCost;
            _accumulator = accumulator - (ticks * TickCost);
            return (int)ticks;
        }

        /// <summary>Empties the accumulator: after loading, and when a paused match resumes.</summary>
        public void Reset() => _accumulator = 0;
    }
}
