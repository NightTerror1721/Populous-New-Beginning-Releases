using Populous.Core.Spatial;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The original's local follower area: people within <see cref="FollowerCensus.LocalRadiusUnits"/> of the player's view
    /// point, measured across the map's wrap. Deterministic, so the selection command uses it too.
    /// </summary>
    public sealed class FollowerRadius : IFollowerArea
    {
        private readonly MapMetrics _metrics;
        private readonly long _radiusSquared;

        /// <summary>An area of <paramref name="radiusUnits"/> around <paramref name="centre"/>.</summary>
        public FollowerRadius(in MapMetrics metrics, WorldCoord centre, int radiusUnits = FollowerCensus.LocalRadiusUnits)
        {
            _metrics = metrics;
            Centre = centre;
            long raw = (long)radiusUnits * WorldCoord.SubUnitsPerUnit;
            _radiusSquared = raw * raw;
        }

        /// <summary>The view point.</summary>
        public WorldCoord Centre { get; private set; }

        /// <inheritdoc/>
        public int Version { get; private set; }

        /// <summary>Moves the area (no allocation).</summary>
        public void MoveTo(WorldCoord centre)
        {
            if (centre != Centre)
            {
                Centre = centre;
                Version++;
            }
        }

        /// <inheritdoc/>
        public bool Contains(WorldCoord position) => _metrics.DistanceSquaredRaw(Centre, position) <= _radiusSquared;
    }
}
