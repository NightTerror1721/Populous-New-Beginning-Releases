namespace Populous.Data.Generation
{
    /// <summary>Why an attempt is rejected (plan F19.6 §3.9).</summary>
    public enum MapGenRejection : byte
    {
        /// <summary>Valid.</summary>
        None = 0,

        /// <summary>A start lacks room for 6 buildings.</summary>
        NoRoom = 1,

        /// <summary>Two rivals are less than 25 % of the side apart.</summary>
        TooClose = 2,

        /// <summary>A land type leaves a rival unreachable on foot.</summary>
        Unreachable = 3,

        /// <summary>More objects than <see cref="MapValidator.MaxObjects"/>.</summary>
        TooManyObjects = 4,
    }
}
