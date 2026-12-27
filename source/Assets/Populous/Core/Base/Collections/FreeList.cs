using System;

namespace Populous.Core.Collections
{
    /// <summary>
    /// Hands out slot indices in [0, <see cref="Capacity"/>) and takes them back: the core of an object pool. Fresh
    /// slots come out in ascending order; released slots are reused last-in, first-out (a stack). Every operation is
    /// O(1), allocation-free and fully deterministic.
    /// </summary>
    public sealed class FreeList
    {
        private readonly int[] _freeStack;
        private readonly bool[] _allocated;
        private int _freeCount;

        /// <summary>All <paramref name="capacity"/> slots free (≥ 0).</summary>
        public FreeList(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "The capacity cannot be negative.");
            }
            _freeStack = new int[capacity];
            _allocated = new bool[capacity];
            Clear();
        }

        /// <summary>Number of slots.</summary>
        public int Capacity => _freeStack.Length;

        /// <summary>Number of allocated slots.</summary>
        public int Count => _freeStack.Length - _freeCount;

        /// <summary>Takes a free slot (the most recently released, or else the lowest never used); false when all are taken.</summary>
        public bool TryAllocate(out int index)
        {
            if (_freeCount == 0)
            {
                index = -1;
                return false;
            }
            index = _freeStack[--_freeCount];
            _allocated[index] = true;
            return true;
        }

        /// <summary>
        /// Returns a slot. Releasing a slot that is free or out of range throws <see cref="InvalidOperationException"/>:
        /// a programming error (a double free would hand the same slot to two owners).
        /// </summary>
        public void Release(int index)
        {
            if ((uint)index >= (uint)_allocated.Length || !_allocated[index])
            {
                throw new InvalidOperationException($"Slot {index} is not allocated.");
            }
            _allocated[index] = false;
            _freeStack[_freeCount++] = index;
        }

        /// <summary>True when <paramref name="index"/> is a slot currently handed out.</summary>
        public bool IsAllocated(int index) => (uint)index < (uint)_allocated.Length && _allocated[index];

        /// <summary>Frees every slot; the next allocations come out in ascending order again.</summary>
        public void Clear()
        {
            int capacity = _freeStack.Length;
            for (int i = 0; i < capacity; i++)
            {
                _freeStack[i] = capacity - 1 - i;
            }
            Array.Clear(_allocated, 0, capacity);
            _freeCount = capacity;
        }
    }
}
