namespace Populous.Data.Content
{
    /// <summary>
    /// The two encodings of the same document (plan F2, Q16): indented JSON is the source reviewed in the repository,
    /// the binary <c>.bjson</c> container is what the game loads. Only fields with a better binary form differ
    /// (the heights of a level).
    /// </summary>
    public enum ContentEncoding : byte
    {
        /// <summary>Indented JSON text.</summary>
        Json = 0,

        /// <summary>BinJson2 container (<c>.bjson</c>).</summary>
        Binary = 1,
    }
}
