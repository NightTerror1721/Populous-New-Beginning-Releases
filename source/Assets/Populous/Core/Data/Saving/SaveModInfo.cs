namespace Populous.Data.Saving
{
    /// <summary>A mod that was active when the match was saved (plan F17.3 §3.4 A).</summary>
    public sealed class SaveModInfo
    {
        /// <summary>A mod.</summary>
        public SaveModInfo(string id, string version, string hash)
        {
            Id = id ?? string.Empty;
            Version = version ?? string.Empty;
            Hash = hash ?? string.Empty;
        }

        /// <summary>Mod id.</summary>
        public string Id { get; }

        /// <summary>Mod version.</summary>
        public string Version { get; }

        /// <summary>Hash of the mod's files.</summary>
        public string Hash { get; }
    }
}
