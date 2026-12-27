using System;

namespace Populous.Core.Collections
{
    /// <summary>
    /// Binary min-heap of (priority, value) int pairs, preallocated. Equal priorities pop by the smaller value, so the
    /// order never depends on the push history (deterministic searches). Grows by doubling only when full.
    /// </summary>
    public sealed class IntMinHeap
    {
        private int[] _priorities;
        private int[] _values;

        /// <summary>An empty heap with room for <paramref name="capacity"/> entries.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A capacity below 1.</exception>
        public IntMinHeap(int capacity)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "a heap holds at least one entry");
            }

            _priorities = new int[capacity];
            _values = new int[capacity];
        }

        /// <summary>Entries in the heap.</summary>
        public int Count { get; private set; }

        /// <summary>Entries the heap holds before it grows.</summary>
        public int Capacity => _values.Length;

        /// <summary>Empties the heap (keeps its room).</summary>
        public void Clear() => Count = 0;

        /// <summary>Adds an entry.</summary>
        public void Push(int priority, int value)
        {
            if (Count == _values.Length)
            {
                Array.Resize(ref _priorities, Count * 2);
                Array.Resize(ref _values, Count * 2);
            }

            int i = Count++;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (!Less(priority, value, _priorities[parent], _values[parent]))
                {
                    break;
                }

                _priorities[i] = _priorities[parent];
                _values[i] = _values[parent];
                i = parent;
            }

            _priorities[i] = priority;
            _values[i] = value;
        }

        /// <summary>Removes the entry with the lowest priority (smallest value on a tie) and returns its value.</summary>
        /// <exception cref="InvalidOperationException">The heap is empty.</exception>
        public int Pop(out int priority)
        {
            if (Count == 0)
            {
                throw new InvalidOperationException("the heap is empty");
            }

            priority = _priorities[0];
            int result = _values[0];
            int last = --Count;
            if (last == 0)
            {
                return result;
            }

            int p = _priorities[last];
            int v = _values[last];
            int i = 0;
            while (true)
            {
                int child = (2 * i) + 1;
                if (child >= last)
                {
                    break;
                }

                if (child + 1 < last && Less(_priorities[child + 1], _values[child + 1], _priorities[child], _values[child]))
                {
                    child++;
                }

                if (!Less(_priorities[child], _values[child], p, v))
                {
                    break;
                }

                _priorities[i] = _priorities[child];
                _values[i] = _values[child];
                i = child;
            }

            _priorities[i] = p;
            _values[i] = v;
            return result;
        }

        private static bool Less(int pa, int va, int pb, int vb) => pa < pb || (pa == pb && va < vb);
    }
}
