using System;

namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// The state hash every <see cref="EveryTicks"/> ticks (1 in tests, 48 in replays), as (tick, hash) pairs in tick
    /// order. Attached to a <see cref="Loop.GameLoop"/>, which records after each tick. Preallocated; grows by doubling
    /// when full (rare: size it for the expected length).
    /// </summary>
    public sealed class HashTimeline
    {
        private long[] _ticks;
        private uint[] _hashes;
        private int _count;

        /// <summary>A timeline for <paramref name="capacity"/> checkpoints, one every <paramref name="everyTicks"/> ticks.</summary>
        public HashTimeline(int capacity, int everyTicks)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "the capacity is at least 1");
            }

            if (everyTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(everyTicks), everyTicks, "a checkpoint every 1 tick or more");
            }

            EveryTicks = everyTicks;
            _ticks = new long[capacity];
            _hashes = new uint[capacity];
        }

        /// <summary>Ticks between checkpoints.</summary>
        public int EveryTicks { get; }

        /// <summary>Checkpoints recorded.</summary>
        public int Count => _count;

        /// <summary>True when a checkpoint is taken after <paramref name="tick"/> ticks.</summary>
        public bool IsDue(long tick) => tick % EveryTicks == 0;

        /// <summary>Tick of checkpoint <paramref name="index"/>.</summary>
        public long TickAt(int index) => _ticks[index];

        /// <summary>Hash of checkpoint <paramref name="index"/>.</summary>
        public uint HashAt(int index) => _hashes[index];

        /// <summary>Records the hash after <paramref name="tick"/> ticks; ignores ticks off the period.</summary>
        public void Record(long tick, uint hash)
        {
            if (!IsDue(tick))
            {
                return;
            }

            if (_count == _ticks.Length)
            {
                Array.Resize(ref _ticks, _ticks.Length * 2);
                Array.Resize(ref _hashes, _hashes.Length * 2);
            }

            _ticks[_count] = tick;
            _hashes[_count] = hash;
            _count++;
        }

        /// <summary>Forgets every checkpoint.</summary>
        public void Clear() => _count = 0;

        /// <summary>
        /// Index of the first checkpoint where the two timelines differ (in tick or hash), or −1 when they agree over
        /// their common length.
        /// </summary>
        public static int FirstDifference(HashTimeline a, HashTimeline b)
        {
            if (a == null)
            {
                throw new ArgumentNullException(nameof(a));
            }

            if (b == null)
            {
                throw new ArgumentNullException(nameof(b));
            }

            int n = a._count < b._count ? a._count : b._count;
            for (int i = 0; i < n; i++)
            {
                if (a._ticks[i] != b._ticks[i] || a._hashes[i] != b._hashes[i])
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
