namespace Populous.Formats.Import
{
    /// <summary>What happens to an original object record.</summary>
    public enum TranslationOutcome : byte
    {
        /// <summary>It becomes a <c>LevelPlacement</c>.</summary>
        Placement = 0,

        /// <summary>It becomes a level feature (<c>LevelDiscovery</c> or <c>LevelTrigger</c>).</summary>
        Feature = 1,

        /// <summary>The game does not create it (with the reason).</summary>
        Skipped = 2,

        /// <summary>No table row knows it; reported, never guessed.</summary>
        Unmapped = 3,
    }
}
