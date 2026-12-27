namespace Populous.AI.MapAnalysis
{
    /// <summary>How a group can travel between two places (design module mapanalysis).</summary>
    public enum MoveDomain
    {
        /// <summary>Walking: same land mass.</summary>
        Foot = 0,

        /// <summary>By boat: land masses joined through a sea they both touch.</summary>
        Boat = 1,

        /// <summary>By balloon: anywhere.</summary>
        Air = 2,
    }
}
