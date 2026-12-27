namespace Populous.Simulation.Navigation
{
    /// <summary>Why a mover asks for a route; refinements are served before new requests.</summary>
    public enum PathRequestKind : byte
    {
        /// <summary>A new order.</summary>
        New = 0,

        /// <summary>The mover reached the refined end of a hierarchical route and needs the next legs.</summary>
        Refine = 1,

        /// <summary>Its path went stale (terrain changed) or its goal became reachable: same goal, from where it is.</summary>
        Replan = 2,
    }
}
