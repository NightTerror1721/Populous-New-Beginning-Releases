using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The queued-orders number over the local tribe's selection (plan F8.3, Q6): how many orders wait after the current
    /// one (the most among the selected units, 1 … 7 with the original's 8), drawn in the overlay's digits above the
    /// selection's centre on the bent ground, like the group numbers of F6. Hidden at 0. Read from the world each frame,
    /// so replays show it too. No allocation.
    /// </summary>
    public sealed class OrderQueueMarker
    {
        private readonly TerrainSampler _ground;
        private readonly TerrainScale _scale;
        private readonly MapMetrics _metrics;

        /// <summary>A marker over <paramref name="ground"/>.</summary>
        public OrderQueueMarker(TerrainSampler ground, TerrainScale scale, MapMetrics metrics)
        {
            _ground = ground;
            _scale = scale;
            _metrics = metrics;
        }

        /// <summary>Whether the number shows.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// The most orders waiting after the current one among <paramref name="tribe"/>'s selected units, and the centre
        /// of those units (wrapped); 0 when nothing waits.
        /// </summary>
        public static int Measure(IWorldView world, TribeId tribe, MapMetrics metrics, out WorldCoord centre)
        {
            centre = default;
            if (world == null || tribe.IsNeutral)
            {
                return 0;
            }

            EntityPoolView<UnitData> units = world.Entities.Units;
            int queued = 0;
            int count = 0;
            WorldCoord first = default;
            long sumX = 0;
            long sumZ = 0;
            foreach (int slot in units.Slots)
            {
                ref readonly UnitData unit = ref units.Read(slot);
                if (!unit.Selected || unit.Owner != tribe)
                {
                    continue;
                }

                queued = Mathf.Max(queued, world.OrderQueues.Count(slot) - 1);
                if (count == 0)
                {
                    first = unit.Transform.Position;
                }
                else
                {
                    // Offsets from the first unit, so a selection across the map's wrap still has its centre among it.
                    WorldOffset d = metrics.Offset(first, unit.Transform.Position);
                    sumX += d.RawX;
                    sumZ += d.RawZ;
                }

                count++;
            }

            if (queued <= 0)
            {
                return 0;
            }

            centre = metrics.Wrap(first + WorldOffset.FromRaw((int)(sumX / count), (int)(sumZ / count)));
            return queued;
        }

        /// <summary>Adds the number for <paramref name="tribe"/>'s selection to <paramref name="overlay"/> for this frame's camera.</summary>
        public void AddTo(SelectionOverlay overlay, IWorldView world, TribeId tribe, in ScreenProjector projector, in CameraFrame frame)
        {
            if (!Enabled || overlay == null)
            {
                return;
            }

            int queued = Measure(world, tribe, _metrics, out WorldCoord centre);
            if (queued <= 0)
            {
                return;
            }

            Vector2 cells = frame.NearestCopy(new Vector2(centre.UnitsX, centre.UnitsZ) / MapMetrics.UnitsPerCell);
            var drawn = new Vector3(cells.x, _scale.HeightToUnits(_ground.HeightAt(centre)), cells.y);
            if (projector.TryProject(frame.Bend(drawn), out Vector2 screen, out _))
            {
                overlay.AddQueueNumber(screen, queued);
            }
        }

        /// <summary>Most distinct orders drawn by <see cref="AddPaths"/> (8 a unit; shared records draw once).</summary>
        public const int MaxPathOrders = 64;

        private readonly OrderHandle[] _drawn = new OrderHandle[MaxPathOrders];
        private readonly long[] _links = new long[MaxPathOrders];

        /// <summary>
        /// Plan F13.8: the queued orders of <paramref name="tribe"/>'s selection drawn on the ground while Ctrl is held: a dot at
        /// each order's point with its place in the queue (1 = current), and a line along the ground from each to the next. Orders are shared
        /// records (one per player order), so a group's common path draws once. No allocation.
        /// </summary>
        public void AddPaths(SelectionOverlay overlay, IWorldView world, TribeId tribe, in ScreenProjector projector, in CameraFrame frame,
            Color32 colour)
        {
            if (!Enabled || overlay == null || world == null || tribe.IsNeutral)
            {
                return;
            }

            int drawn = 0;
            int links = 0;
            EntityPoolView<UnitData> units = world.Entities.Units;
            IOrderQueuesView queues = world.OrderQueues;
            foreach (int slot in units.Slots)
            {
                ref readonly UnitData unit = ref units.Read(slot);
                int count = queues.Count(slot);
                if (!unit.Selected || unit.Owner != tribe || count == 0)
                {
                    continue;
                }

                bool hasPrevious = false;
                WorldCoord previousPoint = default;
                OrderHandle previousHandle = default;
                for (int k = 0; k < count; k++)
                {
                    OrderHandle handle = queues.At(slot, k);
                    WorldCoord point = world.Orders.Get(handle).Point;
                    bool visible = TryScreen(point, projector, frame, out Vector2 screen, out _);
                    if (hasPrevious && links < _links.Length && AddOnce(_links, ref links, Link(previousHandle, handle)))
                    {
                        AddGroundLine(overlay, previousPoint, point, projector, frame, colour);
                    }

                    if (visible && drawn < _drawn.Length && AddOnce(_drawn, ref drawn, handle))
                    {
                        overlay.AddDot(screen, 6f, colour);
                        overlay.AddQueueNumber(screen, k + 1);
                    }

                    hasPrevious = true;
                    previousPoint = point;
                    previousHandle = handle;
                }
            }
        }

        /// <summary>Most pieces of one line between two orders.</summary>
        public const int MaxPieces = 64;

        /// <summary>How many pieces a line of <paramref name="offset"/> takes to follow the ground: one a cell at most.</summary>
        public static int Pieces(WorldOffset offset)
        {
            float x = offset.RawX;
            float z = offset.RawZ;
            float cells = Mathf.Sqrt((x * x) + (z * z)) / (MapMetrics.UnitsPerCell << WorldCoord.SubUnitBits);
            return Mathf.Clamp(Mathf.CeilToInt(cells), 1, MaxPieces);
        }

        // The shortest way over the map, piece by piece on the ground. A piece with an end behind the eye or beyond the horizon is
        // left out, and so is the one that crosses to the map's other copy, which is drawn on the far side.
        private void AddGroundLine(SelectionOverlay overlay, WorldCoord from, WorldCoord to, in ScreenProjector projector, in CameraFrame frame,
            Color32 colour)
        {
            WorldOffset way = _metrics.Offset(from, to);
            int pieces = Pieces(way);
            bool wasVisible = TryScreen(from, projector, frame, out Vector2 last, out Vector2 lastCells);
            for (int i = 1; i <= pieces; i++)
            {
                WorldCoord at = _metrics.Wrap(from + WorldOffset.FromRaw((int)((long)way.RawX * i / pieces), (int)((long)way.RawZ * i / pieces)));
                bool visible = TryScreen(at, projector, frame, out Vector2 screen, out Vector2 cells);
                if (visible && wasVisible && (cells - lastCells).sqrMagnitude <= MaxPieceCells * MaxPieceCells)
                {
                    overlay.AddLine(last, screen, 2f, colour);
                }

                wasVisible = visible;
                last = screen;
                lastCells = cells;
            }
        }

        // Longer than any piece on the largest map, far shorter than the jump between two copies of it.
        private const float MaxPieceCells = 16f;

        private bool TryScreen(WorldCoord point, in ScreenProjector projector, in CameraFrame frame, out Vector2 screen, out Vector2 cells)
        {
            cells = frame.NearestCopy(new Vector2(point.UnitsX, point.UnitsZ) / MapMetrics.UnitsPerCell);
            var at = new Vector3(cells.x, _scale.HeightToUnits(_ground.HeightAt(point)), cells.y);
            return projector.TryProject(frame.Bend(at), out screen, out _) && frame.IsBeforeHorizon(at);
        }

        private static long Link(OrderHandle a, OrderHandle b) => ((long)a.Index << 32) | (uint)b.Index;

        private static bool AddOnce<T>(T[] seen, ref int count, T value)
            where T : System.IEquatable<T>
        {
            for (int i = 0; i < count; i++)
            {
                if (seen[i].Equals(value))
                {
                    return false;
                }
            }

            seen[count++] = value;
            return true;
        }
    }
}
