using System;
using Populous.AI.MapAnalysis;
using Populous.AI.Squads;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;

namespace Populous.AI.Operations
{
    /// <summary>Open ground where a balloon lets its riders off beside what they attack.</summary>
    internal static class LandingGround
    {
        /// <summary>Nearest a landing place may be to its target, in cells: past the footprint of a building.</summary>
        public const int MinCells = 3;

        /// <summary>Farthest a landing place may be from its target, in cells.</summary>
        public const int MaxCells = 12;

        /// <summary>
        /// The walkable cell nearest <paramref name="target"/> (ring by ring, the side of <paramref name="home"/> first) that is
        /// joined to it on foot; out of reach of the known towers of <paramref name="enemy"/> if there is one like that.
        /// </summary>
        public static bool TryFind(in AiContext context, TribeId enemy, WorldCoord target, WorldCoord home, out WorldCoord landing) =>
            TryFind(context, enemy, target, home, true, out landing) || TryFind(context, enemy, target, home, false, out landing);

        private static bool TryFind(in AiContext context, TribeId enemy, WorldCoord target, WorldCoord home, bool safe, out WorldCoord landing)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            CellCoord middle = metrics.CellOf(target);
            landing = target;
            for (int ring = MinCells; ring <= MaxCells; ring++)
            {
                int nearest = int.MaxValue;
                for (int dz = -ring; dz <= ring; dz++)
                {
                    int step = Math.Abs(dz) == ring ? 1 : 2 * ring; // the ring's own cells only
                    for (int dx = -ring; dx <= ring; dx += step)
                    {
                        CellCoord cell = metrics.WrapCell(middle.X + dx, middle.Z + dz);
                        WorldCoord at = metrics.CellCenter(cell);
                        int distance = metrics.DistanceUnits(at, home);
                        if (distance < nearest && WalkableLand.IsWalkable(context.View, cell) && SquadRunner.CanWalk(context, at, target)
                            && (!safe || !EnemyForce.InTowerReach(context, enemy, at)))
                        {
                            nearest = distance;
                            landing = at;
                        }
                    }
                }

                if (nearest != int.MaxValue)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
