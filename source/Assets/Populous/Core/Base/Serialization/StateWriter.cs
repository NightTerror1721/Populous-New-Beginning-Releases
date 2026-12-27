using System;
using System.Text;

namespace Populous.Core.Serialization
{
    /// <summary>
    /// Little-endian binary writer of saved state (plan F17.3 S.1). The buffer grows by doubling and is kept by
    /// <see cref="Reset"/>, so one writer serves every save of a session. Blocks (<see cref="BeginBlock"/>) carry a
    /// name, a version and their length, so a reader can check it is in the right place and that it read all of it.
    /// </summary>
    public sealed class StateWriter
    {
        private byte[] _buffer;
        private int _length;
        private int[] _blockStarts = new int[16];
        private int _depth;

        /// <summary>Creates a writer with <paramref name="capacity"/> bytes to start with.</summary>
        public StateWriter(int capacity = 4096)
        {
            _buffer = new byte[Math.Max(16, capacity)];
        }

        /// <summary>Bytes written so far.</summary>
        public int Length => _length;

        /// <summary>The bytes written so far.</summary>
        public ReadOnlySpan<byte> Written => new ReadOnlySpan<byte>(_buffer, 0, _length);

        /// <summary>A copy of the bytes written so far.</summary>
        public byte[] ToArray() => Written.ToArray();

        /// <summary>Empties the writer, keeping its buffer.</summary>
        public void Reset()
        {
            _length = 0;
            _depth = 0;
        }

        /// <summary>Writes a byte.</summary>
        public void Add(byte value)
        {
            Ensure(1);
            _buffer[_length++] = value;
        }

        /// <summary>Writes a boolean as one byte (0 or 1).</summary>
        public void Add(bool value) => Add(value ? (byte)1 : (byte)0);

        /// <summary>Writes 2 bytes.</summary>
        public void Add(ushort value)
        {
            Ensure(2);
            _buffer[_length] = (byte)value;
            _buffer[_length + 1] = (byte)(value >> 8);
            _length += 2;
        }

        /// <summary>Writes 4 bytes.</summary>
        public void Add(uint value)
        {
            Ensure(4);
            _buffer[_length] = (byte)value;
            _buffer[_length + 1] = (byte)(value >> 8);
            _buffer[_length + 2] = (byte)(value >> 16);
            _buffer[_length + 3] = (byte)(value >> 24);
            _length += 4;
        }

        /// <summary>Writes 4 bytes.</summary>
        public void Add(int value) => Add(unchecked((uint)value));

        /// <summary>Writes 8 bytes.</summary>
        public void Add(ulong value)
        {
            Add((uint)value);
            Add((uint)(value >> 32));
        }

        /// <summary>Writes 8 bytes.</summary>
        public void Add(long value) => Add(unchecked((ulong)value));

        /// <summary>Writes a string as its UTF-8 length and bytes; null is length −1.</summary>
        public void Add(string value)
        {
            if (value == null)
            {
                Add(-1);
                return;
            }

            int count = Encoding.UTF8.GetByteCount(value);
            Add(count);
            Ensure(count);
            _length += Encoding.UTF8.GetBytes(value, 0, value.Length, _buffer, _length);
        }

        /// <summary>Writes raw bytes with their count first.</summary>
        public void AddBytes(ReadOnlySpan<byte> bytes)
        {
            Add(bytes.Length);
            Ensure(bytes.Length);
            bytes.CopyTo(new Span<byte>(_buffer, _length, bytes.Length));
            _length += bytes.Length;
        }

        /// <summary>Starts a block named <paramref name="name"/>; close it with <see cref="EndBlock"/>.</summary>
        public void BeginBlock(string name, ushort version)
        {
            Add(name);
            Add(version);
            if (_depth == _blockStarts.Length)
            {
                Array.Resize(ref _blockStarts, _depth * 2);
            }

            _blockStarts[_depth++] = _length;
            Add(0); // length, patched by EndBlock
        }

        /// <summary>Closes the innermost block and writes its length.</summary>
        public void EndBlock()
        {
            if (_depth == 0)
            {
                throw new InvalidOperationException("no block is open");
            }

            int at = _blockStarts[--_depth];
            int length = _length - at - 4;
            _buffer[at] = (byte)length;
            _buffer[at + 1] = (byte)(length >> 8);
            _buffer[at + 2] = (byte)(length >> 16);
            _buffer[at + 3] = (byte)(length >> 24);
        }

        private void Ensure(int extra)
        {
            if (_length + extra <= _buffer.Length)
            {
                return;
            }

            int size = _buffer.Length;
            while (size < _length + extra)
            {
                size = checked(size * 2);
            }

            Array.Resize(ref _buffer, size);
        }
    }
}
