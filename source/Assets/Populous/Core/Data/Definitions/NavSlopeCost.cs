using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Route cost of slopes on a navigation layer: a step costs the time a walker needs for it with the slope step rule
    /// (<see cref="SlopeStep"/>): drop = height here − height <see cref="LookAhead"/> units ahead (averaged over the step);
    /// m = clamp(|drop|, 1, <see cref="MaxDrop"/>); speed factor = (<see cref="Divisor"/> ± m) / <see cref="Divisor"/> (+
    /// downhill or flat); cost = base × (Divisor + 1) / (Divisor ± m), so flat ground costs the base, a steep downhill about
    /// half, and an uphill at most <see cref="MaxFactor"/> times the base. Not in the original (its planner ignores slopes).
    /// </summary>
    public sealed class NavSlopeCost : IEquatable<NavSlopeCost>
    {
        /// <summary>The values.</summary>
        /// <exception cref="ArgumentException">A value out of range.</exception>
        public NavSlopeCost(int lookAhead, int maxDrop, int divisor, int maxFactor)
        {
            LookAhead = Positive(lookAhead, "lookAhead");
            MaxDrop = Positive(maxDrop, "maxDrop");
            Divisor = Positive(divisor, "divisor");
            MaxFactor = Positive(maxFactor, "maxFactor");
        }

        /// <summary>The walkers' slope step rule (in the original: 32 units, drop ≤ 16, sixteenths); uphill at most
        /// ×16.</summary>
        public static NavSlopeCost Walking { get; } = new NavSlopeCost(32, 16, 16, 16);

        /// <summary>Units over which the drop is measured (the slope step's 32).</summary>
        public int LookAhead { get; }

        /// <summary>Largest drop counted (16).</summary>
        public int MaxDrop { get; }

        /// <summary>Divisor of the speed change (16).</summary>
        public int Divisor { get; }

        /// <summary>Largest cost multiplier of an uphill step (the slope step's minimum step, about 1/16 of a walker's speed).</summary>
        public int MaxFactor { get; }

        /// <inheritdoc />
        public bool Equals(NavSlopeCost other) => other != null && LookAhead == other.LookAhead && MaxDrop == other.MaxDrop
            && Divisor == other.Divisor && MaxFactor == other.MaxFactor;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as NavSlopeCost);

        /// <inheritdoc />
        public override int GetHashCode() => LookAhead ^ (MaxDrop << 8) ^ (Divisor << 16) ^ (MaxFactor << 24);

        private static int Positive(int value, string name)
        {
            if (value <= 0 || value > 4096)
            {
                throw new ArgumentException("NavSlopeCost." + name + " " + value + " is outside 1 … 4096");
            }

            return value;
        }
    }
}
