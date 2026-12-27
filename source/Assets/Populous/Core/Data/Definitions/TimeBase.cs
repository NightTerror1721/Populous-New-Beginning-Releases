using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// How many time units make one second in a content file. Values keep the unit they were authored in and are
    /// converted to simulation ticks once, when the game loads them (ARCHITECTURE §3.1). The original game's values
    /// count game turns, 12 per second.
    /// </summary>
    public readonly struct TimeBase : IEquatable<TimeBase>
    {
        /// <summary>A time base.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Not 1 … 1000 units per second.</exception>
        public TimeBase(int unitsPerSecond)
        {
            if (unitsPerSecond < 1 || unitsPerSecond > 1000)
            {
                throw new ArgumentOutOfRangeException(nameof(unitsPerSecond), unitsPerSecond, "a time base is 1 … 1000 units per second");
            }

            UnitsPerSecond = unitsPerSecond;
        }

        /// <summary>The original's game turns: 12 per second.</summary>
        public static TimeBase Original => new TimeBase(12);

        /// <summary>Time units per second (0 only for <c>default</c>, which is not a valid base).</summary>
        public int UnitsPerSecond { get; }

        /// <summary>False for <c>default(TimeBase)</c>.</summary>
        public bool IsValid => UnitsPerSecond > 0;

        /// <inheritdoc />
        public bool Equals(TimeBase other) => UnitsPerSecond == other.UnitsPerSecond;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is TimeBase other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => UnitsPerSecond;

        /// <summary>"12/s" (allocates).</summary>
        public override string ToString() => UnitsPerSecond + "/s";
    }
}
