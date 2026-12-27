using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Audio;

namespace Populous.Audio.Director
{
    /// <summary>Where sounds are asked for (D9: presentation, UI and, through an adapter, scripts).</summary>
    public interface ISoundRequests
    {
        /// <summary>Starts <paramref name="request"/> if the rules let it; true when a voice started.</summary>
        bool Play(in SoundRequest request);
    }
}
