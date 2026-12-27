using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// The ordered gather's source search: rings of cells around the order point up to <c>sourceCells</c>, nearest ring first,
    /// within a ring the source whose direction is closest to the gatherer's heading; trees and / or piles; fully reserved
    /// sources are skipped. No allocation.
    /// </summary>
    public static class WoodSources
    {
        /// <summary>The source to gather from; false when there is none.</summary>
        public static bool Find(World world, WorldCoord around, WorldCoord from, Angle heading, int cells, WoodSourceKinds kinds,
            out EntityId source) => Find(world, around, from, heading, cells, kinds, false, out source);

        /// <summary>The source to gather from, trees down to their last unit skipped with <paramref name="keepLast"/>; false when there is none.</summary>
        public static bool Find(World world, WorldCoord around, WorldCoord from, Angle heading, int cells, WoodSourceKinds kinds, bool keepLast,
            out EntityId source) => Find(world, around, from, heading, cells, kinds, keepLast ? 1 : 0, out source);

        /// <summary>The source to gather from, trees down to <paramref name="keep"/> units skipped; false when there is none.</summary>
        public static bool Find(World world, WorldCoord around, WorldCoord from, Angle heading, int cells, WoodSourceKinds kinds, int keep,
            out EntityId source)
        {
            MapMetrics map = world.Map.Metrics;
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            SpatialIndex index = world.Entities.SceneryIndex;
            CellCoord centre = map.CellOf(around);
            for (int r = 0; r <= cells; r++)
            {
                int length = r == 0 ? 1 : 8 * r;
                EntityId best = EntityId.None;
                int bestTurn = int.MaxValue;
                for (int i = 0; i < length; i++)
                {
                    int cell = map.CellIndex(IdleSearches.RingCell(map, centre, r, i));
                    for (int slot = index.First(cell); slot >= 0; slot = index.Next(slot))
                    {
                        EntityId id = scenery.IdAt(slot);
                        if (!Wood.IsSource(world, id, kinds) || !Wood.IsFree(world, id, keep))
                        {
                            continue;
                        }

                        WorldOffset d = map.Offset(from, scenery.AtSlot(slot).Transform.Position);
                        int turn = d.RawX == 0 && d.RawZ == 0 ? 0 : Math.Abs(heading.DeltaTo(Angle.Atan2(d)));
                        if (turn < bestTurn)
                        {
                            best = id;
                            bestTurn = turn;
                        }
                    }
                }

                if (!best.IsNone)
                {
                    source = best;
                    return true;
                }
            }

            source = EntityId.None;
            return false;
        }
    }
}
