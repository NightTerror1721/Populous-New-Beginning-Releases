using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Data.Definitions;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// One navigation layer (plan F7, D2): the same navigation code over one medium and hull clearance, with its grid,
    /// its connected regions and its planner (the hierarchy and the path store come in F7.5 and F7.6).
    /// </summary>
    public sealed class NavLayer : IStateHashable
    {
        internal NavLayer(int index, NavLayerDefinition definition, NavGrid grid, NavigationRules rules)
        {
            Index = index;
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Regions = new NavRegions(grid);
            Slope = definition.SlopeCost != null ? new SlopeCosts(grid.Map, grid.Metrics, definition.SlopeCost) : null;
            Starts = new StartResolver(grid, Regions, definition.Medium != NavMedium.Water);
            LocalPlanner = new JumpPointPlanner(grid, Regions, rules.ApproachRadiusNodes, (byte)rules.PathMargin, Slope, Starts);
            Clusters = new NavClusters(grid, Slope);
            Planner = new HierarchicalPlanner(Clusters, LocalPlanner, NoRouteCost.Instance, rules.RefineAheadLegs);
            Store = new PathStore(grid.Metrics, rules.MaxWaypoints);
            Failed = new FailedPathCache(grid.Metrics, rules.FailedCacheEntries);
        }

        /// <summary>Order in the data (ties, hashing).</summary>
        public int Index { get; }

        /// <summary>The layer's data.</summary>
        public NavLayerDefinition Definition { get; }

        /// <summary>Usable nodes and clearance.</summary>
        public NavGrid Grid { get; }

        /// <summary>Route cost of slopes (null: shortest routes, Jump Point Search).</summary>
        public SlopeCosts Slope { get; }

        /// <summary>Connected regions.</summary>
        public NavRegions Regions { get; }

        /// <summary>Where routes from an unusable node start (the escape walk off it, navigation stalls C2/C4).</summary>
        public StartResolver Starts { get; }

        /// <summary>Grid search on this layer (JPS, also used for the hierarchy's legs).</summary>
        public JumpPointPlanner LocalPlanner { get; }

        /// <summary>Portals and intra-cluster costs (F7.5).</summary>
        public NavClusters Clusters { get; }

        /// <summary>The planner every request uses: hierarchical, plain JPS when near (F7.5).</summary>
        public HierarchicalPlanner Planner { get; }

        /// <summary>Shared paths of this layer (F7.6).</summary>
        public PathStore Store { get; }

        /// <summary>Failed requests remembered for a while (F7.6).</summary>
        public FailedPathCache Failed { get; }

        /// <summary>The usable node nearest <paramref name="node"/> (octile, then index) within <paramref name="maxRing"/> nodes, or −1.</summary>
        public int NearestUsable(int node, int maxRing)
        {
            NavMetrics m = Grid.Metrics;
            int x = m.X(node);
            int z = m.Z(node);
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int r = 0; r <= maxRing; r++)
            {
                if (best >= 0 && NavMetrics.StraightCost * r > bestDistance)
                {
                    break;
                }

                for (int i = 0; i < NodeRings.Length(r); i++)
                {
                    int n = NodeRings.Node(m, x, z, r, i);
                    int d = m.OctileDistance(n, node);
                    if (Grid.IsUsable(n) && (d < bestDistance || (d == bestDistance && n < best)))
                    {
                        best = n;
                        bestDistance = d;
                    }
                }
            }

            return best;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Index);
            Grid.AppendTo(ref hasher);
            Regions.AppendTo(ref hasher);
            Clusters.AppendTo(ref hasher);
            Store.AppendTo(ref hasher);
            Failed.AppendTo(ref hasher);
        }

        /// <summary>Writes the layer (plan F17.3): grid, slope cache, regions, planners' counters, clusters, paths and failed queries.</summary>
        internal void WriteState(StateWriter writer)
        {
            Grid.WriteState(writer);
            Slope?.WriteState(writer);
            Regions.WriteState(writer);
            LocalPlanner.WriteState(writer);
            Clusters.WriteState(writer);
            Planner.WriteState(writer);
            Store.WriteState(writer);
            Failed.WriteState(writer);
        }

        /// <summary>Overwrites the layer with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Grid.ReadState(reader);
            Slope?.ReadState(reader);
            Regions.ReadState(reader);
            LocalPlanner.ReadState(reader);
            Clusters.ReadState(reader);
            Planner.ReadState(reader);
            Store.ReadState(reader);
            Failed.ReadState(reader);
        }
    }
}
