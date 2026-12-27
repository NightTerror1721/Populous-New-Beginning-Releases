using System;
using System.Globalization;
using System.Text;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using QFSW.QC;

namespace Populous.DevConsole.Navigation
{
    /// <summary>
    /// Navigation's developer console commands (plan F7.10). Read-only: they look at the layers, the path service, the
    /// region graph and the movers through the world's view and never change the match.
    /// </summary>
    public sealed class NavConsoleCommands
    {
        private readonly IWorldView _world;
        private readonly TripLeg[] _legs = new TripLeg[16];
        private readonly Action<int, int> _show;

        /// <summary>
        /// Commands for the match seen through <paramref name="world"/>; <paramref name="show"/> (layer index, mode: 0 off,
        /// 1 grid, 2 regions, 3 paths) drives the view's overlay for <c>nav.show</c>, null without one.
        /// </summary>
        public NavConsoleCommands(IWorldView world, Action<int, int> show = null)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _show = show;
        }

        /// <summary>Shows a layer's grid, regions or the movers' routes over the terrain (or hides the overlay).</summary>
        [Command("nav.show", "Overlay of a layer (land, sea): grid, regions, paths or off", MonoTargetType.Registry)]
        public string Show([QFSW.QC.Suggestors.Tags.Suggestions("land", "sea")] string layer = "land",
            [QFSW.QC.Suggestors.Tags.Suggestions("grid", "regions", "paths", "off")] string mode = "grid")
        {
            if (_show == null)
            {
                return "no overlay in this view";
            }

            int index = _world.Navigation.Rules.IndexOf(layer);
            if (index < 0)
            {
                return "no layer \"" + layer + "\"";
            }

            int m = mode == "off" ? 0 : mode == "grid" ? 1 : mode == "regions" ? 2 : mode == "paths" ? 3 : -1;
            if (m < 0)
            {
                return "mode is grid, regions, paths or off";
            }

            _show(index, m);
            return m == 0 ? "overlay off" : layer + " " + mode;
        }

        /// <summary>Per layer: regions, portals, live paths; and the request service's last tick.</summary>
        [Command("nav.stats", "Per layer: regions, portals, paths; pending requests, searches and nodes last tick", MonoTargetType.Registry)]
        public string Stats()
        {
            INavLayersView layers = _world.Navigation;
            var text = new StringBuilder();
            for (int i = 0; i < layers.Count; i++)
            {
                NavLayer layer = layers[i];
                text.Append(layer.Definition.Id).Append(": regions ").Append(N(layer.Regions.RegionCount))
                    .Append(", portals ").Append(N(layer.Clusters.PortalCount))
                    .Append(", paths ").Append(N(layer.Store.LiveCount)).Append('\n');
            }

            IPathServiceView paths = _world.Paths;
            text.Append("requests pending ").Append(N(paths.Pending)).Append(", searches ").Append(N(paths.SearchesLastTick))
                .Append(", nodes ").Append(N(paths.ExpansionsLastTick)).Append(", shared ").Append(N(paths.SharedLastTick));
            return text.ToString();
        }

        /// <summary>What one layer says about a node (half cell).</summary>
        [Command("nav.node", "Flags, clearance and region of node x, z on a layer (land, sea)", MonoTargetType.Registry)]
        public string Node([QFSW.QC.Suggestors.Tags.Suggestions("land", "sea")] string layer, int x, int z)
        {
            INavLayersView layers = _world.Navigation;
            if (layers.Rules.IndexOf(layer) < 0)
            {
                return "no layer \"" + layer + "\"";
            }

            NavLayer nav = layers.ById(layer);
            int node = layers.Metrics.Wrap(x, z);
            return layer + " node " + N(x) + ", " + N(z) + ": " + nav.Grid.FlagsOf(node) + ", clearance " + N(nav.Grid.Clearance(node))
                + (nav.Grid.IsUsable(node) ? ", usable" : ", not usable") + ", region " + N(nav.Regions.RegionOf(node))
                + ", cluster " + N(nav.Clusters.ClusterOf(node));
        }

        /// <summary>The four nodes of a cell on every layer.</summary>
        [Command("nav.cell", "The four nodes of cell x, z on every layer", MonoTargetType.Registry)]
        public string Cell(int x, int z)
        {
            INavLayersView layers = _world.Navigation;
            var text = new StringBuilder();
            for (int i = 0; i < layers.Count; i++)
            {
                text.Append(layers[i].Definition.Id).Append(':');
                for (int q = 0; q < 4; q++)
                {
                    int node = layers.Metrics.Wrap((2 * x) + (q & 1), (2 * z) + (q >> 1));
                    text.Append(' ').Append(layers[i].Grid.IsUsable(node) ? 'o' : '.').Append(N(layers[i].Grid.Clearance(node)));
                }

                text.Append('\n');
            }

            return text.ToString().TrimEnd();
        }

        /// <summary>A trip across layers from one cell to another (region graph).</summary>
        [Command("nav.trip", "Legs of a trip from cell x1, z1 (on the first allowed layer) to cell x2, z2; layers e.g. land,sea,air", MonoTargetType.Registry)]
        public string Trip(int x1, int z1, int x2, int z2,
            [QFSW.QC.Suggestors.Tags.Suggestions("land", "sea", "land,sea", "land,sea,air", "land,air")] string layers = "land,sea,air")
        {
            INavLayersView nav = _world.Navigation;
            NavLayerMask mask = NavLayerMask.None;
            int first = -1;
            foreach (string name in layers.Split(','))
            {
                if (name == "air")
                {
                    mask |= NavLayerMask.Air;
                    continue;
                }

                int index = nav.Rules.IndexOf(name);
                if (index < 0)
                {
                    return "no layer \"" + name + "\"";
                }

                mask |= NavLayerMask.Of(index);
                first = first < 0 ? index : first;
            }

            MapMetrics map = _world.Map.Metrics;
            int count = nav.Graph.FindTrip(first, map.CellCenter(new CellCoord(x1, z1)), map.CellCenter(new CellCoord(x2, z2)), mask, _legs);
            if (count <= 0)
            {
                return count == 0 ? "unreachable" : "more than " + N(_legs.Length) + " legs";
            }

            var text = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                TripLeg leg = _legs[i];
                text.Append(i + 1).Append(". ").Append(leg.IsAir ? "air" : nav[leg.Layer].Definition.Id).Append(" region ").Append(N(leg.Region))
                    .Append(": ").Append(Cell(map, leg.Entry)).Append(" → ").Append(Cell(map, leg.Exit)).Append('\n');
            }

            return text.ToString().TrimEnd();
        }

        /// <summary>The route of a mover.</summary>
        [Command("nav.path", "Status, goal and waypoints (cells) of a mover (raw id)", MonoTargetType.Registry)]
        public string Path(ulong rawId)
        {
            if (!EntityId.TryFromRaw(rawId, out EntityId id) || !_world.Movers.TryGet(id, out IMoverPoolView pool, out int slot))
            {
                return "not a live mover: " + rawId.ToString(CultureInfo.InvariantCulture);
            }

            MoverState m = pool.Mover(slot);
            MapMetrics map = _world.Map.Metrics;
            var text = new StringBuilder();
            text.Append(m.Status).Append(", goal ").Append(Cell(map, m.Goal)).Append(m.GoalUnreached ? " (closest)" : string.Empty)
                .Append(m.Approach ? " (shore)" : string.Empty);
            if (m.Route.IsDirect)
            {
                text.Append(", direct route");
            }
            else if (!m.Route.IsNone)
            {
                PathStore store = _world.Navigation[m.Route.Layer].Store;
                if (store.IsLive(m.Route.Path))
                {
                    text.Append(", ").Append(_world.Navigation[m.Route.Layer].Definition.Id).Append(" path, waypoint ").Append(N(m.Waypoint))
                        .Append(':');
                    for (int i = 0; i < store.WaypointCount(m.Route.Path); i++)
                    {
                        text.Append(' ').Append(Cell(map, store.Waypoint(m.Route.Path, i)));
                    }

                    if (store.IsStale(m.Route.Path))
                    {
                        text.Append(" (stale)");
                    }
                }
            }

            return text.ToString();
        }

        private static string Cell(in MapMetrics map, WorldCoord at)
        {
            CellCoord cell = map.CellOf(at);
            return "(" + N(cell.X) + ", " + N(cell.Z) + ")";
        }

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
