using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Scorched land: a value and a "destroyed land" flag per cell, set on the level points of a building destroyed by losing
    /// its wood, and a queue of regions that hold, then fade. Placement refuses flagged cells; the view shades by the value.
    /// With a grid, the flag is mirrored on the cell's <see cref="CellTerrainFlags.DestroyedLand"/> and every flag change asks
    /// for a terrain refresh there, so destroyed land stays land until it fades. Hashed.
    /// </summary>
    public sealed class ScorchedLand : IStateHashable, IScorchedLandView
    {
        private readonly MapMetrics _metrics;
        private readonly MapGrid _grid;
        private readonly byte[] _value;
        private readonly bool[] _flag;
        private readonly Region[] _regions;
        private int _regionCount;
        private long _nextOrder;

        /// <summary>Scorched land over <paramref name="grid"/>, whose cells it keeps as land while flagged.</summary>
        public ScorchedLand(MapGrid grid, ScorchRules rules)
            : this((grid ?? throw new ArgumentNullException(nameof(grid))).Metrics, rules)
        {
            _grid = grid;
        }

        /// <summary>Scorched land over a map of <paramref name="metrics"/> (no grid: the flag only lives here).</summary>
        public ScorchedLand(MapMetrics metrics, ScorchRules rules)
        {
            _metrics = metrics;
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _value = new byte[metrics.CellCount];
            _flag = new bool[metrics.CellCount];
            _regions = new Region[Math.Max(1, rules.MaxRegions)];
        }

        /// <summary>The rules.</summary>
        public ScorchRules Rules { get; }

        /// <summary>Regions in the queue.</summary>
        public int RegionCount => _regionCount;

        /// <summary>Bumped on every change (views redraw when it moves).</summary>
        public int Version { get; private set; }

        /// <summary>The scorch value of a cell (0 … 127).</summary>
        public byte ValueAt(CellCoord cell) => _value[_metrics.CellIndex(cell)];

        /// <summary>True while a cell carries the destroyed-land flag (no building on it).</summary>
        public bool IsDestroyedLand(CellCoord cell) => _flag[_metrics.CellIndex(cell)];

        /// <summary>
        /// The point's code byte for a point whose own slope byte is <paramref name="slope"/>: the destroyed-land value while
        /// it carries the flag (scorch 93 … 127, lava up to 255), else the slope. The texture generator reads this byte as the
        /// slope row and the "+150 colour height" switch, so scorched land takes the dark rows and lava the red ones.
        /// (<paramref name="x"/>, <paramref name="z"/>) wrap.
        /// </summary>
        public int CodeAt(int x, int z, int slope)
        {
            int index = (x & _metrics.CellMask) + ((z & _metrics.CellMask) << _metrics.CellShift);
            return _flag[index] ? _value[index] : slope;
        }

        /// <summary>The overlay of point <paramref name="index"/> (z-major): its value + 1 while flagged, else 0 (views diff it).</summary>
        public int OverlayAt(int index) => _flag[index] ? _value[index] + 1 : 0;

        /// <summary>
        /// Scorches the level points of a footprint at <paramref name="anchor"/>: value <c>scorch.value</c> and the flag, and
        /// queues the region (a full queue drops its oldest region at once, clearing it).
        /// </summary>
        public void Scorch(CellCoord anchor, ReadOnlySpan<FootprintCell> cells)
        {
            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & (FootprintCellFlags.Level | FootprintCellFlags.SeaLevel)) == 0)
                {
                    continue;
                }

                int x = anchor.X + cells[i].Offset.X;
                int z = anchor.Z + cells[i].Offset.Z;
                minX = Math.Min(minX, x);
                minZ = Math.Min(minZ, z);
                maxX = Math.Max(maxX, x);
                maxZ = Math.Max(maxZ, z);
            }

            if (minX > maxX)
            {
                return;
            }

            MakeRoom();
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & (FootprintCellFlags.Level | FootprintCellFlags.SeaLevel)) == 0)
                {
                    continue;
                }

                int index = _metrics.CellIndex(_metrics.WrapCell(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z));
                _value[index] = (byte)Math.Min(byte.MaxValue, Rules.Value);
                SetFlag(index, true);
            }

            _regions[_regionCount++] = new Region { MinX = minX, MinZ = minZ, MaxX = maxX, MaxZ = maxZ, Age = 0, Order = _nextOrder++ };
            Version++;
        }

        /// <summary>
        /// Queues a rectangle of <paramref name="cellsX"/> × <paramref name="cellsZ"/> cells from <paramref name="corner"/> to
        /// hold, then fade, without changing its cells (a lava flow's square); only its cells carrying the destroyed-land flag
        /// fade. A full queue drops its oldest region first.
        /// </summary>
        internal void QueueRegion(CellCoord corner, int cellsX, int cellsZ)
        {
            if (cellsX <= 0 || cellsZ <= 0)
            {
                return;
            }

            MakeRoom();
            _regions[_regionCount++] = new Region
            {
                MinX = corner.X, MinZ = corner.Z, MaxX = corner.X + cellsX - 1, MaxZ = corner.Z + cellsZ - 1, Age = 0, Order = _nextOrder++,
            };
            Version++;
        }

        /// <summary>
        /// Sets a cell's code (lava from 0xc5) to <paramref name="value"/> (0 … 255) and flags it destroyed land (0x4000000);
        /// lava writes it.
        /// </summary>
        internal void SetCode(CellCoord cell, int value)
        {
            int index = _metrics.CellIndex(_metrics.WrapCell(cell.X, cell.Z));
            byte code = (byte)(value < 0 ? 0 : value > byte.MaxValue ? byte.MaxValue : value);
            if (_flag[index] && _value[index] == code)
            {
                return;
            }

            _value[index] = code;
            SetFlag(index, true);
            Version++;
        }

        /// <summary>
        /// Clears cell <paramref name="cell"/>: no longer destroyed land and its code 0.
        /// </summary>
        internal void Clear(CellCoord cell)
        {
            int index = _metrics.CellIndex(_metrics.WrapCell(cell.X, cell.Z));
            if (!_flag[index] && _value[index] == 0)
            {
                return;
            }

            _value[index] = 0;
            SetFlag(index, false);
            Version++;
        }

        /// <summary>
        /// One queue update (every <c>scorch.everyTurns</c>): age += period; past <c>holdTurns</c> each flagged cell of the
        /// region loses <c>fadeStep</c> and drops its flag below <c>clearBelow</c>; a region without flags left is freed.
        /// </summary>
        public void Update(int turns)
        {
            for (int r = _regionCount - 1; r >= 0; r--)
            {
                ref Region region = ref _regions[r];
                region.Age += turns;
                if (region.Age < Rules.HoldTurns)
                {
                    continue;
                }

                bool any = false;
                for (int z = region.MinZ; z <= region.MaxZ; z++)
                {
                    for (int x = region.MinX; x <= region.MaxX; x++)
                    {
                        int index = _metrics.CellIndex(_metrics.WrapCell(x, z));
                        if (!_flag[index])
                        {
                            continue;
                        }

                        int value = Math.Max(0, _value[index] - Rules.FadeStep);
                        _value[index] = (byte)value;
                        if (value < Rules.ClearBelow)
                        {
                            SetFlag(index, false);
                            _value[index] = 0;
                        }
                        else
                        {
                            any = true;
                        }
                    }
                }

                Version++;
                if (!any)
                {
                    RemoveAt(r);
                }
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_regionCount);
            for (int r = 0; r < _regionCount; r++)
            {
                Region region = _regions[r];
                hasher.Add(region.MinX | (region.MinZ << 16));
                hasher.Add(region.MaxX | (region.MaxZ << 16));
                hasher.Add(region.Age);
                hasher.Add(region.Order);
                for (int z = region.MinZ; z <= region.MaxZ; z++)
                {
                    for (int x = region.MinX; x <= region.MaxX; x++)
                    {
                        int index = _metrics.CellIndex(_metrics.WrapCell(x, z));
                        hasher.Add((uint)_value[index] | (_flag[index] ? 0x100u : 0u));
                    }
                }
            }
        }

        // A full queue drops its oldest region first, so clearing it cannot wipe the new region's cells.
        private void MakeRoom()
        {
            if (_regionCount == _regions.Length)
            {
                ClearRegion(Oldest());
            }
        }

        private int Oldest()
        {
            int oldest = 0;
            for (int r = 1; r < _regionCount; r++)
            {
                if (_regions[r].Order < _regions[oldest].Order)
                {
                    oldest = r;
                }
            }

            return oldest;
        }

        private void ClearRegion(int r)
        {
            Region region = _regions[r];
            for (int z = region.MinZ; z <= region.MaxZ; z++)
            {
                for (int x = region.MinX; x <= region.MaxX; x++)
                {
                    int index = _metrics.CellIndex(_metrics.WrapCell(x, z));
                    SetFlag(index, false);
                    _value[index] = 0;
                }
            }

            RemoveAt(r);
            Version++;
        }

        // Mirrors the flag on the grid's cell and asks for a refresh there.
        private void SetFlag(int index, bool on)
        {
            if (_flag[index] == on)
            {
                return;
            }

            _flag[index] = on;
            if (_grid == null)
            {
                return;
            }

            int x = index & _metrics.CellMask;
            int z = index >> _metrics.CellShift;
            ref CellTerrain cell = ref _grid.Cells[x, z];
            cell.Flags = on ? cell.Flags | CellTerrainFlags.DestroyedLand : cell.Flags & ~CellTerrainFlags.DestroyedLand;
            _grid.Heights.MarkChanged(x, z);
        }

        private void RemoveAt(int r)
        {
            for (int i = r; i < _regionCount - 1; i++)
            {
                _regions[i] = _regions[i + 1];
            }

            _regionCount--;
        }

        private struct Region
        {
            public int MinX;
            public int MinZ;
            public int MaxX;
            public int MaxZ;
            public int Age;
            public long Order;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(MinX);
                writer.Add(MinZ);
                writer.Add(MaxX);
                writer.Add(MaxZ);
                writer.Add(Age);
                writer.Add(Order);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                MinX = reader.ReadInt();
                MinZ = reader.ReadInt();
                MaxX = reader.ReadInt();
                MaxZ = reader.ReadInt();
                Age = reader.ReadInt();
                Order = reader.ReadLong();
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _metrics
            writer.AddArray(_value);
            writer.AddArray(_flag);
            writer.Add(_regions.Length);
            for (int i = 0; i < _regions.Length; i++)
            {
                _regions[i].WriteState(writer);
            }

            writer.Add(_regionCount);
            writer.Add(_nextOrder);
            writer.Add(Version);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_value.AsSpan());
            reader.ReadArray(_flag.AsSpan());
            reader.ExpectCount(_regions.Length);
            for (int i = 0; i < _regions.Length; i++)
            {
                _regions[i].ReadState(reader);
            }

            _regionCount = reader.ReadInt();
            _nextOrder = reader.ReadLong();
            Version = reader.ReadInt();
        }
    }
}
