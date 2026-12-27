using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Waiting spaces at the goal: up to 6 people per cell, standing on a ring whose radius depends on how many share the cell
    /// (0 / 80 / 100 / 120 / 130 / 140), placed from angle 0 in steps of 2,048 / n; a cell that changes lays its people out
    /// again after a delay. A full cell sends the next person to the nearest free cell within 16 cells (rings around the goal's
    /// cell, walkable cells of the mover's region only). Preachers take a cell of their own at its centre, without blocking the
    /// shared places. Preallocated; no allocation.
    /// </summary>
    public sealed class WaitingSpaces : IStateHashable
    {
        private readonly MapMetrics _map;
        private readonly NavLayer _land;
        private readonly ArrivalRules _rules;
        private readonly int _perCell;
        private readonly byte[] _count;
        private readonly EntityId[] _members;
        private readonly EntityId[] _preacher;
        private readonly int[] _relayoutAt;
        private readonly int _ticksPerTurn;

        /// <summary>Waiting spaces of a map, on the walkable cells of <paramref name="land"/>.</summary>
        public WaitingSpaces(in MapMetrics map, NavLayer land, ArrivalRules rules, int ticksPerTurn = 4)
        {
            _ticksPerTurn = Math.Max(1, ticksPerTurn);
            _map = map;
            _land = land ?? throw new ArgumentNullException(nameof(land));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _perCell = rules.MaxPerCell;
            _count = new byte[map.CellCount];
            _members = new EntityId[map.CellCount * _perCell];
            _preacher = new EntityId[map.CellCount];
            _relayoutAt = new int[map.CellCount];
        }

        /// <summary>People in a cell.</summary>
        public int CountAt(int cell) => _count[cell];

        /// <summary>The preacher owning a cell, or none.</summary>
        public EntityId PreacherAt(int cell) => _preacher[cell];

        /// <summary>
        /// Claims a place for <paramref name="unit"/> near <paramref name="goal"/>: a shared place (6 per cell) or, for
        /// <see cref="ArrivalRule.OwnCellCentre"/>, a free cell of its own. False when no walkable cell of its region within
        /// the search radius has room.
        /// </summary>
        public bool TryClaim(EntityId unit, ArrivalRule rule, WorldCoord from, WorldCoord goal, out int cell, out int index)
        {
            NavMetrics m = _land.Grid.Metrics;
            int region = _land.Regions.RegionOf(m.NodeOf(from));
            CellCoord centre = _map.CellOf(goal);
            bool own = rule == ArrivalRule.OwnCellCentre;
            int radius = own ? _rules.OwnCellSearchRadiusCells : _rules.SearchRadiusCells;
            for (int r = 0; r <= radius; r++)
            {
                int length = r == 0 ? 1 : 8 * r;
                for (int i = 0; i < length; i++)
                {
                    CellCoord c = RingCell(centre, r, i);
                    int at = _map.CellIndex(c);

                    // A full cell first (cheap), then the walk check: same pick, crowded rings pass fast (plan F18.1 P0.5).
                    bool free = own ? _preacher[at].IsNone : _count[at] < _perCell;
                    if (!free || !Walkable(c, region))
                    {
                        continue;
                    }

                    if (own)
                    {
                        _preacher[at] = unit;
                        cell = at;
                        index = 0;
                        return true;
                    }

                    _members[(at * _perCell) + _count[at]] = unit;
                    index = _count[at]++;
                    cell = at;
                    return true;
                }
            }

            cell = -1;
            index = 0;
            return false;
        }

        /// <summary>Frees the place of <paramref name="unit"/>; the cell's others close up and are laid out again later.</summary>
        public void Release(EntityId unit, int cell, long tick)
        {
            if (cell < 0 || cell >= _count.Length)
            {
                return;
            }

            if (_preacher[cell] == unit)
            {
                _preacher[cell] = EntityId.None;
                return;
            }

            int start = cell * _perCell;
            int n = _count[cell];
            for (int i = 0; i < n; i++)
            {
                if (_members[start + i] != unit)
                {
                    continue;
                }

                for (int j = i; j < n - 1; j++)
                {
                    _members[start + j] = _members[start + j + 1];
                }

                _members[start + n - 1] = EntityId.None;
                _count[cell]--;
                _relayoutAt[cell] = (int)tick + RelayoutTicks;
                return;
            }
        }

        /// <summary>Ticks between a change of a cell and its new layout (the original's 10 turns, in this match's ticks).</summary>
        public int RelayoutTicks => _rules.RelayoutTurns * _ticksPerTurn;

        /// <summary>The member <paramref name="index"/> of a cell.</summary>
        public EntityId MemberAt(int cell, int index) => _members[(cell * _perCell) + index];

        /// <summary>Tick at which the cell lays its people out again (0 = nothing pending).</summary>
        public int RelayoutAt(int cell) => _relayoutAt[cell];

        /// <summary>Marks the cell's layout as done.</summary>
        public void ClearRelayout(int cell) => _relayoutAt[cell] = 0;

        /// <summary>Marks a cell to be laid out again at <paramref name="tick"/>.</summary>
        public void ScheduleRelayout(int cell, long tick) => _relayoutAt[cell] = (int)tick;

        /// <summary>Where place <paramref name="index"/> of a cell holding <paramref name="count"/> people stands.</summary>
        public WorldCoord SlotPoint(int cell, int index, int count)
        {
            WorldCoord centre = _map.CellCenter(_map.CellAt(cell));
            if (count <= 1)
            {
                return centre;
            }

            int radius = _rules.RingRadiusByCount[Math.Min(count, _perCell) - 1] << WorldCoord.SubUnitBits;
            Angle angle = Angle.FromSteps(index * Angle.StepsPerTurn / count);
            return _map.Wrap(centre + WorldOffset.FromRaw(
                (int)(((long)angle.Sin().Raw * radius) >> 16),
                (int)(((long)angle.Cos().Raw * radius) >> 16)));
        }

        /// <summary>The centre of a cell.</summary>
        public WorldCoord CellCentre(int cell) => _map.CellCenter(_map.CellAt(cell));

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int cell = 0; cell < _count.Length; cell++)
            {
                if (_count[cell] == 0 && _preacher[cell].IsNone)
                {
                    continue;
                }

                hasher.Add(cell);
                hasher.Add(_count[cell] | (_relayoutAt[cell] << 8));
                hasher.Add(_preacher[cell].Raw);
                for (int i = 0; i < _count[cell]; i++)
                {
                    hasher.Add(_members[(cell * _perCell) + i].Raw);
                }
            }
        }

        // A cell counts as walkable when the node at its centre is usable and in the mover's region.
        private bool Walkable(CellCoord cell, int region)
        {
            int node = _land.Grid.Metrics.Wrap((cell.X * 2) + 1, (cell.Z * 2) + 1);
            return _land.Grid.IsUsable(node) && (region == 0 || _land.Regions.RegionOf(node) == region);
        }

        private CellCoord RingCell(CellCoord centre, int r, int i)
        {
            if (r == 0)
            {
                return _map.WrapCell(centre.X, centre.Z);
            }

            int side = 2 * r;
            int t = i % side;
            switch (i / side)
            {
                case 0: return _map.WrapCell(centre.X - r + t, centre.Z - r);
                case 1: return _map.WrapCell(centre.X + r, centre.Z - r + t);
                case 2: return _map.WrapCell(centre.X + r - t, centre.Z + r);
                default: return _map.WrapCell(centre.X - r, centre.Z + r - t);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _map
            // not saved, fixed at build: _perCell
            writer.AddArray(_count);
            writer.AddArray(_members);
            writer.AddArray(_preacher);
            writer.AddArray(_relayoutAt);
            // not saved, fixed at build: _ticksPerTurn
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_count.AsSpan());
            reader.ReadArray(_members.AsSpan());
            reader.ReadArray(_preacher.AsSpan());
            reader.ReadArray(_relayoutAt.AsSpan());
        }
    }
}
