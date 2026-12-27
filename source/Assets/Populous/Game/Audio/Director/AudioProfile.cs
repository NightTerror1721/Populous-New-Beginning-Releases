namespace Populous.Audio.Director
{
    /// <summary>Mix profile (plan F14, Q2 / Q3).</summary>
    public enum AudioProfile : byte
    {
        /// <summary>The 1.5: 32 voices, equal-power pan smoothed over 60 ms.</summary>
        Modern = 0,

        /// <summary>The original: 10 voices, the original's linear 0 … 127 pan, no smoothing.</summary>
        Classic = 1,
    }
}
