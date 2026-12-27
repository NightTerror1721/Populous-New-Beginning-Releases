using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Heights of the grid points, 0 … <see cref="MaxHeight"/>, one per point: a 128 map has 128 × 128 points and a cell's
    /// corners are its own point and the next ones (wrapping). Every change made while playing goes through <see cref="Set"/>,
    /// which keeps the bounding region of the changed points so the terrain analysis (and later the renderer) can refresh only
    /// that area. Change tracking is one running <see cref="CellRegion"/>: no list, no allocation. A cell can be held
    /// (<see cref="PinCell"/>: the ground under a building or scenery whose ground stays level, <c>level-ground</c>):
    /// <see cref="Set"/> on one of its points moves every point of the held cells joined to it to the new height at once, so
    /// that ground stays flat but still follows the land (builders flattening a plan beside a stone head waited forever on the
    /// head's shared corner; the original has no hold, the head just follows the land). A point pinned alone
    /// (<see cref="Pin"/>) with no held cell around it is left as it is.
    /// </summary>
    public sealed class HeightLayer : IStateHashable
    {
        /// <summary>Highest height (the original's maximum; 1,024 = 4 cells of vertical size).</summary>
        public const int MaxHeight = 1024;

        /// <summary>Most held cells moved together by one <see cref="Set"/> (the biggest building is 5 × 5).</summary>
        public const int FloodCapacity = 1024;

        private readonly MapLayer<ushort> _points;
        private readonly MapLayer<byte> _pins; // how many things hold each point (0: free)
        private readonly MapLayer<byte> _held; // how many things hold each cell level (its own point is its corner 0)
        private readonly MapLayer<int> _visited; // flood stamp of the held-ground move
        private readonly int[] _flood; // held cells waiting in the flood (x | z << 16)
        private int _stamp;
        private readonly CellBlockSet _changedBlocks;
        private readonly ChangedAreaSet _changedAreas;
        private CellRegion _changed;
        private bool _hasChanges;

        /// <summary>A flat layer (every point at 0) for a map of the given size.</summary>
        public HeightLayer(MapMetrics metrics)
        {
            _points = new MapLayer<ushort>(metrics);
            _pins = new MapLayer<byte>(metrics);
            _held = new MapLayer<byte>(metrics);
            _visited = new MapLayer<int>(metrics);
            _flood = new int[FloodCapacity];
            _changedBlocks = new CellBlockSet(metrics);
            _changedAreas = new ChangedAreaSet(metrics);
        }

        /// <summary>Size and wrapping of the map.</summary>
        public MapMetrics Metrics => _points.Metrics;

        /// <summary>Height of the point at column <paramref name="x"/>, row <paramref name="z"/> (wrapped).</summary>
        public int this[int x, int z] => _points[x, z];

        /// <summary>Every height, z-major.</summary>
        public ReadOnlySpan<ushort> Values => _points.AsReadOnlySpan();

        /// <summary>
        /// Replaces every height at once (level load). Not tracked as a change: the caller rebuilds everything.
        /// </summary>
        /// <exception cref="ArgumentException">Wrong count or a value above <see cref="MaxHeight"/>.</exception>
        public void Load(ReadOnlySpan<ushort> values)
        {
            if (values.Length != Metrics.CellCount)
            {
                throw new ArgumentException("the map has " + Metrics.CellCount + " points, got " + values.Length, nameof(values));
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] > MaxHeight)
                {
                    throw new ArgumentException("height " + values[i] + " at index " + i + " is above " + MaxHeight, nameof(values));
                }
            }

            values.CopyTo(_points.AsSpan());
            _hasChanges = false;
            _changedBlocks.Clear();
            _changedAreas.Clear();
        }

        /// <summary>
        /// Sets the height of one point (wrapped), clamped to 0 … <see cref="MaxHeight"/>, and records the point as
        /// changed when the value really changes.
        /// </summary>
        public void Set(int x, int z, int height)
        {
            if (_pins[x, z] != 0)
            {
                MoveHeldGround(x, z, height); // held level (a level-ground building or scenery stands on it): all of it moves
                return;
            }

            ushort clamped = (ushort)(height < 0 ? 0 : height > MaxHeight ? MaxHeight : height);
            ref ushort point = ref _points[x, z];
            if (point == clamped)
            {
                return;
            }

            point = clamped;
            var changed = CellRegion.OfCell(new CellCoord(x, z), Metrics);
            _changed = _hasChanges ? _changed.Union(changed, Metrics) : changed;
            _hasChanges = true;
            _changedBlocks.Add(x, z);
            _changedAreas.Add(x, z);
        }

        /// <summary>True when something holds the cell at column <paramref name="x"/>, row <paramref name="z"/> (wrapped) level.</summary>
        public bool IsHeld(int x, int z) => _held[x, z] != 0;

        // Every held cell joined (by a shared corner) to the held cells around point (x, z) gets its four corners at
        // the height: the held ground moves flat, as one. No allocation (a stamped flood over a fixed stack).
        private void MoveHeldGround(int x, int z, int height)
        {
            ushort clamped = (ushort)(height < 0 ? 0 : height > MaxHeight ? MaxHeight : height);
            int stamp = ++_stamp;
            int count = 0;
            for (int c = 0; c < 4; c++)
            {
                Push(x - (c & 1), z - (c >> 1), stamp, ref count);
            }

            while (count > 0)
            {
                int packed = _flood[--count];
                int cx = packed & 0xFFFF;
                int cz = packed >> 16;
                for (int c = 0; c < 4; c++)
                {
                    Write(cx + (c & 1), cz + (c >> 1), clamped);
                }

                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx != 0 || dz != 0)
                        {
                            Push(cx + dx, cz + dz, stamp, ref count);
                        }
                    }
                }
            }
        }

        private void Push(int x, int z, int stamp, ref int count)
        {
            int wx = x & Metrics.CellMask;
            int wz = z & Metrics.CellMask;
            if (_held[wx, wz] == 0 || _visited[wx, wz] == stamp || count >= _flood.Length)
            {
                return;
            }

            _visited[wx, wz] = stamp;
            _flood[count++] = wx | (wz << 16);
        }

        // Set without the hold test.
        private void Write(int x, int z, ushort height)
        {
            ref ushort point = ref _points[x, z];
            if (point == height)
            {
                return;
            }

            point = height;
            var changed = CellRegion.OfCell(new CellCoord(x, z), Metrics);
            _changed = _hasChanges ? _changed.Union(changed, Metrics) : changed;
            _hasChanges = true;
            _changedBlocks.Add(x, z);
            _changedAreas.Add(x, z);
        }

        /// <summary>True when something holds the point at column <paramref name="x"/>, row <paramref name="z"/> (wrapped) level.</summary>
        public bool IsPinned(int x, int z) => _pins[x, z] != 0;

        /// <summary>
        /// One more thing holds the point (wrapped) where it is: <see cref="Set"/> leaves it until as many <see cref="Unpin"/>.
        /// Derived from the entities standing there (rebuilt as they are created), so not hashed.
        /// </summary>
        public void Pin(int x, int z)
        {
            ref byte pins = ref _pins[x, z];
            if (pins < byte.MaxValue)
            {
                pins++;
            }
        }

        /// <summary>One thing fewer holds the point (wrapped).</summary>
        public void Unpin(int x, int z)
        {
            ref byte pins = ref _pins[x, z];
            if (pins > 0)
            {
                pins--;
            }
        }

        /// <summary>
        /// Sets the four corner points of <paramref name="cell"/> to <paramref name="height"/> (through <see cref="Set"/>: a point
        /// something already holds stays): the uneven ground under a level-ground thing levelled when it comes.
        /// </summary>
        public void LevelCell(CellCoord cell, int height)
        {
            for (int c = 0; c < 4; c++)
            {
                Set(cell.X + (c & 1), cell.Z + (c >> 1), height);
            }
        }

        /// <summary>Holds (or, with <paramref name="pin"/> false, frees) <paramref name="cell"/> level: its four corner points move together.</summary>
        public void PinCell(CellCoord cell, bool pin)
        {
            ref byte held = ref _held[cell.X, cell.Z];
            if (pin && held < byte.MaxValue)
            {
                held++;
            }
            else if (!pin && held > 0)
            {
                held--;
            }

            for (int c = 0; c < 4; c++)
            {
                int x = cell.X + (c & 1);
                int z = cell.Z + (c >> 1);
                if (pin)
                {
                    Pin(x, z);
                }
                else
                {
                    Unpin(x, z);
                }
            }
        }

        /// <summary>Records a point as changed without changing its height, so the next refresh re-analyses the cells around it.</summary>
        internal void MarkChanged(int x, int z)
        {
            var changed = CellRegion.OfCell(new CellCoord(x, z), Metrics);
            _changed = _hasChanges ? _changed.Union(changed, Metrics) : changed;
            _hasChanges = true;
            _changedBlocks.Add(x, z);
            _changedAreas.Add(x, z);
        }

        /// <summary>
        /// The bounding region of the points changed by <see cref="Set"/> since the last call, and forgets them.
        /// False when nothing changed.
        /// </summary>
        public bool TryTakeChanges(out CellRegion changed)
        {
            changed = _changed;
            bool any = _hasChanges;
            _hasChanges = false;
            return any;
        }

        /// <summary>
        /// Moves the points changed (or marked) since the last call into <paramref name="into"/> as separate areas, emptying it
        /// first (plan F18.1 P8): each area can be refreshed on its own. Unlike <see cref="TryTakeChanges"/>, far changes stay apart.
        /// </summary>
        public void TakeChangedAreas(ChangedAreaSet into)
        {
            if (into == null)
            {
                throw new ArgumentNullException(nameof(into));
            }

            _changedAreas.Normalize();
            into.CopyFrom(_changedAreas);
            _changedAreas.Clear();
        }

        /// <summary>
        /// Moves the blocks holding a point changed (or marked, or raised by the analysis) since the last call into
        /// <paramref name="into"/>, emptying it first (plan F18.1 P3). Unlike <see cref="TryTakeChanges"/>, far changes stay apart.
        /// </summary>
        public void TakeChangedBlocks(CellBlockSet into)
        {
            if (into == null)
            {
                throw new ArgumentNullException(nameof(into));
            }

            into.Clear();
            into.Add(_changedBlocks);
            _changedBlocks.Clear();
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            ReadOnlySpan<ushort> values = Values;
            hasher.Add(values.Length);
            for (int i = 0; i < values.Length; i += 2)
            {
                // Two heights per word; the point count is always even (64², 128², 256²).
                hasher.Add(values[i] | ((uint)values[i + 1] << 16));
            }
        }

        // Analysis-only write (the sea-level pit fill): part of rebuilding the derived data, not a change to refresh.
        // Its block is still marked, so the blocks taken after the analysis hold every point it moved.
        internal void SetDerived(int x, int z, ushort height)
        {
            _points[x, z] = height;
            _changedBlocks.Add(x, z);
        }

        /// <summary>
        /// Writes the layer (plan F17.3): heights, pins, held cells, the flood stamp and the changes not yet taken.
        /// The flood's own arrays are scratch of one call (stamps below <see cref="_stamp"/> never match again).
        /// </summary>
        internal void WriteState(StateWriter writer)
        {
            Span<ushort> points = _points.AsSpan();
            writer.Add(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                writer.Add(points[i]);
            }

            writer.AddBytes(_pins.AsSpan());
            writer.AddBytes(_held.AsSpan());
            writer.Add(_stamp);
            _changedBlocks.WriteState(writer);
            _changedAreas.WriteState(writer);
            writer.Add(in _changed);
            writer.Add(_hasChanges);
        }

        /// <summary>Overwrites the layer with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Span<ushort> points = _points.AsSpan();
            if (reader.ReadInt() != points.Length)
            {
                throw new StateFormatException("the save's map is not this map's size");
            }

            for (int i = 0; i < points.Length; i++)
            {
                points[i] = reader.ReadUShort();
            }

            ReadExactly(reader, _pins.AsSpan());
            ReadExactly(reader, _held.AsSpan());
            _stamp = reader.ReadInt();
            _changedBlocks.ReadState(reader);
            _changedAreas.ReadState(reader);
            _changed = reader.ReadCellRegion(Metrics);
            _hasChanges = reader.ReadBool();
        }

        private static void ReadExactly(StateReader reader, Span<byte> into)
        {
            ReadOnlySpan<byte> bytes = reader.ReadBytes(into.Length);
            if (bytes.Length != into.Length)
            {
                throw new StateFormatException("the save's map is not this map's size");
            }

            bytes.CopyTo(into);
        }
    }
}
