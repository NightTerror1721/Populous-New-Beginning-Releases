using System;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// A tribe's territory: for every cell, the squared distance in cells to the nearest own building (not a plan), up to
    /// <see cref="MaxRadiusCells"/>. The original marks a disc of land round every building and any enemy person or building on
    /// it is an intruder; here the same field answers the territory (<c>territoryCells</c>, land only), the warning ring past
    /// it (<c>warnCells</c>, water too) and the pursuit edge. Rebuilt when the tribe's buildings change (checked each Threats
    /// turn); saved as the building cells it was built from, so a loaded game answers between two turns exactly as the running
    /// one. Not hashed (the threats it makes are). No allocation after the first build for a map size and radius (the cell list
    /// doubles when full).
    /// </summary>
    public sealed class TribeTerritory
    {
        /// <summary>A cell farther than <see cref="MaxRadiusCells"/> from every own building.</summary>
        public const ushort Far = ushort.MaxValue;

        private ushort[] _near = Array.Empty<ushort>();
        private int[] _offsets = Array.Empty<int>(); // packed dx (low 16, signed) | dz (high 16, signed)
        private ushort[] _offsetSquares = Array.Empty<ushort>();
        private int _offsetRadius = -1;
        private int[] _cells = new int[64];
        private int _cellCount;
        private int _side;
        private int _mask;
        private ulong _signature;
        private bool _built;

        /// <summary>How far the field reaches, cells (the last <see cref="Refresh"/>).</summary>
        public int MaxRadiusCells { get; private set; }

        /// <summary>Whether the tribe has any building (not a plan).</summary>
        public bool HasAny { get; private set; }

        /// <summary>
        /// Rebuilds the field when the tribe's buildings (slot, cell, plan or not) or <paramref name="maxRadiusCells"/> changed since
        /// the last call; true when it did.
        /// </summary>
        public bool Refresh(IWorldView view, TribeId tribe, int maxRadiusCells)
        {
            MapMetrics metrics = view.Map.Metrics;
            int radius = Math.Max(0, Math.Min(maxRadiusCells, 255));
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            ulong signature = 1469598103934665603UL;
            int count = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (Counts(buildings, slot, tribe))
                {
                    int cell = metrics.CellIndex(metrics.CellOf(buildings.Read(slot).Transform.Position));
                    signature = (signature ^ (ulong)(uint)((slot << 1) ^ (cell << 20) ^ cell)) * 1099511628211UL;
                    count++;
                }
            }

            signature ^= (ulong)count << 40;
            if (_built && signature == _signature && radius == MaxRadiusCells && _side == metrics.CellsPerSide)
            {
                return false;
            }

            _cellCount = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (Counts(buildings, slot, tribe))
                {
                    if (_cellCount == _cells.Length)
                    {
                        Array.Resize(ref _cells, Math.Max(64, _cells.Length * 2));
                    }

                    _cells[_cellCount++] = metrics.CellIndex(metrics.CellOf(buildings.Read(slot).Transform.Position));
                }
            }

            _signature = signature;
            Build(metrics.CellsPerSide, radius);
            return true;
        }

        /// <summary>Squared distance in cells from <paramref name="cell"/> to the nearest own building, <see cref="Far"/> past the field.</summary>
        public int SquaredCells(CellCoord cell) =>
            _side == 0 ? Far : _near[(cell.X & _mask) + ((cell.Z & _mask) * _side)];

        /// <summary>Whether <paramref name="cell"/> lies within <paramref name="radiusCells"/> of an own building (land or water).</summary>
        public bool IsWithin(CellCoord cell, int radiusCells)
        {
            int squared = SquaredCells(cell);
            return squared != Far && squared <= radiusCells * radiusCells;
        }

        /// <summary>Whether <paramref name="at"/> lies within <paramref name="radiusCells"/> of an own building (land or water).</summary>
        public bool IsWithin(IWorldView view, WorldCoord at, int radiusCells) => IsWithin(view.Map.Metrics.CellOf(at), radiusCells);

        /// <summary>Whether <paramref name="at"/> is territory: land within <paramref name="radiusCells"/> of an own building
        /// (the original: land cells only).</summary>
        public bool IsTerritory(IWorldView view, WorldCoord at, int radiusCells)
        {
            CellCoord cell = view.Map.Metrics.CellOf(at);
            return IsWithin(cell, radiusCells) && ShoreShapes.ClassOf(view.Map.Cells[cell].Shore) != TerrainClass.Sea;
        }

        /// <summary>Forgets the field (the next <see cref="Refresh"/> rebuilds it), e.g. after a load.</summary>
        public void Invalidate() => _built = false;

        private static bool Counts(EntityPoolView<BuildingData> buildings, int slot, TribeId tribe)
        {
            if (!buildings.IsAliveSlot(slot))
            {
                return false;
            }

            ref readonly BuildingData building = ref buildings.Read(slot);
            return building.Owner == tribe && building.Phase != BuildingPhase.None && building.Phase != BuildingPhase.Plan;
        }

        private void Build(int side, int radius)
        {
            if (_near.Length != side * side)
            {
                _near = new ushort[side * side];
            }

            _side = side;
            _mask = side - 1;
            int shift = 0;
            while ((1 << shift) < side)
            {
                shift++;
            }

            MaxRadiusCells = radius;
            HasAny = _cellCount > 0;
            EnsureOffsets(radius);
            Array.Fill(_near, Far);
            for (int c = 0; c < _cellCount; c++)
            {
                int cx = _cells[c] & _mask;
                int cz = (_cells[c] >> shift) & _mask;
                for (int i = 0; i < _offsets.Length; i++)
                {
                    int packed = _offsets[i];
                    int x = (cx + (short)(packed & 0xFFFF)) & _mask;
                    int z = (cz + (short)(packed >> 16)) & _mask;
                    int index = x + (z * side);
                    if (_offsetSquares[i] < _near[index])
                    {
                        _near[index] = _offsetSquares[i];
                    }
                }
            }

            _built = true;
        }

        /// <summary>Writes the state (plan F17.3, by hand): the cells and radius it was built from, so a load rebuilds the same field.</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_built);
            writer.Add(_signature);
            writer.Add(_side);
            writer.Add(MaxRadiusCells);
            writer.Add(_cellCount);
            writer.AddArray(_cells);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote and rebuilds the field.</summary>
        internal void ReadState(StateReader reader)
        {
            bool built = reader.ReadBool();
            _signature = reader.ReadULong();
            int side = reader.ReadInt();
            int radius = reader.ReadInt();
            int count = reader.ReadInt();
            reader.ReadArray(ref _cells, 1 << 24);
            if (count < 0 || count > _cells.Length)
            {
                throw new StateFormatException("territory: " + count + " building cells, " + _cells.Length + " kept");
            }

            _cellCount = count;
            if (!built || !MapMetrics.IsSupported(side) || radius < 0 || radius > 255)
            {
                _built = false;
                _side = 0;
                HasAny = false;
                MaxRadiusCells = 0;
                return;
            }

            Build(side, radius);
        }

        // Every (dx, dz) with dx² + dz² ≤ radius², once per radius.
        private void EnsureOffsets(int radius)
        {
            if (_offsetRadius == radius)
            {
                return;
            }

            int count = 0;
            int squared = radius * radius;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if ((dx * dx) + (dz * dz) <= squared)
                    {
                        count++;
                    }
                }
            }

            _offsets = new int[count];
            _offsetSquares = new ushort[count];
            int n = 0;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int d = (dx * dx) + (dz * dz);
                    if (d <= squared)
                    {
                        _offsets[n] = (dx & 0xFFFF) | (dz << 16);
                        _offsetSquares[n] = (ushort)d;
                        n++;
                    }
                }
            }

            _offsetRadius = radius;
        }
    }
}
