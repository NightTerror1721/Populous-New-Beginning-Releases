namespace Populous.Conversion.Install
{
    /// <summary>What the first-start screen shows.</summary>
    public enum FirstStartPage
    {
        /// <summary>The copy found, or that none was, and how to choose another folder.</summary>
        Copy,

        /// <summary>The copy has no 1.5 patch: what differs, and the recommendation to install it.</summary>
        Unpatched,

        /// <summary>The import, on its way.</summary>
        Importing,

        /// <summary>What stopped the import.</summary>
        Failed,

        /// <summary>Nothing any more: the pack is there.</summary>
        Finished,

        /// <summary>Nothing any more: the player left it as it was.</summary>
        Left,
    }
}
