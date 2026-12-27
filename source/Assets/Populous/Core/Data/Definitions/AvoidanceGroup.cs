namespace Populous.Data.Definitions
{
    /// <summary>Which movers keep apart from each other while moving (plan F7, D29).</summary>
    public enum AvoidanceGroup : byte
    {
        /// <summary>No avoidance.</summary>
        None = 0,

        /// <summary>Walkers sidestep walkers.</summary>
        Walkers = 1,

        /// <summary>Vessels keep their distance.</summary>
        Vessels = 2,

        /// <summary>Flyers bounce off flyers.</summary>
        Flyers = 3,
    }
}
