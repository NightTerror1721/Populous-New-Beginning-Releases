namespace Populous.Simulation.Movement
{
    /// <summary>Why a step is refused (the meaning of the original's move-check codes).</summary>
    public enum MoveBlock : byte
    {
        /// <summary>The step is allowed.</summary>
        None = 0,

        /// <summary>A no-access cell.</summary>
        NoAccess = 1,

        /// <summary>Too steep to walk.</summary>
        TooSteep = 2,

        /// <summary>Not land (sea under a land mover).</summary>
        NotLand = 3,

        /// <summary>Not water, or too close to the coast for the hull.</summary>
        NotWater = 4,

        /// <summary>A building (F9).</summary>
        Structure = 5,
    }
}
