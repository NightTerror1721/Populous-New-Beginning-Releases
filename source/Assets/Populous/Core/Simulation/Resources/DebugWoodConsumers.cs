using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// The F8 wood consumers (plan F8, D16): any entity (usually a building) made a sink with <c>debug.wood-sink</c>, which
    /// wants a number of units for its tribe. Kept sorted by id; hashed (sinks are game state once made). F9.4 replaces
    /// it with plans and buildings behind the same port.
    /// </summary>
    public sealed class DebugWoodConsumers : IWoodConsumers, IStateHashable
    {
        private const int DropOutUnits = 0x200;

        private readonly EntityRegistry _entities;
        private EntityId[] _ids = new EntityId[8];
        private TribeId[] _tribes = new TribeId[8];
        private int[] _wanted = new int[8];
        private int[] _stored = new int[8];
        private int[] _incoming = new int[8];
        private bool[] _noWood = new bool[8];
        private int _count;

        /// <summary>Sinks over <paramref name="entities"/>.</summary>
        public DebugWoodConsumers(EntityRegistry entities)
        {
            _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        }

        /// <summary>Sinks set.</summary>
        public int Count => _count;

        /// <summary>Makes <paramref name="consumer"/> want <paramref name="units"/> more units for <paramref name="tribe"/> (0 removes it).</summary>
        public void Set(EntityId consumer, TribeId tribe, int units)
        {
            int index = IndexOf(consumer);
            if (units <= 0)
            {
                if (index >= 0)
                {
                    RemoveAt(index);
                }

                return;
            }

            if (index < 0)
            {
                index = Insert(consumer);
            }

            _tribes[index] = tribe;
            _wanted[index] = units;
            _stored[index] = 0;
            _noWood[index] = false;
        }

        /// <summary>True when <paramref name="consumer"/> is a sink.</summary>
        public bool Has(EntityId consumer) => IndexOf(consumer) >= 0;

        /// <summary>Units stored by <paramref name="consumer"/> so far.</summary>
        public int StoredOf(EntityId consumer)
        {
            int index = IndexOf(consumer);
            return index < 0 ? 0 : _stored[index];
        }

        /// <summary>Carriers' units heading to <paramref name="consumer"/>.</summary>
        public int IncomingOf(EntityId consumer)
        {
            int index = IndexOf(consumer);
            return index < 0 ? 0 : _incoming[index];
        }

        /// <summary>The "no wood" flag of <paramref name="consumer"/>.</summary>
        public bool NoWoodOf(EntityId consumer)
        {
            int index = IndexOf(consumer);
            return index >= 0 && _noWood[index];
        }

        /// <inheritdoc />
        public int Find(TribeId tribe, WorldCoord around, int radiusUnits, Span<WoodConsumerInfo> dest)
        {
            int written = 0;
            MapMetrics metrics = _entities.Metrics;
            long limit = (long)radiusUnits << WorldCoord.SubUnitBits;
            for (int i = 0; i < _count && written < dest.Length; i++)
            {
                if (_tribes[i] != tribe || !TryGetInfo(_ids[i], out WoodConsumerInfo info) || info.Need <= 0)
                {
                    continue;
                }

                WorldOffset d = metrics.Offset(around, info.Entrance);
                if (Math.Abs((long)d.RawX) <= limit && Math.Abs((long)d.RawZ) <= limit)
                {
                    dest[written++] = info;
                }
            }

            return written;
        }

        /// <inheritdoc />
        public int NeedOf(EntityId consumer)
        {
            int index = IndexOf(consumer);
            return index < 0 || !_entities.IsAlive(consumer) ? 0 : Math.Max(0, _wanted[index] - _stored[index] - _incoming[index]);
        }

        /// <inheritdoc />
        public int FetchNeedOf(EntityId consumer) => NeedOf(consumer);

        /// <inheritdoc />
        public bool TryGetInfo(EntityId consumer, out WoodConsumerInfo info)
        {
            int index = IndexOf(consumer);
            if (index < 0 || !TryPosition(consumer, out WorldCoord at))
            {
                info = default;
                return false;
            }

            // The drop point is in front of the door, one cell out; a sink has none. For a building "out" is away from its
            // body, along the door's main axis (plan F9.4: the body blocks).
            WorldOffset outward = WorldOffset.FromUnits(0, DropOutUnits);
            if (consumer.Kind == EntityKind.Building)
            {
                WorldOffset door = _entities.Metrics.Offset(_entities.Buildings.Get(consumer).Transform.Position, at);
                outward = Math.Abs(door.RawX) > Math.Abs(door.RawZ)
                    ? WorldOffset.FromUnits(door.RawX < 0 ? -DropOutUnits : DropOutUnits, 0)
                    : WorldOffset.FromUnits(0, door.RawZ < 0 ? -DropOutUnits : DropOutUnits);
            }

            WorldCoord drop = _entities.Metrics.Wrap(at + outward);
            info = new WoodConsumerInfo(consumer, NeedOf(consumer), 1, at, drop);
            return true;
        }

        /// <inheritdoc />
        public void AddIncoming(EntityId consumer, int units)
        {
            int index = IndexOf(consumer);
            if (index >= 0)
            {
                _incoming[index] = Math.Max(0, _incoming[index] + units);
            }
        }

        /// <inheritdoc />
        public int Deliver(EntityId consumer, TribeId tribe, int units)
        {
            int index = IndexOf(consumer);
            if (index < 0 || units <= 0 || _tribes[index] != tribe || !_entities.IsAlive(consumer))
            {
                return 0;
            }

            int room = Math.Max(0, _wanted[index] - _stored[index]);
            int taken = Math.Min(room, units);
            _stored[index] += taken;
            return taken;
        }

        /// <inheritdoc />
        public void SetNoWood(EntityId consumer, bool value)
        {
            int index = IndexOf(consumer);
            if (index >= 0)
            {
                _noWood[index] = value;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_count);
            for (int i = 0; i < _count; i++)
            {
                hasher.Add(_ids[i].Raw);
                hasher.Add(_tribes[i].Raw | (_noWood[i] ? 1 << 16 : 0));
                hasher.Add(_wanted[i]);
                hasher.Add(_stored[i]);
                hasher.Add(_incoming[i]);
            }
        }

        private bool TryPosition(EntityId id, out WorldCoord at)
        {
            at = default;
            if (!_entities.IsAlive(id))
            {
                return false;
            }

            switch (id.Kind)
            {
                case EntityKind.Building:
                    // Plan F9.4: the body blocks walking, so wood is handed over at the door.
                    ref BuildingData building = ref _entities.Buildings.Get(id);
                    Populous.Simulation.Definitions.FootprintStats footprint = _entities.Definitions.Building(building.Definition).Footprint;
                    at = _entities.Metrics.Wrap(_entities.Metrics.CellCenter(_entities.Metrics.CellOf(building.Transform.Position))
                        + footprint.Entrance(Populous.Simulation.Definitions.FootprintStats.QuarterOf(building.Transform.Heading)));
                    return true;
                case EntityKind.Unit:
                    at = _entities.Units.Get(id).Transform.Position;
                    return true;
                case EntityKind.Scenery:
                    at = _entities.Scenery.Get(id).Transform.Position;
                    return true;
                case EntityKind.Vehicle:
                    at = _entities.Vehicles.Get(id).Transform.Position;
                    return true;
                default:
                    return false;
            }
        }

        private int IndexOf(EntityId id)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_ids[i] == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private int Insert(EntityId id)
        {
            if (_count == _ids.Length)
            {
                int size = _ids.Length * 2;
                Array.Resize(ref _ids, size);
                Array.Resize(ref _tribes, size);
                Array.Resize(ref _wanted, size);
                Array.Resize(ref _stored, size);
                Array.Resize(ref _incoming, size);
                Array.Resize(ref _noWood, size);
            }

            int at = _count;
            while (at > 0 && _ids[at - 1].Raw > id.Raw)
            {
                _ids[at] = _ids[at - 1];
                _tribes[at] = _tribes[at - 1];
                _wanted[at] = _wanted[at - 1];
                _stored[at] = _stored[at - 1];
                _incoming[at] = _incoming[at - 1];
                _noWood[at] = _noWood[at - 1];
                at--;
            }

            _ids[at] = id;
            _incoming[at] = 0;
            _count++;
            return at;
        }

        private void RemoveAt(int index)
        {
            for (int i = index; i < _count - 1; i++)
            {
                _ids[i] = _ids[i + 1];
                _tribes[i] = _tribes[i + 1];
                _wanted[i] = _wanted[i + 1];
                _stored[i] = _stored[i + 1];
                _incoming[i] = _incoming[i + 1];
                _noWood[i] = _noWood[i + 1];
            }

            _count--;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_ids);
            writer.AddArray(_tribes);
            writer.AddArray(_wanted);
            writer.AddArray(_stored);
            writer.AddArray(_incoming);
            writer.AddArray(_noWood);
            writer.Add(_count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _ids, 1 << 24);
            reader.ReadArray(ref _tribes, 1 << 24);
            reader.ReadArray(ref _wanted, 1 << 24);
            reader.ReadArray(ref _stored, 1 << 24);
            reader.ReadArray(ref _incoming, 1 << 24);
            reader.ReadArray(ref _noWood, 1 << 24);
            _count = reader.ReadInt();
        }
    }
}
