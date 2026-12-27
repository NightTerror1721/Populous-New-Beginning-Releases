namespace Populous.Data.Levels
{
    /// <summary>The lists of a level a <see cref="LevelElementRef"/> can point into.</summary>
    public enum LevelElementKind : byte
    {
        /// <summary><see cref="LevelDefinition.Placements"/>.</summary>
        Placement = 0,

        // 1 was the discoveries of level format 1; they are reward pieces of triggers since F10.7.

        /// <summary><see cref="LevelDefinition.Triggers"/>.</summary>
        Trigger = 2,
    }
}
