using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Saving;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Which building covers each cell (plan F9.4, D10): stamped when a building (or plan) is placed, cleared when it is
    /// removed. Body cells keep the building's slot and get <see cref="CellTerrainFlags.Structure"/> on the map, so land
    /// navigation does not walk them; margin cells are counted, so a regrowing tree avoids them; reincarnation site areas
    /// (F9.15) keep their tribe. Answers "what is on this cell" in O(1) for placement, picking, navigation and occupancy.
    /// Stamps and clears record the changed region for <c>navigation.refresh</c>. Hashed; no allocation after creation.
    /// </summary>
    public sealed class FootprintMap : IStateHashable, IFootprintMapView
    {
        private readonly MapLayer<FootprintCellState> _cells;
        private readonly MapGrid _map;
        private CellRegion _dirty;
        private bool _hasDirty;

        /// <summary>An empty map over <paramref name="map"/>.</summary>
        public FootprintMap(MapGrid map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _cells = new MapLayer<FootprintCellState>(map.Metrics);
        }

        /// <summary>Size and wrapping.</summary>
        public MapMetrics Metrics => _cells.Metrics;

        /// <summary>Cells stamped over another building's body (level data that overlaps; logged by the caller).</summary>
        public int Overlaps { get; private set; }

        /// <summary>The state of a cell (wrapped).</summary>
        public ref readonly FootprintCellState this[CellCoord cell] => ref _cells[cell];

        /// <summary>The slot of the building whose body covers <paramref name="cell"/>.</summary>
        public bool TryGetBuilding(CellCoord cell, out int buildingSlot)
        {
            int value = _cells[cell].Building;
            buildingSlot = value - 1;
            return value != 0;
        }

        /// <summary>The cell a building at <paramref name="position"/> is anchored on.</summary>
        public CellCoord AnchorOf(WorldCoord position) => Metrics.CellOf(position);

        /// <summary>
        /// Stamps a building's footprint: body cells take the building (and block walking when <paramref name="blocking"/>;
        /// a plan does not, plan F9.6), margin cells count one more claim.
        /// </summary>
        public void Stamp(int buildingSlot, TribeId owner, CellCoord anchor, ReadOnlySpan<FootprintCell> cells, bool blocking = true)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                FootprintCell cell = cells[i];
                var at = new CellCoord(anchor.X + cell.Offset.X, anchor.Z + cell.Offset.Z);
                ref FootprintCellState state = ref _cells[at];
                if ((cell.Flags & FootprintCellFlags.Body) != 0)
                {
                    if (state.Building != 0 && state.Building != buildingSlot + 1)
                    {
                        Overlaps++;
                    }

                    state.Building = buildingSlot + 1;
                    state.Owner = owner;
                    state.Flags = cell.Flags;
                    state.GroundChanged = false;
                    if (blocking)
                    {
                        _map.Cells[at].Flags |= CellTerrainFlags.Structure;
                        MarkDirty(at);
                    }
                }
                else if ((cell.Flags & FootprintCellFlags.Clear) != 0 && state.Margins < byte.MaxValue)
                {
                    state.Margins++;
                }
            }
        }

        /// <summary>Makes the body cells of a stamped building block walking or not (a plan that becomes a building, plan F9.7).</summary>
        public void SetBlocking(int buildingSlot, CellCoord anchor, ReadOnlySpan<FootprintCell> cells, bool blocking)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                FootprintCell cell = cells[i];
                if ((cell.Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                var at = new CellCoord(anchor.X + cell.Offset.X, anchor.Z + cell.Offset.Z);
                if (_cells[at].Building != buildingSlot + 1)
                {
                    continue;
                }

                ref CellTerrainFlags flags = ref _map.Cells[at].Flags;
                CellTerrainFlags wanted = blocking ? flags | CellTerrainFlags.Structure : flags & ~CellTerrainFlags.Structure;
                if (wanted != flags)
                {
                    flags = wanted;
                    MarkDirty(at);
                }
            }
        }

        /// <summary>Removes a footprint stamped by <see cref="Stamp"/> (body cells another building took since are left alone).</summary>
        public void Clear(int buildingSlot, CellCoord anchor, ReadOnlySpan<FootprintCell> cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                FootprintCell cell = cells[i];
                var at = new CellCoord(anchor.X + cell.Offset.X, anchor.Z + cell.Offset.Z);
                ref FootprintCellState state = ref _cells[at];
                if ((cell.Flags & FootprintCellFlags.Body) != 0)
                {
                    if (state.Building == buildingSlot + 1)
                    {
                        state.Building = 0;
                        state.Owner = TribeId.Neutral;
                        state.Flags = FootprintCellFlags.None;
                        state.GroundChanged = false;
                        _map.Cells[at].Flags &= ~CellTerrainFlags.Structure;
                        MarkDirty(at);
                    }
                }
                else if ((cell.Flags & FootprintCellFlags.Clear) != 0 && state.Margins > 0)
                {
                    state.Margins--;
                }
            }
        }

        /// <summary>
        /// Holds (or, with <paramref name="pin"/> false, frees) the ground under a footprint's body cells level: their corner
        /// points (<see cref="HeightLayer.PinCell"/>) for a <see cref="BuildingRoles.LevelGround"/> building. Holding first levels
        /// them to <paramref name="height"/> (the building's own height: uneven ground under it is levelled when it comes).
        /// </summary>
        public void PinGround(CellCoord anchor, ReadOnlySpan<FootprintCell> cells, bool pin, int height = -1)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                var cell = new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                if (pin && height >= 0)
                {
                    _map.Heights.LevelCell(cell, height);
                }
            }

            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) != 0)
                {
                    _map.Heights.PinCell(new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z), pin);
                }
            }
        }

        /// <summary>Marks or clears <see cref="FootprintCellState.GroundChanged"/> on a cell.</summary>
        public void SetGroundChanged(CellCoord cell, bool changed) => _cells[cell].GroundChanged = changed;

        /// <summary>The footprint cells of <paramref name="building"/> at its heading.</summary>
        public static ReadOnlySpan<FootprintCell> CellsOf(MatchDefinitions definitions, in BuildingData building) =>
            definitions.Building(building.Definition).Footprint.Cells(FootprintStats.QuarterOf(building.Transform.Heading));

        /// <summary>
        /// Marks <paramref name="tribe"/>'s reincarnation site area: every cell within <paramref name="areaCells"/> of
        /// <paramref name="centre"/> (a disc, dx² + dz² ≤ r² + r) and its eight neighbours, skipping building cells.
        /// </summary>
        public void MarkSite(TribeId tribe, CellCoord centre, int areaCells)
        {
            int limit = (areaCells * areaCells) + areaCells;
            for (int dz = -areaCells; dz <= areaCells; dz++)
            {
                for (int dx = -areaCells; dx <= areaCells; dx++)
                {
                    if ((dx * dx) + (dz * dz) > limit)
                    {
                        continue;
                    }

                    for (int nz = -1; nz <= 1; nz++)
                    {
                        for (int nx = -1; nx <= 1; nx++)
                        {
                            ref FootprintCellState state = ref _cells[centre.X + dx + nx, centre.Z + dz + nz];
                            if (state.Building == 0)
                            {
                                state.SiteOwner = tribe;
                            }
                        }
                    }
                }
            }
        }

        /// <summary>Unmarks <paramref name="tribe"/>'s site area around <paramref name="centre"/>.</summary>
        public void ClearSite(TribeId tribe, CellCoord centre, int areaCells)
        {
            int reach = areaCells + 1;
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    ref FootprintCellState state = ref _cells[centre.X + dx, centre.Z + dz];
                    if (state.SiteOwner == tribe)
                    {
                        state.SiteOwner = TribeId.Neutral;
                    }
                }
            }
        }

        /// <summary>
        /// Marks whether scenery that blocks walking stands on <paramref name="cell"/>
        /// (<see cref="CellTerrainFlags.Obstacle"/>), recording the cell for <c>navigation.refresh</c> when it changes.
        /// </summary>
        public void SetObstacle(CellCoord cell, bool blocked)
        {
            ref CellTerrainFlags flags = ref _map.Cells[cell].Flags;
            CellTerrainFlags wanted = blocked ? flags | CellTerrainFlags.Obstacle : flags & ~CellTerrainFlags.Obstacle;
            if (wanted != flags)
            {
                flags = wanted;
                MarkDirty(Metrics.WrapCell(cell.X, cell.Z));
            }
        }

        /// <summary>The region of body cells stamped or cleared since the last call, and forgets it. False when none.</summary>
        public bool TryTakeDirty(out CellRegion region)
        {
            region = _dirty;
            bool any = _hasDirty;
            _hasDirty = false;
            return any;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            int count = Metrics.CellCount;
            for (int i = 0; i < count; i++)
            {
                ref FootprintCellState state = ref _cells.AtIndex(i);
                hasher.Add(state.Building | (state.GroundChanged ? int.MinValue : 0));
                hasher.Add((uint)state.Owner.Raw | ((uint)state.Flags << 8) | ((uint)state.SiteOwner.Raw << 16) | ((uint)state.Margins << 24));
            }
        }

        private void MarkDirty(CellCoord cell)
        {
            var region = CellRegion.OfCell(cell, Metrics);
            _dirty = _hasDirty ? _dirty.Union(region, Metrics) : region;
            _hasDirty = true;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_dirty);
            writer.Add(_hasDirty);
            writer.Add(Overlaps);
            Span<FootprintCellState> cells = _cells.AsSpan();
            writer.Add(cells.Length);
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].WriteState(writer);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _dirty = reader.ReadCellRegion(Metrics);
            _hasDirty = reader.ReadBool();
            Overlaps = reader.ReadInt();
            Span<FootprintCellState> cells = _cells.AsSpan();
            reader.ExpectCount(cells.Length);
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].ReadState(reader);
            }
        }
    }
}
