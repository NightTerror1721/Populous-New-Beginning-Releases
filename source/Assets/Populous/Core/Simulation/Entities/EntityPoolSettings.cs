using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Sizes of one entity pool: how many slots it starts with, how many it may ever have, and the slots per page. The
    /// initial and maximum capacities are rounded up to whole pages (the maximum never above the id space).
    /// </summary>
    public readonly struct EntityPoolSettings
    {
        /// <summary>Slots per page unless a pool asks for another size (plan F5, Q1).</summary>
        public const int DefaultPageSize = 1024;

        /// <summary>The id space of one kind: 16,777,216 slots (plan F5, Q3).</summary>
        public const int IdSpace = EntityId.MaxIndex + 1;

        /// <summary>Settings; capacities are rounded up to whole pages of <paramref name="pageSize"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// A page size that is not a power of two in 16 … 65,536, a capacity below 1, or an initial capacity above the maximum.
        /// </exception>
        public EntityPoolSettings(int initialCapacity, int maxCapacity, int pageSize = DefaultPageSize)
        {
            if (pageSize < 16 || pageSize > 65536 || (pageSize & (pageSize - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "The page size must be a power of two in 16…65,536.");
            }
            if (maxCapacity < 1 || maxCapacity > IdSpace)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCapacity), maxCapacity, "The maximum must be in 1…16,777,216.");
            }
            if (initialCapacity < 1 || initialCapacity > maxCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "The initial capacity must be in 1…maximum.");
            }

            PageSize = pageSize;
            MaxCapacity = Math.Min(IdSpace, RoundUp(maxCapacity, pageSize));
            InitialCapacity = Math.Min(MaxCapacity, RoundUp(initialCapacity, pageSize));
        }

        /// <summary>Slots the pool starts with (whole pages).</summary>
        public int InitialCapacity { get; }

        /// <summary>Most slots the pool may grow to (whole pages, ≤ <see cref="IdSpace"/>).</summary>
        public int MaxCapacity { get; }

        /// <summary>Slots per page.</summary>
        public int PageSize { get; }

        /// <summary>False for <c>default(EntityPoolSettings)</c>.</summary>
        public bool IsValid => PageSize != 0;

        /// <summary>"1024/16777216 (pages of 1024)" (allocates).</summary>
        public override string ToString() => InitialCapacity + "/" + MaxCapacity + " (pages of " + PageSize + ")";

        private static int RoundUp(int value, int pageSize) => (int)(((long)value + pageSize - 1) / pageSize * pageSize);
    }
}
