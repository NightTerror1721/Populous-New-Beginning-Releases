using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces
{
    /// <summary>Preallocated room for selected entities and their distances (grows rarely; no allocation once warm).</summary>
    public sealed class SelectionBuffer
    {
        private EntityId[] _items;
        private long[] _keys;

        /// <summary>A buffer.</summary>
        public SelectionBuffer(int capacity = 256)
        {
            _items = new EntityId[Math.Max(8, capacity)];
            _keys = new long[_items.Length];
        }

        /// <summary>Entities held, nearest first after a selection.</summary>
        public int Count { get; private set; }

        /// <summary>Room before a growth.</summary>
        public int Capacity => _items.Length;

        /// <summary>Entity <paramref name="index"/>.</summary>
        public EntityId this[int index] => _items[index];

        /// <summary>The selected entities.</summary>
        public ReadOnlySpan<EntityId> Items => new ReadOnlySpan<EntityId>(_items, 0, Count);

        /// <summary>Squared distance (raw units) of entity <paramref name="index"/>.</summary>
        public long KeyAt(int index) => _keys[index];

        /// <summary>Empties the buffer.</summary>
        public void Clear() => Count = 0;

        internal void Add(EntityId id, long key)
        {
            if (Count == _items.Length)
            {
                Array.Resize(ref _items, _items.Length * 2);
                Array.Resize(ref _keys, _keys.Length * 2);
            }

            _items[Count] = id;
            _keys[Count] = key;
            Count++;
        }

        internal void RemoveAt(int index)
        {
            for (int i = index + 1; i < Count; i++)
            {
                _items[i - 1] = _items[i];
                _keys[i - 1] = _keys[i];
            }

            Count--;
        }

        internal void Swap(int a, int b)
        {
            (_items[a], _items[b]) = (_items[b], _items[a]);
            (_keys[a], _keys[b]) = (_keys[b], _keys[a]);
        }

        internal void Truncate(int count) => Count = Math.Min(Count, Math.Max(0, count));

        internal void Reverse()
        {
            for (int i = 0, j = Count - 1; i < j; i++, j--)
            {
                Swap(i, j);
            }
        }

        // Shell sort by (distance, id): stable result whatever the visiting order, no allocation.
        internal void Sort()
        {
            for (int gap = Count / 2; gap > 0; gap /= 2)
            {
                for (int i = gap; i < Count; i++)
                {
                    EntityId item = _items[i];
                    long key = _keys[i];
                    int j = i;
                    while (j >= gap && Before(key, item, _keys[j - gap], _items[j - gap]))
                    {
                        _items[j] = _items[j - gap];
                        _keys[j] = _keys[j - gap];
                        j -= gap;
                    }

                    _items[j] = item;
                    _keys[j] = key;
                }
            }
        }

        private static bool Before(long key, EntityId item, long otherKey, EntityId other) =>
            key < otherKey || (key == otherKey && item.Raw < other.Raw);
    }
}
