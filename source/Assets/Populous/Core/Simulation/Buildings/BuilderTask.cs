namespace Populous.Simulation.Buildings
{
    /// <summary>A builder's job at its site, given by the coordinator every survey (plan F9.7, D7; the original's builder states).</summary>
    public enum BuilderTask : byte
    {
        /// <summary>Not assigned yet.</summary>
        None = 0,

        /// <summary>Main state 2: hammers at a random point around the building under construction; on a plan, waits at a spot at half the radius.</summary>
        Work = 1,

        /// <summary>Clears scenery off a body cell (state 3).</summary>
        Clear = 2,

        /// <summary>Sends own idle people off the body cells to spots around the site (state 4).</summary>
        MovePeople = 3,

        /// <summary>Fetches wood for the site (state 7, F8's fetch loop).</summary>
        FetchWood = 4,

        /// <summary>Flattens a level point (state 8, F9.8).</summary>
        Level = 5,

        /// <summary>Waits by the site, ready (state 9).</summary>
        Around = 6,
    }
}
