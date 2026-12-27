namespace Populous.Editor.Build
{
    /// <summary>One thing a build holds: the project file it was made from and its kind.</summary>
    internal readonly struct PackedFile
    {
        /// <summary>One of kind <paramref name="type"/> made from <paramref name="path"/> (empty: Unity does not say).</summary>
        public PackedFile(string path, string type)
        {
            Path = path ?? string.Empty;
            Type = type;
        }

        /// <summary>Project path of its source, or empty.</summary>
        public string Path { get; }

        /// <summary>Name of its Unity class.</summary>
        public string Type { get; }
    }
}
