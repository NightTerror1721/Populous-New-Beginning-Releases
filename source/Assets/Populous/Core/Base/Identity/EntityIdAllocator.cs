using System;
using Populous.Core.Collections;
using Populous.Core.Hashing;

namespace Populous.Core.Identity
{
    /// <summary>
    /// Allocates the ids of one entity kind over a number of slots that can grow up to a ceiling, and tells whether an
    /// id is still alive. Fresh slots are handed out in ascending order; released slots are reused first-in, first-out,
    /// so reuse is spread over all free slots and no slot's generation races ahead. Releasing bumps the slot's
    /// generation (16,777,215 wraps to 1, never 0), which is what makes every old id to that slot stale.
    /// Generations and alive flags live in pages (<see cref="PagedArray{T}"/>), so <see cref="Grow"/> never moves them.
    /// Allocation-free except in <see cref="Grow"/>; deterministic.
    /// </summary>
    public sealed class EntityIdAllocator
    {
        /// <summary>Page size of the allocator's own storage when the caller does not choose one.</summary>
        public const int DefaultPageSize = 1024;

        private readonly RingBuffer<int> _freeSlots;
        // Stored as generation − 1, so a fresh page (all zeros) already holds generation 1 everywhere.
        private readonly PagedArray<uint> _generations;
        private readonly PagedArray<bool> _alive;
        private int _capacity;
        private int _nextFreshSlot;
        private int _count;

        /// <summary>
        /// An allocator for a fixed <paramref name="capacity"/> in [1, <see cref="EntityId.MaxIndex"/> + 1] of
        /// <paramref name="kind"/> (not <see cref="EntityKind.None"/>, at most <see cref="EntityId.MaxKind"/>): it never grows.
        /// </summary>
        public EntityIdAllocator(EntityKind kind, int capacity)
            : this(kind, capacity, capacity, FixedPageSize(capacity))
        {
        }

        /// <summary>
        /// An allocator that starts with <paramref name="initialCapacity"/> slots and may <see cref="Grow"/> up to
        /// <paramref name="maxCapacity"/> (≤ <see cref="EntityId.MaxIndex"/> + 1). Its storage uses pages of
        /// <paramref name="pageSize"/> slots (a power of two ≥ 16).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">An invalid kind, capacity, ceiling or page size.</exception>
        public EntityIdAllocator(EntityKind kind, int initialCapacity, int maxCapacity, int pageSize)
        {
            if (kind == EntityKind.None || (int)kind > EntityId.MaxKind)
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind must be in 1…31.");
            }
            if (maxCapacity < 1 || maxCapacity > EntityId.MaxIndex + 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCapacity), maxCapacity, "The capacity must be in 1…16,777,216.");
            }
            if (initialCapacity < 1 || initialCapacity > maxCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "The capacity must be in 1…" + maxCapacity + ".");
            }

            Kind = kind;
            MaxCapacity = maxCapacity;
            _capacity = initialCapacity;
            _freeSlots = new RingBuffer<int>(initialCapacity);
            _generations = new PagedArray<uint>(pageSize, initialCapacity);
            _alive = new PagedArray<bool>(pageSize, initialCapacity);
        }

        /// <summary>The kind of every id this allocator hands out.</summary>
        public EntityKind Kind { get; }

        /// <summary>Number of slots now.</summary>
        public int Capacity => _capacity;

        /// <summary>Most slots it can ever have.</summary>
        public int MaxCapacity { get; }

        /// <summary>Slots ever handed out since the last <see cref="Clear"/>: slots [0, HighWater) have been used.</summary>
        public int HighWater => _nextFreshSlot;

        /// <summary>True while <see cref="Capacity"/> is below <see cref="MaxCapacity"/>.</summary>
        public bool CanGrow => _capacity < MaxCapacity;

        /// <summary>Number of live ids.</summary>
        public int Count => _count;

        /// <summary>
        /// Adds <paramref name="slots"/> slots (allocates). Live ids, generations and the reuse order are kept.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A non-positive count, or one that would pass <see cref="MaxCapacity"/>.</exception>
        public void Grow(int slots)
        {
            if (slots < 1 || slots > MaxCapacity - _capacity)
            {
                throw new ArgumentOutOfRangeException(nameof(slots), slots,
                    "Cannot grow by " + slots + " slots: " + _capacity + " of " + MaxCapacity + " used.");
            }

            _capacity += slots;
            _generations.EnsureCapacity(_capacity);
            _alive.EnsureCapacity(_capacity);
            _freeSlots.EnsureCapacity(_capacity);
        }

        /// <summary>
        /// A new id: a never-used slot first, else the slot released longest ago. False (and <see cref="EntityId.None"/>)
        /// when every slot is alive; the owner grows or reports that as a diagnostic event.
        /// </summary>
        public bool TryAllocate(out EntityId id)
        {
            int slot;
            if (_nextFreshSlot < _capacity)
            {
                slot = _nextFreshSlot++;
            }
            else if (!_freeSlots.TryDequeue(out slot))
            {
                id = EntityId.None;
                return false;
            }

            _alive[slot] = true;
            _count++;
            id = EntityId.Create(Kind, slot, (int)_generations[slot] + 1);
            return true;
        }

        /// <summary>
        /// Frees the slot of a live id and makes every copy of the id stale. Returns false (and does nothing) for a stale,
        /// <see cref="EntityId.None"/> or foreign-kind id, so a late release never kills the slot's new owner.
        /// </summary>
        public bool Release(EntityId id)
        {
            if (!IsAlive(id))
            {
                return false;
            }

            int slot = id.Index;
            _alive[slot] = false;
            _generations[slot] = NextStoredGeneration(_generations[slot]);
            _freeSlots.TryEnqueue(slot);
            _count--;
            return true;
        }

        /// <summary>
        /// True when <paramref name="id"/> has this kind, its slot is alive and the generations match. The guarantee
        /// holds for 2^24 − 1 reuses of one slot: after that the generation wraps back to 1 and a very old copy could
        /// match again. FIFO reuse spreads releases over every slot, so that needs ~16.7 M releases of one slot.
        /// </summary>
        public bool IsAlive(EntityId id)
        {
            int slot = id.Index;
            return id.Kind == Kind
                && slot < _capacity
                && _alive[slot]
                && _generations[slot] + 1 == (uint)id.Generation;
        }

        /// <summary>True when <paramref name="slot"/> (in [0, <see cref="Capacity"/>)) holds a live id.</summary>
        public bool IsSlotAlive(int slot) => (uint)slot < (uint)_capacity && _alive[slot];

        /// <summary>The live id in <paramref name="slot"/>, or <see cref="EntityId.None"/> when the slot is free.</summary>
        public EntityId IdAt(int slot) =>
            IsSlotAlive(slot) ? EntityId.Create(Kind, slot, (int)_generations[slot] + 1) : EntityId.None;

        /// <summary>Frees every slot and bumps the generation of every slot ever used, so no earlier id stays valid.</summary>
        public void Clear()
        {
            for (int slot = 0; slot < _nextFreshSlot; slot++)
            {
                _generations[slot] = NextStoredGeneration(_generations[slot]);
                _alive[slot] = false;
            }
            _freeSlots.Clear();
            _nextFreshSlot = 0;
            _count = 0;
        }

        /// <summary>
        /// Adds the allocator's whole state to a state hash: capacity, high water, count, the generation and alive flag
        /// of every used slot, and the free queue in reuse order. Two allocators with the same history hash the same.
        /// </summary>
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_capacity);
            hasher.Add(_nextFreshSlot);
            hasher.Add(_count);
            for (int slot = 0; slot < _nextFreshSlot; slot++)
            {
                hasher.Add(_generations[slot]);
                hasher.Add(_alive[slot]);
            }
            hasher.Add(_freeSlots.Count);
            for (int i = 0; i < _freeSlots.Count; i++)
            {
                hasher.Add(_freeSlots[i]);
            }
        }

        /// <summary>Test hook: sets a slot's generation so the wrap can be tested without 16.7 million reuses.</summary>
        /// <summary>
        /// Writes the allocator (plan F17.3): capacity, counters, every slot's generation and liveness up to the last
        /// slot that differs from a fresh one, and the free slots in their FIFO order.
        /// </summary>
        public void WriteState(Populous.Core.Serialization.StateWriter writer)
        {
            writer.Add(_capacity);
            writer.Add(_nextFreshSlot);
            writer.Add(_count);
            int extent = _capacity;
            while (extent > _nextFreshSlot && _generations[extent - 1] == 0 && !_alive[extent - 1])
            {
                extent--;
            }

            writer.Add(extent);
            for (int slot = 0; slot < extent; slot++)
            {
                writer.Add(_generations[slot]);
                writer.Add(_alive[slot]);
            }

            writer.Add(_freeSlots.Count);
            for (int i = 0; i < _freeSlots.Count; i++)
            {
                writer.Add(_freeSlots[i]);
            }
        }

        /// <summary>Overwrites the allocator with what <see cref="WriteState"/> wrote, growing it to the saved capacity.</summary>
        public void ReadState(Populous.Core.Serialization.StateReader reader)
        {
            int capacity = reader.ReadInt();
            if (capacity < _capacity || capacity > MaxCapacity)
            {
                throw new Populous.Core.Serialization.StateFormatException(Kind + " capacity " + capacity + " outside " + _capacity + "…" + MaxCapacity);
            }

            if (capacity > _capacity)
            {
                Grow(capacity - _capacity);
            }

            int next = reader.ReadInt();
            int count = reader.ReadInt();
            int extent = reader.ReadInt();
            if (next < 0 || next > capacity || count < 0 || count > next || extent < next || extent > capacity)
            {
                throw new Populous.Core.Serialization.StateFormatException(Kind + " allocator counters out of range");
            }

            int alive = 0;
            for (int slot = 0; slot < extent; slot++)
            {
                _generations[slot] = reader.ReadUInt();
                _alive[slot] = reader.ReadBool();
                if (_alive[slot])
                {
                    alive++;
                    if (slot >= next)
                    {
                        throw new Populous.Core.Serialization.StateFormatException(Kind + " slot " + slot + " is alive but was never handed out");
                    }
                }
            }

            if (alive != count)
            {
                throw new Populous.Core.Serialization.StateFormatException(Kind + " has " + alive + " live slots, the save counts " + count);
            }

            for (int slot = extent; slot < _capacity; slot++)
            {
                _generations[slot] = 0;
                _alive[slot] = false;
            }

            _nextFreshSlot = next;
            _count = count;
            _freeSlots.Clear();
            int free = reader.ReadCount(capacity);
            for (int i = 0; i < free; i++)
            {
                int slot = reader.ReadInt();
                if ((uint)slot >= (uint)next || _alive[slot])
                {
                    throw new Populous.Core.Serialization.StateFormatException(Kind + " free slot " + slot + " out of range or alive");
                }

                _freeSlots.TryEnqueue(slot);
            }
        }

        internal void SetGenerationForTests(int slot, int generation) => _generations[slot] = (uint)(generation - 1);

        // Stored values are generation − 1: MaxGeneration − 1 wraps to 0 (generation 1), never to "generation 0".
        private static uint NextStoredGeneration(uint stored) => stored >= EntityId.MaxGeneration - 1 ? 0u : stored + 1;

        // Pages for a fixed allocator: one page that fits it when small, else pages of the default size.
        private static int FixedPageSize(int capacity)
        {
            int size = PagedArray<uint>.MinimumPageSize;
            while (size < capacity && size < DefaultPageSize)
            {
                size <<= 1;
            }
            return size;
        }
    }
}
