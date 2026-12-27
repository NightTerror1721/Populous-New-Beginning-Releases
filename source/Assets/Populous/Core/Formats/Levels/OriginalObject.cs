using System;

namespace Populous.Formats.Levels
{
    /// <summary>
    /// One non-empty 55-byte object record of a <c>levl*.dat</c>, as in the file. The 48 per-type bytes are kept as they are;
    /// <see cref="Byte"/>, <see cref="UInt16"/> and <see cref="Int32"/> read them by their <b>record</b> offset (+7 … +54), the
    /// offsets the documentation uses, and the typed views (<see cref="OriginalDiscovery"/>, <see cref="OriginalTrigger"/>)
    /// name them.
    /// </summary>
    public readonly struct OriginalObject
    {
        /// <summary>Record offset of the first per-type byte.</summary>
        public const int DataOffset = LevelFileLayout.ObjectDataOffset;

        /// <summary>Owner value meaning "nobody".</summary>
        public const byte NoOwner = 255;

        private readonly byte[] _data;

        /// <summary>A record.</summary>
        /// <exception cref="ArgumentException"><paramref name="data"/> is not 48 bytes.</exception>
        public OriginalObject(int recordIndex, byte model, OriginalObjectType type, byte owner, ushort x, ushort z, byte[] data)
        {
            if (data == null || data.Length != LevelFileLayout.ObjectDataBytes)
            {
                throw new ArgumentException("an object record has " + LevelFileLayout.ObjectDataBytes + " per-type bytes", nameof(data));
            }

            RecordIndex = recordIndex;
            Model = model;
            Type = type;
            Owner = owner;
            X = x;
            Z = z;
            _data = data;
        }

        /// <summary>0 … 1,999 in the file. Triggers name objects by <see cref="RecordNumber"/>.</summary>
        public int RecordIndex { get; }

        /// <summary>The record number the original uses in trigger links: <see cref="RecordIndex"/> + 1.</summary>
        public int RecordNumber => RecordIndex + 1;

        /// <summary>Model; its meaning depends on <see cref="Type"/>.</summary>
        public byte Model { get; }

        /// <summary>Type.</summary>
        public OriginalObjectType Type { get; }

        /// <summary>Original tribe 0 … 3, or <see cref="NoOwner"/>.</summary>
        public byte Owner { get; }

        /// <summary>X in world units (512 per cell).</summary>
        public ushort X { get; }

        /// <summary>Z in world units.</summary>
        public ushort Z { get; }

        /// <summary>The 48 per-type bytes (record offsets +7 … +54).</summary>
        public ReadOnlySpan<byte> Data => _data;

        /// <summary>The byte at record offset <paramref name="recordOffset"/>.</summary>
        public byte Byte(int recordOffset) => _data[Index(recordOffset, 1)];

        /// <summary>The little-endian <c>u16</c> at record offset <paramref name="recordOffset"/>.</summary>
        public ushort UInt16(int recordOffset)
        {
            int i = Index(recordOffset, 2);
            return (ushort)(_data[i] | (_data[i + 1] << 8));
        }

        /// <summary>The little-endian <c>i32</c> at record offset <paramref name="recordOffset"/>.</summary>
        public int Int32(int recordOffset)
        {
            int i = Index(recordOffset, 4);
            return _data[i] | (_data[i + 1] << 8) | (_data[i + 2] << 16) | (_data[i + 3] << 24);
        }

        /// <inheritdoc />
        public override string ToString() => "record " + RecordNumber + " (" + Type + " " + Model + ", owner " + Owner + ", " + X + ", " + Z + ")";

        private static int Index(int recordOffset, int size)
        {
            int index = recordOffset - DataOffset;
            if (index < 0 || index + size > LevelFileLayout.ObjectDataBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(recordOffset), recordOffset, "per-type data spans record offsets +7 … +54");
            }

            return index;
        }
    }
}
