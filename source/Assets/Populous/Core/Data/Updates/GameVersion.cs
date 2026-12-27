using System;
using System.Globalization;

namespace Populous.Data.Updates
{
    /// <summary>
    /// A version of the game (<c>0.1.2</c>), ordered part by part. A leading <c>v</c> (the release's tag) and a missing last part
    /// are accepted; a suffix (<c>0.2.0-beta</c>) makes it a preview, which comes before the version of the same number.
    /// </summary>
    public readonly struct GameVersion : IComparable<GameVersion>, IEquatable<GameVersion>
    {
        /// <summary>A version by its parts.</summary>
        public GameVersion(int major, int minor, int patch, bool preview = false)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
            Preview = preview;
        }

        /// <summary>First part.</summary>
        public int Major { get; }

        /// <summary>Second part.</summary>
        public int Minor { get; }

        /// <summary>Third part.</summary>
        public int Patch { get; }

        /// <summary>True for a version with a suffix.</summary>
        public bool Preview { get; }

        /// <summary>Reads <paramref name="text"/>; false when it is not a version.</summary>
        public static bool TryParse(string text, out GameVersion version)
        {
            version = default;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            int start = text[0] == 'v' || text[0] == 'V' ? 1 : 0;
            int dash = text.IndexOf('-', start);
            string[] parts = text.Substring(start, (dash < 0 ? text.Length : dash) - start).Split('.');
            if (parts.Length < 2 || parts.Length > 3)
            {
                return false;
            }

            int patch = 0;
            if (!TryPart(parts[0], out int major) || !TryPart(parts[1], out int minor) || (parts.Length == 3 && !TryPart(parts[2], out patch)))
            {
                return false;
            }

            version = new GameVersion(major, minor, patch, dash >= 0);
            return true;
        }

        /// <inheritdoc/>
        public int CompareTo(GameVersion other)
        {
            int c = Major.CompareTo(other.Major);
            c = c != 0 ? c : Minor.CompareTo(other.Minor);
            c = c != 0 ? c : Patch.CompareTo(other.Patch);
            return c != 0 ? c : other.Preview.CompareTo(Preview);
        }

        /// <inheritdoc/>
        public bool Equals(GameVersion other) => CompareTo(other) == 0;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is GameVersion other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (((Major * 397) ^ Minor) * 397) ^ Patch;

        /// <summary>The three parts, without suffix.</summary>
        public override string ToString() =>
            Major.ToString(CultureInfo.InvariantCulture) + "." + Minor.ToString(CultureInfo.InvariantCulture) + "." + Patch.ToString(CultureInfo.InvariantCulture);

        /// <summary>Earlier than.</summary>
        public static bool operator <(GameVersion a, GameVersion b) => a.CompareTo(b) < 0;

        /// <summary>Later than.</summary>
        public static bool operator >(GameVersion a, GameVersion b) => a.CompareTo(b) > 0;

        private static bool TryPart(string text, out int value) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
