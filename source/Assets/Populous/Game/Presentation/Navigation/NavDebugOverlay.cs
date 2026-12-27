using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.Selection;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Navigation
{
    /// <summary>
    /// What navigation thinks, drawn over the bent terrain near the camera's focus (plan F7.10, <c>nav.show</c>): the
    /// nodes of one layer (usable by clearance, or blocked), its regions in colours, or the routes of the movers on it with
    /// their goals and the walking groups' points. Read-only; screen-space dots and lines on the selection overlay. No
    /// allocation per frame.
    /// </summary>
    public sealed class NavDebugOverlay
    {
        /// <summary>What is drawn.</summary>
        public enum Mode
        {
            Off = 0,
            Grid = 1,
            Regions = 2,
            Paths = 3,
        }

        private static readonly Color32 Blocked = new Color32(220, 40, 40, 200);
        private static readonly Color32 Tight = new Color32(240, 200, 40, 200);
        private static readonly Color32 Open = new Color32(60, 220, 90, 160);
        private static readonly Color32 Route = new Color32(80, 200, 255, 230);
        private static readonly Color32 GoalColour = new Color32(255, 255, 255, 255);
        private static readonly Color32 GroupColour = new Color32(255, 120, 230, 255);

        private readonly TerrainSampler _ground;
        private readonly TerrainScale _scale;
        private readonly MapMetrics _metrics;

        /// <summary>An overlay over <paramref name="ground"/>.</summary>
        public NavDebugOverlay(TerrainSampler ground, TerrainScale scale, MapMetrics metrics)
        {
            _ground = ground;
            _scale = scale;
            _metrics = metrics;
        }

        /// <summary>What is drawn now.</summary>
        public Mode Show { get; set; }

        /// <summary>The layer drawn (index in the navigation layers).</summary>
        public int Layer { get; set; }

        /// <summary>Half the side of the drawn square around the focus, in nodes.</summary>
        public int RadiusNodes { get; set; } = 28;

        /// <summary>Adds this frame's shapes to <paramref name="overlay"/>.</summary>
        public void AddTo(SelectionOverlay overlay, IWorldView world, in ScreenProjector projector, in CameraFrame frame)
        {
            if (Show == Mode.Off || overlay == null || world == null || Layer < 0 || Layer >= world.Navigation.Count)
            {
                return;
            }

            NavLayer layer = world.Navigation[Layer];
            if (Show == Mode.Paths)
            {
                AddPaths(overlay, world, layer, projector, frame);
                return;
            }

            NavMetrics nm = layer.Grid.Metrics;
            WorldCoord focus = WorldCoord.FromUnits((int)(frame.FocusCells.x * MapMetrics.UnitsPerCell), (int)(frame.FocusCells.y * MapMetrics.UnitsPerCell));
            int centre = nm.NodeOf(_metrics.Wrap(focus));
            int cx = nm.X(centre);
            int cz = nm.Z(centre);
            for (int dz = -RadiusNodes; dz <= RadiusNodes; dz++)
            {
                for (int dx = -RadiusNodes; dx <= RadiusNodes; dx++)
                {
                    int node = nm.Wrap(cx + dx, cz + dz);
                    Color32 colour;
                    if (!layer.Grid.IsUsable(node))
                    {
                        colour = Show == Mode.Regions ? new Color32(40, 40, 40, 160) : Blocked;
                    }
                    else if (Show == Mode.Regions)
                    {
                        colour = RegionColour(layer.Regions.RegionOf(node));
                    }
                    else
                    {
                        colour = layer.Grid.Clearance(node) == 0 ? Tight : Open;
                    }

                    if (TryScreen(nm.CenterOf(node), projector, frame, out Vector2 screen))
                    {
                        overlay.AddDot(screen, 4f, colour);
                    }
                }
            }
        }

        private void AddPaths(SelectionOverlay overlay, IWorldView world, NavLayer layer, in ScreenProjector projector, in CameraFrame frame)
        {
            IMoverPoolsView pools = world.Movers;
            for (int p = 0; p < pools.Count; p++)
            {
                IMoverPoolView pool = pools[p];
                for (int slot = 0; slot < pool.HighWater; slot++)
                {
                    if (!pool.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    MoverState m = pool.Mover(slot);
                    if (!m.IsMoving)
                    {
                        continue;
                    }

                    bool hasFrom = TryScreen(pool.Transform(slot).Position, projector, frame, out Vector2 from);
                    if (!m.Route.IsNone && !m.Route.IsDirect && world.Navigation[m.Route.Layer] == layer && layer.Store.IsLive(m.Route.Path))
                    {
                        int count = layer.Store.WaypointCount(m.Route.Path);
                        for (int i = m.Waypoint; i < count; i++)
                        {
                            bool hasTo = TryScreen(layer.Store.Waypoint(m.Route.Path, i), projector, frame, out Vector2 to);
                            if (hasFrom && hasTo)
                            {
                                overlay.AddLine(from, to, 2f, Route);
                            }

                            from = to;
                            hasFrom = hasTo;
                        }
                    }

                    if (TryScreen(m.Goal, projector, frame, out Vector2 goal))
                    {
                        overlay.AddDot(goal, 6f, GoalColour);
                    }
                }
            }

            IFormationsView formations = world.Formations;
            for (int f = 0; f < formations.HighWater; f++)
            {
                if (formations.IsAlive(f) && formations.IsActive(f) && TryScreen(formations.Position(f), projector, frame, out Vector2 point))
                {
                    overlay.AddDot(point, 8f, GroupColour);
                }
            }
        }

        private bool TryScreen(WorldCoord at, in ScreenProjector projector, in CameraFrame frame, out Vector2 screen)
        {
            WorldCoord point = _metrics.Wrap(at);
            Vector2 cells = frame.NearestCopy(new Vector2(point.UnitsX, point.UnitsZ) / MapMetrics.UnitsPerCell);
            if (!frame.IsInView(cells))
            {
                screen = default;
                return false;
            }

            var drawn = new Vector3(cells.x, _scale.HeightToUnits(_ground.HeightAt(point)), cells.y);
            return projector.TryProject(frame.Bend(drawn), out screen, out _);
        }

        private static Color32 RegionColour(int region)
        {
            unchecked
            {
                uint h = (uint)region * 2654435761u;
                return new Color32((byte)(80 + ((h >> 8) & 127)), (byte)(80 + ((h >> 16) & 127)), (byte)(80 + ((h >> 24) & 127)), 190);
            }
        }
    }
}
