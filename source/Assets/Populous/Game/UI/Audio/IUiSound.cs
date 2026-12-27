using Populous.Data.Audio;

namespace Populous.UI.Audio
{
    /// <summary>
    /// The interface's sounds (plan F14.6): presenters ask by meaning, the composition root plays the sound <c>audio.json</c> names
    /// (fixed, bus UI). <see cref="UiSoundPort.Silent"/> when there is no sound.
    /// </summary>
    public interface IUiSound
    {
        /// <summary>Plays <paramref name="sound"/> (refused by the director's rules, such as the 250 ms de-dupe, without notice).</summary>
        void Play(UiSound sound);
    }
}
