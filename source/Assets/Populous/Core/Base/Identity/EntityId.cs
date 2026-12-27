using System;
using Populous.Core.Hashing;

namespace Populous.Core.Identity
{
    /// <summary>
    /// Handle to an entity: kind (bits 52-48) · slot index (bits 47-24) · generation (bits 23-0), packed in a ulong whose
    /// bits 53-63 are always zero, so the value fits a Lua number (a double) exactly and scripts receive ids as plain
    /// numbers. When an entity dies its slot's generation changes, so every old id to it stops being valid instead of
    /// silently pointing at the slot's next owner. <c>default(EntityId)</c> is <see cref="None"/>. An id is valid only
    /// while its <see cref="EntityIdAllocator"/> says <see cref="EntityIdAllocator.IsAlive"/>.
    /// </summary>
    public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>, IStateHashable
    {
        /// <summary>Bits of the generation (the lowest).</summary>
        public const int GenerationBits = 24;

        /// <summary>Bits of the slot index.</summary>
        public const int IndexBits = 24;

        /// <summary>Bits of the kind (the highest used).</summary>
        public const int KindBits = 5;

        /// <summary>Bits used in total: 53, the integer precision of a double.</summary>
        public const int UsedBits = GenerationBits + IndexBits + KindBits;

        /// <summary>Largest slot index: 16,777,215.</summary>
        public const int MaxIndex = (1 << IndexBits) - 1;

        /// <summary>Largest generation: 16,777,215 (0 is never used by a live id).</summary>
        public const int MaxGeneration = (1 << GenerationBits) - 1;

        /// <summary>Largest kind value: 31.</summary>
        public const int MaxKind = (1 << KindBits) - 1;

        /// <summary>Largest raw value: 2^53 − 1.</summary>
        public const ulong MaxRaw = (1UL << UsedBits) - 1;

        private const int IndexShift = GenerationBits;
        private const int KindShift = GenerationBits + IndexBits;

        /// <summary>The packed value (what saves, replays and Lua carry).</summary>
        public readonly ulong Raw;

        private EntityId(ulong raw)
        {
            Raw = raw;
        }

        /// <summary>Nobody.</summary>
        public static EntityId None => default;

        /// <summary>
        /// Packs an id. Throws <see cref="ArgumentOutOfRangeException"/> for kind <see cref="EntityKind.None"/> or above
        /// <see cref="MaxKind"/>, an index outside [0, <see cref="MaxIndex"/>], or a generation outside
        /// [1, <see cref="MaxGeneration"/>]: allocators never produce those.
        /// </summary>
        public static EntityId Create(EntityKind kind, int index, int generation)
        {
            if (kind == EntityKind.None || (int)kind > MaxKind)
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind must be in 1…31.");
            }
            if ((uint)index > MaxIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "The index must be in 0…16,777,215.");
            }
            if (generation < 1 || generation > MaxGeneration)
            {
                throw new ArgumentOutOfRangeException(nameof(generation), generation, "The generation must be in 1…16,777,215.");
            }
            return new EntityId(((ulong)kind << KindShift) | ((ulong)index << IndexShift) | (uint)generation);
        }

        /// <summary>
        /// Reads an id from a saved, replayed or scripted value. False (and <see cref="None"/>) for a value above
        /// <see cref="MaxRaw"/>, for kind None with other bits set, and for a real kind with generation 0.
        /// </summary>
        public static bool TryFromRaw(ulong raw, out EntityId id)
        {
            id = None;
            if (raw == 0)
            {
                return true;
            }
            if (raw > MaxRaw)
            {
                return false;
            }

            var candidate = new EntityId(raw);
            if (candidate.Kind == EntityKind.None || candidate.Generation == 0)
            {
                return false;
            }
            id = candidate;
            return true;
        }

        /// <summary>What the id points at.</summary>
        public EntityKind Kind => (EntityKind)(Raw >> KindShift);

        /// <summary>The slot in its kind's pool.</summary>
        public int Index => (int)((Raw >> IndexShift) & MaxIndex);

        /// <summary>How many times the slot had been reused when this id was handed out (1…16,777,215).</summary>
        public int Generation => (int)(Raw & MaxGeneration);

        /// <summary>True for <see cref="None"/>.</summary>
        public bool IsNone => Raw == 0;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) => hasher.Add(Raw);

        /// <summary>Same entity and generation.</summary>
        public static bool operator ==(EntityId a, EntityId b) => a.Raw == b.Raw;

        /// <summary>Different entity or generation.</summary>
        public static bool operator !=(EntityId a, EntityId b) => a.Raw != b.Raw;

        /// <inheritdoc />
        public bool Equals(EntityId other) => Raw == other.Raw;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is EntityId other && Raw == other.Raw;

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((int)Raw ^ (int)(Raw >> 32));

        /// <summary>Orders by raw value: kind, then index, then generation.</summary>
        public int CompareTo(EntityId other) => Raw.CompareTo(other.Raw);

        /// <summary>"Unit#12.3" (kind, index, generation) or "None" (allocates).</summary>
        public override string ToString() => IsNone ? "None" : Kind + "#" + Index + "." + Generation;
    }
}
