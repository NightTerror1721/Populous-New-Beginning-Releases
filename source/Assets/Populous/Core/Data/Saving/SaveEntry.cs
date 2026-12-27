namespace Populous.Data.Saving
{
    /// <summary>One file of a saves folder as the Load panel lists it (plan F17.3 §3.9): a broken file stays listed with its error.</summary>
    public sealed class SaveEntry
    {
        /// <summary>An entry.</summary>
        public SaveEntry(string path, long bytes, long modifiedUtcTicks, SaveHeader header, int formatVersion, string error)
        {
            Path = path;
            Bytes = bytes;
            ModifiedUtcTicks = modifiedUtcTicks;
            Header = header;
            FormatVersion = formatVersion;
            Error = error;
        }

        /// <summary>Full path of the file.</summary>
        public string Path { get; }

        /// <summary>File name without the extension.</summary>
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

        /// <summary>File size (L11).</summary>
        public long Bytes { get; }

        /// <summary>Last write time (UTC, .NET ticks).</summary>
        public long ModifiedUtcTicks { get; }

        /// <summary>The header, or null when the file could not be read.</summary>
        public SaveHeader Header { get; }

        /// <summary>Layout version of the file (0 when unreadable).</summary>
        public int FormatVersion { get; }

        /// <summary>Why the file could not be read, or null.</summary>
        public string Error { get; }

        /// <summary>True when the header read.</summary>
        public bool IsReadable => Header != null;

        /// <summary>Time to sort by: when saved by the header, else the file's time.</summary>
        public long SortTicks => Header != null && Header.SavedUtcTicks > 0 ? Header.SavedUtcTicks : ModifiedUtcTicks;
    }
}
