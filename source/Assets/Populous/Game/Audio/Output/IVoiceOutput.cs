using Populous.Data.Audio;

namespace Populous.Audio.Output
{
    /// <summary>
    /// What actually makes sound for the <see cref="Director.AudioDirector"/> (plan F14.3): one slot per voice. The Unity
    /// implementation is <see cref="AudioSourceVoices"/>; tests use a recording fake. Volumes 0 … 1, pan −1 … +1.
    /// </summary>
    public interface IVoiceOutput
    {
        /// <summary>Slots available.</summary>
        int Count { get; }

        /// <summary>Starts <paramref name="clip"/> on <paramref name="slot"/> (cutting what it played); false when the clip is unknown.</summary>
        bool Start(int slot, string clip, SoundBus bus, float volume, float pan, float pitch, bool loop);

        /// <summary>New volume and pan for a playing slot.</summary>
        void Set(int slot, float volume, float pan);

        /// <summary>Fades the slot out over <paramref name="fadeSeconds"/> (0 = at once).</summary>
        void Stop(int slot, float fadeSeconds);

        /// <summary>The slot still sounds (playing or fading).</summary>
        bool IsPlaying(int slot);

        /// <summary>Called once a frame after the director's updates (fades, loop points).</summary>
        void Tick(float deltaSeconds);
    }
}
