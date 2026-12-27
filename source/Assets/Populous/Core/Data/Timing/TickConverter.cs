using System;
using Populous.Core.Mathematics;
using Populous.Data.Definitions;

namespace Populous.Data.Timing
{
    /// <summary>
    /// Converts values authored in a <see cref="TimeBase"/> (the original's 12 game turns per second, or any other
    /// unit) into simulation ticks, once, when content is loaded (plan F4, D2). Only quantities that scale linearly
    /// with time are converted here: durations, speeds and linear rates. Chances and multiplicative factors "per
    /// turn" are not divided: they run every <see cref="TicksPerUnit"/> ticks (D3, <c>TickCadence</c>). Integer maths
    /// only, immutable, no allocation.
    /// </summary>
    public readonly struct TickConverter
    {
        /// <summary>Sub-units per world unit used by speeds (1/256 unit).</summary>
        public const int SubUnitsPerUnit = 256;

        /// <summary>A converter from <paramref name="source"/> to <paramref name="rate"/>.</summary>
        /// <exception cref="ArgumentException">The base or the rate is <c>default</c> (not valid).</exception>
        public TickConverter(TimeBase source, TickRate rate)
        {
            if (!source.IsValid)
            {
                throw new ArgumentException("the time base is not valid", nameof(source));
            }

            if (!rate.IsValid)
            {
                throw new ArgumentException("the tick rate is not valid", nameof(rate));
            }

            Source = source;
            Rate = rate;
            bool exact = rate.TicksPerSecond % source.UnitsPerSecond == 0;
            Exactness = exact ? ConversionExactness.Exact : ConversionExactness.Rounded;
            TicksPerUnit = exact ? rate.TicksPerSecond / source.UnitsPerSecond : 0;
        }

        /// <summary>The unit values are authored in.</summary>
        public TimeBase Source { get; }

        /// <summary>The simulation rate values are converted to.</summary>
        public TickRate Rate { get; }

        /// <summary>Whether one source unit is a whole number of ticks.</summary>
        public ConversionExactness Exactness { get; }

        /// <summary>Ticks per source unit when exact (4 for the original at 48 per second); 0 when not exact.</summary>
        public int TicksPerUnit { get; }

        /// <summary>
        /// A duration of <paramref name="units"/> source units, in ticks: units × rate / base, rounded half up. Never 0
        /// for a positive duration, so a one-turn timer stays a timer.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="units"/> is negative.</exception>
        public int DurationToTicks(int units)
        {
            if (units < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(units), units, "a duration is not negative");
            }

            if (units == 0)
            {
                return 0;
            }

            long ticks = DivideRounded((long)units * Rate.TicksPerSecond, Source.UnitsPerSecond);
            return ticks < 1 ? 1 : ToInt(ticks);
        }

        /// <summary>
        /// A speed in world units per source unit, in sub-units (1/256 unit) per tick: units × 256 × base / rate,
        /// rounded half away from zero. The original's brave (70 per turn) is 4,480 (17.5 units) per tick at 48.
        /// </summary>
        public int SpeedToSubUnitsPerTick(int unitsPerUnit) =>
            ToInt(DivideRounded((long)unitsPerUnit * SubUnitsPerUnit * Source.UnitsPerSecond, Rate.TicksPerSecond));

        /// <summary>
        /// A linear rate (an amount per source unit, such as mana per turn) as an amount per tick in Q16.16, rounded
        /// half away from zero; exact whenever the result is representable (always for the original at 48).
        /// </summary>
        public Fixed32 RatePerTick(int amountPerUnit) =>
            Fixed32.FromRaw(ToInt(DivideRounded((long)amountPerUnit * Fixed32.OneRaw * Source.UnitsPerSecond, Rate.TicksPerSecond)));

        /// <summary>Whole seconds in ticks (seconds × rate, always exact), for content authored in seconds.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="seconds"/> is negative.</exception>
        public int SecondsToTicks(int seconds)
        {
            if (seconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "a duration is not negative");
            }

            return ToInt((long)seconds * Rate.TicksPerSecond);
        }

        // numerator / denominator (denominator > 0), rounded half away from zero.
        private static long DivideRounded(long numerator, long denominator)
        {
            long half = denominator / 2;
            return numerator >= 0
                ? (numerator + half) / denominator
                : -((-numerator + half) / denominator);
        }

        private static int ToInt(long value)
        {
            if (value > int.MaxValue || value < int.MinValue)
            {
                throw new OverflowException("the converted value does not fit in 32 bits");
            }

            return (int)value;
        }
    }
}
