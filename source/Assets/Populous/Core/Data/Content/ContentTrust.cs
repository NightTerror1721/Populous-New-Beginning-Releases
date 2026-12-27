namespace Populous.Data.Content
{
    /// <summary>How much a content file is trusted. Decides the read limits and how strict the reader is.</summary>
    public enum ContentTrust : byte
    {
        /// <summary>Content of the game itself (the repository): generous limits, unknown fields ignored (forward compatibility).</summary>
        Official = 0,

        /// <summary>Mods and downloaded files: tight limits, unknown fields rejected.</summary>
        Untrusted = 1,
    }
}
