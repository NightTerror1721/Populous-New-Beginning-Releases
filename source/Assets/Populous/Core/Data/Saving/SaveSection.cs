namespace Populous.Data.Saving
{
    /// <summary>A section this build does not know, kept as read so a rewrite does not lose it (plan F17.3 §3.3).</summary>
    public sealed class SaveSection
    {
        /// <summary>A raw section.</summary>
        public SaveSection(string name, uint version, byte[] bytes)
        {
            Name = name;
            Version = version;
            Bytes = bytes;
        }

        /// <summary>Section name.</summary>
        public string Name { get; }

        /// <summary>Its version.</summary>
        public uint Version { get; }

        /// <summary>Its encoded value.</summary>
        public byte[] Bytes { get; }
    }
}
