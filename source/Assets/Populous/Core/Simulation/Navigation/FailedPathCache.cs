using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Requests that failed lately on one layer (the original keeps 8 for 16 turns): a request from the same start cell to
    /// the same goal cell fails at once until the entry expires. Full: the entry that expires first is replaced. Cleared
    /// when the layer's regions change (a new strait may open the way). Fixed size; no allocation.
    /// </summary>
    public sealed class FailedPathCache : IStateHashable
    {
        private readonly NavMetrics _m;
        private readonly int[] _start;
        private readonly int[] _goal;
        private readonly long[] _expires;

        /// <summary>A cache of <paramref name="entries"/> entries.</summary>
        public FailedPathCache(in NavMetrics metrics, int entries)
        {
            if (entries < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(entries));
            }

            _m = metrics;
            _start = new int[entries];
            _goal = new int[entries];
            _expires = new long[entries];
            Clear();
        }

        /// <summary>Entries the cache holds.</summary>
        public int Capacity => _start.Length;

        /// <summary>Remembers a failure until tick <paramref name="expiresTick"/> (exclusive).</summary>
        public void Add(int startNode, int goalNode, long expiresTick)
        {
            int slot = 0;
            for (int i = 1; i < _expires.Length; i++)
            {
                if (_expires[i] < _expires[slot])
                {
                    slot = i;
                }
            }

            _start[slot] = Cell(startNode);
            _goal[slot] = Cell(goalNode);
            _expires[slot] = expiresTick;
        }

        /// <summary>True when the same start and goal cells failed and the entry has not expired at <paramref name="tick"/>.</summary>
        public bool Contains(int startNode, int goalNode, long tick)
        {
            int start = Cell(startNode);
            int goal = Cell(goalNode);
            for (int i = 0; i < _start.Length; i++)
            {
                if (_expires[i] > tick && _start[i] == start && _goal[i] == goal)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Forgets every failure.</summary>
        public void Clear()
        {
            Array.Fill(_expires, long.MinValue);
            Array.Fill(_start, -1);
            Array.Fill(_goal, -1);
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _start.Length; i++)
            {
                hasher.Add(_start[i]);
                hasher.Add(_goal[i]);
                hasher.Add(_expires[i]);
            }
        }

        private int Cell(int node) => _m.Map.CellIndex(_m.CellOfNode(node));

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _m
            writer.AddArray(_start);
            writer.AddArray(_goal);
            writer.AddArray(_expires);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_start.AsSpan());
            reader.ReadArray(_goal.AsSpan());
            reader.ReadArray(_expires.AsSpan());
        }
    }
}
