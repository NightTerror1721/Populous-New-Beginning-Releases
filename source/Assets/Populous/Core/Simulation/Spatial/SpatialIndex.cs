using System;
using Populous.Core.Collections;
using Populous.Core.Spatial;

namespace Populous.Simulation.Spatial
{
    /// <summary>
    /// For one entity pool: which slots stand in each cell, as doubly linked lists threaded through per-slot links
    /// (plan F5, D10). A head per cell (N × N ints) and, per slot, the next and previous slot in its cell and the cell it
    /// is listed in, in pages parallel to the pool, so they grow with it and never move. Moving within a cell costs
    /// nothing; crossing into another cell unlinks and relinks in O(1). New entries go to the head of their cell.
    /// </summary>
    /// <remarks>
    /// Links are stored "plus one" so a fresh page (all zeros) means "not listed" without a fill. The index knows
    /// nothing of entity data: the <see cref="Entities.EntityRegistry"/> keeps it in step with positions, and
    /// <see cref="SpatialQueries"/> reads both. Allocation-free except in <see cref="Grow"/>.
    /// </remarks>
    public sealed class SpatialIndex
    {
        /// <summary>"No slot" and "no cell".</summary>
        public const int None = -1;

        private readonly int[] _heads;
        private readonly PagedArray<int> _nextPlusOne;
        private readonly PagedArray<int> _previousPlusOne;
        private readonly PagedArray<int> _cellPlusOne;
        private int _slotCapacity;

        /// <summary>An empty index for a map of <paramref name="metrics"/> and <paramref name="slotCapacity"/> slots.</summary>
        /// <exception cref="ArgumentException">Invalid metrics.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A negative capacity or an invalid page size.</exception>
        public SpatialIndex(MapMetrics metrics, int slotCapacity, int pageSize)
        {
            if (!metrics.IsValid)
            {
                throw new ArgumentException("the map metrics are not valid", nameof(metrics));
            }
            if (slotCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(slotCapacity), slotCapacity, "The capacity cannot be negative.");
            }

            Metrics = metrics;
            _heads = new int[metrics.CellCount];
            for (int i = 0; i < _heads.Length; i++)
            {
                _heads[i] = None;
            }
            _nextPlusOne = new PagedArray<int>(pageSize, slotCapacity);
            _previousPlusOne = new PagedArray<int>(pageSize, slotCapacity);
            _cellPlusOne = new PagedArray<int>(pageSize, slotCapacity);
            _slotCapacity = slotCapacity;
        }

        /// <summary>The map the cells belong to.</summary>
        public MapMetrics Metrics { get; }

        /// <summary>Slots the index has links for.</summary>
        public int SlotCapacity => _slotCapacity;

        /// <summary>Entries listed in some cell.</summary>
        public int Count { get; private set; }

        /// <summary>Makes room for <paramref name="slotCapacity"/> slots (with its pool; allocates when it grows).</summary>
        public void Grow(int slotCapacity)
        {
            if (slotCapacity <= _slotCapacity)
            {
                return;
            }
            _nextPlusOne.EnsureCapacity(slotCapacity);
            _previousPlusOne.EnsureCapacity(slotCapacity);
            _cellPlusOne.EnsureCapacity(slotCapacity);
            _slotCapacity = slotCapacity;
        }

        /// <summary>Lists <paramref name="slot"/> at the head of <paramref name="cellIndex"/>.</summary>
        /// <exception cref="InvalidOperationException">The slot is already listed (a programming error).</exception>
        public void Insert(int slot, int cellIndex)
        {
            CheckSlot(slot);
            CheckCell(cellIndex);
            if (_cellPlusOne[slot] != 0)
            {
                throw new InvalidOperationException("slot " + slot + " is already in cell " + (_cellPlusOne[slot] - 1));
            }
            Link(slot, cellIndex);
            Count++;
        }

        /// <summary>Takes <paramref name="slot"/> out of its cell; nothing happens when it is not listed.</summary>
        public void Remove(int slot)
        {
            CheckSlot(slot);
            if (_cellPlusOne[slot] == 0)
            {
                return;
            }
            Unlink(slot);
            Count--;
        }

        /// <summary>Moves <paramref name="slot"/> to <paramref name="cellIndex"/>: nothing to do in the same cell.</summary>
        /// <exception cref="InvalidOperationException">The slot is not listed (a programming error).</exception>
        public void Move(int slot, int cellIndex)
        {
            CheckSlot(slot);
            CheckCell(cellIndex);
            int current = _cellPlusOne[slot] - 1;
            if (current == cellIndex)
            {
                return;
            }
            if (current < 0)
            {
                throw new InvalidOperationException("slot " + slot + " is not in the index");
            }
            Unlink(slot);
            Link(slot, cellIndex);
        }

        /// <summary>The first slot listed in <paramref name="cellIndex"/>, or <see cref="None"/>.</summary>
        public int First(int cellIndex) => _heads[cellIndex];

        /// <summary>The slot after <paramref name="slot"/> in its cell, or <see cref="None"/> at the end.</summary>
        public int Next(int slot) => _nextPlusOne[slot] - 1;

        /// <summary>The cell <paramref name="slot"/> is listed in, or <see cref="None"/>.</summary>
        public int CellOf(int slot) => (uint)slot < (uint)_slotCapacity ? _cellPlusOne[slot] - 1 : None;

        /// <summary>
        /// Checks every list: heads and links agree in both directions, each entry is listed in the cell it records and
        /// appears once, and the total equals <see cref="Count"/>. For tests and debug checks: walks everything, allocates.
        /// </summary>
        public bool Validate(out string problem)
        {
            var seen = new bool[_slotCapacity];
            int listed = 0;
            for (int cell = 0; cell < _heads.Length; cell++)
            {
                int previous = None;
                for (int slot = _heads[cell]; slot != None; slot = Next(slot))
                {
                    if ((uint)slot >= (uint)_slotCapacity)
                    {
                        problem = "cell " + cell + " lists slot " + slot + ", outside the capacity";
                        return false;
                    }
                    if (seen[slot])
                    {
                        problem = "slot " + slot + " is listed twice (or a list has a cycle)";
                        return false;
                    }
                    seen[slot] = true;
                    if (CellOf(slot) != cell)
                    {
                        problem = "slot " + slot + " is listed in cell " + cell + " but records cell " + CellOf(slot);
                        return false;
                    }
                    if (_previousPlusOne[slot] - 1 != previous)
                    {
                        problem = "slot " + slot + " has previous " + (_previousPlusOne[slot] - 1) + ", expected " + previous;
                        return false;
                    }
                    previous = slot;
                    listed++;
                }
            }

            for (int slot = 0; slot < _slotCapacity; slot++)
            {
                if (!seen[slot] && _cellPlusOne[slot] != 0)
                {
                    problem = "slot " + slot + " records cell " + CellOf(slot) + " but is not in its list";
                    return false;
                }
            }

            if (listed != Count)
            {
                problem = "the lists hold " + listed + " entries, the count says " + Count;
                return false;
            }

            problem = null;
            return true;
        }

        /// <summary>
        /// Writes the index (plan F17.3): every non-empty cell with its slots from head to tail, so a load rebuilds the
        /// same order (query results and the simulation depend on it).
        /// </summary>
        internal void WriteState(Populous.Core.Serialization.StateWriter writer)
        {
            writer.Add(_slotCapacity);
            writer.Add(Count);
            for (int cell = 0; cell < _heads.Length; cell++)
            {
                int head = _heads[cell];
                if (head == None)
                {
                    continue;
                }

                int length = 0;
                for (int slot = head; slot != None; slot = _nextPlusOne[slot] - 1)
                {
                    length++;
                }

                writer.Add(cell);
                writer.Add(length);
                for (int slot = head; slot != None; slot = _nextPlusOne[slot] - 1)
                {
                    writer.Add(slot);
                }
            }

            writer.Add(None);
        }

        /// <summary>Replaces the index with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(Populous.Core.Serialization.StateReader reader)
        {
            int capacity = reader.ReadInt();
            Grow(capacity);
            int count = reader.ReadInt();
            for (int i = 0; i < _heads.Length; i++)
            {
                _heads[i] = None;
            }

            for (int slot = 0; slot < _slotCapacity; slot++)
            {
                _nextPlusOne[slot] = 0;
                _previousPlusOne[slot] = 0;
                _cellPlusOne[slot] = 0;
            }

            int listed = 0;
            int[] slots = System.Array.Empty<int>();
            for (int cell = reader.ReadInt(); cell != None; cell = reader.ReadInt())
            {
                if ((uint)cell >= (uint)_heads.Length || _heads[cell] != None)
                {
                    throw new Populous.Core.Serialization.StateFormatException("spatial index cell " + cell + " out of range or repeated");
                }

                int length = reader.ReadCount(_slotCapacity);
                if (slots.Length < length)
                {
                    slots = new int[length];
                }

                for (int i = 0; i < length; i++)
                {
                    int slot = reader.ReadInt();
                    if ((uint)slot >= (uint)_slotCapacity || _cellPlusOne[slot] != 0)
                    {
                        throw new Populous.Core.Serialization.StateFormatException("spatial index slot " + slot + " out of range or repeated");
                    }

                    slots[i] = slot;
                    _cellPlusOne[slot] = cell + 1;
                }

                for (int i = length - 1; i >= 0; i--)
                {
                    _cellPlusOne[slots[i]] = 0;
                    Link(slots[i], cell);
                }

                listed += length;
            }

            if (listed != count)
            {
                throw new Populous.Core.Serialization.StateFormatException("spatial index lists hold " + listed + " slots, the count says " + count);
            }

            Count = count;
        }

        /// <summary>Test hook: breaks a link so <see cref="Validate"/> can be tested.</summary>
        internal void CorruptForTests(int slot, int fakeCell) => _cellPlusOne[slot] = fakeCell + 1;

        private void Link(int slot, int cellIndex)
        {
            int head = _heads[cellIndex];
            _nextPlusOne[slot] = head + 1;
            _previousPlusOne[slot] = 0;
            if (head != None)
            {
                _previousPlusOne[head] = slot + 1;
            }
            _heads[cellIndex] = slot;
            _cellPlusOne[slot] = cellIndex + 1;
        }

        private void Unlink(int slot)
        {
            int cell = _cellPlusOne[slot] - 1;
            int next = _nextPlusOne[slot] - 1;
            int previous = _previousPlusOne[slot] - 1;
            if (previous != None)
            {
                _nextPlusOne[previous] = next + 1;
            }
            else
            {
                _heads[cell] = next;
            }
            if (next != None)
            {
                _previousPlusOne[next] = previous + 1;
            }
            _nextPlusOne[slot] = 0;
            _previousPlusOne[slot] = 0;
            _cellPlusOne[slot] = 0;
        }

        private void CheckSlot(int slot)
        {
            if ((uint)slot >= (uint)_slotCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "The slot is outside the index.");
            }
        }

        private void CheckCell(int cellIndex)
        {
            if ((uint)cellIndex >= (uint)_heads.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(cellIndex), cellIndex, "The cell is outside the map.");
            }
        }
    }
}
