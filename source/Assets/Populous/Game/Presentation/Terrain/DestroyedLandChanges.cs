using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Which points of the land texture the destroyed land changed (scorch, lava). The original keeps a destroyed-land point's
    /// value in the cell byte the texture generator reads as the slope row, so scorched ground takes the world's dark rows and
    /// lava its red ones; we draw it the same way (<see cref="TerrainTextureGenerator.CodeAt"/>) and regenerate only the 16 ×
    /// 16-point blocks whose overlay (<see cref="ScorchedLand.OverlayAt"/>) moved since the last call. Diffed only when
    /// <see cref="ScorchedLand.Version"/> moves. 0 B per call after construction.
    /// </summary>
    public sealed class DestroyedLandChanges
    {
        /// <summary>Points per block side (log2).</summary>
        public const int BlockShift = 4;

        private readonly MapMetrics _metrics;
        private readonly short[] _overlay;
        private readonly List<CellRegion> _changed;
        private readonly bool[] _dirty;
        private readonly int _blocksPerSide;
        private IScorchedLandView _land;
        private int _version = -1;

        /// <summary>Changes over a map of <paramref name="metrics"/>.</summary>
        public DestroyedLandChanges(MapMetrics metrics)
        {
            _metrics = metrics;
            _overlay = new short[metrics.CellCount];
            _blocksPerSide = (metrics.CellsPerSide + (1 << BlockShift) - 1) >> BlockShift;
            _dirty = new bool[_blocksPerSide * _blocksPerSide];
            _changed = new List<CellRegion>(_dirty.Length);
        }

        /// <summary>
        /// The blocks of points whose overlay changed since the last call (a new or removed <paramref name="land"/> counts):
        /// empty when nothing moved. The list is reused by the next call.
        /// </summary>
        public IReadOnlyList<CellRegion> Collect(IScorchedLandView land)
        {
            _changed.Clear();
            int version = land?.Version ?? -1;
            if (ReferenceEquals(land, _land) && version == _version)
            {
                return _changed;
            }

            _land = land;
            _version = version;
            int side = _metrics.CellsPerSide;
            bool any = false;
            for (int z = 0; z < side; z++)
            {
                int row = z * side;
                for (int x = 0; x < side; x++)
                {
                    int now = land?.OverlayAt(row + x) ?? 0;
                    if (_overlay[row + x] == now)
                    {
                        continue;
                    }

                    _overlay[row + x] = (short)now;
                    _dirty[(x >> BlockShift) + ((z >> BlockShift) * _blocksPerSide)] = true;
                    any = true;
                }
            }

            if (!any)
            {
                return _changed;
            }

            int block = 1 << BlockShift;
            for (int i = 0; i < _dirty.Length; i++)
            {
                if (!_dirty[i])
                {
                    continue;
                }

                _dirty[i] = false;
                int bx = (i % _blocksPerSide) << BlockShift;
                int bz = (i / _blocksPerSide) << BlockShift;
                _changed.Add(new CellRegion(new CellCoord(bx, bz), System.Math.Min(block, side - bx), System.Math.Min(block, side - bz), _metrics));
            }

            return _changed;
        }
    }
}
