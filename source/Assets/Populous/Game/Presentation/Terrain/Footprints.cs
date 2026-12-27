using System;
using Populous.Core.Spatial;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The marks people leave on the land they walk on: a ring of marks shared by everybody, each in the list of its cell,
    /// oldest first. The ground is lighter where they lie: 3 levels of the light table for each mark on the texel, 12 at most.
    /// Nothing fades with time: a mark goes when a newer one needs its place. View only: not saved, no part in the simulation.
    /// </summary>
    public sealed class Footprints
    {
        /// <summary>Marks kept for each 128 × 128 cells of map (<c>0x10000</c>, the original's whole map).</summary>
        public const int MarksPerOriginalMap = 0x10000;

        /// <summary>Marks a cell holds: from then on a new one takes the place of its oldest (<c>0x5dc</c>).</summary>
        public const int MaxPerCell = 1500;

        /// <summary>Texels per cell side: a mark is one, 16 units wide.</summary>
        public const int TexelsPerCell = 32;

        /// <summary>Levels of the light table a mark adds to its texel.</summary>
        public const int LevelsPerMark = 3;

        /// <summary>Most levels a texel takes.</summary>
        public const int MaxLevel = 12;

        private const int None = -1;
        private const int TexelShift = 4; // 16 units

        private readonly MapMetrics _metrics;
        private readonly int[] _cellOf;
        private readonly ushort[] _texelOf;
        private readonly int[] _next;
        private readonly int[] _oldest;
        private readonly int[] _newest;
        private readonly ushort[] _count;
        private readonly bool[] _isChanged;
        private readonly int[] _changed;
        private int _turn;

        /// <summary>No marks yet on a map of <paramref name="metrics"/>; <paramref name="capacity"/> 0 = the original's for its size.</summary>
        public Footprints(MapMetrics metrics, int capacity = 0)
        {
            _metrics = metrics;
            int marks = capacity > 0 ? capacity : Math.Max(MarksPerOriginalMap, MarksPerOriginalMap / (128 * 128) * metrics.CellCount);
            _cellOf = new int[marks];
            _texelOf = new ushort[marks];
            _next = new int[marks];
            _oldest = new int[metrics.CellCount];
            _newest = new int[metrics.CellCount];
            _count = new ushort[metrics.CellCount];
            _isChanged = new bool[metrics.CellCount];
            _changed = new int[metrics.CellCount];
            Array.Fill(_cellOf, None);
            Array.Fill(_oldest, None);
            Array.Fill(_newest, None);
        }

        /// <summary>The map the marks are on.</summary>
        public MapMetrics Metrics => _metrics;

        /// <summary>Marks kept at once.</summary>
        public int Capacity => _cellOf.Length;

        /// <summary>Cells whose marks changed since <see cref="TakeChanges"/> last emptied the list.</summary>
        public ReadOnlySpan<int> Changed => _changed.AsSpan(0, ChangedCount);

        /// <summary>Length of <see cref="Changed"/>.</summary>
        public int ChangedCount { get; private set; }

        /// <summary>Marks on cell <paramref name="cell"/>.</summary>
        public int CountAt(int cell) => _count[cell];

        /// <summary>The print of somebody walking at <paramref name="at"/> this turn: four marks, a square of 32 units.</summary>
        public void Add(WorldCoord at)
        {
            int x = at.RawX >> WorldCoord.SubUnitBits;
            int z = at.RawZ >> WorldCoord.SubUnitBits;
            AddMark(x, z);
            AddMark(x - 16, z);
            AddMark(x - 16, z - 16);
            AddMark(x, z - 16);
        }

        /// <summary>The changed cells were read: starts the list again.</summary>
        public void TakeChanges()
        {
            for (int i = 0; i < ChangedCount; i++)
            {
                _isChanged[_changed[i]] = false;
            }

            ChangedCount = 0;
        }

        /// <summary>
        /// The levels of cell <paramref name="cell"/>'s texels, row by row, into <paramref name="levels"/>
        /// (<see cref="TexelsPerCell"/>² long).
        /// </summary>
        public void Levels(int cell, Span<byte> levels)
        {
            levels.Clear();
            for (int mark = _oldest[cell]; mark != None; mark = _next[mark])
            {
                ref byte level = ref levels[_texelOf[mark]];
                level = (byte)Math.Min(MaxLevel, level + LevelsPerMark);
            }
        }

        private void AddMark(int x, int z)
        {
            CellCoord at = _metrics.WrapCell(x >> MapMetrics.UnitsPerCellShift, z >> MapMetrics.UnitsPerCellShift);
            int cell = _metrics.CellIndex(at);

            // the ring gives the next place; a full cell gives its own oldest one instead. A place in use belongs to some cell,
            // which loses its oldest mark (not always the one of that place: the freed place is then the oldest's).
            int place = _turn;
            _turn = _turn + 1 < Capacity ? _turn + 1 : 0;
            if (_count[cell] >= MaxPerCell)
            {
                place = _oldest[cell];
            }

            if (_cellOf[place] != None)
            {
                place = DropOldest(_cellOf[place]);
            }

            _cellOf[place] = cell;
            _texelOf[place] = (ushort)((((z >> TexelShift) & (TexelsPerCell - 1)) * TexelsPerCell) + ((x >> TexelShift) & (TexelsPerCell - 1)));
            _next[place] = None;
            if (_newest[cell] == None)
            {
                _oldest[cell] = place;
            }
            else
            {
                _next[_newest[cell]] = place;
            }

            _newest[cell] = place;
            _count[cell]++;
            MarkChanged(cell);
        }

        private int DropOldest(int cell)
        {
            int place = _oldest[cell];
            _oldest[cell] = _next[place];
            if (_oldest[cell] == None)
            {
                _newest[cell] = None;
            }

            _cellOf[place] = None;
            _count[cell]--;
            MarkChanged(cell);
            return place;
        }

        private void MarkChanged(int cell)
        {
            if (!_isChanged[cell])
            {
                _isChanged[cell] = true;
                _changed[ChangedCount++] = cell;
            }
        }
    }
}
