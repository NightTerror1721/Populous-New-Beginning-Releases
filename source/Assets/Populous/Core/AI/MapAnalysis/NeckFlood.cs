using System;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Navigation;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// Whether sinking a neck of land would part two places (earthquakes thrown at empty land, three in a row: they were cuts
    /// of mountain passes, or of one way of two, that no spell could make). A neck can be cut when the sea is on both sides of
    /// it and no other land joins the places. Scratch only, no state.
    /// </summary>
    internal sealed class NeckFlood
    {
        private static readonly int[] StepX = { 1, -1, 0, 0 };
        private static readonly int[] StepZ = { 0, 0, 1, -1 };

        private int[] _queue = Array.Empty<int>();
        private bool[] _seen = Array.Empty<bool>();

        /// <summary>True when <paramref name="from"/> and <paramref name="to"/> are parted once the land within <paramref name="cells"/> of <paramref name="neck"/> is sea.</summary>
        public bool Parts(IWorldView view, WorldCoord neck, int cells, WorldCoord from, WorldCoord to)
        {
            NavGrid land = MapFacts.LandLayer(view)?.Grid;
            if (land == null || !IsBetweenSeas(land, view.Map.Metrics, neck, cells))
            {
                return false;
            }

            MapMetrics metrics = view.Map.Metrics;
            if (_queue.Length != metrics.CellCount)
            {
                _queue = new int[metrics.CellCount];
                _seen = new bool[metrics.CellCount];
            }

            Array.Clear(_seen, 0, _seen.Length);
            for (int dz = -cells; dz <= cells; dz++)
            {
                for (int dx = -cells; dx <= cells; dx++)
                {
                    if ((dx * dx) + (dz * dz) <= cells * cells)
                    {
                        CellCoord at = metrics.CellOf(neck);
                        _seen[metrics.CellIndex(metrics.WrapCell(at.X + dx, at.Z + dz))] = true;
                    }
                }
            }

            int goal = metrics.CellIndex(metrics.CellOf(to));
            int head = 0;
            int tail = 0;
            _queue[tail++] = metrics.CellIndex(metrics.CellOf(from));
            _seen[_queue[0]] = true;
            while (head < tail)
            {
                int cell = _queue[head++];
                if (cell == goal)
                {
                    return false;
                }

                CellCoord at = metrics.CellAt(cell);
                for (int i = 0; i < StepX.Length; i++)
                {
                    CellCoord next = metrics.WrapCell(at.X + StepX[i], at.Z + StepZ[i]);
                    int index = metrics.CellIndex(next);
                    if (!_seen[index] && (index == goal || PassageWidth.IsOpen(land, land.Metrics.NodeOf(metrics.CellCenter(next)))))
                    {
                        _seen[index] = true;
                        _queue[tail++] = index;
                    }
                }
            }

            return true;
        }

        // Going round the neck, the sea is met twice (two shores) and not once (a bay) or never (a mountain pass).
        private static bool IsBetweenSeas(NavGrid land, MapMetrics metrics, WorldCoord neck, int cells)
        {
            CellCoord centre = metrics.CellOf(neck);
            int seas = 0;
            bool before = IsSea(land, metrics, metrics.WrapCell(centre.X - cells, centre.Z - cells + 1)); // the last of the walk
            int x = -cells;
            int z = -cells;
            for (int i = 0; i < 8 * cells; i++)
            {
                bool sea = IsSea(land, metrics, metrics.WrapCell(centre.X + x, centre.Z + z));
                if (sea && !before)
                {
                    seas++;
                }

                before = sea;
                int side = i / (2 * cells);
                x += side == 0 ? 1 : side == 2 ? -1 : 0;
                z += side == 1 ? 1 : side == 3 ? -1 : 0;
            }

            return seas >= 2;
        }

        private static bool IsSea(NavGrid land, MapMetrics metrics, CellCoord cell) =>
            (land.FlagsOf(land.Metrics.NodeOf(metrics.CellCenter(cell))) & NavNodeFlags.Land) == 0;
    }
}
