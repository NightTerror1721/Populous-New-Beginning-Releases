using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// The int blocks of live effects (plan F10.2): their state words and private arguments. Blocks come in power-of-two size
    /// classes with a free list each, so a released block is reused by the next effect of its class. Memory is paged: a page is
    /// never moved, so a span handed to a piece stays valid while that piece spawns more effects. No allocation once the arena
    /// has seen its largest load. Hashed: blocks and free lists are part of the state.
    /// </summary>
    public sealed class EffectStateArena : IStateHashable
    {
        /// <summary>Ints per page; the largest block an effect may ask for.</summary>
        public const int PageWords = 8192;

        private const int MinClass = 2;
        private const int Classes = 14;

        // Room in each free list from the start [P]: a match full of short effects (the whirlwinds' dust and splashes) frees
        // many blocks of one class in a turn, and a list that grows then allocates mid-match.
        private const int FreeListCapacity = 128;

        private readonly List<int>[] _free = new List<int>[Classes];
        private readonly List<int[]> _pages = new List<int[]>();
        private int _pageTop;

        /// <summary>An empty arena with one page.</summary>
        public EffectStateArena()
        {
            for (int i = 0; i < Classes; i++)
            {
                _free[i] = new List<int>(FreeListCapacity);
            }

            _pages.Add(new int[PageWords]);
        }

        /// <summary>Pages in use.</summary>
        public int Pages => _pages.Count;

        /// <summary>A zeroed block of at least <paramref name="words"/>; returns its offset (−1 for 0 words).</summary>
        /// <exception cref="ArgumentOutOfRangeException">More than <see cref="PageWords"/>.</exception>
        public int Allocate(int words)
        {
            if (words <= 0)
            {
                return -1;
            }

            if (words > PageWords)
            {
                throw new ArgumentOutOfRangeException(nameof(words), words, "an effect block holds at most " + PageWords + " ints");
            }

            int sizeClass = ClassOf(words);
            int size = 1 << sizeClass;
            List<int> free = _free[sizeClass];
            int offset;
            if (free.Count > 0)
            {
                offset = free[free.Count - 1];
                free.RemoveAt(free.Count - 1);
            }
            else
            {
                if (_pageTop + size > PageWords)
                {
                    _pages.Add(new int[PageWords]);
                    _pageTop = 0;
                }

                offset = ((_pages.Count - 1) * PageWords) + _pageTop;
                _pageTop += size;
            }

            Array.Clear(_pages[offset / PageWords], offset % PageWords, size);
            return offset;
        }

        /// <summary>Gives a block back (<paramref name="words"/> as allocated).</summary>
        public void Free(int offset, int words)
        {
            if (offset >= 0 && words > 0)
            {
                _free[ClassOf(words)].Add(offset);
            }
        }

        /// <summary>The block at <paramref name="offset"/>.</summary>
        public Span<int> Slice(int offset, int words) =>
            offset < 0 || words <= 0 ? Span<int>.Empty : new Span<int>(_pages[offset / PageWords], offset % PageWords, words);

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_pages.Count);
            hasher.Add(_pageTop);
            for (int p = 0; p < _pages.Count; p++)
            {
                int used = p == _pages.Count - 1 ? _pageTop : PageWords;
                hasher.Add(new ReadOnlySpan<int>(_pages[p], 0, used));
            }

            for (int c = 0; c < Classes; c++)
            {
                List<int> free = _free[c];
                hasher.Add(free.Count);
                for (int i = 0; i < free.Count; i++)
                {
                    hasher.Add(free[i]);
                }
            }
        }

        private static int ClassOf(int words)
        {
            int sizeClass = MinClass;
            while ((1 << sizeClass) < words)
            {
                sizeClass++;
            }

            return sizeClass;
        }

        /// <summary>Writes the arena (plan F17.3): the pages, the top of the last one and each size class's free blocks in order.</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_pageTop);
            writer.Add(_pages.Count);
            for (int i = 0; i < _pages.Count; i++)
            {
                writer.AddArray(_pages[i]);
            }

            for (int c = 0; c < Classes; c++)
            {
                List<int> free = _free[c];
                writer.Add(free.Count);
                for (int i = 0; i < free.Count; i++)
                {
                    writer.Add(free[i]);
                }
            }
        }

        /// <summary>Overwrites the arena with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _pageTop = reader.ReadInt();
            int pages = reader.ReadCount(1 << 16);
            if (pages < 1)
            {
                throw new StateFormatException("an effect arena has at least one page");
            }

            while (_pages.Count > pages)
            {
                _pages.RemoveAt(_pages.Count - 1);
            }

            for (int i = 0; i < pages; i++)
            {
                if (i == _pages.Count)
                {
                    _pages.Add(new int[PageWords]);
                }

                reader.ReadArray(_pages[i].AsSpan());
            }

            for (int c = 0; c < Classes; c++)
            {
                List<int> free = _free[c];
                free.Clear();
                int count = reader.ReadCount(1 << 24);
                for (int i = 0; i < count; i++)
                {
                    free.Add(reader.ReadInt());
                }
            }
        }
    }
}
