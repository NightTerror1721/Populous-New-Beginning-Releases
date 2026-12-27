using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using Populous.Simulation.Visibility;

namespace Populous.Presentation.Fog
{
    /// <summary>
    /// The land as the viewer knows it (plan F13.12 PR C): a copy of the match's map whose points out of the viewer's sight
    /// keep the heights it remembers. The terrain, its light, sea mask, picker, scanner and globe are drawn from it when the
    /// line-of-sight rule is on; where the viewer sees, it is the live land. <see cref="Sync"/> moves the changed points and
    /// analyses the cells around them, as the simulation does for its own map. No allocation while running.
    /// </summary>
    public sealed class ViewGrid
    {
        private readonly MapGrid _live;
        private readonly TerrainAnalysis _analysis;
        private readonly ChangedAreaSet _areas;
        private readonly List<CellRegion> _changed = new List<CellRegion>(ChangedAreaSet.MaxAreas);
        private readonly ushort[] _target; // the height last given to each point (the analysis may raise a pit over it)
        private bool _landChanged = true;
        private int _version = int.MinValue;
        private TribeId _viewer;
        private bool _wasActive;

        /// <summary>A copy of <paramref name="live"/>, equal to it until the first <see cref="Sync"/>.</summary>
        public ViewGrid(MapGrid live)
        {
            _live = live ?? throw new ArgumentNullException(nameof(live));
            Grid = new MapGrid(live.Metrics);
            Grid.Heights.Load(live.Heights.Values);
            live.Cells.AsReadOnlySpan().CopyTo(Grid.Cells.AsSpan());
            _target = live.Heights.Values.ToArray();
            _analysis = new TerrainAnalysis(Grid);
            _areas = new ChangedAreaSet(live.Metrics);
        }

        /// <summary>The land to draw.</summary>
        public MapGrid Grid { get; }

        /// <summary>The live land changed (a terrain event): the next <see cref="Sync"/> compares it again.</summary>
        public void LandChanged() => _landChanged = true;

        /// <summary>
        /// Brings the copy up to date with what <paramref name="sight"/>'s viewer sees and remembers; the regions of cells to
        /// draw again (empty when nothing moved; the list is reused by the next call).
        /// </summary>
        public IReadOnlyList<CellRegion> Sync(ViewerSight sight)
        {
            _changed.Clear();
            bool active = sight != null && sight.Active;
            int version = active ? sight.Version : -1;
            TribeId viewer = active ? sight.Viewer : TribeId.Neutral;
            if (!_landChanged && version == _version && viewer == _viewer && active == _wasActive)
            {
                return _changed;
            }

            _landChanged = false;
            _version = version;
            _viewer = viewer;
            _wasActive = active;
            ReadOnlySpan<ushort> live = _live.Heights.Values;
            ReadOnlySpan<ushort> known = active ? sight.Memory.Heights(viewer) : live;
            int mask = _live.Metrics.CellMask;
            int shift = _live.Metrics.CellShift;
            for (int i = 0; i < live.Length; i++)
            {
                int height = live[i];
                if (known[i] != height && !Seen(sight.Memory, viewer, i & mask, i >> shift, mask, shift))
                {
                    height = known[i];
                }

                if (_target[i] != height)
                {
                    _target[i] = (ushort)height;
                    Grid.Heights.Set(i & mask, i >> shift, height);
                }
            }

            if (!Grid.Heights.TryTakeChanges(out _))
            {
                return _changed;
            }

            Grid.Heights.TakeChangedAreas(_areas);
            for (int i = 0; i < _areas.Count; i++)
            {
                _changed.Add(_analysis.Refresh(_areas[i]));
            }

            return _changed;
        }

        // A point is live while any of its four cells is shown (the cell's whole ground is then drawn as it is).
        private static bool Seen(ITribeMemoryView memory, TribeId viewer, int x, int z, int mask, int shift)
        {
            int left = (x - 1) & mask;
            int row = z << shift;
            int below = ((z - 1) & mask) << shift;
            return memory.IsShown(viewer, row + x) || memory.IsShown(viewer, row + left) || memory.IsShown(viewer, below + x)
                || memory.IsShown(viewer, below + left);
        }
    }
}
