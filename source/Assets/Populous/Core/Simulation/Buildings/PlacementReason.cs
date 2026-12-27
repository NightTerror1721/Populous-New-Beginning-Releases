namespace Populous.Simulation.Buildings
{
    /// <summary>Why a plan may not go somewhere (the original's <c>BUILD_ERROR_*</c> bits).</summary>
    public enum PlacementReason : byte
    {
        /// <summary>It may.</summary>
        Ok = 0,

        /// <summary>The tribe has as many plans and buildings under construction as the rules allow.</summary>
        TooManyPlans = 1,

        /// <summary>Scenery that blocks building (stone head, portal…) stands on a body cell.</summary>
        BlockedByScenery = 2,

        /// <summary>The tribe has not seen a body cell.</summary>
        Unexplored = 3,

        /// <summary>Another building is on or right next to a body cell.</summary>
        Occupied = 4,

        /// <summary>A body cell's corners differ by more than the slope limit.</summary>
        TooSteep = 5,

        /// <summary>A body cell or one around it is not land.</summary>
        NotLand = 6,

        /// <summary>A coast cell is not land with water close by.</summary>
        NeedsCoast = 7,

        /// <summary>Another building stands on a margin cell.</summary>
        MarginBlocked = 8,

        /// <summary>No own building or site is close enough.</summary>
        TooFarFromOwn = 9,

        /// <summary>Nobody could stand at the door.</summary>
        EntranceBlocked = 10,

        /// <summary>The tribe may not build this (not granted, or placed by levels only).</summary>
        NotAvailable = 11,

        /// <summary>The land of a destroyed building (F9.11).</summary>
        DestroyedLand = 12,

        /// <summary>A reincarnation site's area.</summary>
        OnReincarnationSite = 13,
    }
}
