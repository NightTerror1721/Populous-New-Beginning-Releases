using Populous.Data.Audio;

namespace Populous.UI.Audio
{
    /// <summary>Ports of <see cref="IUiSound"/>.</summary>
    public static class UiSoundPort
    {
        /// <summary>Plays nothing.</summary>
        public static readonly IUiSound Silent = new SilentSound();

        private sealed class SilentSound : IUiSound
        {
            public void Play(UiSound sound)
            {
            }
        }
    }
}
