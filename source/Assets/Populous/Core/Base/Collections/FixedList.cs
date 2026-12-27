using System;
using System.Runtime.CompilerServices;

namespace Populous.Core.Collections
{
    /// <summary>
    /// List with a capacity fixed at construction: one array allocated once, never resized, so adding and removing
    /// allocate nothing. Elements are accessed by <c>ref</c>. Iterate with <c>foreach</c> over the list (a
    /// <see cref="Span{T}"/> enumerator: no allocation) or over <see cref="AsSpan"/>. Removing while iterating is not
    /// supported. A full list refuses new items with <see cref="TryAdd"/> returning false: no exception in the tick.
    /// </summary>
    public sealed class FixedList<T>
    {
        private readonly T[] _items;
        private int _count;

        /// <summary>An empty list for at most <paramref name="capacity"/> items (≥ 0).</summary>
        public FixedList(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "The capacity cannot be negative.");
            }
            _items = new T[capacity];
        }

        /// <summary>Maximum number of items.</summary>
        public int Capacity => _items.Length;

        /// <summary>Number of items.</summary>
        public int Count => _count;

        /// <summary>True when no more items fit.</summary>
        public bool IsFull => _count == _items.Length;

        /// <summary>
        /// The item at <paramref name="index"/>, by reference (it can be changed in place). An index outside
        /// [0, <see cref="Count"/>) throws <see cref="ArgumentOutOfRangeException"/>: a programming error.
        /// </summary>
        public ref T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index), index, "The index is outside the list.");
                }
                return ref _items[index];
            }
        }

        /// <summary>Appends <paramref name="item"/>; false (and nothing changes) when the list is full.</summary>
        public bool TryAdd(in T item)
        {
            if (_count == _items.Length)
            {
                return false;
            }
            _items[_count++] = item;
            return true;
        }

        /// <summary>Removes the item at <paramref name="index"/> and shifts the tail down: keeps the order, O(n).</summary>
        public void RemoveAt(int index)
        {
            CheckIndex(index);
            _count--;
            if (index < _count)
            {
                Array.Copy(_items, index + 1, _items, index, _count - index);
            }
            ClearSlot(_count);
        }

        /// <summary>
        /// Removes the item at <paramref name="index"/> by moving the last item into its place: O(1). The order changes,
        /// always in the same way, so it stays deterministic.
        /// </summary>
        public void RemoveAtSwapBack(int index)
        {
            CheckIndex(index);
            _count--;
            if (index < _count)
            {
                _items[index] = _items[_count];
            }
            ClearSlot(_count);
        }

        /// <summary>Removes every item. Clears the slots only when <typeparamref name="T"/> holds references (so none leak).</summary>
        public void Clear()
        {
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                Array.Clear(_items, 0, _count);
            }
            _count = 0;
        }

        /// <summary>The items, as a span over the backing array (valid until the list changes).</summary>
        public Span<T> AsSpan() => new Span<T>(_items, 0, _count);

        /// <summary>The items, read-only.</summary>
        public ReadOnlySpan<T> AsReadOnlySpan() => new ReadOnlySpan<T>(_items, 0, _count);

        /// <summary>Enumerator for <c>foreach</c>, by reference and without allocation.</summary>
        public Span<T>.Enumerator GetEnumerator() => AsSpan().GetEnumerator();

        private void CheckIndex(int index)
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "The index is outside the list.");
            }
        }

        private void ClearSlot(int index)
        {
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                _items[index] = default;
            }
        }
    }
}
