using Populous.Core.Spatial;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The area the "local" follower counts cover (the original's local mode: people near the player's view). Given by
    /// presentation (cells in the camera view); the simulation only asks it.
    /// </summary>
    public interface IFollowerArea
    {
        /// <summary>Whether a person at <paramref name="position"/> is counted.</summary>
        bool Contains(WorldCoord position);

        /// <summary>Changes whenever the area moves or changes shape (the census counts again).</summary>
        int Version { get; }
    }
}
