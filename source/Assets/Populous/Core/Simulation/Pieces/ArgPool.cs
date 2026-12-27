using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// The shared int store of compiled piece arguments (plan F10.1, D2): one flat array written once at load, read through
    /// spans while the game runs.
    /// </summary>
    public sealed class ArgPool
    {
        private int[] _data = new int[256];

        /// <summary>Ints written.</summary>
        public int Count { get; private set; }

        /// <summary>The ints at <paramref name="offset"/>.</summary>
        public ReadOnlySpan<int> Slice(int offset, int length) => new ReadOnlySpan<int>(_data, offset, length);

        /// <summary>The int at <paramref name="offset"/>.</summary>
        public int this[int offset] => _data[offset];

        /// <summary>Room for <paramref name="length"/> ints at the end; returns their offset.</summary>
        public int Reserve(int length)
        {
            Ensure(Count + length);
            int offset = Count;
            Count += length;
            return offset;
        }

        /// <summary>Writes one int (only while compiling).</summary>
        public void Set(int offset, int value) => _data[offset] = value;

        /// <summary>Appends ints; returns the offset of the first.</summary>
        public int Append(IReadOnlyList<int> values)
        {
            int offset = Reserve(values.Count);
            for (int i = 0; i < values.Count; i++)
            {
                _data[offset + i] = values[i];
            }

            return offset;
        }

        /// <summary>Copies a range into <paramref name="into"/>.</summary>
        public void CopyTo(int offset, Span<int> into) => new ReadOnlySpan<int>(_data, offset, into.Length).CopyTo(into);

        /// <summary>A hash of every int written.</summary>
        public uint Fingerprint()
        {
            uint hash = 2166136261u;
            for (int i = 0; i < Count; i++)
            {
                hash = (hash ^ (uint)_data[i]) * 16777619u;
            }

            return hash;
        }

        private void Ensure(int size)
        {
            if (size > _data.Length)
            {
                Array.Resize(ref _data, Math.Max(size, _data.Length * 2));
            }
        }
    }
}
