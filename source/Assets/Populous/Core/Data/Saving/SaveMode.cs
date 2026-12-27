namespace Populous.Data.Saving
{
    /// <summary>The game mode a save belongs to (plan F17.3 §3.2): it picks the folder and the mode section.</summary>
    public enum SaveMode : byte
    {
        /// <summary>A skirmish (the setup rides in the file).</summary>
        Skirmish = 1,

        /// <summary>A campaign (specified, campaign phase).</summary>
        Campaign = 2,

        /// <summary>A single level played from the level list (no campaign around it).</summary>
        Level = 3,
    }
}
