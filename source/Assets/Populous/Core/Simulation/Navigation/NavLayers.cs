using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Every navigation layer of a match in data order, and the region graph across them (plan F7.2 and F7.3). Terrain
    /// changes of a tick are collected as blocks (<see cref="OnTerrainRefreshed(CellRegion, CellBlockSet)"/>) and applied once by
    /// <see cref="RefreshPending"/> (the <c>navigation.refresh</c> system), layer by layer in order (D16).
    /// </summary>
    public sealed class NavLayers : IStateHashable, ITerrainChangeSink, INavLayersView
    {
        private readonly NavLayer[] _layers;
        private readonly BlockRange _pending;
        private readonly BlockRange _changed;
        private readonly BlockRange _candidates;
        private readonly BlockRange _near;

        /// <summary>Builds every layer of <paramref name="rules"/> over <paramref name="map"/>.</summary>
        /// <exception cref="ArgumentNullException">A null argument.</exception>
        public NavLayers(MapGrid map, NavigationRules rules, int walkableHeightStep)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _layers = new NavLayer[rules.Layers.Count];
            for (int i = 0; i < _layers.Length; i++)
            {
                NavLayerDefinition definition = rules.Layers[i];
                INodeClassifier classifier = definition.Medium == NavMedium.Water
                    ? new WaterClassifier(definition.RespectsNoAccess)
                    : (INodeClassifier)new LandClassifier(walkableHeightStep, definition.RespectsNoAccess);
                _layers[i] = new NavLayer(i, definition, new NavGrid(map, classifier, definition.MinClearance), rules);
            }

            Metrics = _layers[0].Grid.Metrics;
            _pending = new BlockRange(Metrics);
            _changed = new BlockRange(Metrics);
            _candidates = new BlockRange(Metrics);
            _near = new BlockRange(Metrics);
            Graph = new RegionGraph(this, rules.ShorePointsPerEdge);
        }

        /// <summary>The data the layers were built from.</summary>
        public NavigationRules Rules { get; }

        /// <summary>Node geometry shared by every layer.</summary>
        public NavMetrics Metrics { get; }

        /// <summary>Regions of every layer and the shores between them.</summary>
        public RegionGraph Graph { get; }

        /// <summary>Number of layers.</summary>
        public int Count => _layers.Length;

        /// <summary>Layer by index (data order).</summary>
        public NavLayer this[int index] => _layers[index];

        /// <summary>Paths marked stale by the last <see cref="RefreshPending"/>.</summary>
        public int StalePathsLastRefresh { get; private set; }

        /// <summary>True when terrain changes wait for <see cref="RefreshPending"/>.</summary>
        public bool HasPending => _pending.Count > 0;

        /// <summary>Blocks waiting for <see cref="RefreshPending"/> (tests).</summary>
        internal int PendingBlocks => _pending.Count;

        /// <summary>Layer by id (resolve once, when definitions are bound).</summary>
        /// <exception cref="ArgumentException">No layer has that id.</exception>
        public NavLayer ById(string id)
        {
            int index = Rules.IndexOf(id);
            if (index < 0)
            {
                throw new ArgumentException("no navigation layer \"" + id + "\"", nameof(id));
            }

            return _layers[index];
        }

        /// <summary>Adds every block of <paramref name="cells"/> (grown by one node) to the next refresh.</summary>
        public void OnTerrainRefreshed(CellRegion cells) => _pending.Add(cells, 1);

        /// <summary>
        /// Adds the blocks of <paramref name="cells"/> (grown by one node) that are <paramref name="changedBlocks"/> or next to
        /// one: the only blocks a refresh can change (a changed point reaches at most a few cells), so changes far apart no
        /// longer refresh all the land between them (plan F18.1 P3). Null <paramref name="changedBlocks"/>: every block. Relies
        /// on <see cref="TerrainAnalysis"/> changing derived data only within 2 × its refresh margin + 1 cells of a marked
        /// point (pit fills are marked too), less than one block.
        /// </summary>
        public void OnTerrainRefreshed(CellRegion cells, CellBlockSet changedBlocks)
        {
            if (changedBlocks == null)
            {
                OnTerrainRefreshed(cells);
                return;
            }

            if (changedBlocks.BlocksPerSide != Metrics.BlocksPerSide)
            {
                throw new ArgumentException("the blocks belong to another map", nameof(changedBlocks));
            }

            _near.Clear();
            for (int i = 0; i < changedBlocks.Count; i++)
            {
                _near.AddWithNeighbours(changedBlocks[i]);
            }

            _candidates.Clear();
            _candidates.Add(cells, 1);
            for (int block = _candidates.Next(-1); block >= 0; block = _candidates.Next(block))
            {
                if (_near.Contains(block))
                {
                    _pending.Add(block);
                }
            }
        }

        /// <summary>
        /// Applies the collected terrain changes: per layer in order, grid, regions, clusters, stale paths and (when the regions
        /// changed) the failed cache; then the region graph when any
        /// layer's regions changed. Returns true when anything changed.
        /// </summary>
        public bool RefreshPending() => RefreshPending(null);

        /// <summary><see cref="RefreshPending()"/>, timing its steps with <paramref name="probe"/> when given (plan F18.1 P3).</summary>
        public bool RefreshPending(Diagnostics.ISimProbe probe)
        {
            if (_pending.Count == 0)
            {
                return false;
            }

            bool any = false;
            bool regionsChanged = false;
            StalePathsLastRefresh = 0;
            for (int i = 0; i < _layers.Length; i++)
            {
                _changed.Clear();
                NavLayer layer = _layers[i];
                probe?.Enter(Diagnostics.ProbeSections.NavGrid);
                bool grid = layer.Grid.Refresh(_pending, _changed);
                probe?.Exit(Diagnostics.ProbeSections.NavGrid);
                probe?.Enter(Diagnostics.ProbeSections.NavSlope);
                bool heights = layer.Slope != null && layer.Slope.Refresh(_pending, _changed);
                probe?.Exit(Diagnostics.ProbeSections.NavSlope);
                if (grid || heights)
                {
                    any = true;
                    Graph.MarkChanged(_changed);
                    bool regions = layer.Regions.Refresh(_changed, probe);
                    probe?.Enter(Diagnostics.ProbeSections.NavClusters);
                    layer.Clusters.Refresh(_changed);
                    probe?.Exit(Diagnostics.ProbeSections.NavClusters);
                    probe?.Enter(Diagnostics.ProbeSections.NavStale);
                    StalePathsLastRefresh += layer.Store.MarkStale(_changed);
                    probe?.Exit(Diagnostics.ProbeSections.NavStale);
                    if (regions)
                    {
                        layer.Failed.Clear();
                        regionsChanged = true;
                    }
                }
            }

            _pending.Clear();
            if (regionsChanged)
            {
                probe?.Enter(Diagnostics.ProbeSections.NavGraph);
                Graph.RebuildChanged();
                probe?.Exit(Diagnostics.ProbeSections.NavGraph);
            }

            return any;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_layers.Length);
            for (int i = 0; i < _layers.Length; i++)
            {
                _layers[i].AppendTo(ref hasher);
            }

            Graph.AppendTo(ref hasher);
        }

        /// <summary>Writes the navigation (plan F17.3, Q5 a: saved as it is, not rebuilt): every layer, the block ranges waiting and the region graph.</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_layers.Length);
            for (int i = 0; i < _layers.Length; i++)
            {
                _layers[i].WriteState(writer);
            }

            _pending.WriteState(writer);
            _changed.WriteState(writer);
            _candidates.WriteState(writer);
            _near.WriteState(writer);
            Graph.WriteState(writer);
            writer.Add(StalePathsLastRefresh);
        }

        /// <summary>Overwrites the navigation with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_layers.Length);
            for (int i = 0; i < _layers.Length; i++)
            {
                _layers[i].ReadState(reader);
            }

            _pending.ReadState(reader);
            _changed.ReadState(reader);
            _candidates.ReadState(reader);
            _near.ReadState(reader);
            Graph.ReadState(reader);
            StalePathsLastRefresh = reader.ReadInt();
        }
    }
}
