namespace Populous.Audio.Ambience
{
    /// <summary>Where the ambience reads its counts (the match's sampler; a fake in tests).</summary>
    public interface IAmbienceSource
    {
        /// <summary>The counts now.</summary>
        AmbienceCounts Count();
    }
}
