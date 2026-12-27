using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Simulation.Pieces
{
    /// <summary>Movement helpers shared by the movers and the pieces that move things.</summary>
    internal static class PieceMotion
    {
        /// <summary>One step of <paramref name="speed"/> world units along <paramref name="heading"/>, wrapped on the map.</summary>
        internal static WorldCoord Step(MapMetrics metrics, WorldCoord from, Angle heading, int speed) =>
            metrics.Wrap(WorldCoord.FromUnits(from.UnitsX + (int)(((long)speed * heading.Sin().Raw) >> 16),
                from.UnitsZ + (int)(((long)speed * heading.Cos().Raw) >> 16)));
    }
}
