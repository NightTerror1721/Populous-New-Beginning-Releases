namespace Populous.Data.Saving
{
    /// <summary>Who made a save (plan F17.3 L3): the Load panel shows it as a badge.</summary>
    public enum SaveOrigin : byte
    {
        /// <summary>From the Save screen.</summary>
        Manual = 1,

        /// <summary>The quick-save key.</summary>
        Quick = 2,

        /// <summary>The autosave timer or a level start.</summary>
        Auto = 3,
    }
}
