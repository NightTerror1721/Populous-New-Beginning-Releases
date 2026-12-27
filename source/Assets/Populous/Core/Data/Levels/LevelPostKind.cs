namespace Populous.Data.Levels
{
    /// <summary>Kind of a level-defined defence post.</summary>
    public enum LevelPostKind : byte
    {
        /// <summary>Units guard <see cref="LevelPost.Cell"/>.</summary>
        Guard = 0,

        /// <summary>Units walk between <see cref="LevelPost.Cell"/> and <see cref="LevelPost.To"/>.</summary>
        Patrol = 1,
    }
}
