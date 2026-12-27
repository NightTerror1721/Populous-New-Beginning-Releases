using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Where a plan may go: one rule set for the build preview, the place command, the AI (F16) and scripts (F15). Read only
    /// and allocation-free; numbers from <c>economy.placement</c>.
    /// </summary>
    /// <remarks>
    /// Order: availability; plans in progress; per body cell blocking scenery, reincarnation site, destroyed land,
    /// exploration, other buildings (the cell and the 3 × 3 around), slope, then land (every cell of the 3 × 3 around;
    /// coast and sea-level cells skip it) and coast (land with water within <c>coastWaterCells</c>); margin cells; near own;
    /// the door. The first failure is the answer; every cell's own reason can go to the caller for the preview.
    /// </remarks>
    public sealed class PlacementRules
    {
        private readonly World _world;

        internal PlacementRules(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>The numbers used.</summary>
        public PlacementLimits Limits => _world.Definitions.Source.Economy.Placement;

        /// <summary>
        /// Checks <paramref name="query"/>. <paramref name="cellReasons"/> (optional; one entry per footprint cell, in the
        /// order of <see cref="FootprintStats.Cells"/>) gets each cell's own reason (<see cref="PlacementReason.Ok"/> when the
        /// cell is fine) for the preview.
        /// </summary>
        public PlacementResult Check(in PlacementQuery query, Span<PlacementReason> cellReasons = default)
        {
            MatchDefinitions definitions = _world.Definitions;
            if (query.Building.Value >= definitions.BuildingCount)
            {
                return new PlacementResult(PlacementReason.NotAvailable, query.Anchor);
            }

            ref readonly BuildingStats stats = ref definitions.Building(query.Building);
            ReadOnlySpan<FootprintCell> cells = stats.Footprint.Cells(query.Quarter);
            PlacementLimits limits = Limits;
            CellCoord anchor = _world.Map.Metrics.WrapCell(query.Anchor.X, query.Anchor.Z);
            bool coastal = stats.Has(BuildingRoles.Coastal);

            var result = new PlacementResult(PlacementReason.Ok, anchor);
            if (query.Tribe.IsNeutral || stats.Has(BuildingRoles.LevelOnly) || !_world.Tribes.IsAvailable(query.Tribe, query.Building))
            {
                result = new PlacementResult(PlacementReason.NotAvailable, anchor);
            }
            else if (limits.MaxPlansInProgress > 0 && _world.Tribes[query.Tribe].PlansInProgress >= limits.MaxPlansInProgress)
            {
                result = new PlacementResult(PlacementReason.TooManyPlans, anchor);
            }
            else if (_world.Tribes.MaxBuildings(query.Tribe) > 0
                && _world.Tribes[query.Tribe].PlansInProgress + _world.Tribes[query.Tribe].Buildings >= _world.Tribes.MaxBuildings(query.Tribe))
            {
                // The level's buildings cap (plan F19.5, P7 as the 1.5 lobby): plans count, so a cap cannot be overrun.
                result = new PlacementResult(PlacementReason.TooManyPlans, anchor);
            }

            // Body cells first, then margins (the original's order), each cell's reason kept for the preview.
            PlacementReason firstBody = PlacementReason.Ok;
            PlacementReason firstMargin = PlacementReason.Ok;
            CellCoord bodyCell = anchor;
            CellCoord marginCell = anchor;
            for (int i = 0; i < cells.Length; i++)
            {
                FootprintCell cell = cells[i];
                var at = new CellCoord(anchor.X + cell.Offset.X, anchor.Z + cell.Offset.Z);
                PlacementReason reason = PlacementReason.Ok;
                if ((cell.Flags & FootprintCellFlags.Body) != 0)
                {
                    reason = CheckBody(query.Tribe, at, cell.Flags, coastal, limits);
                    if (reason != PlacementReason.Ok && firstBody == PlacementReason.Ok)
                    {
                        firstBody = reason;
                        bodyCell = at;
                    }
                }
                else if ((cell.Flags & FootprintCellFlags.Clear) != 0 && _world.Footprints[at].Building != 0)
                {
                    reason = PlacementReason.MarginBlocked;
                    if (firstMargin == PlacementReason.Ok)
                    {
                        firstMargin = reason;
                        marginCell = at;
                    }
                }

                if (i < cellReasons.Length)
                {
                    cellReasons[i] = reason;
                }
            }

            if (!result.Ok)
            {
                return result;
            }

            if (firstBody != PlacementReason.Ok)
            {
                return new PlacementResult(firstBody, bodyCell);
            }

            if (firstMargin != PlacementReason.Ok)
            {
                return new PlacementResult(firstMargin, marginCell);
            }

            int near = coastal ? limits.CoastalNearOwnCells : limits.NearOwnCells;
            if (near > 0 && !stats.Has(BuildingRoles.NearExempt) && !IsNearOwn(query.Tribe, anchor, cells, near))
            {
                return new PlacementResult(PlacementReason.TooFarFromOwn, anchor);
            }

            if (!IsStandable(anchor, stats.Footprint.Entrance(query.Quarter), out CellCoord door))
            {
                return new PlacementResult(PlacementReason.EntranceBlocked, door);
            }

            return result;
        }

        /// <summary>
        /// Whether a guard post may go on <paramref name="cell"/>: land, no building or plan on it, no blocking scenery (trees
        /// are fine).
        /// </summary>
        public bool IsFreeForPost(CellCoord cell)
        {
            CellCoord wrapped = _world.Map.Metrics.WrapCell(cell.X, cell.Z);
            return IsLand(wrapped) && _world.Footprints[wrapped].Building == 0 && !HasBlockingScenery(wrapped);
        }

        private PlacementReason CheckBody(TribeId tribe, CellCoord cell, FootprintCellFlags flags, bool coastal, PlacementLimits limits)
        {
            MapGrid map = _world.Map;
            if (HasBlockingScenery(cell))
            {
                return PlacementReason.BlockedByScenery;
            }

            if (!_world.Footprints[cell].SiteOwner.IsNeutral)
            {
                return PlacementReason.OnReincarnationSite;
            }

            if (_world.ScorchedLand.IsDestroyedLand(_world.Map.Metrics.WrapCell(cell.X, cell.Z)))
            {
                return PlacementReason.DestroyedLand;
            }

            if (limits.ExploredOnly && !_world.Exploration.IsExplored(tribe, cell))
            {
                return PlacementReason.Unexplored;
            }

            // The cell and the 3 × 3 around it hold no other building.
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (_world.Footprints[new CellCoord(cell.X + dx, cell.Z + dz)].Building != 0)
                    {
                        return PlacementReason.Occupied;
                    }
                }
            }

            CellCorners corners = CellCorners.Of(map.Heights, cell.X, cell.Z);
            int min = Math.Min(Math.Min(corners.H00, corners.H10), Math.Min(corners.H01, corners.H11));
            int max = Math.Max(Math.Max(corners.H00, corners.H10), Math.Max(corners.H01, corners.H11));
            if (max - min > (coastal ? limits.CoastSlopeLimit : limits.SlopeLimit))
            {
                return PlacementReason.TooSteep;
            }

            if ((flags & FootprintCellFlags.Coast) != 0)
            {
                return IsLand(cell) && HasWaterWithin(cell, limits.CoastWaterCells) ? PlacementReason.Ok : PlacementReason.NeedsCoast;
            }

            if ((flags & FootprintCellFlags.SeaLevel) != 0)
            {
                return PlacementReason.Ok;
            }

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!IsLand(new CellCoord(cell.X + dx, cell.Z + dz)))
                    {
                        return PlacementReason.NotLand;
                    }
                }
            }

            return PlacementReason.Ok;
        }

        // The original's shore class "land": the cell and its three neighbours at its far corner are not open sea.
        private bool IsLand(CellCoord cell) => _world.Map.Cells[cell].Shore == ShoreShape.Land;

        private bool HasWaterWithin(CellCoord cell, int cells)
        {
            for (int dz = -cells; dz <= cells; dz++)
            {
                for (int dx = -cells; dx <= cells; dx++)
                {
                    if (!IsLand(new CellCoord(cell.X + dx, cell.Z + dz)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool HasBlockingScenery(CellCoord cell)
        {
            EntityRegistry entities = _world.Entities;
            EntityPool<SceneryData> scenery = entities.Scenery;
            for (int slot = entities.SceneryIndex.First(entities.Metrics.CellIndex(cell)); slot >= 0; slot = entities.SceneryIndex.Next(slot))
            {
                if ((entities.Definitions.Scenery(scenery.ReadAtSlot(slot).Definition).Roles & SceneryRoles.BlocksBuilding) != 0
                    && !scenery.IsDestroyRequested(scenery.IdAt(slot)))
                {
                    return true;
                }
            }

            return false;
        }

        // D26: some own cell within the distance of a body cell: a built own building (an upgrading hut counts, plans and
        // buildings under construction do not) or the tribe's own reincarnation site area.
        private bool IsNearOwn(TribeId tribe, CellCoord anchor, ReadOnlySpan<FootprintCell> cells, int distance)
        {
            FootprintMap footprints = _world.Footprints;
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            MatchDefinitions definitions = _world.Definitions;
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                int cx = anchor.X + cells[i].Offset.X;
                int cz = anchor.Z + cells[i].Offset.Z;
                for (int dz = -distance; dz <= distance; dz++)
                {
                    for (int dx = -distance; dx <= distance; dx++)
                    {
                        ref readonly FootprintCellState state = ref footprints[new CellCoord(cx + dx, cz + dz)];
                        if (state.SiteOwner == tribe)
                        {
                            return true;
                        }

                        if (state.Building != 0 && state.Owner == tribe)
                        {
                            ref readonly BuildingData building = ref buildings.ReadAtSlot(state.Building - 1);
                            if (CountsAsBuilt(in building, definitions.Building(building.Definition)))
                            {
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        // A damaged building under repair (Repairing) still stands: it counts as built.
        private static bool CountsAsBuilt(in BuildingData building, in BuildingStats stats) =>
            building.Phase == BuildingPhase.Active || building.Phase == BuildingPhase.Collapsing
            || (building.Phase == BuildingPhase.Construction && (stats.IsUpgradeStage || building.Repairing));

        // Someone could stand at the door point: land, no building body, not no-access.
        private bool IsStandable(CellCoord anchor, WorldOffset entrance, out CellCoord door)
        {
            MapMetrics metrics = _world.Map.Metrics;
            WorldCoord point = metrics.Wrap(metrics.CellCenter(anchor) + entrance);
            door = metrics.CellOf(point);
            return _world.Footprints[door].Building == 0
                && (_world.Map.Cells[door].Flags & CellTerrainFlags.NoAccess) == 0
                && ShoreLand.IsLandAt(_world.Map, point);
        }
    }
}
