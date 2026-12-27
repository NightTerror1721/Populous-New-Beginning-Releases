namespace Populous.Conversion.Pack
{
    /// <summary>How far a build is.</summary>
    public readonly struct PackProgress
    {
        /// <summary>A moment of a build.</summary>
        public PackProgress(string family, int done, int total)
        {
            Family = family;
            Done = done;
            Total = total;
        }

        /// <summary>The family being made, or null at the end.</summary>
        public string Family { get; }

        /// <summary>Weight of the families made.</summary>
        public int Done { get; }

        /// <summary>Weight of all the families to make.</summary>
        public int Total { get; }
    }
}
