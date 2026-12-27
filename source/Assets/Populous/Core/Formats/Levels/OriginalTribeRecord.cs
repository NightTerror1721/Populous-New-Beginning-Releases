using System;

namespace Populous.Formats.Levels
{
    /// <summary>
    /// One 16-byte tribe record of a <c>levl*.dat</c>: a start position nobody reads ((1,1) … (4,4) in every shipped
    /// level; the shaman gives the real start) and 12 zero bytes. Kept so the decoder covers every byte.
    /// </summary>
    public readonly struct OriginalTribeRecord
    {
        private readonly byte[] _unused;

        /// <summary>A record.</summary>
        public OriginalTribeRecord(ushort startX, ushort startZ, byte[] unused)
        {
            StartX = startX;
            StartZ = startZ;
            _unused = unused ?? Array.Empty<byte>();
        }

        /// <summary>X in world units.</summary>
        public ushort StartX { get; }

        /// <summary>Z in world units.</summary>
        public ushort StartZ { get; }

        /// <summary>Bytes 4-15.</summary>
        public ReadOnlySpan<byte> Unused => _unused;
    }
}
