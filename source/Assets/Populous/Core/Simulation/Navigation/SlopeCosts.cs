using System;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Route cost of slopes on one layer (<see cref="NavSlopeCost"/>): the time a walker needs for a step with the slope step
    /// rule, in the planner's cost units (a flat straight step costs <see cref="NavMetrics.StraightCost"/>). Uphill costs
    /// more, downhill less, so the planner, the portal graph and the smoothing pick the fastest way, not the shortest.
    /// Keeps the ground height at every node centre, refreshed per block with the terrain. 0 B per call.
    /// </summary>
    public sealed class SlopeCosts
    {
        private const int DiagonalUnits = 362;

        private readonly MapGrid _map;
        private readonly NavMetrics _m;
        private readonly NavSlopeCost _rules;
        private readonly int[] _height;

        /// <summary>Costs of <paramref name="rules"/> over <paramref name="map"/>, heights read at once.</summary>
        public SlopeCosts(MapGrid map, in NavMetrics metrics, NavSlopeCost rules)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _m = metrics;
            _height = new int[_m.NodeCount];
            var sampler = new TerrainSampler(map);
            for (int node = 0; node < _height.Length; node++)
            {
                _height[node] = sampler.HeightAt(_m.CenterOf(node));
            }
        }

        /// <summary>The data.</summary>
        public NavSlopeCost Rules => _rules;

        /// <summary>Ground height at the centre of <paramref name="node"/>.</summary>
        public int HeightOf(int node) => _height[node];

        /// <summary>Cost of the step between neighbours <paramref name="from"/> and <paramref name="to"/> (straight or diagonal).</summary>
        public int Step(int from, int to, bool diagonal)
        {
            int units = diagonal ? DiagonalUnits : NavMetrics.UnitsPerNode;
            return Scale(diagonal ? NavMetrics.DiagonalCost : NavMetrics.StraightCost, _height[from] - _height[to], units);
        }

        /// <summary>
        /// Cost of the straight line between two node centres, sampled once per node crossed (the shorter way round): the
        /// same measure as the steps of a grid route, so a shortcut can be compared with the route it replaces.
        /// </summary>
        public int Line(int fromNode, int toNode)
        {
            int dx = _m.Delta(_m.X(fromNode), _m.X(toNode));
            int dz = _m.Delta(_m.Z(fromNode), _m.Z(toNode));
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dz));
            if (steps == 0)
            {
                return 0;
            }

            int total = _m.OctileDistance(fromNode, toNode);
            long lengthUnits = (long)Core.Mathematics.IntMath.Sqrt((ulong)(((long)dx * dx) + ((long)dz * dz)) * NavMetrics.UnitsPerNode * NavMetrics.UnitsPerNode);
            int units = (int)Math.Max(1, lengthUnits / steps);
            int x0 = _m.X(fromNode);
            int z0 = _m.Z(fromNode);
            int previous = _height[fromNode];
            int cost = 0;
            int spent = 0;
            for (int i = 1; i <= steps; i++)
            {
                // Node nearest to the point i/steps along the line.
                int x = x0 + RoundDiv(dx * i, steps);
                int z = z0 + RoundDiv(dz * i, steps);
                int height = _height[_m.Wrap(x, z)];
                int share = (int)((long)total * i / steps) - spent;
                spent += share;
                cost += Scale(share, previous - height, units);
                previous = height;
            }

            return cost;
        }

        /// <summary>
        /// Re-reads the heights of every node of <paramref name="blocks"/>; adds to <paramref name="changed"/> each block whose
        /// heights changed. True when any did.
        /// </summary>
        public bool Refresh(BlockRange blocks, BlockRange changed)
        {
            if (blocks == null)
            {
                throw new ArgumentNullException(nameof(blocks));
            }

            var sampler = new TerrainSampler(_map);
            bool any = false;
            for (int block = blocks.Next(-1); block >= 0; block = blocks.Next(block))
            {
                int origin = _m.BlockOrigin(block);
                int x0 = _m.X(origin);
                int z0 = _m.Z(origin);
                bool blockChanged = false;
                for (int z = 0; z < NavMetrics.BlockSize; z++)
                {
                    for (int x = 0; x < NavMetrics.BlockSize; x++)
                    {
                        int node = _m.Wrap(x0 + x, z0 + z);
                        int height = sampler.HeightAt(_m.CenterOf(node));
                        if (height != _height[node])
                        {
                            _height[node] = height;
                            blockChanged = true;
                        }
                    }
                }

                if (blockChanged)
                {
                    changed?.Add(block);
                    any = true;
                }
            }

            return any;
        }

        // base × (Divisor + 1) / (Divisor ± m), m = clamp(|drop over LookAhead units|, 1, MaxDrop); at most base × MaxFactor.
        private int Scale(int baseCost, int drop, int units)
        {
            int d = (int)((long)drop * _rules.LookAhead / units);
            int m = Math.Abs(d);
            m = m < 1 ? 1 : m > _rules.MaxDrop ? _rules.MaxDrop : m;
            int divisor = _rules.Divisor;
            int speed = d >= 0 ? divisor + m : divisor - m;
            int cap = baseCost * _rules.MaxFactor;
            if (speed <= 0)
            {
                return cap;
            }

            int cost = ((baseCost * (divisor + 1)) + (speed >> 1)) / speed;
            return cost > cap ? cap : cost;
        }

        private static int RoundDiv(int a, int b) => a >= 0 ? (a + (b >> 1)) / b : -((-a + (b >> 1)) / b);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _m
            writer.AddArray(_height);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_height.AsSpan());
        }
    }
}
