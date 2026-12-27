using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// The shared order records of a match (plan F8, D7): preallocated, doubled when full (handles stay valid), freed
    /// when their last unit releases them. Freed slots are reused last-freed first, so reuse is deterministic.
    /// Hashed with the world.
    /// </summary>
    public sealed class OrderStore : IStateHashable, IOrderStoreView
    {
        private OrderRecord[] _records;
        private int[] _generations;
        private bool[] _live;
        private int[] _free;
        private int _freeCount;
        private int _highWater;

        /// <summary>A store with room for <paramref name="initialRecords"/> records.</summary>
        public OrderStore(int initialRecords)
        {
            int size = Math.Max(1, initialRecords);
            _records = new OrderRecord[size];
            _generations = new int[size];
            _live = new bool[size];
            _free = new int[size];
        }

        /// <summary>The wood distributors freed with their records (set by the world).</summary>
        internal Resources.WoodDistributions Distributions { get; set; }

        /// <summary>Records in use.</summary>
        public int LiveCount { get; private set; }

        /// <summary>Records the store can hold before it grows.</summary>
        public int Capacity => _records.Length;

        /// <summary>Slots used so far (live or freed): <see cref="HandleAt"/> walks them.</summary>
        public int HighWater => _highWater;

        /// <summary>The handle of the record in <paramref name="slot"/>, or none when that slot is free.</summary>
        public OrderHandle HandleAt(int slot) =>
            slot >= 0 && slot < _highWater && _live[slot] ? new OrderHandle(slot + 1, _generations[slot]) : OrderHandle.None;

        /// <summary>Stores <paramref name="record"/> (with no references) and returns its handle.</summary>
        public OrderHandle Create(in OrderRecord record)
        {
            int slot;
            if (_freeCount > 0)
            {
                slot = _free[--_freeCount];
            }
            else
            {
                if (_highWater == _records.Length)
                {
                    Grow();
                }

                slot = _highWater++;
            }

            _records[slot] = record;
            _records[slot].References = 0;
            _live[slot] = true;
            LiveCount++;
            return new OrderHandle(slot + 1, _generations[slot]);
        }

        /// <summary>True when <paramref name="handle"/> names a record still in use.</summary>
        public bool IsLive(OrderHandle handle)
        {
            int slot = handle.Index - 1;
            return slot >= 0 && slot < _highWater && _live[slot] && _generations[slot] == handle.Generation;
        }

        /// <summary>The record of <paramref name="handle"/>.</summary>
        /// <exception cref="ArgumentException">A stale or empty handle.</exception>
        public ref OrderRecord Get(OrderHandle handle)
        {
            if (!IsLive(handle))
            {
                throw new ArgumentException("stale order handle " + handle, nameof(handle));
            }

            return ref _records[handle.Index - 1];
        }

        /// <summary>One more queue holds <paramref name="handle"/>.</summary>
        public void AddReference(OrderHandle handle) => Get(handle).References++;

        /// <summary>One queue fewer holds <paramref name="handle"/>; the last frees the record. A stale handle is ignored.</summary>
        public void Release(OrderHandle handle)
        {
            if (!IsLive(handle))
            {
                return;
            }

            int slot = handle.Index - 1;
            if (--_records[slot].References > 0)
            {
                return;
            }

            // The record's wood distributor goes with it (the original frees its linked thing with the command).
            if (_records[slot].Distribution >= 0)
            {
                Distributions?.Release(_records[slot].Distribution);
            }

            _records[slot] = default;
            _live[slot] = false;
            _generations[slot]++;
            _free[_freeCount++] = slot;
            LiveCount--;
        }

        /// <summary>Frees a record nobody took (an order refused by every unit).</summary>
        public void ReleaseIfUnreferenced(OrderHandle handle)
        {
            if (IsLive(handle) && _records[handle.Index - 1].References == 0)
            {
                _records[handle.Index - 1].References = 1;
                Release(handle);
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_highWater);
            hasher.Add(LiveCount);
            for (int i = 0; i < _freeCount; i++)
            {
                hasher.Add(_free[i]);
            }

            for (int slot = 0; slot < _highWater; slot++)
            {
                hasher.Add(_generations[slot]);
                if (_live[slot])
                {
                    _records[slot].AppendTo(ref hasher);
                }
            }
        }

        private void Grow()
        {
            int size = _records.Length * 2;
            Array.Resize(ref _records, size);
            Array.Resize(ref _generations, size);
            Array.Resize(ref _live, size);
            Array.Resize(ref _free, size);
        }

        /// <inheritdoc />
        ref readonly OrderRecord IOrderStoreView.Get(OrderHandle handle) => ref Get(handle);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_records.Length);
            for (int i = 0; i < _records.Length; i++)
            {
                _records[i].WriteState(writer);
            }

            writer.AddArray(_generations);
            writer.AddArray(_live);
            writer.AddArray(_free);
            writer.Add(_freeCount);
            writer.Add(_highWater);
            writer.Add(LiveCount);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int recordsCount = reader.ReadCount(1 << 24);
            if (_records.Length != recordsCount)
            {
                _records = new OrderRecord[recordsCount];
            }

            for (int i = 0; i < _records.Length; i++)
            {
                _records[i].ReadState(reader);
            }

            reader.ReadArray(ref _generations, 1 << 24);
            reader.ReadArray(ref _live, 1 << 24);
            reader.ReadArray(ref _free, 1 << 24);
            _freeCount = reader.ReadInt();
            _highWater = reader.ReadInt();
            LiveCount = reader.ReadInt();
        }
    }
}
