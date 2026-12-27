using UnityEngine;

namespace Populous.Audio.Clips
{
    /// <summary>
    /// Clip key → audio clip (plan F14.2). The game's own clips come from <see cref="BuiltInAudioClips"/>; mods (F19.3) will
    /// load files from disk with another implementation.
    /// </summary>
    public interface IAudioClipSource
    {
        /// <summary>True when <paramref name="key"/> names a clip.</summary>
        bool Contains(string key);

        /// <summary>The clip of <paramref name="key"/>.</summary>
        bool TryGetClip(string key, out AudioClip clip);
    }
}
