namespace Populous.Simulation.Buildings
{
    /// <summary>The two runs of a building's roster (plan F9.7).</summary>
    public enum RosterKind : byte
    {
        /// <summary>Its builders (plan, construction, repair).</summary>
        Builders = 0,

        /// <summary>The people inside it (F9.9).</summary>
        Occupants = 1,

        /// <summary>Its door queue, head first (training buildings; <c>DoorQueue</c>).</summary>
        Waiters = 2,
    }
}
