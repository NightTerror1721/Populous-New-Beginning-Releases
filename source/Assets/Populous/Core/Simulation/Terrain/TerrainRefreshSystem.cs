using System;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Once per tick: takes the height changes made during the tick (spells, commands) as separate areas (plan F18.1 P8: far
    /// changes no longer refresh the land between them, as the original's queue of changed squares), refreshes the derived
    /// cell data around each, then tells the sink of each refreshed region and reports each as a
    /// <see cref="SimEventKinds.TerrainChanged"/> event, in area order. Runs last, so many changes in one tick cost one refresh.
    /// </summary>
    public sealed class TerrainRefreshSystem : ISimSystem, ISavedState
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "terrain.refresh";

        private readonly MapGrid _map;
        private readonly TerrainAnalysis _analysis;
        private readonly ITerrainChangeSink _sink;
        private readonly CellBlockSet _changedBlocks;
        private readonly ChangedAreaSet _areas;
        private readonly CellRegion[] _refreshed = new CellRegion[ChangedAreaSet.MaxAreas];

        /// <summary>
        /// A refresh system for <paramref name="map"/> (owns its <see cref="TerrainAnalysis"/>); <paramref name="sink"/>, if any,
        /// is told of every refreshed region (navigation, plan F7.2).
        /// </summary>
        public TerrainRefreshSystem(MapGrid map, ITerrainChangeSink sink = null)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _analysis = new TerrainAnalysis(map);
            _sink = sink;
            _changedBlocks = new CellBlockSet(map.Metrics);
            _areas = new ChangedAreaSet(map.Metrics);
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <summary>Ticks in which something was refreshed (tests, stats).</summary>
        public int RefreshCount { get; private set; }

        /// <summary>The region holding every cell refreshed by the last refresh (valid when <see cref="RefreshCount"/> &gt; 0).</summary>
        public CellRegion LastRefreshed { get; private set; }

        /// <summary>Separate regions refreshed by the last refresh.</summary>
        public int LastRefreshedAreas { get; private set; }

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if (!_map.Heights.TryTakeChanges(out _))
            {
                return;
            }

            // Areas further apart than ChangedAreaSet.MergeCells never read what another's refresh writes: any order gives
            // the same cells.
            _map.Heights.TakeChangedAreas(_areas);
            MapMetrics metrics = _map.Metrics;
            int count = _areas.Count;
            for (int i = 0; i < count; i++)
            {
                _refreshed[i] = _analysis.Refresh(_areas[i]);
                LastRefreshed = i == 0 ? _refreshed[0] : LastRefreshed.Union(_refreshed[i], metrics);
            }

            _map.Heights.TakeChangedBlocks(_changedBlocks);
            RefreshCount++;
            LastRefreshedAreas = count;
            for (int i = 0; i < count; i++)
            {
                _sink?.OnTerrainRefreshed(_refreshed[i], _changedBlocks);
                context.Events.Emit(TerrainChangedEvent.Create(context.Tick, _refreshed[i]));
            }
        }

        /// <summary>Saves the refresh counters (plan F17.3); the block and area sets are filled anew each tick.</summary>
        void ISavedState.WriteState(StateWriter writer)
        {
            writer.Add(RefreshCount);
            writer.Add(LastRefreshed);
            writer.Add(LastRefreshedAreas);
        }

        /// <summary>Restores what the save wrote.</summary>
        void ISavedState.ReadState(StateReader reader)
        {
            RefreshCount = reader.ReadInt();
            LastRefreshed = reader.ReadCellRegion(_map.Metrics);
            LastRefreshedAreas = reader.ReadInt();
        }
    }
}
