using System;
using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// Each unit's order queue (plan F8, D7, D8): a ring of <see cref="MaxQueued"/> handles per units-pool slot, stored as
    /// one array of slots × size with a head and a count per slot (SoA). Holding a handle is one reference on its record.
    /// Grows with the units pool (the only allocation). Hashed with the world.
    /// </summary>
    public sealed class OrderQueues : IStateHashable, IOrderQueuesView
    {
        private readonly OrderStore _store;
        private OrderHandle[] _handles;
        private byte[] _head;
        private byte[] _count;
        private bool[] _repeat;

        /// <summary>Queues of <paramref name="maxQueued"/> orders over <paramref name="store"/>, with room for <paramref name="initialUnits"/> slots.</summary>
        public OrderQueues(OrderStore store, int maxQueued, int initialUnits)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            if (maxQueued < 1 || maxQueued > byte.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(maxQueued));
            }

            MaxQueued = maxQueued;
            int units = Math.Max(1, initialUnits);
            _handles = new OrderHandle[units * maxQueued];
            _head = new byte[units];
            _count = new byte[units];
            _repeat = new bool[units];
        }

        /// <summary>Orders a queue may hold (current included).</summary>
        public int MaxQueued { get; }

        /// <summary>Orders in the queue of <paramref name="unitSlot"/> (current included).</summary>
        public int Count(int unitSlot) => unitSlot < _count.Length ? _count[unitSlot] : 0;

        /// <summary>The order the unit carries out now; none when its queue is empty.</summary>
        public OrderHandle Current(int unitSlot) => At(unitSlot, 0);

        /// <summary>The order at <paramref name="position"/> (0 = current); none past the end.</summary>
        public OrderHandle At(int unitSlot, int position)
        {
            if (position < 0 || position >= Count(unitSlot))
            {
                return OrderHandle.None;
            }

            return _handles[Index(unitSlot, position)];
        }

        /// <summary>Makes <paramref name="order"/> the only order of the unit (releasing the old ones).</summary>
        public void Replace(int unitSlot, OrderHandle order)
        {
            Clear(unitSlot);
            Enqueue(unitSlot, order);
        }

        /// <summary>Appends <paramref name="order"/>; false when the queue is full.</summary>
        public bool Enqueue(int unitSlot, OrderHandle order)
        {
            Ensure(unitSlot);
            int count = _count[unitSlot];
            if (count >= MaxQueued)
            {
                return false;
            }

            _store.AddReference(order);
            _handles[Index(unitSlot, count)] = order;
            _count[unitSlot] = (byte)(count + 1);
            return true;
        }

        /// <summary>
        /// Puts <paramref name="order"/> in front of the queue: it becomes current and the old current order waits behind it (an
        /// auto attack interrupting a walk, plan F11.4). A full queue drops its last order to make room.
        /// </summary>
        public void PushFront(int unitSlot, OrderHandle order)
        {
            Ensure(unitSlot);
            int count = _count[unitSlot];
            if (count >= MaxQueued)
            {
                int last = Index(unitSlot, count - 1);
                OrderHandle dropped = _handles[last];
                _handles[last] = OrderHandle.None;
                _count[unitSlot] = (byte)(--count);
                _store.Release(dropped);
            }

            _store.AddReference(order);
            _head[unitSlot] = (byte)((_head[unitSlot] + MaxQueued - 1) % MaxQueued);
            _handles[Index(unitSlot, 0)] = order;
            _count[unitSlot] = (byte)(count + 1);
        }

        /// <summary>Releases the current order and moves to the next one.</summary>
        public void CompleteCurrent(int unitSlot)
        {
            int count = Count(unitSlot);
            if (count == 0)
            {
                return;
            }

            int index = Index(unitSlot, 0);
            OrderHandle done = _handles[index];
            _handles[index] = OrderHandle.None;
            _head[unitSlot] = (byte)((_head[unitSlot] + 1) % MaxQueued);
            _count[unitSlot] = (byte)(count - 1);
            if (count == 1)
            {
                _head[unitSlot] = 0;
            }

            _store.Release(done);
        }

        /// <summary>Takes <paramref name="order"/> out of the queue wherever it is and releases it; false when it is not there.</summary>
        public bool Remove(int unitSlot, OrderHandle order)
        {
            int count = Count(unitSlot);
            for (int i = 0; i < count; i++)
            {
                if (_handles[Index(unitSlot, i)] != order)
                {
                    continue;
                }

                if (i == 0)
                {
                    CompleteCurrent(unitSlot);
                    return true;
                }

                for (int j = i; j < count - 1; j++)
                {
                    _handles[Index(unitSlot, j)] = _handles[Index(unitSlot, j + 1)];
                }

                _handles[Index(unitSlot, count - 1)] = OrderHandle.None;
                _count[unitSlot] = (byte)(count - 1);
                _store.Release(order);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Moves the current order to the back of the queue without releasing it (a patrol cycling its posts, plan F9.14):
        /// the next order becomes current. Nothing happens with fewer than two orders.
        /// </summary>
        public void CycleCurrent(int unitSlot)
        {
            int count = Count(unitSlot);
            if (count < 2)
            {
                return;
            }

            OrderHandle current = _handles[Index(unitSlot, 0)];
            for (int i = 0; i < count - 1; i++)
            {
                _handles[Index(unitSlot, i)] = _handles[Index(unitSlot, i + 1)];
            }

            _handles[Index(unitSlot, count - 1)] = current;
        }

        /// <summary>Releases every order of the unit (a new plain order, or the unit is destroyed).</summary>
        public void Clear(int unitSlot)
        {
            while (Count(unitSlot) > 0)
            {
                CompleteCurrent(unitSlot);
            }

            if (unitSlot < _repeat.Length)
            {
                _repeat[unitSlot] = false; // a new plain order (or a new unit in the slot) does not loop
            }
        }

        /// <summary>True when the unit's queue loops: a finished order goes to the back instead of away (plan F13.8).</summary>
        public bool IsRepeating(int unitSlot) => unitSlot < _repeat.Length && _repeat[unitSlot];

        /// <summary>Makes the unit's queue loop or not (plan F13.8; cleared with the queue).</summary>
        public void SetRepeating(int unitSlot, bool repeat)
        {
            Ensure(unitSlot);
            _repeat[unitSlot] = repeat;
        }

        /// <summary>
        /// Drops the last queued order (plan F13.8); the current one stays (its activity is running): false when nothing is
        /// queued behind it.
        /// </summary>
        public bool RemoveLast(int unitSlot)
        {
            int count = Count(unitSlot);
            if (count < 2)
            {
                return false;
            }

            int last = Index(unitSlot, count - 1);
            OrderHandle dropped = _handles[last];
            _handles[last] = OrderHandle.None;
            _count[unitSlot] = (byte)(count - 1);
            _store.Release(dropped);
            return true;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(MaxQueued);
            for (int slot = 0; slot < _count.Length; slot++)
            {
                int count = _count[slot];
                if (count == 0)
                {
                    continue;
                }

                // A looping queue adds a mark (older states hash as before).
                hasher.Add(slot | (count << 24) | (IntMath.Bit(_repeat[slot]) << 23));
                for (int i = 0; i < count; i++)
                {
                    OrderHandle handle = _handles[Index(slot, i)];
                    hasher.Add(handle.Index);
                    hasher.Add(handle.Generation);
                }
            }
        }

        private int Index(int unitSlot, int position) => (unitSlot * MaxQueued) + ((_head[unitSlot] + position) % MaxQueued);

        private void Ensure(int unitSlot)
        {
            if (unitSlot < _count.Length)
            {
                return;
            }

            int units = Math.Max(unitSlot + 1, _count.Length * 2);
            Array.Resize(ref _handles, units * MaxQueued);
            Array.Resize(ref _head, units);
            Array.Resize(ref _count, units);
            Array.Resize(ref _repeat, units);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_handles.Length);
            for (int i = 0; i < _handles.Length; i++)
            {
                writer.Add(_handles[i]);
            }

            writer.AddArray(_head);
            writer.AddArray(_count);
            writer.AddArray(_repeat);
            // not saved, fixed at build: MaxQueued
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int handlesCount = reader.ReadCount(1 << 24);
            if (_handles.Length != handlesCount)
            {
                _handles = new OrderHandle[handlesCount];
            }

            for (int i = 0; i < _handles.Length; i++)
            {
                _handles[i] = reader.ReadOrderHandle();
            }

            reader.ReadArray(ref _head, 1 << 24);
            reader.ReadArray(ref _count, 1 << 24);
            reader.ReadArray(ref _repeat, 1 << 24);
        }
    }
}
