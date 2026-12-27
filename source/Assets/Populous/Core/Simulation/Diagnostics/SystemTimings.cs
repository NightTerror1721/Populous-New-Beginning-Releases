using System;

namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// Per-tick times of every system of a loop and of the whole tick (plan F18.1 P0), kept as raw clock units so the
    /// simulation never reads a clock itself: an <see cref="ISystemTimer"/> measures and calls <see cref="Add"/> and
    /// <see cref="CommitTick"/>. Preallocated for <see cref="Capacity"/> ticks; ticks past it are counted but not kept.
    /// Summaries run after the measured run (they sort a copy) and may allocate; recording never does.
    /// </summary>
    public sealed class SystemTimings
    {
        /// <summary>The scope index of the whole tick in <see cref="Summarise"/>.</summary>
        public const int Total = -1;

        private readonly long[] _samples; // [tick * (systems + 1) + scope + 1], scope −1 = whole tick
        private readonly long[] _pending;
        private readonly int _stride;
        private long[] _scratch;
        private int _ticks;

        /// <summary>Room for <paramref name="capacityTicks"/> ticks of a loop of <paramref name="systems"/> systems.</summary>
        public SystemTimings(int systems, int capacityTicks)
        {
            if (systems < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(systems), systems, "not negative");
            }

            if (capacityTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityTicks), capacityTicks, "at least one tick");
            }

            Systems = systems;
            Capacity = capacityTicks;
            _stride = systems + 1;
            _samples = new long[capacityTicks * _stride];
            _pending = new long[_stride];
        }

        /// <summary>Systems timed.</summary>
        public int Systems { get; }

        /// <summary>Ticks kept.</summary>
        public int Capacity { get; }

        /// <summary>Ticks kept so far (at most <see cref="Capacity"/>).</summary>
        public int Ticks => _ticks;

        /// <summary>Ticks committed past <see cref="Capacity"/> and dropped.</summary>
        public long Dropped { get; private set; }

        /// <summary>Adds <paramref name="elapsed"/> to <paramref name="scope"/> (a system index, or <see cref="Total"/>) in the open tick.</summary>
        public void Add(int scope, long elapsed)
        {
            if (scope < Total || scope >= Systems)
            {
                throw new ArgumentOutOfRangeException(nameof(scope), scope, "a system index or Total");
            }

            _pending[scope + 1] += elapsed;
        }

        /// <summary>Closes the open tick: keeps its times (while there is room) and starts the next one at 0.</summary>
        public void CommitTick()
        {
            if (_ticks < Capacity)
            {
                Array.Copy(_pending, 0, _samples, _ticks * _stride, _stride);
                _ticks++;
            }
            else
            {
                Dropped++;
            }

            Array.Clear(_pending, 0, _stride);
        }

        /// <summary>The time of <paramref name="scope"/> in kept tick <paramref name="tick"/>.</summary>
        public long At(int tick, int scope)
        {
            if ((uint)tick >= (uint)_ticks)
            {
                throw new ArgumentOutOfRangeException(nameof(tick), tick, "a kept tick");
            }

            if (scope < Total || scope >= Systems)
            {
                throw new ArgumentOutOfRangeException(nameof(scope), scope, "a system index or Total");
            }

            return _samples[(tick * _stride) + scope + 1];
        }

        /// <summary>
        /// The spread of <paramref name="scope"/> over kept ticks [<paramref name="from"/>, <paramref name="to"/>), one
        /// sample per <paramref name="ticksPerSample"/> ticks (1: per tick; 4: per original turn, each sample the sum of 4
        /// ticks, aligned to <paramref name="from"/>; a trailing partial group is left out).
        /// </summary>
        public TimingSummary Summarise(int scope, int from, int to, int ticksPerSample = 1)
        {
            if (scope < Total || scope >= Systems)
            {
                throw new ArgumentOutOfRangeException(nameof(scope), scope, "a system index or Total");
            }

            if (from < 0 || to > _ticks || from > to)
            {
                throw new ArgumentOutOfRangeException(nameof(from), from, "a range of kept ticks");
            }

            if (ticksPerSample < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSample), ticksPerSample, "at least one tick per sample");
            }

            int count = (to - from) / ticksPerSample;
            if (count == 0)
            {
                return default;
            }

            if (_scratch == null || _scratch.Length < count)
            {
                _scratch = new long[count];
            }

            long sum = 0;
            for (int s = 0; s < count; s++)
            {
                long value = 0;
                int first = from + (s * ticksPerSample);
                for (int t = 0; t < ticksPerSample; t++)
                {
                    value += _samples[((first + t) * _stride) + scope + 1];
                }

                _scratch[s] = value;
                sum += value;
            }

            Array.Sort(_scratch, 0, count);
            long median = _scratch[(count - 1) / 2];
            long p95 = _scratch[Math.Max(0, ((95 * count) + 99) / 100 - 1)];
            return new TimingSummary(count, median, p95, _scratch[count - 1], sum / count);
        }
    }
}
