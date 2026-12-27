namespace Populous.AI.Operations
{
    /// <summary>How a wave reaches its target (plan F15.9b, design module <c>military</c>, RoutePlanner; Lua <c>pop.AttackMode</c>).</summary>
    public enum AttackMode : byte
    {
        /// <summary>Walking.</summary>
        Foot = 0,

        /// <summary>By boat (Transport, F15.10).</summary>
        Boat = 1,

        /// <summary>By balloon (Transport, F15.10).</summary>
        Balloon = 2,

        /// <summary>Over a land bridge the shaman casts for the wave.</summary>
        Bridge = 3,

        /// <summary>Through an erosion pass the shaman opens.</summary>
        Pass = 4,
    }
}
