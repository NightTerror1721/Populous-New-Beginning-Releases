using System;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// The things of one kind a tribe remembers (plan F13.12 PR C): a copy of each one's data as last seen, found by the cell it
    /// stood on (a list per cell) or by its entity slot. One record per entity; a record outlives its entity (a building
    /// destroyed out of sight stays remembered) until its cell is seen. Slots of forgotten records are reused; no allocation
    /// once the arrays reach their high water.
    /// </summary>
    public sealed class MemoryRecords<T>
        where T : struct
    {
        private const int None = -1;
        private const int MaxSlots = 1 << 24; // an entity index has 24 bits
        private readonly int[] _first; // per cell: its first record
        private EntityId[] _ids;
        private T[] _data;
        private int[] _cells;
        private int[] _next; // the next record of the cell; of a free slot, the next free one
        private int[] _ofEntity = Array.Empty<int>(); // per entity index: the newest record made for that index + 1
        private int _free = None;

        internal MemoryRecords(int cells, int capacity)
        {
            _first = new int[cells];
            Array.Fill(_first, None);
            capacity = Math.Max(16, capacity);
            _ids = new EntityId[capacity];
            _data = new T[capacity];
            _cells = new int[capacity];
            _next = new int[capacity];
        }

        /// <summary>Records held.</summary>
        public int Count { get; private set; }

        /// <summary>Slots ever used: iterate 0 … HighWater − 1 and skip those whose <see cref="IdAt"/> is none.</summary>
        public int HighWater { get; private set; }

        /// <summary>The entity remembered in <paramref name="slot"/>, or none.</summary>
        public EntityId IdAt(int slot) => _ids[slot];

        /// <summary>The cell the thing in <paramref name="slot"/> stood on.</summary>
        public int CellAt(int slot) => _cells[slot];

        /// <summary>The thing in <paramref name="slot"/> as last seen.</summary>
        public ref readonly T At(int slot) => ref _data[slot];

        /// <summary>Finds the record of <paramref name="id"/>.</summary>
        public bool TryFind(EntityId id, out int slot)
        {
            slot = !id.IsNone && id.Index < _ofEntity.Length ? _ofEntity[id.Index] - 1 : None;
            if (slot >= 0 && _ids[slot] == id)
            {
                return true;
            }

            slot = None;
            return false;
        }

        internal void Remember(EntityId id, int cell, in T data)
        {
            if (TryFind(id, out int old))
            {
                if (_cells[old] == cell)
                {
                    _data[old] = data;
                    return;
                }

                Remove(old);
            }

            int slot = _free;
            if (slot != None)
            {
                _free = _next[slot];
            }
            else
            {
                slot = HighWater;
                if (slot == _ids.Length)
                {
                    int size = slot * 2;
                    Array.Resize(ref _ids, size);
                    Array.Resize(ref _data, size);
                    Array.Resize(ref _cells, size);
                    Array.Resize(ref _next, size);
                }

                HighWater++;
            }

            _ids[slot] = id;
            _data[slot] = data;
            _cells[slot] = cell;
            _next[slot] = _first[cell];
            _first[cell] = slot;
            Count++;
            if (id.Index >= _ofEntity.Length)
            {
                Array.Resize(ref _ofEntity, Math.Max(id.Index + 1, Math.Max(64, _ofEntity.Length * 2)));
            }

            Index(id, slot);
        }

        /// <summary>Forgets everything on <paramref name="cell"/>; the number of records dropped.</summary>
        internal int ForgetCell(int cell)
        {
            int dropped = 0;
            int slot = _first[cell];
            while (slot != None)
            {
                int next = _next[slot];
                Free(slot);
                dropped++;
                slot = next;
            }

            _first[cell] = None;
            return dropped;
        }

        internal void Clear()
        {
            Array.Fill(_first, None);
            Array.Clear(_ids, 0, HighWater);
            Array.Clear(_ofEntity, 0, _ofEntity.Length);
            HighWater = 0;
            Count = 0;
            _free = None;
        }

        /// <summary>Writes the records with their slots and links, so a loaded match goes on in the same order.</summary>
        internal void WriteState<TCodec>(StateWriter writer, TCodec codec)
            where TCodec : struct, IEntityStateCodec<T>
        {
            writer.Add(_ids.Length);
            writer.Add(_ofEntity.Length);
            writer.Add(HighWater);
            writer.Add(_free);
            for (int slot = 0; slot < HighWater; slot++)
            {
                writer.Add(_ids[slot]);
                writer.Add(_next[slot]);
                if (!_ids[slot].IsNone)
                {
                    writer.Add(_cells[slot]);
                    codec.Write(writer, in _data[slot]);
                }
            }
        }

        /// <summary>Overwrites the records with what <see cref="WriteState"/> wrote; every id must be of <paramref name="kind"/>.</summary>
        internal void ReadState<TCodec>(StateReader reader, TCodec codec, EntityKind kind)
            where TCodec : struct, IEntityStateCodec<T>
        {
            int capacity = reader.ReadInt();
            int entities = reader.ReadInt();
            int high = reader.ReadInt();
            int free = reader.ReadInt();
            if (capacity <= 0 || capacity > MaxSlots || (uint)entities > MaxSlots || (uint)high > (uint)capacity || free < None || free >= high)
            {
                throw new StateFormatException("bad memory records");
            }

            Array.Fill(_first, None);
            _ids = new EntityId[capacity];
            _data = new T[capacity];
            _cells = new int[capacity];
            _next = new int[capacity];
            _ofEntity = new int[entities];
            _free = free;
            HighWater = high;
            Count = 0;
            var linked = new bool[high];
            for (int slot = 0; slot < high; slot++)
            {
                EntityId id = reader.ReadEntityId();
                int next = reader.ReadInt();
                if (next < None || next >= high)
                {
                    throw new StateFormatException("a memory record linked out of range");
                }

                _ids[slot] = id;
                _next[slot] = next;
                if (id.IsNone)
                {
                    continue;
                }

                int cell = reader.ReadInt();
                if (id.Kind != kind || id.Index >= entities || (uint)cell >= (uint)_first.Length || (next != None && linked[next]))
                {
                    throw new StateFormatException("bad memory record");
                }

                if (next != None)
                {
                    linked[next] = true;
                }

                _cells[slot] = cell;
                codec.Read(reader, ref _data[slot]);
                Count++;
                Index(id, slot);
            }

            // A cell's first record is the one no other links to.
            for (int slot = 0; slot < high; slot++)
            {
                if (!_ids[slot].IsNone && !linked[slot])
                {
                    if (_first[_cells[slot]] != None)
                    {
                        throw new StateFormatException("two lists of memories on a cell");
                    }

                    _first[_cells[slot]] = slot;
                }
            }
        }

        // The newest entity of an index wins: an older one's record is a ghost (it is gone), found by its cell alone.
        private void Index(EntityId id, int slot)
        {
            int held = _ofEntity[id.Index] - 1;
            if (held < 0 || _ids[held].Generation <= id.Generation)
            {
                _ofEntity[id.Index] = slot + 1;
            }
        }

        private void Remove(int slot)
        {
            int cell = _cells[slot];
            if (_first[cell] == slot)
            {
                _first[cell] = _next[slot];
            }
            else
            {
                int before = _first[cell];
                while (_next[before] != slot)
                {
                    before = _next[before];
                }

                _next[before] = _next[slot];
            }

            Free(slot);
        }

        private void Free(int slot)
        {
            EntityId id = _ids[slot];
            if (_ofEntity[id.Index] == slot + 1)
            {
                _ofEntity[id.Index] = 0;
            }

            _ids[slot] = EntityId.None;
            _data[slot] = default;
            _cells[slot] = 0;
            _next[slot] = _free;
            _free = slot;
            Count--;
        }
    }
}
