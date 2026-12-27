using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// A plan's "move people off" need (builder state 4): every own person with no order standing on a body cell, not one of
    /// the site's builders, is sent to the nearest land cell of the ring just outside the footprint that no building covers.
    /// Run by the builder given the task. No allocation.
    /// </summary>
    public static class SiteMoveOff
    {
        /// <summary>Sends the own idle people off the body cells of the plan <paramref name="id"/>; how many were sent.</summary>
        public static int Run(World world, EntityId id, long tick, ISimEventWriter events)
        {
            EntityRegistry entities = world.Entities;
            MapMetrics metrics = entities.Metrics;
            ref BuildingData building = ref entities.Buildings.Get(id);
            TribeId owner = building.Owner;
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            ReadOnlySpan<FootprintCell> cells = FootprintMap.CellsOf(world.Definitions, building);
            int ring = 1;
            for (int i = 0; i < cells.Length; i++)
            {
                ring = Math.Max(ring, Math.Max(Math.Abs(cells[i].Offset.X), Math.Abs(cells[i].Offset.Z)) + 1);
            }

            int sent = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                var at = new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                int next;
                for (int u = entities.UnitIndex.First(metrics.CellIndex(at)); u >= 0; u = next)
                {
                    next = entities.UnitIndex.Next(u);
                    ref UnitData unit = ref entities.Units.AtSlot(u);
                    EntityId unitId = entities.Units.IdAt(u);
                    if (unit.Owner != owner || world.OrderQueues.Count(u) > 0 || entities.Units.IsDestroyRequested(unitId)
                        || world.Rosters.IndexOf(id.Index, RosterKind.Builders, unitId) >= 0
                        || !TrySpot(world, anchor, ring, at, out WorldCoord spot))
                    {
                        continue;
                    }

                    OrderHandle move = world.Orders.Create(OrderRecord.Create(OrderKind.Move, OrderFlags.None, owner, spot, EntityId.None, tick));
                    OrderIssue.IssueOne(world, unitId, ref unit, move, OrderKind.Move, false, tick, events, out _);
                    world.Orders.ReleaseIfUnreferenced(move);
                    sent++;
                }
            }

            return sent;
        }

        // The ring cell nearest to `from` (Chebyshev, then ring order) that is land and under no building.
        private static bool TrySpot(World world, CellCoord anchor, int ring, CellCoord from, out WorldCoord spot)
        {
            MapMetrics metrics = world.Map.Metrics;
            int best = int.MaxValue;
            spot = default;
            for (int dz = -ring; dz <= ring; dz++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != ring)
                    {
                        continue;
                    }

                    CellCoord cell = metrics.WrapCell(anchor.X + dx, anchor.Z + dz);
                    int distance = Math.Max(Math.Abs(anchor.X + dx - from.X), Math.Abs(anchor.Z + dz - from.Z));
                    if (distance >= best || world.Footprints.TryGetBuilding(cell, out _))
                    {
                        continue;
                    }

                    WorldCoord centre = metrics.CellCenter(cell);
                    if (!ShoreLand.IsLandAt(world.Map, centre))
                    {
                        continue;
                    }

                    best = distance;
                    spot = centre;
                }
            }

            return best != int.MaxValue;
        }
    }
}
