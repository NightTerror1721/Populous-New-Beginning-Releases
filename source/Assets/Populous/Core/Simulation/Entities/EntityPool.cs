using System;
using Populous.Core.Collections;
using Populous.Core.Diagnostics;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// The live entities of one kind: their data in pages (slot = <see cref="EntityId.Index"/>) and their ids. Creating
    /// takes a slot, growing the pool by one page when every slot is taken and the pool is below its ceiling; a struct
    /// never moves, so a <c>ref</c> taken during a tick stays valid. Releasing is done only by the
    /// <see cref="EntityRegistry"/> at the end of a tick (plan F5, D5), never by game code.
    /// </summary>
    /// <remarks>
    /// Iterate with <c>foreach (int slot in pool.Slots)</c>: ascending slot order over [0, <see cref="HighWater"/>),
    /// skipping free slots. The order depends only on the history of creations and releases, so it is the same on every
    /// machine (D6). Allocation-free except when it grows.
    /// </remarks>
    public sealed class EntityPool<T> where T : struct
    {
        private readonly PagedArray<T> _data;
        private readonly PagedArray<bool> _destroyRequested;
        private readonly EntityIdAllocator _ids;
        private readonly ILog _log;

        /// <summary>Slots per page of the pool's storage (a power of two).</summary>
        public int PageSize => _data.PageSize;

        /// <summary>Pages of the pool's storage; slot s is item s mod <see cref="PageSize"/> of page s / <see cref="PageSize"/>.</summary>
        public int PageCount => _data.PageCount;

        /// <summary>Page <paramref name="page"/> of the pool's items, for reading only (plan F18.1 P6).</summary>
        public ReadOnlyMemory<T> ReadPage(int page) => _data.Page(page);

        internal EntityPool(EntityKind kind, EntityPoolSettings settings, ILog log)
        {
            if (!settings.IsValid)
            {
                throw new ArgumentException("the pool settings are not valid", nameof(settings));
            }

            _log = log ?? throw new ArgumentNullException(nameof(log));
            Settings = settings;
            _ids = new EntityIdAllocator(kind, settings.InitialCapacity, settings.MaxCapacity, settings.PageSize);
            _data = new PagedArray<T>(settings.PageSize, settings.InitialCapacity);
            _destroyRequested = new PagedArray<bool>(settings.PageSize, settings.InitialCapacity);
        }

        /// <summary>The kind of every entity of the pool.</summary>
        public EntityKind Kind => _ids.Kind;

        /// <summary>The sizes the pool was built with.</summary>
        public EntityPoolSettings Settings { get; }

        /// <summary>Live entities.</summary>
        public int Count => _ids.Count;

        /// <summary>Slots now (whole pages).</summary>
        public int Capacity => _ids.Capacity;

        /// <summary>Most slots the pool can grow to.</summary>
        public int MaxCapacity => _ids.MaxCapacity;

        /// <summary>Slots ever used: iterate [0, HighWater).</summary>
        public int HighWater => _ids.HighWater;

        /// <summary>Pages added after the pool was created (shown on the debug panel: each one was an allocation).</summary>
        public int PageGrowths { get; private set; }

        /// <summary>The live slots in ascending order (allocation-free <c>foreach</c>).</summary>
        public EntitySlots Slots => new EntitySlots(_ids);

        /// <summary>True when <paramref name="id"/> is a live entity of this pool.</summary>
        public bool IsAlive(EntityId id) => _ids.IsAlive(id);

        /// <summary>True when <paramref name="slot"/> holds a live entity.</summary>
        public bool IsAliveSlot(int slot) => _ids.IsSlotAlive(slot);

        /// <summary>The id of the entity in <paramref name="slot"/>; <see cref="EntityId.None"/> for a free slot.</summary>
        public EntityId IdAt(int slot) => _ids.IdAt(slot);

        /// <summary>True when the entity's destruction was requested this tick (it is still alive until the tick ends).</summary>
        public bool IsDestroyRequested(EntityId id) => _ids.IsAlive(id) && _destroyRequested[id.Index];

        /// <summary>
        /// The data of a live entity, by reference. A stale or foreign id throws <see cref="InvalidOperationException"/>:
        /// callers that may hold old ids check <see cref="IsAlive"/> first.
        /// </summary>
        public ref T Get(EntityId id)
        {
            if (!_ids.IsAlive(id))
            {
                ThrowNotAlive(id);
            }
            return ref _data[id.Index];
        }

        /// <summary>The slot of a live entity; false (and -1) for a stale or foreign id.</summary>
        public bool TryGetSlot(EntityId id, out int slot)
        {
            if (_ids.IsAlive(id))
            {
                slot = id.Index;
                return true;
            }
            slot = -1;
            return false;
        }

        /// <summary>The data in <paramref name="slot"/>, by reference, without an aliveness check (hot loops after <see cref="IsAliveSlot"/>).</summary>
        public ref T AtSlot(int slot) => ref _data[slot];

        /// <summary>The data in <paramref name="slot"/>, read only, without an aliveness check.</summary>
        public ref readonly T ReadAtSlot(int slot) => ref _data[slot];

        /// <summary>
        /// Takes a slot for a new entity and resets its data to <c>default</c>. Grows one page when full and below the
        /// ceiling (<paramref name="grew"/> = true, logged at Info); false when the pool is at its ceiling.
        /// </summary>
        internal bool TryCreate(out EntityId id, out bool grew)
        {
            grew = false;
            if (!_ids.TryAllocate(out id))
            {
                if (!_ids.CanGrow)
                {
                    return false;
                }

                Grow();
                grew = true;
                _ids.TryAllocate(out id);
            }

            _data[id.Index] = default;
            _destroyRequested[id.Index] = false;
            return true;
        }

        /// <summary>Marks a live entity for release at the end of the tick; false when it was already marked or is not alive.</summary>
        internal bool MarkDestroyRequested(EntityId id)
        {
            if (!_ids.IsAlive(id) || _destroyRequested[id.Index])
            {
                return false;
            }
            _destroyRequested[id.Index] = true;
            return true;
        }

        /// <summary>Releases a live entity's slot (the registry only, at the end of the tick); false for a stale id.</summary>
        internal bool Release(EntityId id)
        {
            if (!_ids.Release(id))
            {
                return false;
            }
            _destroyRequested[id.Index] = false;
            _data[id.Index] = default;
            return true;
        }

        /// <summary>Adds the pool's state to a state hash: allocator state, then every live struct, field by field, in slot order.</summary>
        internal void AppendTo<TFields>(ref StateHasher hasher, TFields fields) where TFields : struct, IEntityFieldHasher<T>
        {
            hasher.Add((int)Kind);
            _ids.AppendTo(ref hasher);
            int highWater = _ids.HighWater;
            for (int slot = 0; slot < highWater; slot++)
            {
                if (_ids.IsSlotAlive(slot))
                {
                    fields.Append(ref hasher, in _data[slot]);
                }
            }
        }

        /// <summary>Writes the pool (plan F17.3): its allocator, then every live slot's data and destroy flag, in slot order.</summary>
        internal void WriteState<TCodec>(StateWriter writer, TCodec codec) where TCodec : struct, IEntityStateCodec<T>
        {
            writer.Add((byte)Kind);
            _ids.WriteState(writer);
            writer.Add(PageGrowths);
            int highWater = _ids.HighWater;
            for (int slot = 0; slot < highWater; slot++)
            {
                if (_ids.IsSlotAlive(slot))
                {
                    codec.Write(writer, in _data[slot]);
                    writer.Add(_destroyRequested[slot]);
                }
            }
        }

        /// <summary>Overwrites the pool with what <see cref="WriteState{TCodec}"/> wrote; free slots are left cleared.</summary>
        internal void ReadState<TCodec>(StateReader reader, TCodec codec) where TCodec : struct, IEntityStateCodec<T>
        {
            if (reader.ReadByte() != (byte)Kind)
            {
                throw new StateFormatException("the save's pool is not of " + Kind);
            }

            int oldHighWater = _ids.HighWater;
            _ids.ReadState(reader);
            _data.EnsureCapacity(_ids.Capacity);
            _destroyRequested.EnsureCapacity(_ids.Capacity);
            PageGrowths = reader.ReadInt();
            int highWater = _ids.HighWater;
            int end = Math.Max(highWater, oldHighWater);
            for (int slot = 0; slot < end; slot++)
            {
                _data[slot] = default;
                _destroyRequested[slot] = false;
                if (slot < highWater && _ids.IsSlotAlive(slot))
                {
                    codec.Read(reader, ref _data[slot]);
                    _destroyRequested[slot] = reader.ReadBool();
                }
            }
        }

        private void Grow()
        {
            int slots = Math.Min(Settings.PageSize, _ids.MaxCapacity - _ids.Capacity);
            _ids.Grow(slots);
            _data.EnsureCapacity(_ids.Capacity);
            _destroyRequested.EnsureCapacity(_ids.Capacity);
            PageGrowths++;
            if (_log.IsEnabled(LogLevel.Info))
            {
                _log.Info(LogCategories.Simulation, Kind + " pool grew to " + _ids.Capacity + " slots (" + _ids.Count + " alive).");
            }
        }

        private void ThrowNotAlive(EntityId id) =>
            throw new InvalidOperationException(id + " is not a live " + Kind + " (stale, released or of another kind).");
    }
}
