using System;
using System.Diagnostics;
using Populous.Simulation.Diagnostics;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// An <see cref="ISystemTimer"/> on the high-resolution clock (plan F18.1 P0): each system's time and the whole tick's
    /// go into <see cref="Timings"/>, in <see cref="Stopwatch"/> ticks (<see cref="ToMilliseconds"/> converts). Allocation-free.
    /// </summary>
    public sealed class StopwatchSystemTimer : ISystemTimer
    {
        private long _tickStart;
        private long _systemStart;

        /// <summary>A timer that records into <paramref name="timings"/>.</summary>
        public StopwatchSystemTimer(SystemTimings timings)
        {
            Timings = timings ?? throw new ArgumentNullException(nameof(timings));
        }

        /// <summary>Where the times go.</summary>
        public SystemTimings Timings { get; }

        /// <summary>Milliseconds in <paramref name="stopwatchTicks"/> ticks of the clock.</summary>
        public static double ToMilliseconds(long stopwatchTicks) => stopwatchTicks * 1000.0 / Stopwatch.Frequency;

        /// <inheritdoc />
        public void BeginTick(long tick) => _tickStart = Stopwatch.GetTimestamp();

        /// <inheritdoc />
        public void BeginSystem(int index) => _systemStart = Stopwatch.GetTimestamp();

        /// <inheritdoc />
        public void EndSystem(int index) => Timings.Add(index, Stopwatch.GetTimestamp() - _systemStart);

        /// <inheritdoc />
        public void EndTick(long tick)
        {
            Timings.Add(SystemTimings.Total, Stopwatch.GetTimestamp() - _tickStart);
            Timings.CommitTick();
        }
    }
}
