using System;

namespace Populous.Data.Levels
{
    /// <summary>
    /// Provenance of a level, for people and tools; the game never reads it. Kind "original" with the original file
    /// name (<c>levl2001</c>), or "authored" for levels made with our tools.
    /// </summary>
    public readonly struct LevelSource : IEquatable<LevelSource>
    {
        /// <summary>A level converted from the original game.</summary>
        public const string OriginalKind = "original";

        /// <summary>A level made with our own tools.</summary>
        public const string AuthoredKind = "authored";

        /// <summary>A provenance record.</summary>
        public LevelSource(string kind, string reference)
        {
            if (string.IsNullOrEmpty(kind))
            {
                throw new ArgumentException("a level source needs a kind", nameof(kind));
            }

            Kind = kind;
            Reference = reference ?? string.Empty;
        }

        /// <summary>"original", "authored" or a tool's own kind.</summary>
        public string Kind { get; }

        /// <summary>File or document it came from; may be "".</summary>
        public string Reference { get; }

        /// <inheritdoc />
        public bool Equals(LevelSource other) =>
            string.Equals(Kind, other.Kind, StringComparison.Ordinal) && string.Equals(Reference, other.Reference, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is LevelSource other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Kind == null ? 0 : StringComparer.Ordinal.GetHashCode(Kind);
    }
}
