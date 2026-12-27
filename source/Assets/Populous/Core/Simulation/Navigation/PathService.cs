using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// One request queue and one budget for every layer (plan F7.6, D11). A mover has at most one pending request (a new
    /// one replaces it). Each tick, refinements first, then the rest in FIFO order, while the searches and nodes per tick
    /// last: the layer's regions answer an unreachable goal at once (closest reachable node, D13); a shared path is
    /// reused (D12); a recent failure fails at once; otherwise the hierarchical planner searches and the path is stored.
    /// Requests left over wait for the next tick. Answers go to an <see cref="IRouteSink"/>. No allocation in steady state.
    /// </summary>
    public sealed class PathService : IStateHashable, IPathServiceView
    {
        private const int GoalRing = 64;

        // Requests held without growing (the pending map is sized with the slots, so it does not grow first).
        private const int InitialRequests = 64;

        private readonly NavLayers _layers;
        private readonly NavigationRules _rules;
        private readonly long _failedTicks;
        private readonly int _shareRadiusNodes;
        private readonly Dictionary<EntityId, int> _pendingOf = new Dictionary<EntityId, int>(InitialRequests);
        private readonly int[] _waypoints;
        private Entry[] _requests = new Entry[InitialRequests];
        private int[] _free = new int[64];
        private int _freeCount;
        private int[] _refineQueue = new int[64];
        private int[] _normalQueue = new int[64];
        private int _refineHead;
        private int _refineCount;
        private int _normalHead;
        private int _normalCount;

        /// <summary>A service over every layer of <paramref name="layers"/>, ticking at <paramref name="ticksPerSecond"/>.</summary>
        public PathService(NavLayers layers, int ticksPerSecond)
        {
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _rules = layers.Rules;
            _failedTicks = (long)_rules.FailedCacheSeconds * ticksPerSecond;
            _shareRadiusNodes = _rules.ShareStartRadiusCells * 2;
            _waypoints = new int[_rules.MaxWaypoints];
            for (int i = _requests.Length - 1; i >= 0; i--)
            {
                _free[_freeCount++] = i;
            }
        }

        /// <summary>Requests waiting.</summary>
        public int Pending => _pendingOf.Count;

        /// <summary>Searches run in the last <see cref="Process"/>.</summary>
        public int SearchesLastTick { get; private set; }

        /// <summary>Nodes scanned in the last <see cref="Process"/>.</summary>
        public int ExpansionsLastTick { get; private set; }

        /// <summary>Requests answered from a shared path in the last <see cref="Process"/>.</summary>
        public int SharedLastTick { get; private set; }

        /// <summary>True when <paramref name="mover"/> has a request waiting.</summary>
        public bool IsPending(EntityId mover) => _pendingOf.ContainsKey(mover);

        /// <summary>Queues a route for <paramref name="mover"/> on <paramref name="layer"/> to <paramref name="goalNode"/>, replacing any request it had.</summary>
        public void Request(EntityId mover, int layer, PathRequestKind kind, int goalNode, bool approach = false, TribeId tribe = default)
        {
            if (layer < 0 || layer >= _layers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(layer));
            }

            Cancel(mover);
            if (_freeCount == 0)
            {
                GrowRequests();
            }

            int slot = _free[--_freeCount];
            _requests[slot] = new Entry(mover, layer, kind, goalNode, approach, tribe);
            _pendingOf.Add(mover, slot);
            if (kind == PathRequestKind.Refine)
            {
                Enqueue(ref _refineQueue, ref _refineHead, ref _refineCount, slot);
            }
            else
            {
                Enqueue(ref _normalQueue, ref _normalHead, ref _normalCount, slot);
            }
        }

        /// <summary>Drops the request of <paramref name="mover"/>, if any.</summary>
        public void Cancel(EntityId mover)
        {
            if (_pendingOf.TryGetValue(mover, out int slot))
            {
                _requests[slot].Live = false;
                _pendingOf.Remove(mover);
            }
        }

        /// <summary>Answers queued requests within this tick's budget.</summary>
        public void Process(IRouteSink sink, long tick)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            int searches = 0;
            int expansions = 0;
            SharedLastTick = 0;
            while (searches < _rules.SearchesPerTick && expansions < _rules.ExpansionsPerTick)
            {
                int slot;
                if (_refineCount > 0)
                {
                    slot = Dequeue(_refineQueue, ref _refineHead, ref _refineCount);
                }
                else if (_normalCount > 0)
                {
                    slot = Dequeue(_normalQueue, ref _normalHead, ref _normalCount);
                }
                else
                {
                    break;
                }

                Entry request = _requests[slot];
                _free[_freeCount++] = slot;
                if (!request.Live)
                {
                    continue;
                }

                _pendingOf.Remove(request.Mover);
                if (!sink.IsAlive(request.Mover))
                {
                    continue;
                }

                if (Answer(sink, request, tick, ref expansions))
                {
                    searches++;
                }
            }

            SearchesLastTick = searches;
            ExpansionsLastTick = expansions;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Pending);
            AppendQueue(ref hasher, _refineQueue, _refineHead, _refineCount);
            AppendQueue(ref hasher, _normalQueue, _normalHead, _normalCount);
        }

        private void AppendQueue(ref StateHasher hasher, int[] queue, int head, int count)
        {
            for (int i = 0; i < count; i++)
            {
                ref Entry r = ref _requests[queue[(head + i) % queue.Length]];
                if (r.Live)
                {
                    hasher.Add(r.Mover);
                    hasher.Add(r.Layer);
                    hasher.Add((int)r.Kind);
                    hasher.Add(r.Goal);
                    hasher.Add(r.Approach);
                }
            }
        }

        // Returns true when a search ran.
        private bool Answer(IRouteSink sink, in Entry request, long tick, ref int expansions)
        {
            NavLayer layer = _layers[request.Layer];
            int start = sink.CurrentNode(request.Mover, request.Layer);
            int goal = request.Goal;
            PlanStatus status = PlanStatus.Found;
            int from = start;
            int region = layer.Regions.RegionOf(start);
            if (region == 0 && !request.Approach)
            {
                // Off usable ground: the region it walks off into (the goal's when the escape walk reaches it).
                int preferred = layer.Grid.IsUsable(goal) ? layer.Regions.RegionOf(goal) : layer.Regions.AttachedRegion(goal);
                from = layer.Starts.Resolve(start, preferred);
                region = from >= 0 ? layer.Regions.RegionOf(from) : 0;
            }

            if (region != 0)
            {
                bool reachable = request.Approach && !layer.Grid.IsUsable(goal)
                    ? layer.Regions.AttachedRegion(goal) == region
                    : layer.Regions.RegionOf(goal) == region;
                if (!reachable)
                {
                    goal = layer.Regions.ClosestReachable(from, goal, GoalRing);
                    status = PlanStatus.Partial;
                }
            }

            int costKey = layer.Planner.Costs.CostKey(request.Tribe);
            // Only a new order shares. A refine or replan asks from where the mover stands now: a shared path, maybe its own,
            // starts up to 2 cells back and would walk it back there.
            if (request.Kind == PathRequestKind.New && layer.Store.TryShare(start, goal, _shareRadiusNodes, costKey, out PathHandle shared))
            {
                layer.Store.Retain(shared);
                SharedLastTick++;
                sink.OnRouteReady(request.Mover, RouteRef.Stored(request.Layer, shared), status);
                return false;
            }

            if (layer.Failed.Contains(start, goal, tick))
            {
                sink.OnRouteFailed(request.Mover, PlanStatus.Unreachable);
                return false;
            }

            var query = new PathQuery(start, goal, _rules.MaxExpansionsPerSearch, -1, request.Approach);
            PlanResult result = layer.Planner.Plan(query, request.Tribe, _waypoints);
            expansions += result.Expansions;
            if (!result.HasRoute)
            {
                layer.Failed.Add(start, goal, tick + _failedTicks);
                sink.OnRouteFailed(request.Mover, result.Status);
                return true;
            }

            if (status == PlanStatus.Found)
            {
                status = result.Status;
            }

            PathHandle path = layer.Store.Add(start, goal, costKey, _waypoints.AsSpan(0, result.WaypointCount), status, result.HasUnrefinedLegs);
            sink.OnRouteReady(request.Mover, RouteRef.Stored(request.Layer, path), status);
            return true;
        }

        private static void Enqueue(ref int[] queue, ref int head, ref int count, int slot)
        {
            if (count == queue.Length)
            {
                var bigger = new int[queue.Length * 2];
                for (int i = 0; i < count; i++)
                {
                    bigger[i] = queue[(head + i) % queue.Length];
                }

                queue = bigger;
                head = 0;
            }

            queue[(head + count) % queue.Length] = slot;
            count++;
        }

        private static int Dequeue(int[] queue, ref int head, ref int count)
        {
            int slot = queue[head];
            head = (head + 1) % queue.Length;
            count--;
            return slot;
        }

        private void GrowRequests()
        {
            int old = _requests.Length;
            Array.Resize(ref _requests, old * 2);
            Array.Resize(ref _free, old * 2);
            for (int i = (old * 2) - 1; i >= old; i--)
            {
                _free[_freeCount++] = i;
            }
        }

        private struct Entry
        {
            public Entry(EntityId mover, int layer, PathRequestKind kind, int goal, bool approach, TribeId tribe)
            {
                Mover = mover;
                Layer = layer;
                Kind = kind;
                Goal = goal;
                Approach = approach;
                Tribe = tribe;
                Live = true;
            }

            public EntityId Mover;
            public int Layer;
            public PathRequestKind Kind;
            public int Goal;
            public bool Approach;
            public TribeId Tribe;
            public bool Live;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(Mover);
                writer.Add(Layer);
                writer.Add((byte)Kind);
                writer.Add(Goal);
                writer.Add(Approach);
                writer.Add(Tribe);
                writer.Add(Live);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                Mover = reader.ReadEntityId();
                Layer = reader.ReadInt();
                Kind = (Populous.Simulation.Navigation.PathRequestKind)reader.ReadByte();
                Goal = reader.ReadInt();
                Approach = reader.ReadBool();
                Tribe = reader.ReadTribeId();
                Live = reader.ReadBool();
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _failedTicks
            // not saved, fixed at build: _shareRadiusNodes
            writer.AddArray(_waypoints);
            writer.Add(_requests.Length);
            for (int i = 0; i < _requests.Length; i++)
            {
                _requests[i].WriteState(writer);
            }

            writer.AddArray(_free);
            writer.Add(_freeCount);
            writer.AddArray(_refineQueue);
            writer.AddArray(_normalQueue);
            writer.Add(_refineHead);
            writer.Add(_refineCount);
            writer.Add(_normalHead);
            writer.Add(_normalCount);
            writer.Add(SearchesLastTick);
            writer.Add(ExpansionsLastTick);
            writer.Add(SharedLastTick);
            writer.Add(_pendingOf.Count);
            foreach (KeyValuePair<EntityId, int> pending in _pendingOf)
            {
                writer.Add(pending.Key);
                writer.Add(pending.Value);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_waypoints.AsSpan());
            int requestsCount = reader.ReadCount(1 << 24);
            if (_requests.Length != requestsCount)
            {
                _requests = new Entry[requestsCount];
            }

            for (int i = 0; i < _requests.Length; i++)
            {
                _requests[i].ReadState(reader);
            }

            reader.ReadArray(ref _free, 1 << 24);
            _freeCount = reader.ReadInt();
            reader.ReadArray(ref _refineQueue, 1 << 24);
            reader.ReadArray(ref _normalQueue, 1 << 24);
            _refineHead = reader.ReadInt();
            _refineCount = reader.ReadInt();
            _normalHead = reader.ReadInt();
            _normalCount = reader.ReadInt();
            SearchesLastTick = reader.ReadInt();
            ExpansionsLastTick = reader.ReadInt();
            SharedLastTick = reader.ReadInt();
            _pendingOf.Clear();
            int pending = reader.ReadCount(1 << 24);
            for (int i = 0; i < pending; i++)
            {
                EntityId mover = reader.ReadEntityId();
                _pendingOf.Add(mover, reader.ReadInt());
            }
        }
    }
}
