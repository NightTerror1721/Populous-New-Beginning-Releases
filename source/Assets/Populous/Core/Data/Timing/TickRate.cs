using System;

namespace Populous.Data.Timing
{
    /// <summary>
    /// Ticks per second of game time: how often the simulation advances. One value per match, 48 by default
    /// (ARCHITECTURE §3.1: four ticks per game turn of the original). Every value authored in another time unit is
    /// converted with a <see cref="TickConverter"/>; nothing writes a tick count by hand.
    /// </summary>
    public readonly struct TickRate : IEquatable<TickRate>
    {
        /// <summary>The simulation rate of the game: 48 ticks per second.</summary>
        public const int DefaultTicksPerSecond = 48;

        /// <summary>The lowest accepted rate.</summary>
        public const int MinTicksPerSecond = 1;

        /// <summary>The highest accepted rate.</summary>
        public const int MaxTicksPerSecond = 1000;

        /// <summary>A rate of <paramref name="ticksPerSecond"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Not <see cref="MinTicksPerSecond"/> … <see cref="MaxTicksPerSecond"/>.</exception>
        public TickRate(int ticksPerSecond)
        {
            if (ticksPerSecond < MinTicksPerSecond || ticksPerSecond > MaxTicksPerSecond)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), ticksPerSecond, "a tick rate is 1 … 1000 ticks per second");
            }

            TicksPerSecond = ticksPerSecond;
        }

        /// <summary>48 ticks per second.</summary>
        public static TickRate Default => new TickRate(DefaultTicksPerSecond);

        /// <summary>Ticks per second (0 only for <c>default</c>, which is not a valid rate).</summary>
        public int TicksPerSecond { get; }

        /// <summary>False for <c>default(TickRate)</c>.</summary>
        public bool IsValid => TicksPerSecond > 0;

        /// <inheritdoc />
        public bool Equals(TickRate other) => TicksPerSecond == other.TicksPerSecond;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is TickRate other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => TicksPerSecond;

        /// <summary>Equality.</summary>
        public static bool operator ==(TickRate a, TickRate b) => a.Equals(b);

        /// <summary>Inequality.</summary>
        public static bool operator !=(TickRate a, TickRate b) => !a.Equals(b);

        /// <summary>"48/s" (allocates; debug only).</summary>
        public override string ToString() => TicksPerSecond + "/s";
    }
}
