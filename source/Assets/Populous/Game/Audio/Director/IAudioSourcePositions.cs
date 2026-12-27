using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Audio.Director
{
    /// <summary>Where the entities the voices follow are now.</summary>
    public interface IAudioSourcePositions
    {
        /// <summary>The position of <paramref name="id"/>; false when it is gone.</summary>
        bool TryGetPosition(Populous.Core.Identity.EntityId id, out WorldCoord at);
    }
}
