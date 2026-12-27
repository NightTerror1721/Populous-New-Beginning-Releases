namespace Populous.Simulation.Movement
{
    /// <summary>What a mover is doing (plan F7.7). One meaning per value.</summary>
    public enum MoveStatus : byte
    {
        /// <summary>Not moving.</summary>
        Idle = 0,

        /// <summary>Asked for a route; already heading straight for the goal (instant start).</summary>
        WaitingForRoute = 1,

        /// <summary>Following a stored path or a direct route.</summary>
        Following = 2,

        /// <summary>Walking to its waiting space at the goal (F7.11).</summary>
        ToSlot = 3,

        /// <summary>Waiting (vessel spacing, F7.14).</summary>
        Waiting = 4,

        /// <summary>Gave up: no route, or stuck too often.</summary>
        Failed = 5,

        /// <summary>Stands where its domain cannot be (plan F7, D18).</summary>
        MediumLost = 6,

        /// <summary>
        /// Ordered to a point it cannot reach on foot (another land mass, a cut-off plateau): it stands where it is and does
        /// not walk (the original <c>S_PERSON_NAVIGATION_FAILED</c> 33). Tribe people only. Tries again when the land regions
        /// change; a new order ends it.
        /// </summary>
        Unreachable = 7,
    }
}
