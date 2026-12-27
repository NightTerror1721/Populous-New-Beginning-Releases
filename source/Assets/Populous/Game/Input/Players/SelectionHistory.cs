using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Selection;

namespace Populous.Input.Players
{
    /// <summary>
    /// The local tribe's last selections, for Shift + Backspace (plan F6.6, D23, Q18): a stack of up to
    /// <see cref="Depth"/> entries of up to <see cref="OrderLimits.MaxListedUnits"/> ids each, in fixed buffers made once.
    /// <see cref="Observe"/> pushes the selection each time its version moves, skipping empty selections and repeats;
    /// <see cref="TryRestore"/> drops the entry that is the current selection and hands out the one before it, which the
    /// caller sends as <c>selection.units</c> (Replace): the simulation skips ids that died meanwhile, and the restored
    /// selection is pushed again when it arrives. Local to this seat, so the history is not game state; the restore is a
    /// normal command, so replays stay exact. No allocation after construction.
    /// </summary>
    public sealed class SelectionHistory
    {
        /// <summary>Entries kept (Q18).</summary>
        public const int DefaultDepth = 8;

        private readonly EntityId[][] _entries;
        private readonly int[] _counts;
        private readonly EntityId[] _current = new EntityId[OrderLimits.MaxListedUnits];
        private int _first;
        private int _seenVersion = -1;

        /// <summary>A history of <paramref name="depth"/> entries.</summary>
        public SelectionHistory(int depth = DefaultDepth)
        {
            if (depth < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(depth), "the history keeps at least one selection");
            }

            _entries = new EntityId[depth][];
            _counts = new int[depth];
            for (int i = 0; i < depth; i++)
            {
                _entries[i] = new EntityId[OrderLimits.MaxListedUnits];
            }
        }

        /// <summary>Entries the stack can hold.</summary>
        public int Depth => _entries.Length;

        /// <summary>Entries held now.</summary>
        public int Count { get; private set; }

        /// <summary>Pushes <paramref name="tribe"/>'s selection if its version moved since the last call and it is new.</summary>
        public void Observe(ISelectionView view, TribeId tribe)
        {
            int version = view.VersionOf(tribe);
            if (version == _seenVersion)
            {
                return;
            }

            _seenVersion = version;
            int count = ReadSelection(view, tribe, _current);
            if (count == 0 || (Count > 0 && IsTop(_current, count)))
            {
                return;
            }

            int slot;
            if (Count == Depth)
            {
                slot = _first; // full: the oldest makes room
                _first = (_first + 1) % Depth;
            }
            else
            {
                slot = (_first + Count) % Depth;
                Count++;
            }

            Array.Copy(_current, _entries[slot], count);
            _counts[slot] = count;
        }

        /// <summary>
        /// The selection to restore: the newest entry that is not the current selection, taken off the stack. False when
        /// there is none. <paramref name="ids"/> is the history's own buffer, valid until the next call.
        /// </summary>
        public bool TryRestore(ISelectionView view, TribeId tribe, out EntityId[] ids, out int count)
        {
            if (Count > 0)
            {
                int current = ReadSelection(view, tribe, _current);
                if (current > 0 && IsTop(_current, current))
                {
                    Count--; // the current selection is not a step back
                }
            }

            if (Count == 0)
            {
                ids = null;
                count = 0;
                return false;
            }

            Count--;
            int slot = (_first + Count) % Depth;
            ids = _entries[slot];
            count = _counts[slot];
            return true;
        }

        /// <summary>Forgets every entry (a new match).</summary>
        public void Clear()
        {
            Count = 0;
            _first = 0;
            _seenVersion = -1;
        }

        private static int ReadSelection(ISelectionView view, TribeId tribe, EntityId[] into)
        {
            int count = 0;
            foreach (EntityId id in view.Selected(tribe))
            {
                if (count == into.Length)
                {
                    break;
                }

                into[count++] = id;
            }

            return count;
        }

        private bool IsTop(EntityId[] ids, int count)
        {
            int slot = (_first + Count - 1) % Depth;
            if (_counts[slot] != count)
            {
                return false;
            }

            EntityId[] top = _entries[slot];
            for (int i = 0; i < count; i++)
            {
                if (top[i] != ids[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
