using System;

namespace Populous.Formats.Levels
{
    /// <summary>
    /// The original's packed cell position ("MapPosXZ"): one <c>u16</c> with X in the low byte and Z in the high byte,
    /// each byte = world coordinate &gt;&gt; 8, i.e. twice the cell index (the files always hold even bytes).
    /// Used by the header's markers and camera start.
    /// </summary>
    public readonly struct OriginalMapPos : IEquatable<OriginalMapPos>
    {
        /// <summary>Wraps a raw word.</summary>
        public OriginalMapPos(ushort raw)
        {
            Raw = raw;
        }

        /// <summary>The raw word.</summary>
        public ushort Raw { get; }

        /// <summary>Low byte: X in units of 256 world units.</summary>
        public byte X => (byte)(Raw & 0xFF);

        /// <summary>High byte: Z in units of 256 world units.</summary>
        public byte Z => (byte)(Raw >> 8);

        /// <summary>Cell column (X / 2).</summary>
        public int CellX => X >> 1;

        /// <summary>Cell row (Z / 2).</summary>
        public int CellZ => Z >> 1;

        /// <summary>True for 0, which the game reads as "not set".</summary>
        public bool IsZero => Raw == 0;

        /// <inheritdoc />
        public bool Equals(OriginalMapPos other) => Raw == other.Raw;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is OriginalMapPos other && Raw == other.Raw;

        /// <inheritdoc />
        public override int GetHashCode() => Raw;

        /// <summary>"(cx, cz)" in cells (allocates).</summary>
        public override string ToString() => "(" + CellX + ", " + CellZ + ")";
    }
}
