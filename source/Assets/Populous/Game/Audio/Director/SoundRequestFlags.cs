using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Audio;

namespace Populous.Audio.Director
{
    /// <summary>How a <see cref="SoundRequest"/> is placed.</summary>
    [System.Flags]
    public enum SoundRequestFlags : byte
    {
        /// <summary>Follows <see cref="SoundRequest.Source"/>, else fixed when there is none.</summary>
        None = 0,

        /// <summary>Plays at <see cref="SoundRequest.At"/> (no entity to follow).</summary>
        AtPoint = 1,

        /// <summary>No position: full volume, centred (the original flag 1). Also when the sound's space is fixed.</summary>
        Fixed = 2,

        /// <summary>The source is the local player's shaman: an <c>ownShamanAlwaysAudible</c> sound is clamped into range (0x19).</summary>
        OwnShaman = 4,

        /// <summary>
        /// A loop kept alive by asking again (a cue sent every turn): it ends <c>loopHoldMs</c> after the last request. Without
        /// it a loop lasts until <see cref="AudioDirector.Stop"/>, its source is gone or it leaves the range.
        /// </summary>
        Held = 8,

        /// <summary>Refused while any voice follows the same source (the per-turn eat / drink sounds).</summary>
        IfSourceSilent = 16,
    }
}
