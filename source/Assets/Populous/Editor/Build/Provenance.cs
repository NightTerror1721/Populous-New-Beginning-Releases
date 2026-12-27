namespace Populous.Editor.Build
{
    /// <summary>Where an asset comes from (plan F18.5.8), which says whether the shareable build may hold it.</summary>
    internal enum Provenance
    {
        /// <summary>From the original game: never shared. What no rule names counts as this.</summary>
        Original,

        /// <summary>Made from the original by our tools: never shared.</summary>
        Derived,

        /// <summary>Made by us.</summary>
        Ours,

        /// <summary>By the authors of the community's 1.5 patch, used with their permission: only the exact files listed.</summary>
        Community,

        /// <summary>From somebody else, whose licence lets it ship inside a game.</summary>
        ThirdParty,
    }
}
