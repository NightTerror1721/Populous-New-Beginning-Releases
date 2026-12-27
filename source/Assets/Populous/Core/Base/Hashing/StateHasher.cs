using System;
using Populous.Core.Mathematics;

namespace Populous.Core.Hashing
{
    /// <summary>
    /// Streaming xxHash32 over 32-bit little-endian words: a fast fingerprint of the simulation state, to compare two
    /// runs tick by tick (determinism tests, replays, desync detection). Feeding the words w0…wn gives the same result
    /// as the reference XXH32 over their bytes. Mutable struct: create it, pass it by <c>ref</c>, call
    /// <see cref="Finish"/> when done (it can be called mid-stream). Allocation-free. <c>default(StateHasher)</c> and
    /// <c>new StateHasher()</c> are the same hasher as <c>new StateHasher(0)</c>: the lanes are seeded lazily, at the
    /// first full stripe, so no way of creating it skips the seeding.
    /// </summary>
    public struct StateHasher
    {
        private const uint Prime1 = 2654435761u;
        private const uint Prime2 = 2246822519u;
        private const uint Prime3 = 3266489917u;
        private const uint Prime4 = 668265263u;
        private const uint Prime5 = 374761393u;

        private uint _v1;
        private uint _v2;
        private uint _v3;
        private uint _v4;
        private uint _buffer0;
        private uint _buffer1;
        private uint _buffer2;
        private int _buffered;
        private uint _totalBytes;
        private bool _lanesSeeded;
        private readonly uint _seed;

        /// <summary>A hasher with no input yet.</summary>
        public StateHasher(uint seed)
        {
            _seed = seed;
            _v1 = 0;
            _v2 = 0;
            _v3 = 0;
            _v4 = 0;
            _lanesSeeded = false;
            _buffer0 = 0;
            _buffer1 = 0;
            _buffer2 = 0;
            _buffered = 0;
            _totalBytes = 0;
        }

        /// <summary>Adds one 32-bit word: the primitive every other overload uses.</summary>
        public void Add(uint value)
        {
            _totalBytes = unchecked(_totalBytes + 4);
            switch (_buffered)
            {
                case 0:
                    _buffer0 = value;
                    _buffered = 1;
                    break;
                case 1:
                    _buffer1 = value;
                    _buffered = 2;
                    break;
                case 2:
                    _buffer2 = value;
                    _buffered = 3;
                    break;
                default:
                    // A full 16-byte stripe: one round per lane. The lanes are seeded here, on the first stripe,
                    // so default(StateHasher) behaves exactly like new StateHasher(0).
                    if (!_lanesSeeded)
                    {
                        SeedLanes();
                    }
                    _v1 = Round(_v1, _buffer0);
                    _v2 = Round(_v2, _buffer1);
                    _v3 = Round(_v3, _buffer2);
                    _v4 = Round(_v4, value);
                    _buffered = 0;
                    break;
            }
        }

        /// <summary>Adds an int as one word.</summary>
        public void Add(int value) => Add(unchecked((uint)value));

        /// <summary>Adds a long as two words: low, then high.</summary>
        public void Add(long value) => Add(unchecked((ulong)value));

        /// <summary>Adds a ulong as two words: low, then high.</summary>
        public void Add(ulong value)
        {
            Add((uint)value);
            Add((uint)(value >> 32));
        }

        /// <summary>Adds a bool as the word 0 or 1.</summary>
        public void Add(bool value) => Add(value ? 1u : 0u);

        /// <summary>Adds a fixed-point number as its raw word.</summary>
        public void Add(Fixed32 value) => Add(value.Raw);

        /// <summary>Adds every int, in order.</summary>
        public void Add(ReadOnlySpan<int> values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                Add(unchecked((uint)values[i]));
            }
        }

        /// <summary>Adds every uint, in order.</summary>
        public void Add(ReadOnlySpan<uint> values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                Add(values[i]);
            }
        }

        /// <summary>
        /// Adds bytes: first their count as a word, then 4 bytes per word, little-endian, the last word zero-padded.
        /// The count makes padding unambiguous: [1] and [1, 0] hash differently.
        /// </summary>
        public void Add(ReadOnlySpan<byte> values)
        {
            Add(values.Length);
            int i = 0;
            for (; i + 4 <= values.Length; i += 4)
            {
                Add(values[i] | ((uint)values[i + 1] << 8) | ((uint)values[i + 2] << 16) | ((uint)values[i + 3] << 24));
            }

            if (i < values.Length)
            {
                uint last = 0;
                for (int shift = 0; i < values.Length; i++, shift += 8)
                {
                    last |= (uint)values[i] << shift;
                }
                Add(last);
            }
        }

        /// <summary>Lets the value add its own fields. A constrained generic call: no boxing.</summary>
        public void Add<T>(in T value) where T : struct, IStateHashable
        {
            T copy = value;
            copy.AppendTo(ref this);
        }

        /// <summary>Adds every value, in order, through <see cref="IStateHashable.AppendTo"/>.</summary>
        public void Add<T>(ReadOnlySpan<T> values) where T : struct, IStateHashable
        {
            for (int i = 0; i < values.Length; i++)
            {
                T copy = values[i];
                copy.AppendTo(ref this);
            }
        }

        /// <summary>The 32-bit hash of everything added so far. Does not change the hasher.</summary>
        public readonly uint Finish()
        {
            uint hash = _lanesSeeded
                ? unchecked(RotateLeft(_v1, 1) + RotateLeft(_v2, 7) + RotateLeft(_v3, 12) + RotateLeft(_v4, 18))
                : unchecked(_seed + Prime5);
            hash = unchecked(hash + _totalBytes);

            if (_buffered > 0)
            {
                hash = MixTail(hash, _buffer0);
            }
            if (_buffered > 1)
            {
                hash = MixTail(hash, _buffer1);
            }
            if (_buffered > 2)
            {
                hash = MixTail(hash, _buffer2);
            }

            unchecked
            {
                hash ^= hash >> 15;
                hash *= Prime2;
                hash ^= hash >> 13;
                hash *= Prime3;
                hash ^= hash >> 16;
            }
            return hash;
        }

        private void SeedLanes()
        {
            _v1 = unchecked(_seed + Prime1 + Prime2);
            _v2 = unchecked(_seed + Prime2);
            _v3 = _seed;
            _v4 = unchecked(_seed - Prime1);
            _lanesSeeded = true;
        }

        private static uint Round(uint lane, uint input) =>
            unchecked(RotateLeft(lane + input * Prime2, 13) * Prime1);

        private static uint MixTail(uint hash, uint word) => unchecked(RotateLeft(hash + word * Prime3, 17) * Prime4);

        private static uint RotateLeft(uint value, int count) => IntMath.RotateRight(value, 32 - count);
    }
}
