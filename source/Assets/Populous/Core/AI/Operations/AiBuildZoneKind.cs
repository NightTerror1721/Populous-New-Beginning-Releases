namespace Populous.AI.Operations
{
    /// <summary>What a build zone does to the AI's own building placement (for level makers).</summary>
    public enum AiBuildZoneKind : byte
    {
        /// <summary>No building body of the tribe goes within the zone.</summary>
        Forbid = 0,

        /// <summary>Listed spots inside the zone (within the build radius) rank first and are taken on any ground but a narrow passage.</summary>
        Prefer = 1,
    }
}
