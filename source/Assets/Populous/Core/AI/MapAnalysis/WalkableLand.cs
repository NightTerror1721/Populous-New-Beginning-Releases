using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Navigation;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// Snaps a cell or point the AI sends units to onto walkable land (rally points, patrol ends and guard posts in the sea had
    /// units re-ordered there for ever, clicking at the same spot). Walkable = open on the land layer
    /// (<see cref="PassageWidth.IsOpen"/>: land, not steep, accessible).
    /// </summary>
    public static class WalkableLand
    {
        /// <summary>True when <paramref name="cell"/> is walkable land (true when there is no land layer yet).</summary>
        public static bool IsWalkable(IWorldView view, CellCoord cell)
        {
            NavGrid land = MapFacts.LandLayer(view)?.Grid;
            return land == null || PassageWidth.IsOpen(land, land.Metrics.NodeOf(view.Map.Metrics.CellCenter(cell)));
        }

        /// <summary>
        /// <paramref name="cell"/> when walkable, else the nearest walkable cell within <paramref name="cells"/> (ring by ring);
        /// false (and <paramref name="cell"/>) when there is none.
        /// </summary>
        public static bool TrySnap(IWorldView view, CellCoord cell, int cells, out CellCoord snapped)
        {
            NavGrid land = MapFacts.LandLayer(view)?.Grid;
            snapped = cell;
            if (land == null)
            {
                return true;
            }

            MapMetrics metrics = view.Map.Metrics;
            NavMetrics nav = land.Metrics;
            for (int ring = 0; ring <= cells; ring++)
            {
                int best = int.MaxValue;
                for (int dz = -ring; dz <= ring; dz++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != ring)
                        {
                            continue;
                        }

                        CellCoord at = metrics.WrapCell(cell.X + dx, cell.Z + dz);
                        int distance = (dx * dx) + (dz * dz);
                        if (distance < best && PassageWidth.IsOpen(land, nav.NodeOf(metrics.CellCenter(at))))
                        {
                            best = distance;
                            snapped = at;
                        }
                    }
                }

                if (best != int.MaxValue)
                {
                    return true;
                }
            }

            snapped = cell;
            return false;
        }

        /// <summary>
        /// <paramref name="point"/> when its cell is walkable, else the centre of the nearest walkable cell within
        /// <paramref name="cells"/>; false (and <paramref name="point"/>) when there is none.
        /// </summary>
        public static bool TrySnap(IWorldView view, WorldCoord point, int cells, out WorldCoord snapped)
        {
            MapMetrics metrics = view.Map.Metrics;
            CellCoord cell = metrics.CellOf(point);
            snapped = point;
            if (!TrySnap(view, cell, cells, out CellCoord at))
            {
                return false;
            }

            if (at != cell)
            {
                snapped = metrics.CellCenter(at);
            }

            return true;
        }
    }
}
