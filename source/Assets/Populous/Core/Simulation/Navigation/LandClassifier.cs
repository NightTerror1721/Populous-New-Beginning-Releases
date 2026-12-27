using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Land (plan F7, D3): usable when the centre is on land, the height range of the node's triangle is at most the
    /// walkable step (the original's <c>WALK_ALT_DIFF2</c>, 384) and, if the layer respects it, the cell is not no-access.
    /// </summary>
    public sealed class LandClassifier : INodeClassifier
    {
        private readonly int _walkableHeightStep;
        private readonly bool _respectsNoAccess;

        /// <summary>A land classifier.</summary>
        public LandClassifier(int walkableHeightStep, bool respectsNoAccess)
        {
            _walkableHeightStep = walkableHeightStep;
            _respectsNoAccess = respectsNoAccess;
        }

        /// <inheritdoc />
        public NavNodeFlags Classify(MapGrid map, in NavMetrics metrics, int node)
        {
            NavNodeFlags flags = NodeTriangle.SurfaceFlags(map, metrics, node);
            if ((flags & NavNodeFlags.Land) == 0)
            {
                return flags;
            }

            NodeTriangle.Range(map, metrics, node, out int min, out int max);
            if (max - min > _walkableHeightStep)
            {
                return flags | NavNodeFlags.Steep;
            }

            if (_respectsNoAccess && (flags & NavNodeFlags.NoAccess) != 0)
            {
                return flags;
            }

            // Plan F9.4, D10: a building's body is never walkable (MC_INSIDE_BUILDING), nor a blocking scenery's cell (out of
            // the walk bitmaps).
            if ((flags & (NavNodeFlags.Structure | NavNodeFlags.Obstacle)) != 0)
            {
                return flags;
            }

            return flags | NavNodeFlags.Usable;
        }
    }
}
