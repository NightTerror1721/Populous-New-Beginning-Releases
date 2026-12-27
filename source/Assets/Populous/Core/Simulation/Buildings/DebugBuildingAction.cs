namespace Populous.Simulation.Buildings
{
    /// <summary>What a building availability cheat does.</summary>
    public enum DebugBuildingAction : byte
    {
        /// <summary>The building becomes available for good.</summary>
        Grant = 0,

        /// <summary>The building is taken away (not available, no uses left).</summary>
        Revoke = 1,

        /// <summary>Every building a tribe can place becomes available for good (level-only ones are left out).</summary>
        GrantAll = 2,

        /// <summary>Every building is taken away.</summary>
        RevokeAll = 3,
    }
}
