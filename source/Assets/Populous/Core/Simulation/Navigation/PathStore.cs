using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Shared, refcounted paths of one layer (plan F7.6, D12). A request reuses a live path with the same goal node and
    /// cost key whose start is within a few nodes of its own (the original's rule: same end, start within 2 cells), so a
    /// group order plans once. Waypoints live in fixed pages that never move; records are reused through a free list
    /// with a new generation. A terrain change marks stale only the paths whose legs cross a changed block.
    /// </summary>
    public sealed class PathStore : IStateHashable
    {
        private const int PageRecords = 32;
        private const byte FlagLive = 1;
        private const byte FlagStale = 2;
        private const byte FlagUnrefined = 4;

        private readonly NavMetrics _m;
        private readonly List<int[]> _pages = new List<int[]>();
        private int[] _generation = Array.Empty<int>();
        private int[] _refs = Array.Empty<int>();
        private int[] _start = Array.Empty<int>();
        private int[] _goal = Array.Empty<int>();
        private int[] _costKey = Array.Empty<int>();
        private int[] _count = Array.Empty<int>();
        private int[] _sequence = Array.Empty<int>();
        private byte[] _flags = Array.Empty<byte>();
        private byte[] _status = Array.Empty<byte>();
        private int[] _free = Array.Empty<int>();
        private int _freeCount;
        private int _records;
        private int _nextSequence;

        /// <summary>A store for paths of up to <paramref name="maxWaypoints"/> waypoints.</summary>
        public PathStore(in NavMetrics metrics, int maxWaypoints, int initialCapacity = PageRecords)
        {
            if (maxWaypoints < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxWaypoints));
            }

            _m = metrics;
            MaxWaypoints = maxWaypoints;
            Grow(Math.Max(initialCapacity, 1));
        }

        /// <summary>Waypoints a path may hold.</summary>
        public int MaxWaypoints { get; }

        /// <summary>Live paths.</summary>
        public int LiveCount { get; private set; }

        /// <summary>Waypoint pages allocated so far (tests: pages never move).</summary>
        public int PageCount => _pages.Count;

        /// <summary>Stores a new path with one reference (the requester's).</summary>
        public PathHandle Add(int startNode, int goalNode, int costKey, ReadOnlySpan<int> nodes, PlanStatus status, bool hasUnrefinedLegs)
        {
            if (nodes.Length > MaxWaypoints)
            {
                throw new ArgumentException("a path holds at most " + MaxWaypoints + " waypoints", nameof(nodes));
            }

            if (_freeCount == 0)
            {
                Grow(_records * 2);
            }

            int index = _free[--_freeCount];
            _generation[index]++;
            _refs[index] = 1;
            _start[index] = startNode;
            _goal[index] = goalNode;
            _costKey[index] = costKey;
            _count[index] = nodes.Length;
            _sequence[index] = ++_nextSequence;
            _status[index] = (byte)status;
            _flags[index] = (byte)(FlagLive | (hasUnrefinedLegs ? FlagUnrefined : 0));
            nodes.CopyTo(_pages[index / PageRecords].AsSpan((index % PageRecords) * MaxWaypoints, nodes.Length));
            LiveCount++;
            return new PathHandle(index, _generation[index]);
        }

        /// <summary>
        /// A live, fresh path to <paramref name="goalNode"/> with the same cost key whose start is within
        /// <paramref name="startRadiusNodes"/> of <paramref name="startNode"/>: the most recent one. Does not retain it.
        /// </summary>
        public bool TryShare(int startNode, int goalNode, int startRadiusNodes, int costKey, out PathHandle handle)
        {
            int best = -1;
            for (int i = 0; i < _records; i++)
            {
                if (_flags[i] != FlagLive && _flags[i] != (FlagLive | FlagUnrefined))
                {
                    continue;
                }

                if (_goal[i] == goalNode && _costKey[i] == costKey && _m.ChebyshevDistance(_start[i], startNode) <= startRadiusNodes
                    && (best < 0 || _sequence[i] > _sequence[best]))
                {
                    best = i;
                }
            }

            handle = best < 0 ? PathHandle.None : new PathHandle(best, _generation[best]);
            return best >= 0;
        }

        /// <summary>True when the handle names a live path.</summary>
        public bool IsLive(PathHandle h) => !h.IsNone && h.Index < _records && _generation[h.Index] == h.Generation && (_flags[h.Index] & FlagLive) != 0;

        /// <summary>One more mover follows the path.</summary>
        public void Retain(PathHandle h)
        {
            Check(h);
            _refs[h.Index]++;
        }

        /// <summary>One mover less; the path is freed when none is left.</summary>
        public void Release(PathHandle h)
        {
            if (!IsLive(h))
            {
                return;
            }

            if (--_refs[h.Index] > 0)
            {
                return;
            }

            _flags[h.Index] = 0;
            _free[_freeCount++] = h.Index;
            LiveCount--;
        }

        /// <summary>Movers following the path.</summary>
        public int RefCount(PathHandle h) => IsLive(h) ? _refs[h.Index] : 0;

        /// <summary>Waypoints of the path.</summary>
        public int WaypointCount(PathHandle h)
        {
            Check(h);
            return _count[h.Index];
        }

        /// <summary>Node of waypoint <paramref name="index"/>.</summary>
        public int WaypointNode(PathHandle h, int index)
        {
            Check(h);
            if ((uint)index >= (uint)_count[h.Index])
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _pages[h.Index / PageRecords][((h.Index % PageRecords) * MaxWaypoints) + index];
        }

        /// <summary>Centre of waypoint <paramref name="index"/>.</summary>
        public WorldCoord Waypoint(PathHandle h, int index) => _m.CenterOf(WaypointNode(h, index));

        /// <summary>The goal node the path was planned to.</summary>
        public int GoalNode(PathHandle h)
        {
            Check(h);
            return _goal[h.Index];
        }

        /// <summary>How the search that made the path ended.</summary>
        public PlanStatus Status(PathHandle h)
        {
            Check(h);
            return (PlanStatus)_status[h.Index];
        }

        /// <summary>True when only the first legs of a hierarchical route were refined.</summary>
        public bool HasUnrefinedLegs(PathHandle h)
        {
            Check(h);
            return (_flags[h.Index] & FlagUnrefined) != 0;
        }

        /// <summary>True when a terrain change crossed the path since it was planned.</summary>
        public bool IsStale(PathHandle h)
        {
            Check(h);
            return (_flags[h.Index] & FlagStale) != 0;
        }

        /// <summary>Marks stale every live path whose start, legs or goal touch a block of <paramref name="blocks"/>; returns how many.</summary>
        public int MarkStale(BlockRange blocks)
        {
            if (blocks == null)
            {
                throw new ArgumentNullException(nameof(blocks));
            }

            if (blocks.Count == 0)
            {
                return 0;
            }

            int marked = 0;
            for (int i = 0; i < _records; i++)
            {
                if ((_flags[i] & FlagLive) == 0 || (_flags[i] & FlagStale) != 0)
                {
                    continue;
                }

                int[] page = _pages[i / PageRecords];
                int at = (i % PageRecords) * MaxWaypoints;
                int from = _start[i];
                bool touched = blocks.Contains(_m.BlockOf(_goal[i]));
                for (int k = 0; k < _count[i] && !touched; k++)
                {
                    touched = GridLine.Touches(_m, from, page[at + k], blocks);
                    from = page[at + k];
                }

                if (touched)
                {
                    _flags[i] |= FlagStale;
                    marked++;
                }
            }

            return marked;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(LiveCount);
            for (int i = 0; i < _records; i++)
            {
                if ((_flags[i] & FlagLive) == 0)
                {
                    continue;
                }

                hasher.Add(i);
                hasher.Add(_generation[i]);
                hasher.Add(_refs[i]);
                hasher.Add(_start[i]);
                hasher.Add(_goal[i]);
                hasher.Add((int)_flags[i]);
                hasher.Add(_pages[i / PageRecords].AsSpan((i % PageRecords) * MaxWaypoints, _count[i]));
            }
        }

        private void Check(PathHandle h)
        {
            if (!IsLive(h))
            {
                throw new ArgumentException("the path handle is not live", nameof(h));
            }
        }

        private void Grow(int records)
        {
            int target = ((Math.Max(records, _records + 1) + PageRecords - 1) / PageRecords) * PageRecords;
            while (_pages.Count * PageRecords < target)
            {
                _pages.Add(new int[PageRecords * MaxWaypoints]);
            }

            int old = _records;
            Array.Resize(ref _generation, target);
            Array.Resize(ref _refs, target);
            Array.Resize(ref _start, target);
            Array.Resize(ref _goal, target);
            Array.Resize(ref _costKey, target);
            Array.Resize(ref _count, target);
            Array.Resize(ref _sequence, target);
            Array.Resize(ref _flags, target);
            Array.Resize(ref _status, target);
            Array.Resize(ref _free, target);
            for (int i = target - 1; i >= old; i--)
            {
                _free[_freeCount++] = i;
            }

            _records = target;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _m
            writer.AddArray(_generation);
            writer.AddArray(_refs);
            writer.AddArray(_start);
            writer.AddArray(_goal);
            writer.AddArray(_costKey);
            writer.AddArray(_count);
            writer.AddArray(_sequence);
            writer.AddArray(_flags);
            writer.AddArray(_status);
            writer.AddArray(_free);
            writer.Add(_freeCount);
            writer.Add(_records);
            writer.Add(_nextSequence);
            // not saved, fixed at build: MaxWaypoints
            writer.Add(LiveCount);
            writer.Add(_pages.Count);
            for (int i = 0; i < _pages.Count; i++)
            {
                writer.AddArray(_pages[i]);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _generation, 1 << 24);
            reader.ReadArray(ref _refs, 1 << 24);
            reader.ReadArray(ref _start, 1 << 24);
            reader.ReadArray(ref _goal, 1 << 24);
            reader.ReadArray(ref _costKey, 1 << 24);
            reader.ReadArray(ref _count, 1 << 24);
            reader.ReadArray(ref _sequence, 1 << 24);
            reader.ReadArray(ref _flags, 1 << 24);
            reader.ReadArray(ref _status, 1 << 24);
            reader.ReadArray(ref _free, 1 << 24);
            _freeCount = reader.ReadInt();
            _records = reader.ReadInt();
            _nextSequence = reader.ReadInt();
            LiveCount = reader.ReadInt();
            int pages = reader.ReadCount(1 << 16);
            while (_pages.Count > pages)
            {
                _pages.RemoveAt(_pages.Count - 1);
            }

            for (int i = 0; i < pages; i++)
            {
                if (i == _pages.Count)
                {
                    _pages.Add(new int[PageRecords * MaxWaypoints]);
                }

                reader.ReadArray(_pages[i].AsSpan());
            }
        }
    }
}
