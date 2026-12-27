using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Navigation
{
    /// <summary>Whether somebody can walk from one place to another, without looking for the way: cheap.</summary>
    internal static class WaysOnFoot
    {
        /// <summary>How far, in nodes, a point may be from the nearest one that can be stood on.</summary>
        public const int StartReach = 4;

        /// <summary>The layer of those who walk or of those who sail; null when the match has none.</summary>
        public static NavLayer Layer(World world, NavMedium medium)
        {
            for (int i = 0; i < world.Navigation.Count; i++)
            {
                if (world.Navigation[i].Definition.Medium == medium)
                {
                    return world.Navigation[i];
                }
            }

            return null;
        }

        /// <summary>The node of <paramref name="point"/>, or the nearest usable one; −1 when there is none close.</summary>
        public static int Near(NavLayer layer, WorldCoord point)
        {
            int node = layer.Grid.Metrics.NodeOf(point);
            return layer.Grid.IsUsable(node) ? node : layer.NearestUsable(node, StartReach);
        }

        /// <summary>True when the two places are joined by land.</summary>
        public static bool Joins(World world, WorldCoord from, WorldCoord to)
        {
            NavLayer land = Layer(world, NavMedium.Land);
            if (land == null)
            {
                return false;
            }

            int start = Near(land, from);
            int goal = Near(land, to);
            return start >= 0 && goal >= 0 && land.Regions.AreConnected(start, goal);
        }
    }
}
