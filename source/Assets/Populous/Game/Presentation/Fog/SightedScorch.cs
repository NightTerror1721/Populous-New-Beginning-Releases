using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Fog
{
    /// <summary>
    /// The destroyed land (scorch, lava) as the viewer last saw it (plan F13.12 PR C): a point whose cell is out of sight keeps
    /// the picture it had. Kept by the view alone: after a load or a change of viewer it starts from the live land.
    /// </summary>
    public sealed class SightedScorch : IScorchedLandView
    {
        private readonly IScorchedLandView _live;
        private readonly MapMetrics _metrics;
        private readonly short[] _overlay;
        private TribeId _viewer;
        private bool _wasActive;
        private int _liveVersion = int.MinValue;
        private int _sightVersion = int.MinValue;
        private bool _fresh = true;

        /// <summary>A view of <paramref name="live"/> on a map of <paramref name="metrics"/>.</summary>
        public SightedScorch(IScorchedLandView live, MapMetrics metrics)
        {
            _live = live ?? throw new ArgumentNullException(nameof(live));
            _metrics = metrics;
            _overlay = new short[metrics.CellCount];
        }

        /// <inheritdoc />
        public ScorchRules Rules => _live.Rules;

        /// <inheritdoc />
        public int RegionCount => _live.RegionCount;

        /// <inheritdoc />
        public int Version { get; private set; }

        /// <summary>Takes the live state of the points in sight (of all without the grey fog).</summary>
        public void Sync(ViewerSight sight)
        {
            bool active = sight != null && sight.Active;
            TribeId viewer = active ? sight.Viewer : TribeId.Neutral;
            int sightVersion = active ? sight.Version : -1;
            bool all = _fresh || !active || viewer != _viewer || !_wasActive;
            if (!_fresh && viewer == _viewer && active == _wasActive && _liveVersion == _live.Version && _sightVersion == sightVersion)
            {
                return;
            }

            _fresh = false;
            _viewer = viewer;
            _wasActive = active;
            _liveVersion = _live.Version;
            _sightVersion = sightVersion;
            bool changed = false;
            for (int i = 0; i < _overlay.Length; i++)
            {
                short now = (short)_live.OverlayAt(i);
                if (_overlay[i] != now && (all || sight.Memory.IsShown(viewer, i)))
                {
                    _overlay[i] = now;
                    changed = true;
                }
            }

            if (changed)
            {
                Version++;
            }
        }

        /// <inheritdoc />
        public byte ValueAt(CellCoord cell) => (byte)Math.Max(0, _overlay[_metrics.CellIndex(cell)] - 1);

        /// <inheritdoc />
        public bool IsDestroyedLand(CellCoord cell) => _overlay[_metrics.CellIndex(cell)] != 0;

        /// <inheritdoc />
        public int CodeAt(int x, int z, int slope)
        {
            int overlay = _overlay[(x & _metrics.CellMask) + ((z & _metrics.CellMask) << _metrics.CellShift)];
            return overlay != 0 ? overlay - 1 : slope;
        }

        /// <inheritdoc />
        public int OverlayAt(int index) => _overlay[index];
    }
}
