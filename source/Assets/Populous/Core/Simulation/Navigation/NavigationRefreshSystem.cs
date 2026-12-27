using System;
using Populous.Core.Serialization;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Once per tick, after the terrain refresh: applies the tick's terrain changes to every navigation layer at once
    /// (plan F7, D16). F7.6 adds stale paths, retries and movers that lost their medium.
    /// </summary>
    public sealed class NavigationRefreshSystem : ISimSystem, ISavedState
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "navigation.refresh";

        private readonly NavLayers _layers;
        private readonly Buildings.FootprintMap _footprints;

        /// <summary>A refresh system for <paramref name="layers"/>; <paramref name="footprints"/> (may be null) adds the cells buildings stamped or cleared (plan F9.4).</summary>
        public NavigationRefreshSystem(NavLayers layers, Buildings.FootprintMap footprints = null)
        {
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            _footprints = footprints;
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <summary>Ticks in which a layer changed (tests, stats).</summary>
        public int RefreshCount { get; private set; }

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if (_footprints != null && _footprints.TryTakeDirty(out Terrain.CellRegion stamped))
            {
                _layers.OnTerrainRefreshed(stamped);
            }

            if (_layers.RefreshPending(context.World.Probe))
            {
                RefreshCount++;
            }
        }

        /// <summary>Saves the refresh counter (plan F17.3).</summary>
        void ISavedState.WriteState(StateWriter writer) => writer.Add(RefreshCount);

        /// <summary>Restores what the save wrote.</summary>
        void ISavedState.ReadState(StateReader reader) => RefreshCount = reader.ReadInt();
    }
}
