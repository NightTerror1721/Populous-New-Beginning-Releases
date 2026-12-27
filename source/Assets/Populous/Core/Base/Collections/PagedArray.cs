using System;
using System.Runtime.CompilerServices;

namespace Populous.Core.Collections
{
    /// <summary>
    /// Storage of <typeparamref name="T"/> in fixed-size pages: element <c>i</c> is <c>pages[i &gt;&gt; shift][i &amp; mask]</c>.
    /// Growing adds whole pages and never moves an element, so a <c>ref</c> or an index stays valid for the life of the
    /// array. Allocation-free except in <see cref="AddPages"/> and <see cref="EnsureCapacity"/>.
    /// </summary>
    /// <remarks>
    /// Why pages instead of one array that doubles: doubling copies every element and invalidates every <c>ref</c>
    /// held at that moment; with pages the cost of growth is one new array of <see cref="PageSize"/> elements and the
    /// existing ones are untouched (plan F5, D1).
    /// </remarks>
    public sealed class PagedArray<T>
    {
        /// <summary>Smallest page size accepted.</summary>
        public const int MinimumPageSize = 16;

        private readonly int _shift;
        private readonly int _mask;
        private T[][] _pages;
        private int _pageCount;

        /// <summary>
        /// An array of at least <paramref name="initialCapacity"/> elements (rounded up to whole pages, at least 0) in
        /// pages of <paramref name="pageSize"/> elements (a power of two ≥ <see cref="MinimumPageSize"/>).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A page size that is not a power of two ≥ 16, or a negative capacity.</exception>
        public PagedArray(int pageSize, int initialCapacity)
        {
            if (pageSize < MinimumPageSize || (pageSize & (pageSize - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "The page size must be a power of two of at least 16.");
            }
            if (initialCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "The capacity cannot be negative.");
            }

            PageSize = pageSize;
            _mask = pageSize - 1;
            int shift = 0;
            while ((1 << shift) < pageSize)
            {
                shift++;
            }
            _shift = shift;
            _pages = new T[Math.Max(4, PagesFor(initialCapacity))][];
            AddPages(PagesFor(initialCapacity));
        }

        /// <summary>Elements per page (a power of two).</summary>
        public int PageSize { get; }

        /// <summary>Pages allocated.</summary>
        public int PageCount => _pageCount;

        /// <summary>Elements that fit: <see cref="PageCount"/> × <see cref="PageSize"/>.</summary>
        public int Capacity => _pageCount << _shift;

        /// <summary>
        /// The element at <paramref name="index"/>, by reference. An index outside [0, <see cref="Capacity"/>) throws
        /// <see cref="IndexOutOfRangeException"/> (the inner array access does the check).
        /// </summary>
        public ref T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                int page = index >> _shift;
                if ((uint)page >= (uint)_pageCount)
                {
                    ThrowOutside(index);
                }
                return ref _pages[page][index & _mask];
            }
        }

        /// <summary>Adds <paramref name="count"/> pages of default elements (allocates). Existing pages are untouched.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative count, or a capacity above <see cref="int.MaxValue"/>.</exception>
        public void AddPages(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "The page count cannot be negative.");
            }
            if (((long)_pageCount + count) << _shift > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "The capacity would exceed int.MaxValue.");
            }

            int needed = _pageCount + count;
            if (needed > _pages.Length)
            {
                // Only the small table of page references grows; the pages themselves never move.
                var table = new T[Math.Max(needed, _pages.Length * 2)][];
                Array.Copy(_pages, table, _pageCount);
                _pages = table;
            }

            for (int i = 0; i < count; i++)
            {
                _pages[_pageCount++] = new T[PageSize];
            }
        }

        /// <summary>Adds pages until at least <paramref name="capacity"/> elements fit (allocates only when it grows).</summary>
        public void EnsureCapacity(int capacity)
        {
            if (capacity > Capacity)
            {
                AddPages(PagesFor(capacity) - _pageCount);
            }
        }

        /// <summary>Sets every element to <c>default</c>; the pages are kept.</summary>
        public void Clear()
        {
            for (int i = 0; i < _pageCount; i++)
            {
                Array.Clear(_pages[i], 0, PageSize);
            }
        }

        /// <summary>
        /// The elements [<paramref name="start"/>, <paramref name="start"/> + <paramref name="length"/>) of one page, as a
        /// span (the range must not cross a page edge). For bulk work (clearing, hashing) without per-element indexing.
        /// </summary>
        public Span<T> PageSpan(int start, int length)
        {
            int page = start >> _shift;
            int offset = start & _mask;
            if ((uint)page >= (uint)_pageCount || length < 0 || offset + length > PageSize)
            {
                throw new ArgumentOutOfRangeException(nameof(start), start, "The range is outside one page.");
            }
            return new Span<T>(_pages[page], offset, length);
        }

        /// <summary>
        /// Page <paramref name="page"/> for reading (plan F18.1 P6: a job reads the people where they are). Pages never move or
        /// shrink, so the memory stays valid while the array lives; a page added later is not in it.
        /// </summary>
        public ReadOnlyMemory<T> Page(int page)
        {
            if ((uint)page >= (uint)_pageCount)
            {
                throw new ArgumentOutOfRangeException(nameof(page), page, "No such page.");
            }

            return _pages[page];
        }

        // Kept out of the indexer so the hot path stays small enough to inline.
        private void ThrowOutside(int index) =>
            throw new IndexOutOfRangeException("Index " + index + " is outside the paged array (capacity " + Capacity + ").");

        private int PagesFor(int capacity) => (int)(((long)capacity + PageSize - 1) >> _shift);
    }
}
