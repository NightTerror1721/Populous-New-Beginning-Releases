using System;
using System.Buffers.Binary;

namespace Populous.Simulation.Commands
{
    /// <summary>Reads back what a <see cref="CommandBlobWriter"/> wrote, in the same order. Reading past the end gives 0.</summary>
    public ref struct CommandBlobReader
    {
        private readonly ReadOnlySpan<byte> _blob;
        private int _position;

        /// <summary>A reader over <paramref name="blob"/>.</summary>
        public CommandBlobReader(ReadOnlySpan<byte> blob)
        {
            _blob = blob;
            _position = 0;
        }

        /// <summary>Bytes not read yet.</summary>
        public int Remaining => _blob.Length - _position;

        /// <summary>The next 32-bit integer.</summary>
        public int ReadInt()
        {
            if (Remaining < 4)
            {
                _position = _blob.Length;
                return 0;
            }

            int value = BinaryPrimitives.ReadInt32LittleEndian(_blob.Slice(_position, 4));
            _position += 4;
            return value;
        }

        /// <summary>The next 64-bit integer.</summary>
        public long ReadLong()
        {
            if (Remaining < 8)
            {
                _position = _blob.Length;
                return 0;
            }

            long value = BinaryPrimitives.ReadInt64LittleEndian(_blob.Slice(_position, 8));
            _position += 8;
            return value;
        }
    }
}
