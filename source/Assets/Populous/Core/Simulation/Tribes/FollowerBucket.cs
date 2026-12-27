namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// A row of the followers page. Buckets from <see cref="FirstVehicle"/> on are one per vehicle definition (base game: boat,
    /// balloon), so mod vehicles get a row. A selected person counts in <see cref="Selected"/> and in its own bucket.
    /// </summary>
    public enum FollowerBucket : byte
    {
        /// <summary>Selected by the tribe's player (counted besides the person's own bucket).</summary>
        Selected = 0,

        /// <summary>No order, outside (a preaching preacher too, as in the original).</summary>
        Idle = 1,

        /// <summary>Inside a building that houses people (huts).</summary>
        Housed = 2,

        /// <summary>Following an order, or inside a building that does not house (training, guard post, worship).</summary>
        Busy = 3,

        /// <summary>The first vehicle bucket: <c>FirstVehicle + vehicle definition index</c>.</summary>
        FirstVehicle = 4,
    }
}
