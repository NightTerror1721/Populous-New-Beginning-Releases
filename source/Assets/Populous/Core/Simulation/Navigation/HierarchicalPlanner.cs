using System;
using Populous.Core.Collections;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Hierarchical search on one layer (plan F7.5, D9): A* over the layer's portal graph (<see cref="NavClusters"/>),
    /// then each leg refined by a bounded JPS search and the whole route smoothed. Start and goal in the same or
    /// neighbouring clusters use plain JPS. Only the first <see cref="RefineAheadLegs"/> legs are refined; the result then
    /// says <see cref="PlanResult.HasUnrefinedLegs"/> and the mover asks again from the refined end, so a long path costs
    /// about as much as a short one. A shore approach (D14) plans to the usable node nearest the shore goal and adds a
    /// clearance-free leg. Route-cost providers add costs on portal edges only (D10). With the layer's slope costs the
    /// portal graph, the legs and the smoothing all count time instead of length. No allocation after construction.
    /// </summary>
    public sealed class HierarchicalPlanner : IPathPlanner
    {
        private readonly NavClusters _clusters;
        private readonly JumpPointPlanner _local;
        private readonly IRouteCostProvider _costs;
        private readonly NavMetrics _m;
        private readonly int[] _g;
        private readonly int[] _parent;
        private readonly int[] _open;
        private readonly int[] _closed;
        private readonly int[] _startCosts = new int[NavClusters.EntrancesPerBlock];
        private readonly int[] _goalCosts = new int[NavClusters.EntrancesPerBlock];
        private readonly int[] _chain;
        private readonly int[] _raw;
        private readonly IntMinHeap _heap = new IntMinHeap(1024);
        private readonly int _goalId;
        private int _search;

        /// <summary>A hierarchical planner over <paramref name="clusters"/>, refining with <paramref name="local"/>.</summary>
        public HierarchicalPlanner(NavClusters clusters, JumpPointPlanner local, IRouteCostProvider costs = null, int refineAhead = 8)
        {
            _clusters = clusters ?? throw new ArgumentNullException(nameof(clusters));
            _local = local ?? throw new ArgumentNullException(nameof(local));
            _costs = costs ?? NoRouteCost.Instance;
            RefineAheadLegs = Math.Max(1, refineAhead);
            _m = clusters.Grid.Metrics;
            int ids = (_m.BlockCount * NavClusters.EntrancesPerBlock) + 1;
            _goalId = ids - 1;
            _g = new int[ids];
            _parent = new int[ids];
            _open = new int[ids];
            _closed = new int[ids];
            _chain = new int[ids];
            _raw = new int[_m.NodeCount];
        }

        /// <summary>Legs refined per answer.</summary>
        public int RefineAheadLegs { get; }

        /// <summary>The route costs this planner applies.</summary>
        public IRouteCostProvider Costs => _costs;

        /// <inheritdoc />
        public PlanResult Plan(in PathQuery query, Span<int> waypoints) => Plan(query, default, waypoints);

        /// <summary>Plans <paramref name="query"/> for <paramref name="tribe"/> (route costs).</summary>
        public PlanResult Plan(in PathQuery query, TribeId tribe, Span<int> waypoints)
        {
            if (query.BoundsCluster >= 0)
            {
                return _local.Plan(query, waypoints);
            }

            if (!_local.Resolve(query, out int start, out int goal, out PlanStatus status))
            {
                return new PlanResult(status, -1, 0, 0);
            }

            // A shore approach: search to the usable node nearest the shore goal, then one clearance-free leg.
            int approachGoal = -1;
            if (query.Approach && !_clusters.Grid.IsUsable(goal))
            {
                approachGoal = goal;
                goal = NearestUsable(goal, _local.ApproachRadiusNodes);
                if (goal < 0)
                {
                    return _local.Plan(query, waypoints);
                }
            }

            int expansions = 0;
            if (Near(start, goal))
            {
                // Near: a grid search kept to the 3×3 blocks round the start. When the way round leaves that window (a lake or
                // a ridge between two close points) the portal graph finds it; an unbounded grid search would scan the whole
                // map and run out of budget (navigation stalls C1).
                PlanResult near = _local.Plan(new PathQuery(start, approachGoal >= 0 ? approachGoal : goal, query.MaxExpansions, _m.BlockOf(start), query.Approach), waypoints);
                if (near.HasRoute)
                {
                    int nearCount = near.WaypointCount;
                    if (start != query.StartNode && nearCount < waypoints.Length && (nearCount == 0 || waypoints[0] != start))
                    {
                        waypoints.Slice(0, nearCount).CopyTo(waypoints.Slice(1));
                        waypoints[0] = start;
                        nearCount++;
                    }

                    PlanStatus nearStatus = status == PlanStatus.Partial ? PlanStatus.Partial : near.Status;
                    return new PlanResult(nearStatus, near.EndNode, near.Expansions, nearCount, near.Cost);
                }

                expansions = near.Expansions;
                if (near.Status == PlanStatus.BudgetExceeded)
                {
                    return near;
                }
            }

            int maxExpansions = query.MaxExpansions <= 0 ? int.MaxValue : query.MaxExpansions;
            int links = AbstractSearch(start, goal, tribe, maxExpansions, ref expansions);
            if (links < 0)
            {
                return new PlanResult(links == -2 ? PlanStatus.BudgetExceeded : PlanStatus.Unreachable, -1, expansions, 0);
            }

            // Refine: start → e1 (in start block), e_i → e_(i+1) (across a border or inside a block), e_k → goal.
            int count = 0;
            int cost = 0;
            int at = start;
            int refinedLegs = 0;
            bool unrefined = false;
            for (int i = 0; i <= links; i++)
            {
                int next = i < links ? _clusters.EntranceNode(_chain[i]) : goal;
                if (next == at)
                {
                    continue;
                }

                if (_m.ChebyshevDistance(at, next) == 1 && (_m.X(at) == _m.X(next) || _m.Z(at) == _m.Z(next)))
                {
                    _raw[count++] = next;
                    cost += _local.Slope != null ? _local.Slope.Step(at, next, false) : NavMetrics.StraightCost;
                    at = next;
                    continue;
                }

                if (refinedLegs == RefineAheadLegs)
                {
                    unrefined = true;
                    break;
                }

                PlanResult leg = _local.PlanRaw(new PathQuery(at, next, maxExpansions, _m.BlockOf(at)), out int legCount);
                expansions += leg.Expansions;
                if (!leg.HasRoute)
                {
                    return new PlanResult(PlanStatus.Unreachable, -1, expansions, 0);
                }

                for (int k = 0; k < legCount; k++)
                {
                    _raw[count++] = _local.RawWaypoint(k);
                }

                cost += leg.Cost;
                refinedLegs++;
                at = next;
            }

            if (!unrefined && approachGoal >= 0)
            {
                PlanResult leg = _local.PlanRaw(new PathQuery(at, approachGoal, maxExpansions, -1, approach: true), out int legCount);
                expansions += leg.Expansions;
                if (leg.HasRoute)
                {
                    for (int k = 0; k < legCount; k++)
                    {
                        _raw[count++] = _local.RawWaypoint(k);
                    }

                    cost += leg.Cost;
                    at = approachGoal;
                }
            }

            byte margin = (byte)Math.Min(_clusters.Grid.MinClearance + _local.PathMargin, 7);
            count = PathSmoother.Smooth(_clusters.Grid, start, _raw, count, margin, _local.Slope, _local.SmoothScratch);
            count = JumpPointPlanner.PrependStart(_raw, count, query.StartNode, start);
            if (count > waypoints.Length)
            {
                count = waypoints.Length;
                status = PlanStatus.Partial;
                unrefined = true;
            }

            _raw.AsSpan(0, count).CopyTo(waypoints);
            int end = count > 0 ? waypoints[count - 1] : start;
            return new PlanResult(status, end, expansions, count, cost, unrefined);
        }

        /// <summary>Raw grid cost of the hierarchical route with every leg refined (tests: quality against JPS).</summary>
        public int FullCost(int start, int goal)
        {
            if (Near(start, goal))
            {
                return _local.PlanRaw(new PathQuery(start, goal, 0), out _).Cost;
            }

            int expansions = 0;
            int links = AbstractSearch(start, goal, default, int.MaxValue, ref expansions);
            if (links < 0)
            {
                return -1;
            }

            int cost = 0;
            int at = start;
            for (int i = 0; i <= links; i++)
            {
                int next = i < links ? _clusters.EntranceNode(_chain[i]) : goal;
                if (next != at)
                {
                    PlanResult leg = _local.PlanRaw(new PathQuery(at, next, 0, _m.BlockOf(at)), out _);
                    if (!leg.HasRoute)
                    {
                        return -1;
                    }

                    cost += leg.Cost;
                    at = next;
                }
            }

            return cost;
        }

        private bool Near(int a, int b)
        {
            int mask = _m.BlocksPerSide - 1;
            int dx = ((_m.X(a) >> NavMetrics.BlockSizeShift) - (_m.X(b) >> NavMetrics.BlockSizeShift)) & mask;
            int dz = ((_m.Z(a) >> NavMetrics.BlockSizeShift) - (_m.Z(b) >> NavMetrics.BlockSizeShift)) & mask;
            return (dx <= 1 || dx == mask) && (dz <= 1 || dz == mask);
        }

        private int NearestUsable(int node, int radius)
        {
            NavGrid grid = _clusters.Grid;
            int x = _m.X(node);
            int z = _m.Z(node);
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int r = 1; r <= radius; r++)
            {
                for (int i = 0; i < NodeRings.Length(r); i++)
                {
                    int n = NodeRings.Node(_m, x, z, r, i);
                    int d = _m.OctileDistance(n, node);
                    if (grid.IsUsable(n) && (d < bestDistance || (d == bestDistance && n < best)))
                    {
                        best = n;
                        bestDistance = d;
                    }
                }

                if (best >= 0)
                {
                    return best;
                }
            }

            return -1;
        }

        // A* over the entrances. Writes the entrance chain (start side first) into _chain and returns its length;
        // −1 when the goal cannot be reached, −2 when the budget ran out.
        private int AbstractSearch(int start, int goal, TribeId tribe, int maxExpansions, ref int expansions)
        {
            _search++;
            _heap.Clear();
            int startBlock = _m.BlockOf(start);
            int goalBlock = _m.BlockOf(goal);
            _clusters.CostsFrom(start, _startCosts, -1);
            _clusters.CostsTo(goal, _goalCosts);
            for (int i = 0; i < NavClusters.EntrancesPerBlock; i++)
            {
                if (_startCosts[i] != int.MaxValue)
                {
                    Relax((startBlock * NavClusters.EntrancesPerBlock) + i, _startCosts[i], -1, goal);
                }
            }

            while (_heap.Count > 0)
            {
                int e = _heap.Pop(out int f);
                if (_closed[e] == _search)
                {
                    continue;
                }

                int h = e == _goalId ? 0 : _m.OctileDistance(_clusters.EntranceNode(e), goal);
                if (f != _g[e] + h)
                {
                    continue;
                }

                _closed[e] = _search;
                if (e == _goalId)
                {
                    int length = 0;
                    for (int n = _parent[_goalId]; n >= 0; n = _parent[n])
                    {
                        length++;
                    }

                    int i = length;
                    for (int n = _parent[_goalId]; n >= 0; n = _parent[n])
                    {
                        _chain[--i] = n;
                    }

                    return length;
                }

                if (++expansions > maxExpansions)
                {
                    return -2;
                }

                int block = e / NavClusters.EntrancesPerBlock;
                int local = e % NavClusters.EntrancesPerBlock;
                if (block == goalBlock && _goalCosts[local] != int.MaxValue)
                {
                    Relax(_goalId, _g[e] + _goalCosts[local], e, goal);
                }

                int partner = _clusters.Partner(e);
                int cross = _local.Slope != null
                    ? _local.Slope.Step(_clusters.EntranceNode(e), _clusters.EntranceNode(partner), false)
                    : NavMetrics.StraightCost;
                Relax(partner, _g[e] + cross + _costs.ExtraCost(tribe, e, partner), e, goal);
                int baseIndex = block * NavClusters.EntrancesPerBlock;
                for (int j = 0; j < NavClusters.EntrancesPerBlock; j++)
                {
                    ushort c = _clusters.IntraCost(block, local, j);
                    if (c != NavClusters.NoRoute && j != local)
                    {
                        Relax(baseIndex + j, _g[e] + c, e, goal);
                    }
                }
            }

            return -1;
        }

        private void Relax(int e, int g, int parent, int goal)
        {
            if (_closed[e] == _search || (_open[e] == _search && _g[e] <= g))
            {
                return;
            }

            _open[e] = _search;
            _g[e] = g;
            _parent[e] = parent;
            int h = e == _goalId ? 0 : _m.OctileDistance(_clusters.EntranceNode(e), goal);
            _heap.Push(g + h, e);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _m
            // not saved, fixed at build: _goalId
            writer.Add(_search);
            // not saved, fixed at build: RefineAheadLegs
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _search = reader.ReadInt();
        }
    }
}
