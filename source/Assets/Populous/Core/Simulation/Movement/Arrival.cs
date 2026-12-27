using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Arrival per rule (plan F7.11, D26, D27): people walk on to a waiting space (shared cell, 6 per cell) or a cell of
    /// their own (preachers); the shaman, vessels and flyers stop (the locomotion stops them early); vehicles then settle:
    /// a straight slide to the settle point (cell centre in open water, the shore node when moored), then periodic turns
    /// toward the shore direction (<see cref="ArrivalSystem"/>).
    /// </summary>
    public static class Arrival
    {
        // Orientation of each coast shape in eighths of a turn; 255 = none.
        private static readonly byte[] ShoreOrientation = { 255, 255, 4, 6, 0, 2, 5, 7, 1, 3, 1, 3, 5, 7, 1, 3 };

        private static readonly byte[] ShapeFromMask = { 1, 8, 9, 5, 6, 14, 2, 11, 7, 4, 15, 10, 3, 13, 12, 0 };

        /// <summary>Claims a waiting space and sends the mover to it; false when there is none (it stops where it is).</summary>
        internal static bool TryToSlot(World world, IMoverPool pool, int slot, ref MoverState m, MovementStats stats, long tick)
        {
            EntityId id = pool.IdAt(slot);
            WorldCoord at = pool.Transform(slot).Position;
            ReleaseSlot(world, id, ref m, tick);
            if (!world.Waiting.TryClaim(id, stats.Arrival, at, m.RequestedGoal, out int cell, out int index))
            {
                return false;
            }

            m.SlotCell = cell + 1;
            m.FaceTicks = 0;
            m.SlotIndex = (byte)index;
            int count = stats.Arrival == ArrivalRule.OwnCellCentre ? 1 : world.Waiting.CountAt(cell);
            m.Goal = world.Waiting.SlotPoint(cell, index, count);
            if (stats.Arrival == ArrivalRule.SharedCell && count > 1)
            {
                world.Waiting.ScheduleRelayout(cell, tick + world.Waiting.RelayoutTicks);
            }

            MovementOrders.ReleaseRoute(world, id, ref m);
            m.Route = RouteRef.Direct;
            m.Status = MoveStatus.ToSlot;
            return true;
        }

        /// <summary>
        /// The centre of the goal's cell when it is walkable land of the mover's region, else of the nearest such cell
        /// (rings of cells up to 32 out); the goal itself when there is none. Off usable ground the mover's region is where its
        /// escape walk takes it, the goal cell's first (<see cref="StartResolver"/>).
        /// </summary>
        internal static WorldCoord WalkableCellCentre(World world, NavLayer land, WorldCoord from, WorldCoord goal)
        {
            MapMetrics map = world.Map.Metrics;
            NavMetrics m = land.Grid.Metrics;
            CellCoord centre = map.CellOf(goal);
            int goalNode = m.Wrap((centre.X * 2) + 1, (centre.Z * 2) + 1);
            int region = land.Starts.RegionFrom(m.NodeOf(from), land.Regions.RegionOf(goalNode));
            for (int r = 0; r <= UnwalkableGoalSearchCells; r++)
            {
                int length = r == 0 ? 1 : 8 * r;
                for (int i = 0; i < length; i++)
                {
                    int side = 2 * r;
                    int t = r == 0 ? 0 : i % side;
                    int edge = r == 0 ? 0 : i / side;
                    CellCoord c = r == 0 ? centre
                        : edge == 0 ? new CellCoord(centre.X - r + t, centre.Z - r)
                        : edge == 1 ? new CellCoord(centre.X + r, centre.Z - r + t)
                        : edge == 2 ? new CellCoord(centre.X + r - t, centre.Z + r)
                        : new CellCoord(centre.X - r, centre.Z + r - t);
                    c = map.WrapCell(c.X, c.Z);
                    int node = m.Wrap((c.X * 2) + 1, (c.Z * 2) + 1);
                    if (land.Grid.IsUsable(node) && (region == 0 || land.Regions.RegionOf(node) == region))
                    {
                        return map.CellCenter(c);
                    }
                }
            }

            return goal;
        }

        private const int UnwalkableGoalSearchCells = 32;

        /// <summary>Frees the mover's waiting space, if any.</summary>
        internal static void ReleaseSlot(World world, EntityId id, ref MoverState m, long tick)
        {
            if (m.SlotCell != 0)
            {
                world.Waiting.Release(id, m.SlotCell - 1, tick);
                m.SlotCell = 0;
            }
        }

        /// <summary>A person in a shared cell with others faces the cell centre.</summary>
        internal static bool FaceCentre(World world, ref MoverState m, WorldCoord at)
        {
            bool faced = false;
            if (m.SlotCell == 0 || !world.Entities.Definitions.Source.Arrival.FaceCellCentre || world.Waiting.CountAt(m.SlotCell - 1) < 2)
            {
                return false;
            }

            WorldOffset toCentre = world.Map.Metrics.Offset(at, world.Waiting.CellCentre(m.SlotCell - 1));
            if (toCentre.RawX != 0 || toCentre.RawZ != 0)
            {
                m.MoveHeading = Angle.Atan2(toCentre);
                m.BodyHeading = m.MoveHeading;
                faced = true;
            }

            return faced;
        }

        /// <summary>Starts a vehicle's settle slide (D27): to the shore node when moored, else to the centre of its cell.</summary>
        internal static void BeginSettle(World world, IMoverPool pool, int slot, ref MoverState m, MovementStats stats)
        {
            ref VehicleData vehicle = ref world.Entities.Vehicles.AtSlot(slot);
            MapMetrics map = world.Map.Metrics;
            WorldCoord at = pool.Transform(slot).Position;
            vehicle.Motion.SettlePoint = m.Approach ? m.Goal : map.CellCenter(map.CellOf(at));
            vehicle.Motion.SubState = stats.Domain == MovementDomain.Air ? (byte)0 : (byte)1;
            vehicle.Motion.AlignTimer = (ushort)(world.Entities.Definitions.Source.VehicleMotion.AlignEveryTurns * stats.TicksPerTurn);
            vehicle.Motion.IdleCheck = (ushort)(world.Entities.Definitions.Source.VehicleMotion.IdleCheckTurns * stats.TicksPerTurn);
        }

        /// <summary>
        /// The orientation (0–7, eighths of a turn) of a coast cell's shape, or 255 for open sea and land.
        /// </summary>
        public static byte ShoreOrientationOf(MapGrid map, CellCoord cell) => ShoreOrientation[ShapeFromMask[(int)map.Cells[cell].Shore]];

        /// <summary>The shore direction of a coast cell (the coast shape's orientation), or <paramref name="keep"/> in open water.</summary>
        public static Angle ShoreDirection(MapGrid map, CellCoord cell, Angle keep)
        {
            int mask = (int)map.Cells[cell].Shore;
            byte orientation = ShoreOrientation[ShapeFromMask[mask]];
            return orientation == 255 ? keep : Angle.FromSteps(orientation * 256);
        }
    }
}
