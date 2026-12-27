using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>The points the spectator's camera flies over while touring a tribe: its buildings.</summary>
    public interface ITribeFlyby
    {
        /// <summary>
        /// Fills <paramref name="into"/> with where <paramref name="tribe"/>'s buildings stand (spread over all of them when it
        /// has more than fit) and returns how many it wrote; 0 when it has none.
        /// </summary>
        int Buildings(TribeId tribe, WorldCoord[] into);
    }
}
