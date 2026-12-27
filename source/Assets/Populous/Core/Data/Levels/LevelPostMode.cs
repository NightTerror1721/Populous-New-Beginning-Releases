namespace Populous.Data.Levels
{
    /// <summary>How the computer keeps a level-defined post (same values as the AI's post modes).</summary>
    public enum LevelPostMode : byte
    {
        /// <summary>The AI may move or resize it.</summary>
        Auto = 0,

        /// <summary>Kept and remade while possible.</summary>
        Keep = 1,

        /// <summary>Staffed once, never remade.</summary>
        Once = 2,
    }
}
