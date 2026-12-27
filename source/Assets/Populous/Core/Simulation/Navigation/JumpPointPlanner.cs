using System;
using System.Runtime.CompilerServices;
using Populous.Core.Collections;
using Populous.Core.Serialization;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// A* with Jump Point Search on one layer's uniform 8-neighbour grid without corner cutting (plan F7.4, D8): a diagonal
    /// step needs both side nodes, so the routes equal plain A*'s with far fewer heap operations. Costs 10 / 14, octile
    /// heuristic on the wrapped delta, ties by node index; jumps are capped at half the map side so every jump has one
    /// direction on the torus. A blocked start moves to the nearest usable node within 2 nodes; an unusable or unreachable
    /// goal is replaced by the closest reachable node of the start's region (D13, when the planner has the regions). The
    /// planner never knows which medium it works on. One per layer; arrays allocated once, stamps per search.
    /// With <see cref="SlopeCosts"/> the grid is no longer uniform, so the search is plain A* over the 8 neighbours (same
    /// moves, no jumps) with each step's slope cost and the octile heuristic of flat ground; the route keeps only the nodes
    /// where its direction changes, and smoothing only takes shortcuts that are not slower.
    /// </summary>
    public sealed class JumpPointPlanner : IPathPlanner
    {
        /// <summary>Default radius of the closest-reachable search around an unreachable goal.</summary>
        public const int GoalSearchRing = 64;

        private const int StartNudgeNodes = 2;

        private readonly NavGrid _grid;
        private readonly NavRegions _regions;
        private readonly NavMetrics _m;
        private readonly int[] _g;
        private readonly int[] _parent;
        private readonly int[] _openStamp;
        private readonly int[] _closedStamp;
        private readonly int[] _route;
        private readonly IntMinHeap _heap;
        private readonly int _jumpCap;
        private int _search;
        private int _goal;
        private int _start;
        private int _bounds;
        private bool _approach;
        private int _expansions;
        private int _maxExpansions;
        private bool _plain;
        private readonly bool[] _usable;
        private readonly int _mask;
        private readonly int _shift;
        private readonly SlopeCosts _slope;
        private readonly int[] _smoothScratch;
        private readonly StartResolver _starts;

        /// <summary>A planner over <paramref name="grid"/>; <paramref name="regions"/> (optional) answer unreachable goals at once.</summary>
        public JumpPointPlanner(NavGrid grid, NavRegions regions = null, int approachRadiusNodes = 6, byte pathMargin = 1, SlopeCosts slope = null,
            StartResolver starts = null)
        {
            _starts = starts;
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _regions = regions;
            _m = grid.Metrics;
            ApproachRadiusNodes = approachRadiusNodes;
            PathMargin = pathMargin;
            _g = new int[_m.NodeCount];
            _parent = new int[_m.NodeCount];
            _openStamp = new int[_m.NodeCount];
            _closedStamp = new int[_m.NodeCount];
            _route = new int[_m.NodeCount];
            // Plain A* by time pushes far more entries than JPS: size the heap up front so a long search does not grow it.
            _heap = new IntMinHeap(slope != null ? Math.Max(1024, _m.NodeCount / 4) : 1024);
            _jumpCap = (_m.NodesPerSide >> 1) - 1;
            _usable = grid.UsableNodes;
            _mask = _m.NodeMask;
            _shift = _m.NodeShift;
            _slope = slope;
            _smoothScratch = slope != null ? new int[_m.NodeCount + 1] : null;
        }

        /// <summary>Slope costs of the layer, or null (uniform grid, Jump Point Search).</summary>
        public SlopeCosts Slope => _slope;

        /// <summary>Scratch for <see cref="PathSmoother"/> with slope costs (route cost prefix), or null.</summary>
        internal Span<int> SmoothScratch => _smoothScratch;

        /// <summary>The grid searched.</summary>
        public NavGrid Grid => _grid;

        /// <summary>Radius around the goal where an approach query lifts the hull clearance.</summary>
        public int ApproachRadiusNodes { get; }

        /// <summary>Clearance kept by smoothed legs on top of the layer's hull.</summary>
        public byte PathMargin { get; }

        /// <inheritdoc />
        public PlanResult Plan(in PathQuery query, Span<int> waypoints)
        {
            PlanResult raw = PlanRaw(query, out int count);
            if (!raw.HasRoute)
            {
                return raw;
            }

            byte margin = (byte)Math.Min(_grid.MinClearance + PathMargin, 7);
            count = PathSmoother.Smooth(_grid, _start, _route, count, margin, _slope, _smoothScratch);
            count = PrependStart(_route, count, query.StartNode, _start);
            PlanStatus status = raw.Status;
            if (count > waypoints.Length)
            {
                count = waypoints.Length;
                status = PlanStatus.Partial;
            }

            _route.AsSpan(0, count).CopyTo(waypoints);
            return new PlanResult(status, raw.EndNode, raw.Expansions, count, raw.Cost);
        }

        /// <summary>
        /// Plans without smoothing: the jump points of the optimal grid route (start excluded, end included) are left in an
        /// internal buffer read by <see cref="RawWaypoint"/>; <paramref name="count"/> says how many.
        /// </summary>
        public PlanResult PlanRaw(in PathQuery query, out int count)
        {
            count = 0;
            _search++;
            _bounds = query.BoundsCluster;
            _approach = query.Approach;
            _plain = _bounds < 0 && !_approach;
            _expansions = 0;
            _maxExpansions = query.MaxExpansions <= 0 ? int.MaxValue : query.MaxExpansions;
            _goal = query.GoalNode;

            int start = StartOf(query);
            _start = start;
            if (start < 0)
            {
                return new PlanResult(PlanStatus.StartBlocked, -1, 0, 0);
            }

            PlanStatus found = PlanStatus.Found;
            if (!GoalReachable(start, _goal))
            {
                int replaced = _regions != null && _bounds < 0 ? _regions.ClosestReachable(start, _goal, GoalSearchRing) : -1;
                if (replaced < 0)
                {
                    return new PlanResult(PlanStatus.Unreachable, -1, 0, 0);
                }

                _goal = replaced;
                found = PlanStatus.Partial;
            }

            if (start == _goal)
            {
                _route[0] = _goal;
                count = 1;
                return new PlanResult(found, _goal, 0, 1);
            }

            _heap.Clear();
            Open(start, 0, -1);
            while (_heap.Count > 0)
            {
                int node = _heap.Pop(out int f);
                if (_closedStamp[node] == _search || f != _g[node] + _m.OctileDistance(node, _goal))
                {
                    continue;
                }

                _closedStamp[node] = _search;
                if (node == _goal)
                {
                    count = Reconstruct(start);
                    return new PlanResult(found, _goal, _expansions, count, _g[_goal]);
                }

                if (_slope != null)
                {
                    ExpandNeighbours(node);
                }
                else
                {
                    ExpandSuccessors(node);
                }

                if (_expansions > _maxExpansions)
                {
                    return new PlanResult(PlanStatus.BudgetExceeded, -1, _expansions, 0);
                }
            }

            // The regions said reachable but the bounds or the approach rule cut the way.
            return new PlanResult(PlanStatus.Unreachable, -1, _expansions, 0);
        }

        /// <summary>
        /// Resolves a query like <see cref="PlanRaw"/> does before searching: the start (nudged within 2 nodes) and the
        /// goal (replaced by the closest reachable node when the regions say it cannot be reached). False with the
        /// failing status when there is nothing to search; <paramref name="status"/> is Partial for a replaced goal.
        /// </summary>
        public bool Resolve(in PathQuery query, out int start, out int goal, out PlanStatus status)
        {
            _search++;
            _bounds = query.BoundsCluster;
            _approach = query.Approach;
            _plain = _bounds < 0 && !_approach;
            _goal = query.GoalNode;
            goal = query.GoalNode;
            status = PlanStatus.Found;
            start = StartOf(query);
            if (start < 0)
            {
                status = PlanStatus.StartBlocked;
                return false;
            }

            if (!GoalReachable(start, goal))
            {
                int replaced = _regions != null && _bounds < 0 ? _regions.ClosestReachable(start, goal, GoalSearchRing) : -1;
                if (replaced < 0)
                {
                    status = PlanStatus.Unreachable;
                    return false;
                }

                goal = replaced;
                status = PlanStatus.Partial;
            }

            return true;
        }

        /// <summary>Waypoint <paramref name="index"/> of the last <see cref="PlanRaw"/>.</summary>
        public int RawWaypoint(int index) => _route[index];

        /// <summary>
        /// Puts the resolved start in front of a route from an unusable node, so the mover first walks off onto it (the escape
        /// walk) instead of cutting straight to a far waypoint across more unusable ground. Returns the new count.
        /// </summary>
        internal static int PrependStart(int[] route, int count, int queryStart, int start)
        {
            if (start == queryStart || start < 0 || (count > 0 && route[0] == start) || count + 1 > route.Length)
            {
                return count;
            }

            Array.Copy(route, 0, route, 1, count);
            route[0] = start;
            return count + 1;
        }

        private int StartOf(in PathQuery query)
        {
            int start = query.StartNode;
            if (Usable(start))
            {
                return start;
            }

            if (_starts != null && _bounds < 0 && !_approach)
            {
                int goal = query.GoalNode;
                int preferred = _regions == null ? 0 : _grid.IsUsable(goal) ? _regions.RegionOf(goal) : _regions.AttachedRegion(goal);
                int resolved = _starts.Resolve(start, preferred);
                if (resolved >= 0)
                {
                    return resolved;
                }
            }

            int x = _m.X(start);
            int z = _m.Z(start);
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int r = 1; r <= StartNudgeNodes; r++)
            {
                for (int i = 0; i < NodeRings.Length(r); i++)
                {
                    int n = NodeRings.Node(_m, x, z, r, i);
                    int d = _m.OctileDistance(n, start);
                    if (Usable(n) && (d < bestDistance || (d == bestDistance && n < best)))
                    {
                        best = n;
                        bestDistance = d;
                    }
                }
            }

            return best;
        }

        private bool GoalReachable(int start, int goal)
        {
            if (!Usable(goal))
            {
                return false;
            }

            if (_regions == null)
            {
                return true;
            }

            int region = _regions.RegionOf(start);
            if (region == 0)
            {
                // The start is only usable through the approach rule: trust the search.
                return true;
            }

            return _grid.IsUsable(goal) ? _regions.RegionOf(goal) == region : _regions.AttachedRegion(goal) == region;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool Usable(int node)
        {
            if (_plain)
            {
                return _usable[node];
            }

            if (_bounds >= 0 && !InBounds(node))
            {
                return false;
            }

            if (_grid.IsUsable(node))
            {
                return true;
            }

            return _approach && _grid.HasMedium(node) && _m.ChebyshevDistance(node, _goal) <= ApproachRadiusNodes;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool Usable(int x, int z) => Usable((x & _mask) + ((z & _mask) << _shift));

        private bool InBounds(int node)
        {
            int mask = _m.BlocksPerSide - 1;
            int bx = (_m.X(node) >> NavMetrics.BlockSizeShift) - (_bounds & mask);
            int bz = (_m.Z(node) >> NavMetrics.BlockSizeShift) - (_bounds >> _m.BlockShift);
            bx &= mask;
            bz &= mask;
            return (bx <= 1 || bx == mask) && (bz <= 1 || bz == mask);
        }

        private void Open(int node, int g, int parent)
        {
            _openStamp[node] = _search;
            _g[node] = g;
            _parent[node] = parent;
            // Flat octile also on a layer timed by slope: it overestimates downhill (a steep downhill step costs about half),
            // so the search there is weighted A*, not optimal. Deliberate: an admissible h (× 17/32) widens every search for a
            // small gain on downhill stretches only.
            _heap.Push(g + _m.OctileDistance(node, _goal), node);
        }

        // Plain A* step to the 8 neighbours (a diagonal needs both side nodes), each at its slope cost.
        private void ExpandNeighbours(int node)
        {
            int x = _m.X(node);
            int z = _m.Z(node);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dz == 0) || !Usable(x + dx, z + dz))
                    {
                        continue;
                    }

                    bool diagonal = dx != 0 && dz != 0;
                    if (diagonal && (!Usable(x + dx, z) || !Usable(x, z + dz)))
                    {
                        continue;
                    }

                    _expansions++;
                    int next = _m.Wrap(x + dx, z + dz);
                    if (_closedStamp[next] == _search)
                    {
                        continue;
                    }

                    int g = _g[node] + _slope.Step(node, next, diagonal);
                    if (_openStamp[next] != _search || g < _g[next])
                    {
                        Open(next, g, node);
                    }
                }
            }
        }

        private void ExpandSuccessors(int node)
        {
            int x = _m.X(node);
            int z = _m.Z(node);
            int parent = _parent[node];
            if (parent < 0)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if ((dx != 0 || dz != 0) && (dx == 0 || dz == 0 || (Usable(x + dx, z) && Usable(x, z + dz))))
                        {
                            TryJump(node, x, z, dx, dz);
                        }
                    }
                }

                return;
            }

            int pdx = Math.Sign(_m.Delta(_m.X(parent), x));
            int pdz = Math.Sign(_m.Delta(_m.Z(parent), z));
            if (pdx != 0 && pdz != 0)
            {
                bool alongZ = Usable(x, z + pdz);
                bool alongX = Usable(x + pdx, z);
                if (alongZ)
                {
                    TryJump(node, x, z, 0, pdz);
                }

                if (alongX)
                {
                    TryJump(node, x, z, pdx, 0);
                }

                if (alongZ && alongX)
                {
                    TryJump(node, x, z, pdx, pdz);
                }
            }
            else if (pdx != 0)
            {
                bool next = Usable(x + pdx, z);
                bool up = Usable(x, z + 1);
                bool down = Usable(x, z - 1);
                if (next)
                {
                    TryJump(node, x, z, pdx, 0);
                    if (up)
                    {
                        TryJump(node, x, z, pdx, 1);
                    }

                    if (down)
                    {
                        TryJump(node, x, z, pdx, -1);
                    }
                }

                if (up)
                {
                    TryJump(node, x, z, 0, 1);
                }

                if (down)
                {
                    TryJump(node, x, z, 0, -1);
                }
            }
            else
            {
                bool next = Usable(x, z + pdz);
                bool right = Usable(x + 1, z);
                bool left = Usable(x - 1, z);
                if (next)
                {
                    TryJump(node, x, z, 0, pdz);
                    if (right)
                    {
                        TryJump(node, x, z, 1, pdz);
                    }

                    if (left)
                    {
                        TryJump(node, x, z, -1, pdz);
                    }
                }

                if (right)
                {
                    TryJump(node, x, z, 1, 0);
                }

                if (left)
                {
                    TryJump(node, x, z, -1, 0);
                }
            }
        }

        private void TryJump(int from, int x, int z, int dx, int dz)
        {
            int jump = dx != 0 && dz != 0 ? JumpDiagonal(x, z, dx, dz, out int steps) : JumpStraight(x, z, dx, dz, out steps);
            if (jump < 0 || _closedStamp[jump] == _search)
            {
                return;
            }

            int g = _g[from] + (steps * (dx != 0 && dz != 0 ? NavMetrics.DiagonalCost : NavMetrics.StraightCost));
            if (_openStamp[jump] != _search || g < _g[jump])
            {
                Open(jump, g, from);
            }
        }

        // Straight scan; returns the jump point (forced neighbour, goal or cap) or −1.
        private int JumpStraight(int x, int z, int dx, int dz, out int steps)
        {
            steps = 0;
            while (true)
            {
                if (!Usable(x + dx, z + dz))
                {
                    return -1;
                }

                x += dx;
                z += dz;
                steps++;
                if (++_expansions > _maxExpansions)
                {
                    return -1;
                }

                int node = _m.Wrap(x, z);
                if (node == _goal || steps >= _jumpCap)
                {
                    return node;
                }

                bool forced = dx != 0
                    ? (Usable(x, z + 1) && !Usable(x - dx, z + 1)) || (Usable(x, z - 1) && !Usable(x - dx, z - 1))
                    : (Usable(x + 1, z) && !Usable(x + 1, z - dz)) || (Usable(x - 1, z) && !Usable(x - 1, z - dz));
                if (forced)
                {
                    return node;
                }
            }
        }

        // Diagonal scan: each step needs both side nodes; a node from which a straight scan finds a jump point is one.
        private int JumpDiagonal(int x, int z, int dx, int dz, out int steps)
        {
            steps = 0;
            while (true)
            {
                if (!Usable(x + dx, z) || !Usable(x, z + dz) || !Usable(x + dx, z + dz))
                {
                    return -1;
                }

                x += dx;
                z += dz;
                steps++;
                if (++_expansions > _maxExpansions)
                {
                    return -1;
                }

                int node = _m.Wrap(x, z);
                if (node == _goal || steps >= _jumpCap)
                {
                    return node;
                }

                if (JumpStraight(x, z, dx, 0, out _) >= 0 || JumpStraight(x, z, 0, dz, out _) >= 0)
                {
                    return node;
                }

                if (_expansions > _maxExpansions)
                {
                    return -1;
                }
            }
        }

        private int Reconstruct(int start)
        {
            int count = 0;
            for (int n = _goal; n != start; n = _parent[n])
            {
                count++;
            }

            int i = count;
            for (int n = _goal; n != start; n = _parent[n])
            {
                _route[--i] = n;
            }

            return _slope != null ? KeepTurns(start, count) : count;
        }

        // A* routes list every node; keep the goal and the nodes where the step direction changes (like jump points).
        private int KeepTurns(int start, int count)
        {
            int kept = 0;
            int previous = start;
            for (int i = 0; i < count; i++)
            {
                int node = _route[i];
                if (i == count - 1)
                {
                    _route[kept++] = node;
                    break;
                }

                int next = _route[i + 1];
                bool same = _m.Delta(_m.X(previous), _m.X(node)) == _m.Delta(_m.X(node), _m.X(next))
                    && _m.Delta(_m.Z(previous), _m.Z(node)) == _m.Delta(_m.Z(node), _m.Z(next));
                if (!same)
                {
                    _route[kept++] = node;
                }

                previous = node;
            }

            return kept;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _m
            // not saved, fixed at build: _jumpCap
            writer.Add(_search);
            // not saved, fixed at build: _mask
            // not saved, fixed at build: _shift
            // not saved, fixed at build: ApproachRadiusNodes
            // not saved, fixed at build: PathMargin
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _search = reader.ReadInt();
        }
    }
}
