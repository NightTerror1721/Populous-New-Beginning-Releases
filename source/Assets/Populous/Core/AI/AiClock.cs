using System;
using Populous.Data.Timing;

namespace Populous.AI
{
    /// <summary>
    /// Converts AI durations to the match's tick rate. Every AI duration (module constants, tactic steps,
    /// <see cref="Data.AI.AiParameterType.Ticks"/> parameters) is authored in ticks at the reference rate of
    /// <see cref="ReferenceTicksPerSecond"/> (the game's default); <see cref="Ticks(int)"/> turns it into ticks at the match
    /// rate, so the AI keeps the same pace in seconds at any rate. Identity at 48 per second (bit-identical). Immutable, no
    /// allocation.
    /// </summary>
    public readonly struct AiClock
    {
        /// <summary>The rate AI durations are authored at.</summary>
        public const int ReferenceTicksPerSecond = TickRate.DefaultTicksPerSecond;

        private readonly int _rate;

        /// <summary>A clock for a match at <paramref name="rate"/> (an invalid rate means the reference one).</summary>
        public AiClock(TickRate rate) => _rate = rate.IsValid ? rate.TicksPerSecond : ReferenceTicksPerSecond;

        /// <summary>The clock of a match at 48 ticks per second.</summary>
        public static AiClock Reference => new AiClock(TickRate.Default);

        /// <summary>Ticks per second of the match.</summary>
        public int TicksPerSecond => _rate == 0 ? ReferenceTicksPerSecond : _rate;

        /// <summary>True when durations need no conversion (48 per second).</summary>
        public bool IsReference => TicksPerSecond == ReferenceTicksPerSecond;

        /// <summary>
        /// <paramref name="referenceTicks"/> (ticks at 48 per second) at the match rate, rounded half away from zero; a
        /// positive duration never becomes 0, so a short wait stays a wait.
        /// </summary>
        public int Ticks(int referenceTicks)
        {
            long ticks = Ticks((long)referenceTicks);
            return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, ticks));
        }

        /// <inheritdoc cref="Ticks(int)" />
        public long Ticks(long referenceTicks)
        {
            int rate = TicksPerSecond;
            if (rate == ReferenceTicksPerSecond || referenceTicks == 0)
            {
                return referenceTicks;
            }

            const long half = ReferenceTicksPerSecond / 2;
            long product = referenceTicks * rate;
            long ticks = product >= 0 ? (product + half) / ReferenceTicksPerSecond : -((-product + half) / ReferenceTicksPerSecond);
            if (ticks == 0)
            {
                return referenceTicks > 0 ? 1 : -1;
            }

            return ticks;
        }

        /// <summary>
        /// The other way: <paramref name="matchTicks"/> at the match rate as ticks at 48 per second, rounded half away from
        /// zero, never 0 for a positive duration (a value a script or the inspector gives in match ticks).
        /// </summary>
        public int ToReference(int matchTicks)
        {
            int rate = TicksPerSecond;
            if (rate == ReferenceTicksPerSecond || matchTicks == 0)
            {
                return matchTicks;
            }

            long product = (long)matchTicks * ReferenceTicksPerSecond;
            long half = rate / 2;
            long ticks = product >= 0 ? (product + half) / rate : -((-product + half) / rate);
            if (ticks == 0)
            {
                ticks = matchTicks > 0 ? 1 : -1;
            }

            return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, ticks));
        }

        /// <summary>
        /// An amount per tick authored at 48 per second (such as map cells analysed per tick) at the match rate, so the
        /// amount per second stays the same; at least 1 for a positive amount.
        /// </summary>
        public int PerTick(int perReferenceTick)
        {
            int rate = TicksPerSecond;
            if (rate == ReferenceTicksPerSecond || perReferenceTick <= 0)
            {
                return perReferenceTick;
            }

            long amount = (((long)perReferenceTick * ReferenceTicksPerSecond) + (rate / 2)) / rate;
            return amount < 1 ? 1 : (int)amount;
        }

        /// <summary>Whole seconds in ticks at the match rate.</summary>
        public long Seconds(int seconds) => (long)seconds * TicksPerSecond;
    }
}
