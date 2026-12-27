using System;

namespace Populous.Formats.Levels
{
    /// <summary>Decoded <c>levl*.hdr</c> (616 bytes). Mirrors the file; nothing is interpreted.</summary>
    public sealed class OriginalLevelHeader
    {
        /// <summary>Size of the file.</summary>
        public const int FileBytes = 616;

        /// <summary>Number of script markers.</summary>
        public const int MarkerCount = 256;

        /// <summary>Original tribes the header has slots for.</summary>
        public const int TribeSlots = 4;

        private readonly byte[] _computerScripts;
        private readonly byte[] _allianceMasks;
        private readonly ushort[] _markers;

        /// <summary>The decoded header (arrays are kept, not copied).</summary>
        public OriginalLevelHeader(OriginalAvailability defaultAvailability, string name, byte tribeCount, byte[] computerScripts,
            byte[] allianceMasks, byte landscape, byte objectBank, OriginalLevelFlags flags, byte padding, ushort[] markers,
            OriginalMapPos cameraPosition, ushort cameraAngle)
        {
            DefaultAvailability = defaultAvailability ?? throw new ArgumentNullException(nameof(defaultAvailability));
            Name = name ?? string.Empty;
            TribeCount = tribeCount;
            _computerScripts = Check(computerScripts, TribeSlots - 1, nameof(computerScripts));
            _allianceMasks = Check(allianceMasks, TribeSlots, nameof(allianceMasks));
            Landscape = landscape;
            ObjectBank = objectBank;
            Flags = flags;
            Padding = padding;
            _markers = markers ?? throw new ArgumentNullException(nameof(markers));
            if (markers.Length != MarkerCount)
            {
                throw new ArgumentException("a header has " + MarkerCount + " markers", nameof(markers));
            }

            CameraPosition = cameraPosition;
            CameraAngle = cameraAngle;
        }

        /// <summary>+0, 56 bytes: what every tribe can build and cast at the start.</summary>
        public OriginalAvailability DefaultAvailability { get; }

        /// <summary>+56, 32 bytes: the level name, e.g. "Level 1".</summary>
        public string Name { get; }

        /// <summary>+88: tribes in play (2 … 4); tribes 0 … TribeCount − 1 play.</summary>
        public byte TribeCount { get; }

        /// <summary>+89: number n of the AI script <c>cpscr&lt;n&gt;.dat</c> of original tribes 1, 2 and 3.</summary>
        public ReadOnlySpan<byte> ComputerScripts => _computerScripts;

        /// <summary>+92: default alliances, one bit mask per original tribe 0-3 (bit t = allied with tribe t).</summary>
        public ReadOnlySpan<byte> AllianceMasks => _allianceMasks;

        /// <summary>+96: world / landscape number, 0 … 35 (<see cref="LandscapeCode"/>).</summary>
        public byte Landscape { get; }

        /// <summary>+97: object bank (which set of building/scenery models the level uses).</summary>
        public byte ObjectBank { get; }

        /// <summary>+98: level flags.</summary>
        public OriginalLevelFlags Flags { get; }

        /// <summary>+99: unused byte (0 in every shipped level), kept for research.</summary>
        public byte Padding { get; }

        /// <summary>+100: the 256 raw marker words, each a <see cref="OriginalMapPos"/> (0 = not set).</summary>
        public ReadOnlySpan<ushort> Markers => _markers;

        /// <summary>Marker <paramref name="index"/> as a packed position.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not 0 … 255.</exception>
        public OriginalMapPos Marker(int index)
        {
            if ((uint)index >= (uint)_markers.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "a level has " + MarkerCount + " markers");
            }

            return new OriginalMapPos(_markers[index]);
        }

        /// <summary>+612: camera start position (the game uses the cell corner); 0 = the tribe's default.</summary>
        public OriginalMapPos CameraPosition { get; }

        /// <summary>+614: camera start angle, 0 … 2047; 0 = default.</summary>
        public ushort CameraAngle { get; }

        private static byte[] Check(byte[] values, int length, string name)
        {
            if (values == null)
            {
                throw new ArgumentNullException(name);
            }

            if (values.Length != length)
            {
                throw new ArgumentException(name + " must have " + length + " entries", name);
            }

            return values;
        }
    }
}
