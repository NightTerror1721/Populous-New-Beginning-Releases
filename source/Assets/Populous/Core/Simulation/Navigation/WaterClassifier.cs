using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>Water (plan F7, D2): usable when every corner of the node's triangle is at sea level (and, if respected, not no-access).</summary>
    public sealed class WaterClassifier : INodeClassifier
    {
        private readonly bool _respectsNoAccess;

        /// <summary>A water classifier.</summary>
        public WaterClassifier(bool respectsNoAccess)
        {
            _respectsNoAccess = respectsNoAccess;
        }

        /// <inheritdoc />
        public NavNodeFlags Classify(MapGrid map, in NavMetrics metrics, int node)
        {
            NavNodeFlags flags = NodeTriangle.SurfaceFlags(map, metrics, node);
            NodeTriangle.Range(map, metrics, node, out _, out int max);
            if (max > 0 || (_respectsNoAccess && (flags & NavNodeFlags.NoAccess) != 0))
            {
                return flags;
            }

            return flags | NavNodeFlags.Usable;
        }
    }
}
