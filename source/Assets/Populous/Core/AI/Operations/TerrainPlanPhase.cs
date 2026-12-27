namespace Populous.AI.Operations
{
    /// <summary>Where a <see cref="TerrainPlan"/> stands (plan F15.9b).</summary>
    public enum TerrainPlanPhase : byte
    {
        /// <summary>Waiting for a charge (a charge want is kept up).</summary>
        Charging = 0,

        /// <summary>The shaman walks to the spot and casts (a task runs).</summary>
        Casting = 1,

        /// <summary>Cast: waiting for a fresh map analysis to check the result.</summary>
        Verifying = 2,

        /// <summary>Cast: letting the land settle (a bridge rises over time) before the analysis to check is awaited.</summary>
        Settling = 3,
    }
}
