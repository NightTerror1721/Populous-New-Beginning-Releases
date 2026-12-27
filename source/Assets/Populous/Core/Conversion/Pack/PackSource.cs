using System;

namespace Populous.Conversion.Pack
{
    /// <summary>The copy a pack was made from.</summary>
    public readonly struct PackSource : IEquatable<PackSource>
    {
        /// <summary>A copy.</summary>
        public PackSource(string edition, bool patched)
        {
            Edition = edition ?? throw new ArgumentNullException(nameof(edition));
            Patched = patched;
        }

        /// <summary>"gog", "steam"…</summary>
        public string Edition { get; }

        /// <summary>True when it has the community's 1.5 patch.</summary>
        public bool Patched { get; }

        /// <inheritdoc/>
        public bool Equals(PackSource other) => string.Equals(Edition, other.Edition, StringComparison.Ordinal) && Patched == other.Patched;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is PackSource other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (Edition == null ? 0 : StringComparer.Ordinal.GetHashCode(Edition) * 2) + (Patched ? 1 : 0);
    }
}
