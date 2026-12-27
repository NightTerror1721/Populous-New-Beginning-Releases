namespace Populous.Data.Definitions
{
    /// <summary>The kinds of definition that carry an <c>ai</c> block.</summary>
    public enum AiContentKind : byte
    {
        /// <summary><c>units</c>.</summary>
        Unit = 0,
        /// <summary><c>buildings</c>.</summary>
        Building = 1,
        /// <summary><c>spells</c>.</summary>
        Spell = 2,
        /// <summary><c>vehicles</c>.</summary>
        Vehicle = 3,
    }
}
