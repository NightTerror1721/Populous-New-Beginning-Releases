using BinJson2;

namespace Populous.Data.Content
{
    /// <summary>Read limits of BinJson2 for each <see cref="ContentTrust"/>, so a hostile file fails before it allocates much.</summary>
    public static class ContentLimits
    {
        private const long MiB = 1024 * 1024;

        /// <summary>Limits for <paramref name="trust"/>.</summary>
        public static BJReadLimits For(ContentTrust trust) =>
            trust == ContentTrust.Official
                ? BJReadLimits.Trusted
                : BJReadLimits.Pack.WithMaxDecodedBytes(4 * MiB).WithMaxDepth(16).WithMaxBinaryBytes((int)(1 * MiB));
    }
}
