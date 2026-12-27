using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>Where the director goes when nothing is happening (plan F19.7 §3.4 Tour): one stop per tribe still in play.</summary>
    public interface ITourStops
    {
        /// <summary>The place to show for <paramref name="tribe"/>; false when it has none (gone, never played).</summary>
        bool TryGetStop(TribeId tribe, out WorldCoord at);
    }
}
