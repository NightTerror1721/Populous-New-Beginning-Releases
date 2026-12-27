using System;
using System.Collections.Generic;
using Populous.AI.Saving;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// What one tribe remembers of its enemies under fog (plan F15.3, step 4; design part Memory): a fixed table of the
    /// last sightings, found by id in O(1). When full, a new sighting replaces the oldest entry, unless that one was seen this
    /// same tick (then the new one is left out, so one pass never churns its own sightings); entries older than <c>memoryTicks</c> drop; an
    /// entry whose place is in sight again but which was not seen there is gone. Hashed with the AI.
    /// </summary>
    public sealed class EnemyMemory : IStateHashable
    {
        /// <summary>Sightings a tribe keeps.</summary>
        public const int Capacity = 512;

        private readonly KnownEntity[] _entries = new KnownEntity[Capacity];

        // Id → entry index. Never iterated (order-free), sized once: no allocation after construction.
        private readonly Dictionary<ulong, int> _index = new Dictionary<ulong, int>(Capacity);
        private int _count;

        /// <summary>Remembered sightings.</summary>
        public int Count => _count;

        /// <summary>The sighting at <paramref name="index"/> (0 … <see cref="Count"/> − 1; order changes when entries drop).</summary>
        public ref readonly KnownEntity At(int index) => ref _entries[index];

        /// <summary>Records (or refreshes) a sighting.</summary>
        public void See(EntityId id, TribeId owner, int definition, WorldCoord position, long tick)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                if (_count < Capacity)
                {
                    index = _count++;
                }
                else
                {
                    index = Oldest();
                    if (_entries[index].SeenTick >= tick)
                    {
                        return;
                    }

                    _index.Remove(_entries[index].Id.Raw);
                }

                _index[id.Raw] = index;
            }

            _entries[index] = new KnownEntity(id, owner, definition, position, tick);
        }

        /// <summary>The last sighting of <paramref name="id"/>.</summary>
        public bool TryGet(EntityId id, out KnownEntity entity)
        {
            int index = IndexOf(id);
            entity = index >= 0 ? _entries[index] : default;
            return index >= 0;
        }

        /// <summary>
        /// Drops unit sightings older than <paramref name="memoryTicks"/> and any sighting whose cell
        /// <paramref name="visibility"/> shows now although it was not seen at <paramref name="tick"/> (it left, died or was
        /// destroyed). Buildings do not age out: like a player's map under fog, a base once seen stays known until seen gone
        /// (tribes forgot the enemy bases they had found and stopped attacking).
        /// </summary>
        public void Forget(long tick, int memoryTicks, IVisibilitySource visibility, TribeId observer, MapMetrics metrics)
        {
            for (int i = _count - 1; i >= 0; i--)
            {
                ref readonly KnownEntity entry = ref _entries[i];
                bool old = entry.Id.Kind != EntityKind.Building && tick - entry.SeenTick > memoryTicks;
                bool gone = entry.SeenTick != tick && visibility != null && visibility.Sees(observer, metrics.CellOf(entry.Position));
                if (old || gone)
                {
                    _index.Remove(entry.Id.Raw);
                    _entries[i] = _entries[--_count];
                    _entries[_count] = default;
                    if (i < _count)
                    {
                        _index[_entries[i].Id.Raw] = i;
                    }
                }
            }
        }

        /// <summary>Forgets everything.</summary>
        public void Clear()
        {
            Array.Clear(_entries, 0, _count);
            _index.Clear();
            _count = 0;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_count);
            for (int i = 0; i < _count; i++)
            {
                ref readonly KnownEntity entry = ref _entries[i];
                hasher.Add(entry.Id.Raw);
                hasher.Add(entry.Owner.Raw);
                hasher.Add(entry.Definition);
                hasher.Add(entry.Position.RawX);
                hasher.Add(entry.Position.RawZ);
                hasher.Add(entry.SeenTick);
            }
        }

        private int IndexOf(EntityId id) => _index.TryGetValue(id.Raw, out int index) ? index : -1;

        private int Oldest()
        {
            int oldest = 0;
            for (int i = 1; i < _count; i++)
            {
                if (_entries[i].SeenTick < _entries[oldest].SeenTick)
                {
                    oldest = i;
                }
            }

            return oldest;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_entries.Length);
            for (int i = 0; i < _entries.Length; i++)
            {
                writer.Add(_entries[i]);
            }

            writer.Add(_count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_entries.Length);
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i] = reader.ReadKnownEntity();
            }

            _count = reader.ReadInt();
            if (_count < 0 || _count > Capacity)
            {
                throw new StateFormatException("enemy memory count " + _count + " out of range");
            }

            // _index is derived: rebuilt from the entries.
            _index.Clear();
            for (int i = 0; i < _count; i++)
            {
                _index[_entries[i].Id.Raw] = i;
            }
        }
    }
}
