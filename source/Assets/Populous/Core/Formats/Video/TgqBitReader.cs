using System;
using System.Buffers.Binary;

namespace Populous.Formats.Video
{
    /// <summary>Bits of a <c>.TGQ</c> picture: 32-bit little-endian words, each from its highest bit. Past the end it gives zeros.</summary>
    internal ref struct TgqBitReader
    {
        private readonly ReadOnlySpan<byte> _data;
        private int _position;

        public TgqBitReader(ReadOnlySpan<byte> data)
        {
            _data = data;
            _position = 0;
        }

        /// <summary>True when more bits were taken than there are.</summary>
        public bool IsPastEnd => _position > _data.Length * 8;

        /// <summary>Bits taken.</summary>
        public int Position => _position;

        /// <summary>The next <paramref name="count"/> bits (1 … 25), without taking them.</summary>
        public int Peek(int count)
        {
            int word = (_position >> 5) * 4;
            ulong bits = ((ulong)Word(word) << 32) | Word(word + 4);
            return (int)((bits << (_position & 31)) >> (64 - count));
        }

        /// <summary>Takes <paramref name="count"/> bits.</summary>
        public void Skip(int count) => _position += count;

        /// <summary>Takes and gives the next <paramref name="count"/> bits (1 … 25).</summary>
        public int Read(int count)
        {
            int bits = Peek(count);
            _position += count;
            return bits;
        }

        private uint Word(int offset) =>
            offset <= _data.Length - 4 ? BinaryPrimitives.ReadUInt32LittleEndian(_data.Slice(offset)) : 0u;
    }
}
