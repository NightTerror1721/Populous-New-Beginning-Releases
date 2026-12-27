using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// The memory of every playing tribe under the line-of-sight rule (plan F13.12 PR C, G3): <see cref="Update"/> compares what
    /// each tribe is shown (its own sight and its partners') with the last time. A cell that goes out of sight is copied as it is
    /// then (its four points' heights, the buildings and scenery standing on it); one that comes back into sight is forgotten,
    /// for the live world shows there. So nothing is copied while seen, and what changes out of sight changes no memory.
    /// <para>A tribe never remembers its own things (it always knows them), others' plans, or fires. A cell explored without
    /// being seen (a <c>reveal-fog</c> area, "explore") is remembered as it is at that moment.</para>
    /// <para>Saved whole (heights as their differences from the live land). The hash takes a running value of every change
    /// (<c>_journal</c>), so it costs nothing a tick.</para>
    /// </summary>
    public sealed class TribeMemories : ITribeMemoryView, IStateHashable
    {
        private const int Tribes = TribeId.MaxTribes;
        private readonly VisibilityLayer _layer;
        private readonly MapMetrics _metrics;
        private readonly HeightLayer _live;
        private readonly ushort[][] _heights = new ushort[Tribes][];
        private readonly MemoryRecords<BuildingData>[] _buildings = new MemoryRecords<BuildingData>[Tribes];
        private readonly MemoryRecords<SceneryData>[] _scenery = new MemoryRecords<SceneryData>[Tribes];
        private readonly byte[] _shown;    // per cell: the tribes shown it at the last update
        private readonly byte[] _explored; // per cell: the tribes (or a partner) that had explored it at the last update
        private readonly byte[] _copy;     // per cell: the tribes that must copy it in this update (0 between updates)
        private readonly int[] _copied;    // the cells of _copy that are not 0
        private readonly byte[] _shares = new byte[256]; // mask of tribes that see → mask of tribes that are shown it
        private byte _users;
        private ulong _journal;
        private int _layerVersion = int.MinValue;

        internal TribeMemories(VisibilityLayer layer, HeightLayer live)
        {
            _layer = layer ?? throw new ArgumentNullException(nameof(layer));
            _live = live ?? throw new ArgumentNullException(nameof(live));
            _metrics = layer.Metrics;
            _shown = new byte[_metrics.CellCount];
            _explored = new byte[_metrics.CellCount];
            _copy = new byte[_metrics.CellCount];
            _copied = new int[_metrics.CellCount];
        }

        /// <inheritdoc />
        public int Version { get; private set; }

        /// <inheritdoc />
        public bool Remembers(TribeId tribe) => !tribe.IsNeutral && (_users & (1 << tribe.Index)) != 0;

        /// <inheritdoc />
        public bool IsShown(TribeId tribe, int cellIndex) => tribe.IsNeutral || (_shown[cellIndex] & (1 << tribe.Index)) != 0;

        /// <inheritdoc />
        public ReadOnlySpan<ushort> Heights(TribeId tribe) => Remembers(tribe) ? _heights[tribe.Index] : ReadOnlySpan<ushort>.Empty;

        /// <inheritdoc />
        public MemoryRecords<BuildingData> Buildings(TribeId tribe) => Remembers(tribe) ? _buildings[tribe.Index] : null;

        /// <inheritdoc />
        public MemoryRecords<SceneryData> Scenery(TribeId tribe) => Remembers(tribe) ? _scenery[tribe.Index] : null;

        /// <summary>True when <paramref name="tribe"/> remembers <paramref name="id"/>, a building or scenery out of its sight.</summary>
        public bool Knows(TribeId tribe, EntityId id) => Remembers(tribe)
            && (id.Kind == EntityKind.Building ? _buildings[tribe.Index].TryFind(id, out _)
                : id.Kind == EntityKind.Scenery && _scenery[tribe.Index].TryFind(id, out _));

        /// <summary>
        /// The start of a level, after the first sight refresh: <paramref name="tribes"/> (bit raw − 1) know the land, its scenery
        /// and the neutral buildings of every cell they have explored (of all without the exploration rule) as the level places
        /// them; other tribes' buildings must be found.
        /// </summary>
        internal void AtLevelStart(World world, byte tribes)
        {
            Use(tribes);
            CopyAll(world, neutralOnly: true);
        }

        /// <summary>
        /// A save written before the memory existed (or before the fog): everything explored is remembered as it is now, other
        /// tribes' buildings too (nothing seen may be lost by loading).
        /// </summary>
        internal void ConvertFromNoMemory(World world) => CopyAll(world, neutralOnly: false);

        /// <summary>
        /// Brings the memories up to date with what the layer shows now (<see cref="VisibilitySystem"/>, after the sight). Nothing
        /// is read while the layer has not changed.
        /// </summary>
        internal void Update(World world)
        {
            if (_layer.Version == _layerVersion)
            {
                return;
            }

            _layerVersion = _layer.Version;
            FillShares();
            ReadOnlySpan<byte> seen = _layer.SeenCells;
            ReadOnlySpan<byte> explored = _layer.ExploredCells;
            byte users = _users;
            int copied = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                byte now = (byte)(_shares[seen[i]] & users);
                byte before = _shown[i];
                byte found = (byte)(_shares[explored[i]] & users);
                if (now == before && found == _explored[i])
                {
                    continue;
                }

                // Out of sight, or explored without having been seen.
                byte copy = (byte)((before & ~now) | (found & ~_explored[i] & ~now));
                byte gained = (byte)(now & ~before);
                _shown[i] = now;
                _explored[i] = found;
                if (gained != 0)
                {
                    Forget(i, gained);
                }

                if (copy != 0)
                {
                    _copy[i] = copy;
                    _copied[copied++] = i;
                }
            }

            Copy(world, copied, neutralOnly: false);
            Version++;
        }

        private void Use(byte tribes)
        {
            _users = tribes;
            for (int t = 0; t < Tribes; t++)
            {
                if ((tribes & (1 << t)) != 0 && _heights[t] == null)
                {
                    _heights[t] = new ushort[_metrics.CellCount];
                    _buildings[t] = new MemoryRecords<BuildingData>(_metrics.CellCount, 64);
                    _scenery[t] = new MemoryRecords<SceneryData>(_metrics.CellCount, 256);
                }
            }
        }

        // Every tribe's memory from nothing: the live land, and the things on the cells it has explored and is not shown.
        private void CopyAll(World world, bool neutralOnly)
        {
            _layerVersion = _layer.Version;
            FillShares();
            for (int t = 0; t < Tribes; t++)
            {
                if ((_users & (1 << t)) != 0)
                {
                    _live.Values.CopyTo(_heights[t]);
                    _buildings[t].Clear();
                    _scenery[t].Clear();
                }
            }

            ReadOnlySpan<byte> seen = _layer.SeenCells;
            ReadOnlySpan<byte> explored = _layer.ExploredCells;
            int copied = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                _shown[i] = (byte)(_shares[seen[i]] & _users);
                _explored[i] = (byte)(_shares[explored[i]] & _users);
                byte copy = (byte)((_layer.ExplorationOn ? _explored[i] : _users) & ~_shown[i]);
                if (copy != 0)
                {
                    _copy[i] = copy;
                    _copied[copied++] = i;
                }
            }

            Copy(world, copied, neutralOnly);
            Version++;
        }

        // Which tribes are shown a cell seen by a mask of tribes: those with a sight partner in it.
        private void FillShares()
        {
            for (int mask = 0; mask < _shares.Length; mask++)
            {
                byte shown = 0;
                for (int t = 0; t < Tribes; t++)
                {
                    if ((_layer.PartnersOf(TribeId.FromIndex(t)) & mask) != 0)
                    {
                        shown |= (byte)(1 << t);
                    }
                }

                _shares[mask] = shown;
            }
        }

        private void Forget(int cell, byte tribes)
        {
            for (int t = 0; t < Tribes; t++)
            {
                if ((tribes & (1 << t)) != 0)
                {
                    int dropped = _buildings[t].ForgetCell(cell) + _scenery[t].ForgetCell(cell);
                    if (dropped != 0)
                    {
                        Note(((ulong)dropped << 40) | ((ulong)t << 32) | (uint)cell);
                    }
                }
            }
        }

        // Copies the cells of _copied into the memories of the tribes in _copy, and clears both.
        private void Copy(World world, int copied, bool neutralOnly)
        {
            if (copied == 0)
            {
                return;
            }

            for (int n = 0; n < copied; n++)
            {
                CopyHeights(_copied[n], _copy[_copied[n]]);
            }

            CopyBuildings(world, neutralOnly);
            CopyScenery(world);
            for (int n = 0; n < copied; n++)
            {
                _copy[_copied[n]] = 0;
            }
        }

        private void CopyHeights(int cell, byte tribes)
        {
            int mask = _metrics.CellMask;
            int shift = _metrics.CellShift;
            int x = cell & mask;
            int z = cell >> shift;
            ReadOnlySpan<ushort> live = _live.Values;
            for (int c = 0; c < 4; c++)
            {
                int point = ((x + (c & 1)) & mask) + (((z + (c >> 1)) & mask) << shift);
                ushort height = live[point];
                for (int t = 0; t < Tribes; t++)
                {
                    if ((tribes & (1 << t)) != 0 && _heights[t][point] != height)
                    {
                        _heights[t][point] = height;
                        Note(((ulong)height << 40) | ((ulong)(t + 8) << 32) | (uint)point);
                    }
                }
            }
        }

        private void CopyBuildings(World world, bool neutralOnly)
        {
            EntityPool<BuildingData> pool = world.Entities.Buildings;
            for (int slot = 0; slot < pool.HighWater; slot++)
            {
                if (!pool.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref pool.ReadAtSlot(slot);
                int cell = _metrics.CellIndex(_metrics.CellOf(building.Transform.Position));
                byte tribes = _copy[cell];
                if (tribes == 0 || building.Phase == BuildingPhase.None || building.Phase == BuildingPhase.Plan
                    || (neutralOnly && !building.Owner.IsNeutral))
                {
                    continue;
                }

                BuildingData kept = building;
                kept.Transform = Still(in building.Transform);
                kept.AttackedTurns = 0;
                EntityId id = pool.IdAt(slot);
                for (int t = 0; t < Tribes; t++)
                {
                    if ((tribes & (1 << t)) != 0 && !(building.Owner == TribeId.FromIndex(t)))
                    {
                        _buildings[t].Remember(id, cell, in kept);
                        Note(id.Raw ^ ((ulong)t << 60) ^ ((ulong)kept.Stage << 56) ^ ((ulong)(uint)kept.Wood << 32));
                    }
                }
            }
        }

        /// <summary>Puts what each tribe remembers of scenery <paramref name="id"/> at <paramref name="place"/>, on the same cell (a converted save).</summary>
        internal void ConvertPlace(EntityId id, WorldCoord place)
        {
            for (int t = 0; t < Tribes; t++)
            {
                if (_scenery[t] != null && _scenery[t].TryFind(id, out int slot))
                {
                    SceneryData kept = _scenery[t].At(slot);
                    kept.Transform = EntityTransform.Placed(place, kept.Transform.Altitude, kept.Transform.Heading);
                    _scenery[t].Remember(id, _scenery[t].CellAt(slot), in kept);
                }
            }
        }

        private void CopyScenery(World world)
        {
            EntityPool<SceneryData> pool = world.Entities.Scenery;
            for (int slot = 0; slot < pool.HighWater; slot++)
            {
                if (!pool.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly SceneryData scenery = ref pool.ReadAtSlot(slot);
                int cell = _metrics.CellIndex(_metrics.CellOf(scenery.Transform.Position));
                byte tribes = _copy[cell];
                if (tribes == 0 || (world.Definitions.Scenery(scenery.Definition).Roles & SceneryRoles.Fire) != 0)
                {
                    continue;
                }

                SceneryData kept = scenery;
                kept.Transform = Still(in scenery.Transform);
                kept.Sinking = false;
                EntityId id = pool.IdAt(slot);
                for (int t = 0; t < Tribes; t++)
                {
                    if ((tribes & (1 << t)) != 0 && !(scenery.Owner == TribeId.FromIndex(t)))
                    {
                        _scenery[t].Remember(id, cell, in kept);
                        Note(id.Raw ^ ((ulong)t << 60) ^ ((ulong)(uint)kept.Wood << 32));
                    }
                }
            }
        }

        private static EntityTransform Still(in EntityTransform transform) =>
            EntityTransform.Placed(transform.Position, transform.Altitude, transform.Heading);

        private void Note(ulong change) => _journal = (_journal ^ change) * 0x100000001B3UL ^ (_journal >> 29);

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_users);
            hasher.Add(_journal);
        }

        /// <summary>Writes every tribe's memory; the live land is saved before (the map part).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_users);
            writer.Add(_journal);
            writer.AddBytes(_shown);
            writer.AddBytes(_explored);
            ReadOnlySpan<ushort> live = _live.Values;
            for (int t = 0; t < Tribes; t++)
            {
                if ((_users & (1 << t)) == 0)
                {
                    continue;
                }

                ushort[] heights = _heights[t];
                int differing = 0;
                for (int i = 0; i < heights.Length; i++)
                {
                    differing += heights[i] != live[i] ? 1 : 0;
                }

                writer.Add(differing);
                for (int i = 0; i < heights.Length; i++)
                {
                    if (heights[i] != live[i])
                    {
                        writer.Add(i);
                        writer.Add(heights[i]);
                    }
                }

                _buildings[t].WriteState(writer, default(BuildingStateCodec));
                _scenery[t].WriteState(writer, default(SceneryStateCodec));
            }
        }

        /// <summary>Overwrites the memories with what <see cref="WriteState"/> wrote (the map is read before).</summary>
        internal void ReadState(StateReader reader)
        {
            Use(reader.ReadByte());
            _journal = reader.ReadULong();
            VisibilityLayer.Copy(reader.ReadBytes(_shown.Length), _shown);
            VisibilityLayer.Copy(reader.ReadBytes(_explored.Length), _explored);
            for (int t = 0; t < Tribes; t++)
            {
                if ((_users & (1 << t)) == 0)
                {
                    continue;
                }

                ushort[] heights = _heights[t];
                _live.Values.CopyTo(heights);
                int differing = Count(reader.ReadInt(), heights.Length);
                for (int i = 0; i < differing; i++)
                {
                    int point = Cell(reader.ReadInt());
                    heights[point] = reader.ReadUShort();
                }

                _buildings[t].ReadState(reader, default(BuildingStateCodec), EntityKind.Building);
                _scenery[t].ReadState(reader, default(SceneryStateCodec), EntityKind.Scenery);
            }

            _layerVersion = int.MinValue; // compare again at the next refresh
            Version++;
        }

        private int Cell(int index) => (uint)index < (uint)_metrics.CellCount ? index : throw new StateFormatException("a memory is off the map");

        private static int Count(int count, int most) => (uint)count <= (uint)most ? count : throw new StateFormatException("bad memory count");
    }
}
