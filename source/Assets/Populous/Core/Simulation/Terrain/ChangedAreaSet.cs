using System;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// The changed points of a tick as a few separate rectangles (plan F18.1 P8), like the original's queue of changed squares:
    /// a point joins the area it is near (within <see cref="MergeCells"/>), else starts one; areas that come near each other
    /// are joined by <see cref="Normalize"/>. Areas further apart than <see cref="MergeCells"/> do not reach each other's
    /// analysis (<see cref="TerrainAnalysis.RefreshReach"/>), so each can be refreshed on its own. Past <see cref="MaxAreas"/>
    /// a point joins the last area (a larger area is always safe). No allocation after construction.
    /// </summary>
    public sealed class ChangedAreaSet
    {
        /// <summary>Most separate areas kept.</summary>
        public const int MaxAreas = 64;

        /// <summary>
        /// Gap (cells) below which two areas are joined: more than twice the analysis's reach, so the cells one area's refresh
        /// writes are never read by another's.
        /// </summary>
        public const int MergeCells = (2 * TerrainAnalysis.RefreshReach) + 2;

        private readonly CellRegion[] _areas = new CellRegion[MaxAreas];
        private int _last;

        /// <summary>An empty set for a map of <paramref name="metrics"/>.</summary>
        public ChangedAreaSet(in MapMetrics metrics)
        {
            Metrics = metrics;
        }

        /// <summary>The map.</summary>
        public MapMetrics Metrics { get; }

        /// <summary>Areas held.</summary>
        public int Count { get; private set; }

        /// <summary>Area <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        public CellRegion this[int index] => (uint)index < (uint)Count ? _areas[index] : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>Adds the point (wrapped).</summary>
        public void Add(int x, int z)
        {
            var point = new CellCoord(x, z);
            CellRegion cell = CellRegion.OfCell(point, Metrics);
            if (Count > 0 && Near(_areas[_last], cell))
            {
                _areas[_last] = _areas[_last].Union(cell, Metrics);
                return;
            }

            for (int i = 0; i < Count; i++)
            {
                if (Near(_areas[i], cell))
                {
                    _areas[i] = _areas[i].Union(cell, Metrics);
                    _last = i;
                    return;
                }
            }

            if (Count == MaxAreas)
            {
                _last = Count - 1;
                _areas[_last] = _areas[_last].Union(cell, Metrics);
                return;
            }

            _areas[Count] = cell;
            _last = Count;
            Count++;
        }

        /// <summary>Joins every two areas within <see cref="MergeCells"/> of each other, until none are; keeps the order of the rest.</summary>
        public void Normalize()
        {
            bool joined = true;
            while (joined)
            {
                joined = false;
                for (int i = 0; i < Count && !joined; i++)
                {
                    for (int j = i + 1; j < Count; j++)
                    {
                        if (Near(_areas[i], _areas[j]))
                        {
                            _areas[i] = _areas[i].Union(_areas[j], Metrics);
                            Array.Copy(_areas, j + 1, _areas, j, Count - j - 1);
                            Count--;
                            joined = true;
                            break;
                        }
                    }
                }
            }

            _last = 0;
        }

        /// <summary>Empties the set.</summary>
        public void Clear()
        {
            Count = 0;
            _last = 0;
        }

        /// <summary>Copies <paramref name="other"/>'s areas into this set (emptied first).</summary>
        public void CopyFrom(ChangedAreaSet other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            Array.Copy(other._areas, _areas, other.Count);
            Count = other.Count;
            _last = 0;
        }

        // True when b overlaps a grown by MergeCells (on the wrapped map).
        private bool Near(in CellRegion a, in CellRegion b) => Overlaps(a.Expand(MergeCells, Metrics), b);

        private bool Overlaps(in CellRegion a, in CellRegion b) =>
            AxisOverlaps(a.Origin.X, a.Width, b.Origin.X, b.Width) && AxisOverlaps(a.Origin.Z, a.Height, b.Origin.Z, b.Height);

        private bool AxisOverlaps(int startA, int lengthA, int startB, int lengthB)
        {
            int mask = Metrics.CellMask;
            return ((startB - startA) & mask) < lengthA || ((startA - startB) & mask) < lengthB;
        }

        /// <summary>Writes the areas and the merge cursor (plan F17.3).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(Count);
            writer.Add(_last);
            for (int i = 0; i < Count; i++)
            {
                writer.Add(in _areas[i]);
            }
        }

        /// <summary>Replaces the set with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Clear();
            int count = reader.ReadCount(MaxAreas);
            _last = reader.ReadInt();
            for (int i = 0; i < count; i++)
            {
                _areas[i] = reader.ReadCellRegion(Metrics);
            }

            Count = count;
        }
    }
}
