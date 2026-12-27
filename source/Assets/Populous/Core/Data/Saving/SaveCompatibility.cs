namespace Populous.Data.Saving
{
    /// <summary>
    /// Whether a save can be loaded by this build (plan F17.3 L9: anything but <see cref="Ok"/> refuses). A save of an older
    /// build or other content is <see cref="Ok"/> (it is converted); only what cannot be converted refuses.
    /// </summary>
    public enum SaveCompatibility : byte
    {
        /// <summary>Loads.</summary>
        Ok = 0,

        /// <summary>No longer given (another version or other content converts); kept so the value stays.</summary>
        ContentChanged = 1,

        /// <summary>A mod the save used is not active.</summary>
        ModMissing = 2,

        /// <summary>A level script changed since the save.</summary>
        ScriptChanged = 3,

        /// <summary>Written by a newer build (format version above this one's).</summary>
        NewerFormat = 4,

        /// <summary>Written in a format version this build no longer reads.</summary>
        OlderFormat = 5,

        /// <summary>The file is broken.</summary>
        Corrupt = 6,
    }
}
