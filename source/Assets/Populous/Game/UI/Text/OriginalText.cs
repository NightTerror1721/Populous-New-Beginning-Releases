namespace Populous.UI.Text
{
    /// <summary>Keys of the original game's texts: string <c>n</c> of <c>language/langNN.dat</c> is <c>Original/orig.n</c>.</summary>
    public static class OriginalText
    {
        /// <summary>Prefix of the entries.</summary>
        public const string Prefix = "orig.";

        /// <summary>The key of original string <paramref name="originalId"/> (allocates its entry name: keep the key).</summary>
        public static TextKey Id(int originalId) => new TextKey(TextKey.OriginalTable, Prefix + originalId);
    }
}
