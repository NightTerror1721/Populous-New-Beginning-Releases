namespace Populous.AI.MapAnalysis
{
    /// <summary>What a resource cluster holds.</summary>
    public enum ResourceKind
    {
        /// <summary>Trees: amount = wood.</summary>
        Wood = 0,

        /// <summary>Wild people: amount = people.</summary>
        Wildmen = 1,

        /// <summary>Worship sites bound to a trigger (stone heads and the like): amount = sites.</summary>
        Site = 2,
    }
}
