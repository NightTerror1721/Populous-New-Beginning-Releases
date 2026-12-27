using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// Where a cue's sound goes (plan F14.3, D3: simulation sounds only through cues and events). The App plays it on the
    /// audio director; presentation does not reference the audio assembly.
    /// </summary>
    public interface IEffectSounds
    {
        /// <summary>
        /// Plays the sound named <paramref name="sound"/> following <paramref name="target"/> (none = at <paramref name="at"/>), owned by
        /// <paramref name="tribe"/>, as <paramref name="flags"/> say.
        /// </summary>
        void Play(string sound, EntityId target, WorldCoord at, TribeId tribe, EffectSoundFlags flags);

        /// <summary>Stops the sound named <paramref name="sound"/> that follows <paramref name="target"/> (a mark's loop when the mark ends).</summary>
        void Stop(string sound, EntityId target);
    }
}
