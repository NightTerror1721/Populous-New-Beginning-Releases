namespace Populous.Conversion.Install
{
    /// <summary>Why an import stopped, as far as the player can do something about it.</summary>
    public enum ImportFailure
    {
        /// <summary>It did not.</summary>
        None,

        /// <summary>The copy lacks a file.</summary>
        MissingFile,

        /// <summary>A file of the copy is damaged.</summary>
        DamagedFile,

        /// <summary>The disk of the player's data is full.</summary>
        DiskFull,

        /// <summary>A file could not be read or written.</summary>
        NoAccess,

        /// <summary>Anything else: a fault of ours.</summary>
        Unexpected,
    }
}
