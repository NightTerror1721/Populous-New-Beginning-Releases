using System;

namespace Populous.Formats.Animations
{
    /// <summary>
    /// Which variant elements of a frame are drawn: elements of kind ≥ 2 are drawn only when their kind is <see cref="Group"/>
    /// and their tag is <see cref="Version"/>. Group 0 draws none of them.
    /// </summary>
    public readonly struct PersonVariant : IEquatable<PersonVariant>
    {
        public PersonVariant(int group, int version)
        {
            Group = group;
            Version = version;
        }

        /// <summary>The kind of variant elements drawn; 0 = none.</summary>
        public int Group { get; }

        /// <summary>The tag those elements must have.</summary>
        public int Version { get; }

        /// <summary>No variant elements: the shared body only (braves, shamans, wild people).</summary>
        public static PersonVariant Brave => new PersonVariant(0, 0);

        public bool Equals(PersonVariant other) => Group == other.Group && Version == other.Version;

        public override bool Equals(object obj) => obj is PersonVariant other && Equals(other);

        public override int GetHashCode() => (Group * 397) ^ Version;

        public override string ToString() => "(" + Group + ", " + Version + ")";
    }
}
