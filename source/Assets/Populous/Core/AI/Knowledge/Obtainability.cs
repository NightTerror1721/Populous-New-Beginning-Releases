namespace Populous.AI.Knowledge
{
    /// <summary>
    /// Whether a tribe can have a unit type, building type, vehicle or spell (plan F15.3, design module <c>capabilities</c>,
    /// part Obtainability). Everything filters by it: Cannot things are dropped from mixes, construction and tactics.
    /// </summary>
    public enum Obtainability : byte
    {
        /// <summary>No building makes it and no plan to build one (a reward still in the level is not counted on).</summary>
        Cannot = 0,

        /// <summary>The tribe may build what makes it: only time and wood are missing.</summary>
        CanGet = 1,

        /// <summary>A finished building makes it (or, for a spell, the tribe has it or charges of it).</summary>
        Have = 2,
    }
}
