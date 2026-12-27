namespace Populous.Simulation.Behaviours
{
    /// <summary>Why an activity is left (plan F8.2).</summary>
    public enum ActivityExit : byte
    {
        /// <summary>It returned Done or Failed.</summary>
        Finished = 0,

        /// <summary>A new order (or, later, an interrupt) took its place.</summary>
        Replaced = 1,

        /// <summary>The unit is being destroyed.</summary>
        Destroyed = 2,
    }
}
