namespace Populous.Presentation.Worlds
{
    /// <summary>Where a world comes from. Classification only: every origin is loaded and drawn the same way.</summary>
    public enum WorldOrigin : byte
    {
        /// <summary>Imported from the original game's files.</summary>
        Original = 0,

        /// <summary>Imported from the modern patch's extra content.</summary>
        ModernPatch = 1,

        /// <summary>Made for this game or by a mod.</summary>
        Custom = 2,
    }
}
