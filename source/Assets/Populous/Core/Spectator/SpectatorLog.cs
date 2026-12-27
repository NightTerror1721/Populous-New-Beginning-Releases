using System;
using Populous.Data.Spectator;

namespace Populous.Spectator
{
    /// <summary>
    /// The spectator's event feed (plan F19.7 P8): the last <see cref="Capacity"/> notable interest events, newest first.
    /// A kind writes a line as its <see cref="InterestFeed"/> says (a battle when it starts, a death every time); the same
    /// line (kind, tribes and detail) again within <c>feedGapMs</c> is skipped. No allocation after construction.
    /// </summary>
    public sealed class SpectatorLog
    {
        /// <summary>Lines kept.</summary>
        public const int Capacity = 16;

        private readonly SpectatorCatalog _catalog;
        private readonly SpectatorLogEntry[] _lines = new SpectatorLogEntry[Capacity];
        private int _head;
        private int _count;
        private int _serial;

        /// <summary>A log of the kinds of <paramref name="catalog"/>.</summary>
        public SpectatorLog(SpectatorCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        /// <summary>Lines kept now.</summary>
        public int Count => _count;

        /// <summary>The serial of the newest line (0: none yet); a view redraws when it moves.</summary>
        public int Version => _serial;

        /// <summary>Line <paramref name="index"/>, 0 the newest.</summary>
        public ref readonly SpectatorLogEntry this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return ref _lines[(_head - 1 - index + Capacity) % Capacity];
            }
        }

        /// <summary>
        /// Notes <paramref name="e"/>, summed into hotspot <paramref name="hotspot"/> (<paramref name="born"/>: it started it)
        /// at <paramref name="nowMs"/>. Returns whether a line was written.
        /// </summary>
        public bool Note(in InterestEvent e, int hotspot, bool born, long nowMs)
        {
            if ((uint)e.Kind >= (uint)_catalog.Kinds.Count)
            {
                return false;
            }

            InterestFeed rule = _catalog.Kinds[e.Kind].Feed;
            if (rule == InterestFeed.Never || (rule == InterestFeed.New && !born))
            {
                return false;
            }

            int gap = _catalog.Tuning.FeedGapMs;
            for (int i = 0; i < _count; i++)
            {
                ref readonly SpectatorLogEntry line = ref this[i];
                if (nowMs - line.Ms >= gap)
                {
                    break; // newest first: the rest are older still
                }

                if (line.Kind == e.Kind && line.Tribe == e.Tribe && line.Other == e.Other && line.Detail == e.Detail)
                {
                    return false;
                }
            }

            _lines[_head] = new SpectatorLogEntry(++_serial, e.Kind, e.Tribe, e.Other, e.Detail, e.At, hotspot, nowMs);
            _head = (_head + 1) % Capacity;
            if (_count < Capacity)
            {
                _count++;
            }

            return true;
        }

        /// <summary>Forgets every line (a new match).</summary>
        public void Clear()
        {
            _head = 0;
            _count = 0;
            _serial++; // views keyed on Version redraw (serials keep growing)
        }
    }
}
