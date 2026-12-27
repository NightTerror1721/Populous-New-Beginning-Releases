namespace Populous.Data.Levels
{
    /// <summary>Who controls a tribe at the start of a level. Backed by code (input vs. scripts), so a closed set.</summary>
    public enum TribeControl : byte
    {
        /// <summary>A human player.</summary>
        Human = 0,

        /// <summary>The computer: its tribe scripts (one of them its AI) decide.</summary>
        Computer = 1,
    }
}
