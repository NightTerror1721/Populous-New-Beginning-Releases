using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Read-only access to a pool for presentation and tools: <c>ref readonly</c> data by slot and the slot enumerator.
    /// A struct over the pool, so taking one allocates nothing.
    /// </summary>
    public readonly struct EntityPoolView<T> where T : struct
    {
        private readonly EntityPool<T> _pool;

        /// <summary>A view of <paramref name="pool"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="pool"/> is null.</exception>
        public EntityPoolView(EntityPool<T> pool)
        {
            _pool = pool ?? throw new ArgumentNullException(nameof(pool));
        }

        /// <summary>The kind of the pool.</summary>
        public EntityKind Kind => _pool.Kind;

        /// <summary>Live entities.</summary>
        public int Count => _pool.Count;

        /// <summary>Slots allocated (pages × page size): a view pool of this size never needs to grow.</summary>
        public int Capacity => _pool.Capacity;

        /// <summary>One past the highest slot ever used: iterate slots below it.</summary>
        public int HighWater => _pool.HighWater;

        /// <summary>Whether <paramref name="slot"/> holds a live entity.</summary>
        public bool IsAliveSlot(int slot) => _pool.IsAliveSlot(slot);

        /// <summary>The id of the entity in <paramref name="slot"/> (its current generation).</summary>
        public EntityId IdAt(int slot) => _pool.IdAt(slot);

        /// <summary>The data in <paramref name="slot"/>, without an aliveness check.</summary>
        public ref readonly T Read(int slot) => ref _pool.ReadAtSlot(slot);

        /// <summary>The slot of a live <paramref name="id"/>; false for a stale id or another kind.</summary>
        public bool TryRead(EntityId id, out int slot) => _pool.TryGetSlot(id, out slot);

        /// <summary>The live slots, in slot order (foreach without allocation).</summary>
        public EntitySlots Slots => _pool.Slots;

        /// <summary>Slots per page of the storage (a power of two).</summary>
        public int PageSize => _pool.PageSize;

        /// <summary>Pages of the storage.</summary>
        public int PageCount => _pool.PageCount;

        /// <summary>
        /// Page <paramref name="page"/> of the items, for reading only (plan F18.1 P6: the people view's job reads the units where they
        /// are, pinned for the frame). Valid while the match lives; the pool adds pages, it never moves them.
        /// </summary>
        public ReadOnlyMemory<T> ReadPage(int page) => _pool.ReadPage(page);
    }
}
