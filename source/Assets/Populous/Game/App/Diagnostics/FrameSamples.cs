using System;
using Populous.Simulation.Diagnostics;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// What each drawn frame of a rendered benchmark cost (plan F18.1 P0): frame time, main and render thread time,
    /// draw and SetPass calls and managed memory allocated, tagged with the benchmark phase. Preallocated for
    /// <see cref="Capacity"/> frames (recording never allocates); frames past it are counted in <see cref="Dropped"/>.
    /// </summary>
    public sealed class FrameSamples
    {
        /// <summary>Metrics kept per frame, in <see cref="FrameMetric"/> order.</summary>
        public const int MetricCount = 14;

        private readonly long[] _values; // [frame * MetricCount + metric]
        private readonly byte[] _phases;
        private long[] _scratch;
        private bool _lastAdded; // the last Add kept its frame

        /// <summary>Room for <paramref name="capacity"/> frames.</summary>
        public FrameSamples(int capacity)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "at least one frame");
            }

            Capacity = capacity;
            _values = new long[capacity * MetricCount];
            _phases = new byte[capacity];
        }

        /// <summary>Frames kept.</summary>
        public int Capacity { get; }

        /// <summary>Frames recorded (at most <see cref="Capacity"/>).</summary>
        public int Count { get; private set; }

        /// <summary>Frames past <see cref="Capacity"/>, not kept.</summary>
        public long Dropped { get; private set; }

        /// <summary>Records one frame of <paramref name="phase"/>; the view timings stay −1 until <see cref="SetLast"/>.</summary>
        public void Add(StressPhase phase, long frameMicroseconds, long mainNanoseconds, long renderNanoseconds, long drawCalls,
            long setPassCalls, long gcBytes)
        {
            if (Count == Capacity)
            {
                Dropped++;
                _lastAdded = false;
                return;
            }

            int at = Count * MetricCount;
            _values[at] = frameMicroseconds;
            _values[at + 1] = mainNanoseconds;
            _values[at + 2] = renderNanoseconds;
            _values[at + 3] = drawCalls;
            _values[at + 4] = setPassCalls;
            _values[at + 5] = gcBytes;
            for (int m = (int)FrameMetric.EffectsNanoseconds; m < MetricCount; m++)
            {
                _values[at + m] = -1;
            }

            _phases[Count] = (byte)phase;
            Count++;
            _lastAdded = true;
        }

        /// <summary>
        /// Sets <paramref name="metric"/> of the frame just added (−1: not recorded); ignored when that frame was dropped.
        /// </summary>
        public void SetLast(FrameMetric metric, long value)
        {
            if (_lastAdded && Count > 0)
            {
                _values[((Count - 1) * MetricCount) + (int)metric] = value;
            }
        }

        /// <summary>Forgets every frame (the buffers are kept).</summary>
        public void Clear()
        {
            _lastAdded = false;
            Count = 0;
            Dropped = 0;
        }

        /// <summary>Frames recorded in <paramref name="phase"/>.</summary>
        public int FramesIn(StressPhase phase)
        {
            int frames = 0;
            for (int i = 0; i < Count; i++)
            {
                frames += _phases[i] == (byte)phase ? 1 : 0;
            }

            return frames;
        }

        /// <summary>Frames of <paramref name="phase"/> whose <paramref name="metric"/> is above <paramref name="threshold"/>.</summary>
        public int CountAbove(StressPhase phase, FrameMetric metric, long threshold)
        {
            int frames = 0;
            for (int i = 0; i < Count; i++)
            {
                frames += _phases[i] == (byte)phase && _values[(i * MetricCount) + (int)metric] > threshold ? 1 : 0;
            }

            return frames;
        }

        /// <summary>
        /// Median, 95th (as <see cref="TimingSummary.P95"/>) and largest value of <paramref name="metric"/> in
        /// <paramref name="phase"/>, frames whose counter was missing left out; <paramref name="p99"/> is the 99th percentile.
        /// </summary>
        public TimingSummary Summarise(StressPhase phase, FrameMetric metric, out long p99)
        {
            if (_scratch == null || _scratch.Length < Count)
            {
                _scratch = new long[Math.Max(Count, 1)];
            }

            int n = 0;
            long sum = 0;
            for (int i = 0; i < Count; i++)
            {
                long value = _values[(i * MetricCount) + (int)metric];
                if (_phases[i] != (byte)phase || value < 0)
                {
                    continue;
                }

                _scratch[n++] = value;
                sum += value;
            }

            if (n == 0)
            {
                p99 = 0;
                return default;
            }

            Array.Sort(_scratch, 0, n);
            p99 = _scratch[Math.Max(0, ((99 * n) + 99) / 100 - 1)];
            return new TimingSummary(n, _scratch[(n - 1) / 2], _scratch[Math.Max(0, ((95 * n) + 99) / 100 - 1)], _scratch[n - 1], sum / n);
        }
    }
}
