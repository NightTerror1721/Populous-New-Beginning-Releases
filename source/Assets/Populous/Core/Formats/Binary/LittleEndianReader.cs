using System;
using System.Buffers.Binary;

namespace Populous.Formats.Binary
{
    /// <summary>
    /// Sequential little-endian reader over a byte span. Every read checks the remaining length and throws
    /// <see cref="OriginalFormatException"/> with the source name and the absolute offset when the data is too short,
    /// so a wrong layout is reported where it goes wrong instead of producing garbage further on.
    /// </summary>
    /// <remarks>
    /// A <c>ref struct</c>: it lives on the stack and reads the caller's buffer directly (no copies). Pass it by
    /// <c>ref</c> to helper methods so they advance the same position.
    /// </remarks>
    public ref struct LittleEndianReader
    {
        private readonly ReadOnlySpan<byte> _data;
        private int _position;

        /// <summary>A reader positioned at offset 0 of <paramref name="data"/>.</summary>
        public LittleEndianReader(ReadOnlySpan<byte> data, string sourceName)
        {
            _data = data;
            _position = 0;
            SourceName = sourceName ?? "?";
        }

        /// <summary>Absolute offset of the next byte to read.</summary>
        public int Position => _position;

        /// <summary>Total length of the data.</summary>
        public int Length => _data.Length;

        /// <summary>Bytes left after <see cref="Position"/>.</summary>
        public int Remaining => _data.Length - _position;

        /// <summary>Name of the file, used in error messages.</summary>
        public string SourceName { get; }

        /// <summary>Reads one unsigned byte.</summary>
        public byte ReadByte()
        {
            Require(1);
            return _data[_position++];
        }

        /// <summary>Reads one signed byte.</summary>
        public sbyte ReadSByte() => unchecked((sbyte)ReadByte());

        /// <summary>Reads an unsigned 16-bit little-endian integer.</summary>
        public ushort ReadUInt16()
        {
            Require(2);
            ushort value = BinaryPrimitives.ReadUInt16LittleEndian(_data.Slice(_position, 2));
            _position += 2;
            return value;
        }

        /// <summary>Reads a signed 16-bit little-endian integer.</summary>
        public short ReadInt16() => unchecked((short)ReadUInt16());

        /// <summary>Reads an unsigned 32-bit little-endian integer.</summary>
        public uint ReadUInt32()
        {
            Require(4);
            uint value = BinaryPrimitives.ReadUInt32LittleEndian(_data.Slice(_position, 4));
            _position += 4;
            return value;
        }

        /// <summary>Reads a signed 32-bit little-endian integer.</summary>
        public int ReadInt32() => unchecked((int)ReadUInt32());

        /// <summary>Returns the next <paramref name="count"/> bytes as a slice of the data (no copy) and advances.</summary>
        public ReadOnlySpan<byte> ReadBytes(int count)
        {
            RequireCount(count);
            Require(count);
            ReadOnlySpan<byte> slice = _data.Slice(_position, count);
            _position += count;
            return slice;
        }

        /// <summary>Advances <paramref name="count"/> bytes without reading them.</summary>
        public void Skip(int count)
        {
            RequireCount(count);
            Require(count);
            _position += count;
        }

        /// <summary>Moves to an absolute offset, from 0 to <see cref="Length"/> (the end) inclusive.</summary>
        public void Seek(int absoluteOffset)
        {
            if (absoluteOffset < 0 || absoluteOffset > _data.Length)
            {
                throw Error("cannot seek to offset " + absoluteOffset + " (length " + _data.Length + ")");
            }

            _position = absoluteOffset;
        }

        /// <summary>
        /// Reads a fixed-size zero-terminated text field of <paramref name="byteCount"/> bytes and always advances by
        /// the whole field. Bytes are Latin-1 (the original's code page: byte value = character code); the text stops
        /// at the first zero byte.
        /// </summary>
        public string ReadFixedText(int byteCount)
        {
            ReadOnlySpan<byte> field = ReadBytes(byteCount);
            int length = field.IndexOf((byte)0);
            if (length < 0)
            {
                length = field.Length;
            }

            return Latin1(field.Slice(0, length));
        }

        /// <summary>Throws when the reader did not end exactly at the end of the data (catches wrong layouts).</summary>
        public void ExpectEnd()
        {
            if (_position != _data.Length)
            {
                throw Error("expected the end of the data, " + Remaining + " bytes left");
            }
        }

        /// <summary>Builds (does not throw) an exception located at the current offset.</summary>
        public OriginalFormatException Error(string message) => new OriginalFormatException(SourceName, _position, message);

        /// <summary>Builds (does not throw) an exception located at an explicit offset.</summary>
        public OriginalFormatException ErrorAt(int offset, string message) => new OriginalFormatException(SourceName, offset, message);

        /// <summary>Decodes bytes as Latin-1 (each byte is the character of the same code).</summary>
        internal static string Latin1(ReadOnlySpan<byte> bytes)
        {
            if (bytes.IsEmpty)
            {
                return string.Empty;
            }

            char[] chars = new char[bytes.Length];
            for (int i = 0; i < bytes.Length; i++)
            {
                chars[i] = (char)bytes[i];
            }

            return new string(chars);
        }

        private void Require(int count)
        {
            if (count > _data.Length - _position)
            {
                throw Error("needs " + count + " bytes, only " + Remaining + " left");
            }
        }

        private void RequireCount(int count)
        {
            if (count < 0)
            {
                throw Error("negative byte count " + count);
            }
        }
    }
}
