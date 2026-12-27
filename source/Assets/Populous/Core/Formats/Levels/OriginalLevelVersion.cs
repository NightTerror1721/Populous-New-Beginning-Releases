namespace Populous.Formats.Levels
{
    /// <summary>Decoded <c>levl*.ver</c> (68 bytes): format version, editor name and build date.</summary>
    public sealed class OriginalLevelVersion
    {
        /// <summary>The decoded file.</summary>
        public OriginalLevelVersion(byte version, string tool, string buildDate)
        {
            Version = version;
            Tool = tool ?? string.Empty;
            BuildDate = buildDate ?? string.Empty;
        }

        /// <summary>The version every shipped level has.</summary>
        public static OriginalLevelVersion Default { get; } = new OriginalLevelVersion(11, string.Empty, string.Empty);

        /// <summary>Format version (11 in all 82 shipped levels).</summary>
        public byte Version { get; }

        /// <summary>Name of the tool that saved the level, e.g. "ALACN Populous World Editor".</summary>
        public string Tool { get; }

        /// <summary>Build date of that tool, e.g. "Jul 31 2005, 08:05:21".</summary>
        public string BuildDate { get; }

        /// <summary>The <c>.dat</c> stores objects (version 10 or later); older files hold only heights.</summary>
        public bool HasObjects => Version >= LevelFileLayout.MinVersionWithObjects;

        /// <summary>The <c>.dat</c> ends with the 150-byte tail (version above 10).</summary>
        public bool HasTail => Version > LevelFileLayout.MinVersionWithObjects;
    }
}
