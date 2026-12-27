using System;
using System.Runtime.CompilerServices;

namespace Populous.Core.Collections
{
    /// <summary>
    /// First-in, first-out queue with a fixed capacity: a circular buffer over one array allocated once. The head moves
    /// forward and wraps to the start, so enqueuing and dequeuing are O(1) and allocate nothing. A full buffer never
    /// overwrites: <see cref="TryEnqueue"/> returns false. The owner may enlarge it with <see cref="EnsureCapacity"/>
    /// (allocates; not for hot paths).
    /// </summary>
    public sealed class RingBuffer<T>
    {
        private T[] _items;
        private int _head;
        private int _count;

        /// <summary>An empty queue for at most <paramref name="capacity"/> items (≥ 1).</summary>
        public RingBuffer(int capacity)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "The capacity must be at least 1.");
            }
            _items = new T[capacity];
        }

        /// <summary>Maximum number of items.</summary>
        public int Capacity => _items.Length;

        /// <summary>Number of items.</summary>
        public int Count => _count;

        /// <summary>True when there is nothing to dequeue.</summary>
        public bool IsEmpty => _count == 0;

        /// <summary>True when no more items fit.</summary>
        public bool IsFull => _count == _items.Length;

        /// <summary>
        /// The <paramref name="index"/>-th item from the oldest (0 = the next to dequeue), by reference. An index outside
        /// [0, <see cref="Count"/>) throws <see cref="ArgumentOutOfRangeException"/>.
        /// </summary>
        public ref T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index), index, "The index is outside the queue.");
                }
                return ref _items[Slot(index)];
            }
        }

        /// <summary>Adds <paramref name="item"/> as the newest; false (and nothing changes) when full.</summary>
        public bool TryEnqueue(in T item)
        {
            if (_count == _items.Length)
            {
                return false;
            }
            _items[Slot(_count)] = item;
            _count++;
            return true;
        }

        /// <summary>Removes the oldest item into <paramref name="item"/>; false (and default) when empty.</summary>
        public bool TryDequeue(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }

            item = _items[_head];
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                _items[_head] = default;
            }
            _head = Slot(1);
            _count--;
            return true;
        }

        /// <summary>The oldest item without removing it; false (and default) when empty.</summary>
        public bool TryPeek(out T item)
        {
            if (_count == 0)
            {
                item = default;
                return false;
            }
            item = _items[_head];
            return true;
        }

        /// <summary>
        /// Enlarges the buffer to at least <paramref name="capacity"/> items, keeping them in order (oldest first).
        /// Allocates a new array when it grows; does nothing when it is already large enough.
        /// </summary>
        public void EnsureCapacity(int capacity)
        {
            if (capacity <= _items.Length)
            {
                return;
            }

            var items = new T[capacity];
            for (int i = 0; i < _count; i++)
            {
                items[i] = _items[Slot(i)];
            }
            _items = items;
            _head = 0;
        }

        /// <summary>Removes everything (clearing references when <typeparamref name="T"/> holds them).</summary>
        public void Clear()
        {
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                Array.Clear(_items, 0, _items.Length);
            }
            _head = 0;
            _count = 0;
        }

        // Array slot of the offset-th item from the head, without a division.
        private int Slot(int offset)
        {
            int slot = _head + offset;
            return slot >= _items.Length ? slot - _items.Length : slot;
        }
    }
}
